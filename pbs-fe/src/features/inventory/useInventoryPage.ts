import { ChangeEvent, FormEvent, useMemo, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { createInventoryTransactions, getInventoryTransactions } from '../../api/inventory.api';
import { getErrorMessage } from '../../api/client';
import type { InventoryStockItem, InventoryTransactionItem, LossSummary, PendingTransfer } from '../../types/payments';

const MAX_FILE_BYTES = 2 * 1024 * 1024;
const MAX_IMPORT_ROWS = 500;
const MAX_QTY = 100_000;
const MAX_EXPORT_PAGES = 200; // 200 trang x 50 = 10.000 bút toán
const TEMPLATE_HEADERS = ['SKU', 'Tên sản phẩm (tham khảo)', 'Số lượng nhập'];
const TRANSFER_HEADERS = ['SKU', 'Tên sản phẩm (tham khảo)', 'Số lượng chuyển'];

export interface LedgerFilter {
  fromDate?: string;
  toDate?: string;
  type?: string;
}

interface RawRow {
  line: number;
  sku: string;
  qtyText: string;
}

export interface PreviewRow extends RawRow {
  productId: number;
  productName: string;
  quantity: number;
  stockBefore: number;
  error: string | null;
}

type Cell = string | number | Date;

// Excel không lưu múi giờ: ghi đúng giờ địa phương đang hiển thị trên màn hình.
function toExcelDate(iso: string) {
  const d = new Date(iso);
  return new Date(Date.UTC(d.getFullYear(), d.getMonth(), d.getDate(), d.getHours(), d.getMinutes(), d.getSeconds()));
}

async function loadExcel() {
  const { default: ExcelJS } = await import('exceljs');
  return ExcelJS;
}

// Chuỗi được ghi thành ô dạng chữ, nên nội dung bắt đầu bằng "=" không bị Excel chạy như công thức.
async function downloadSheet(fileName: string, sheetName: string, headers: string[], rows: Cell[][]) {
  const ExcelJS = await loadExcel();
  const wb = new ExcelJS.Workbook();
  const ws = wb.addWorksheet(sheetName, { views: [{ state: 'frozen', ySplit: 1 }] });
  ws.addRow(headers).font = { bold: true };
  for (const row of rows) ws.addRow(row);
  ws.columns.forEach((col, i) => {
    const longest = Math.max(headers[i].length, ...rows.map((r) => (r[i] instanceof Date ? 18 : String(r[i] ?? '').length)));
    col.width = Math.min(50, longest + 3);
    if (rows[0]?.[i] instanceof Date) col.numFmt = 'dd/mm/yyyy hh:mm';
  });
  const buffer = await wb.xlsx.writeBuffer();
  const url = URL.createObjectURL(new Blob([buffer], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' }));
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  a.click();
  URL.revokeObjectURL(url);
}

async function readImportFile(file: File, qtyHeader = TEMPLATE_HEADERS[2]): Promise<RawRow[]> {
  if (!file.name.toLowerCase().endsWith('.xlsx')) throw new Error('Chỉ nhận file .xlsx.');
  if (file.size > MAX_FILE_BYTES) throw new Error('File quá 2 MB.');
  const ExcelJS = await loadExcel();
  const wb = new ExcelJS.Workbook();
  try {
    await wb.xlsx.load(await file.arrayBuffer());
  } catch {
    throw new Error('Không đọc được file Excel.');
  }
  const ws = wb.worksheets[0];
  const header = (col: number) => ws?.getRow(1).getCell(col).text.trim().toLowerCase();
  if (!ws || header(1) !== 'sku' || header(3) !== qtyHeader.toLowerCase()) {
    throw new Error('File không đúng mẫu. Hãy bấm "Tải file mẫu" rồi điền vào đó.');
  }
  const rows: RawRow[] = [];
  ws.eachRow((row, line) => {
    if (line === 1) return;
    const sku = row.getCell(1).text.trim().toUpperCase();
    const cell = row.getCell(3);
    const value = cell.formula ? cell.result : cell.value;
    const qtyText = value === null || value === undefined ? '' : String(value).trim();
    if (qtyText === '') return; // dòng không nhập số lượng: bỏ qua
    rows.push({ line, sku, qtyText });
  });
  if (rows.length === 0) throw new Error('Chưa có dòng nào điền số lượng.');
  if (rows.length > MAX_IMPORT_ROWS) throw new Error(`Tối đa ${MAX_IMPORT_ROWS} dòng mỗi file.`);
  return rows;
}

function toPreview(rows: RawRow[], stocks: InventoryStockItem[]): PreviewRow[] {
  const bySku = new Map(stocks.map((s) => [s.sku.toUpperCase(), s]));
  const count = new Map<string, number>();
  for (const r of rows) count.set(r.sku, (count.get(r.sku) ?? 0) + 1);
  return rows.map((r) => {
    const stock = bySku.get(r.sku);
    const quantity = /^\d+$/.test(r.qtyText) ? Number(r.qtyText) : 0;
    let error: string | null = null;
    if (!r.sku) error = 'Thiếu SKU';
    else if (!stock) error = 'SKU không tồn tại hoặc đã ngừng bán';
    else if ((count.get(r.sku) ?? 0) > 1) error = 'SKU bị lặp, hãy gộp thành một dòng';
    else if (quantity < 1 || quantity > MAX_QTY) error = `Số lượng phải là số nguyên từ 1 đến ${MAX_QTY}`;
    return {
      ...r,
      quantity,
      productId: stock?.productId ?? 0,
      productName: stock?.productName ?? '',
      stockBefore: stock?.stockQuantity ?? 0,
      error,
    };
  });
}

const today = () => new Date().toLocaleDateString('sv-SE');

export function useInventoryExport() {
  const [exporting, setExporting] = useState(false);
  const [exportError, setExportError] = useState<string | null>(null);

  const run = async (job: () => Promise<void>) => {
    setExporting(true);
    setExportError(null);
    try {
      await job();
    } catch (e) {
      setExportError(getErrorMessage(e));
    } finally {
      setExporting(false);
    }
  };

  const exportStocks = (stocks: InventoryStockItem[], includeCost: boolean) =>
    run(() =>
      downloadSheet(
        `ton-kho-${today()}.xlsx`,
        'Tồn kho',
        ['Chi nhánh', 'SKU', 'Sản phẩm', 'Tồn kho', 'Trạng thái', 'Giá bán', ...(includeCost ? ['Giá vốn'] : []), 'Cập nhật'],
        stocks.map((s) => [
          s.branchName,
          s.sku,
          s.productName,
          s.stockQuantity,
          s.stockQuantity === 0 ? 'Hết hàng' : s.isLowStock ? 'Sắp hết hàng' : 'Ổn định',
          s.unitPrice,
          ...(includeCost ? [s.costPrice ?? ''] : []),
          toExcelDate(s.updatedAt),
        ]),
      ),
    );

  const exportLedger = (filter: LedgerFilter) =>
    run(async () => {
      const byId = new Map<number, InventoryTransactionItem>();
      for (let page = 1; ; page++) {
        const { data, meta } = await getInventoryTransactions({ ...filter, page, pageSize: 50 });
        const total = meta?.total ?? 0;
        if (total > MAX_EXPORT_PAGES * 50) throw new Error('Quá 10.000 bút toán, hãy thu hẹp khoảng ngày.');
        for (const t of data.transactions) byId.set(t.transactionId, t);
        if (page * 50 >= total) break;
      }
      await downloadSheet(
        `so-cai-kho-${today()}.xlsx`,
        'Sổ cái',
        ['Thời gian', 'Chi nhánh', 'Loại', 'SKU', 'Sản phẩm', 'Thay đổi', 'Mã tham chiếu', 'Ghi chú', 'Người thực hiện'],
        [...byId.values()].map((t) => [
          toExcelDate(t.createdAt),
          t.branchName,
          t.type,
          t.sku,
          t.productName,
          t.quantityDelta,
          t.referenceCode ?? '',
          t.note,
          t.performedByName,
        ]),
      );
    });

  const exportLoss = (rows: LossSummary[]) =>
    run(() =>
      downloadSheet(
        `that-thoat-${today()}.xlsx`,
        'Thất thoát',
        ['Chi nhánh', 'Người ghi', 'Dùng nội bộ', 'Hỏng', 'Kiểm kê giảm', 'Kiểm kê tăng', 'Giá trị giảm'],
        rows.map((r) => [r.branchName, r.userName, r.internalUseQty, r.damagedQty, r.adjustDownQty, r.adjustUpQty, r.lossValue]),
      ),
    );

  return { exporting, exportError, exportStocks, exportLedger, exportLoss };
}

export function useStockImport(stocks: InventoryStockItem[], isAdmin: boolean, onDone: (message: string) => void) {
  const qc = useQueryClient();
  const [branchId, setBranchId] = useState(0);
  const [lines, setLines] = useState<ProductLine[]>([{ productId: 0, quantity: 1 }]);
  const [refCode, setRefCode] = useState('');
  const [note, setNote] = useState('');
  const [error, setError] = useState<string | null>(null);

  const activeBranchId = branchId || stocks[0]?.branchId || 0;
  const branchStocks = useMemo(() => stocks.filter((s) => s.branchId === activeBranchId), [stocks, activeBranchId]);

  const lineError = (line: ProductLine) => {
    if (!branchStocks.some((s) => s.productId === line.productId)) return 'Chọn sản phẩm';
    if (lines.filter((l) => l.productId === line.productId).length > 1) return 'Sản phẩm bị lặp';
    if (!Number.isInteger(line.quantity) || line.quantity < 1 || line.quantity > MAX_QTY) return `Số lượng phải từ 1 đến ${MAX_QTY}`;
    return null;
  };

  const mutation = useMutation({
    mutationFn: createInventoryTransactions,
    onSuccess: (created) => {
      onDone(`Đã nhập kho ${created.length} sản phẩm theo phiếu ${created[0]?.referenceCode}.`);
      void qc.invalidateQueries({ queryKey: ['inventory-stocks'] });
      void qc.invalidateQueries({ queryKey: ['inventory-transactions'] });
    },
    onError: (e) => setError(getErrorMessage(e)),
  });

  const reset = () => {
    setLines([{ productId: 0, quantity: 1 }]);
    setRefCode('');
    setNote('');
    setError(null);
  };

  // File chỉ để điền nhanh các dòng; người nhập vẫn kiểm tra và sửa được trên form.
  const onFile = async (e: ChangeEvent<HTMLInputElement>) => {
    const input = e.target;
    const file = input.files?.[0];
    if (!file) return;
    setError(null);
    try {
      const preview = toPreview(await readImportFile(file), branchStocks);
      const bad = preview.filter((r) => r.error);
      if (bad.length > 0) throw new Error(bad.slice(0, 5).map((r) => `Dòng ${r.line}: ${r.error}`).join('; '));
      setLines(preview.map((r) => ({ productId: r.productId, quantity: r.quantity })));
    } catch (ex) {
      setError((ex as Error).message);
    } finally {
      input.value = ''; // cho phép chọn lại đúng file đó sau khi sửa
    }
  };

  const downloadTemplate = () =>
    downloadSheet(
      'mau-nhap-kho.xlsx',
      'Nhập kho',
      TEMPLATE_HEADERS,
      branchStocks.map((s) => [s.sku, s.productName, '']),
    ).catch((e) => setError(getErrorMessage(e)));

  const canSubmit = lines.length > 0 && lines.every((l) => !lineError(l)) && !!refCode.trim() && !!note.trim() && !mutation.isPending;

  const submit = (e: FormEvent) => {
    e.preventDefault();
    if (!canSubmit) return;
    setError(null);
    mutation.mutate({
      type: 'STOCK_IN',
      branchId: isAdmin ? activeBranchId : null,
      referenceCode: refCode.trim(),
      note: note.trim(),
      items: lines.map((l) => ({ productId: l.productId, quantityDelta: l.quantity })),
    });
  };

  return {
    reset,
    setBranchId: (id: number) => {
      setBranchId(id);
      setLines([{ productId: 0, quantity: 1 }]);
    },
    branchStocks,
    lines,
    addLine: () => setLines((ls) => [...ls, { productId: 0, quantity: 1 }]),
    removeLine: (index: number) => setLines((ls) => ls.filter((_, i) => i !== index)),
    setLine: (index: number, patch: Partial<ProductLine>) =>
      setLines((ls) => ls.map((l, i) => (i === index ? { ...l, ...patch } : l))),
    lineError,
    refCode,
    setRefCode,
    note,
    setNote,
    error,
    onFile,
    downloadTemplate,
    canSubmit,
    pending: mutation.isPending,
    submit,
  };
}

export interface ProductLine {
  productId: number;
  quantity: number;
}

export function useStockTransfer(
  stocks: InventoryStockItem[],
  branches: { branchId: number; name: string }[],
  isAdmin: boolean,
  onDone: (message: string) => void,
) {
  const qc = useQueryClient();
  const [open, setOpen] = useState(false);
  const [fromId, setFromId] = useState(0);
  const [toId, setToId] = useState(0);
  const [lines, setLines] = useState<ProductLine[]>([]);
  const [note, setNote] = useState('');
  const [receiving, setReceiving] = useState<PendingTransfer | null>(null);
  const [error, setError] = useState<string | null>(null);

  const activeFromId = fromId || stocks[0]?.branchId || 0;
  const destinations = branches.filter((b) => b.branchId !== activeFromId);
  const activeToId = destinations.some((b) => b.branchId === toId) ? toId : (destinations[0]?.branchId ?? 0);
  const fromStocks = useMemo(() => stocks.filter((s) => s.branchId === activeFromId), [stocks, activeFromId]);

  const lineError = (line: ProductLine) => {
    const stock = fromStocks.find((s) => s.productId === line.productId);
    if (!stock) return 'Chọn sản phẩm';
    if (lines.filter((l) => l.productId === line.productId).length > 1) return 'Sản phẩm bị lặp';
    if (!Number.isInteger(line.quantity) || line.quantity < 1) return 'Số lượng phải từ 1';
    if (line.quantity > stock.stockQuantity) return `Chỉ còn ${stock.stockQuantity}`;
    return null;
  };

  const mutation = useMutation({
    mutationFn: createInventoryTransactions,
    onSuccess: (created) => {
      setOpen(false);
      setReceiving(null);
      setError(null);
      onDone(
        created[0]?.type === 'TRANSFER_IN'
          ? `Đã nhận ${created.length} sản phẩm theo phiếu ${created[0].referenceCode}.`
          : `Đã gửi phiếu ${created[0]?.referenceCode}. Chờ chi nhánh nhận xác nhận.`,
      );
      void qc.invalidateQueries({ queryKey: ['inventory-stocks'] });
      void qc.invalidateQueries({ queryKey: ['inventory-transactions'] });
    },
    onError: (e) => {
      setError(getErrorMessage(e));
      void qc.invalidateQueries({ queryKey: ['inventory-transactions'] });
    },
  });

  const openModal = () => {
    setLines([{ productId: 0, quantity: 1 }]);
    setNote('');
    setError(null);
    setOpen(true);
  };

  const downloadTemplate = () =>
    downloadSheet(
      'mau-chuyen-kho.xlsx',
      'Chuyển kho',
      TRANSFER_HEADERS,
      fromStocks.map((s) => [s.sku, s.productName, '']),
    ).catch((e) => setError(getErrorMessage(e)));

  // File chỉ để điền nhanh các dòng; người gửi vẫn kiểm tra và sửa được trên form.
  const onFile = async (e: ChangeEvent<HTMLInputElement>) => {
    const input = e.target;
    const file = input.files?.[0];
    if (!file) return;
    setError(null);
    try {
      const preview = toPreview(await readImportFile(file, TRANSFER_HEADERS[2]), fromStocks);
      const bad = preview.filter((r) => r.error);
      if (bad.length > 0) throw new Error(bad.slice(0, 5).map((r) => `Dòng ${r.line}: ${r.error}`).join('; '));
      setLines(preview.map((r) => ({ productId: r.productId, quantity: r.quantity })));
    } catch (ex) {
      setError((ex as Error).message);
    } finally {
      input.value = '';
    }
  };

  const canSend = activeToId > 0 && lines.length > 0 && lines.every((l) => !lineError(l)) && !!note.trim() && !mutation.isPending;

  const send = (e: FormEvent) => {
    e.preventDefault();
    if (!canSend) return;
    setError(null);
    const suffix = Math.random().toString(36).slice(2, 6).toUpperCase();
    mutation.mutate({
      type: 'TRANSFER_OUT',
      branchId: isAdmin ? activeFromId : null,
      referenceCode: `TRANSFER-CN${activeFromId}-CN${activeToId}-${today().replaceAll('-', '')}-${suffix}`,
      note: note.trim(),
      items: lines.map((l) => ({ productId: l.productId, quantityDelta: l.quantity })),
    });
  };

  const confirmReceive = () => {
    const t = receiving;
    if (!t) return;
    setError(null);
    mutation.mutate({
      type: 'TRANSFER_IN',
      branchId: isAdmin ? t.toBranchId : null,
      referenceCode: t.referenceCode,
      note: `Nhận hàng từ ${t.fromBranchName}`,
      items: t.items.map((i) => ({ productId: i.productId, quantityDelta: i.quantity })),
    });
  };

  return {
    open,
    openModal,
    close: () => setOpen(false),
    activeFromId,
    setFromId: (id: number) => {
      setFromId(id);
      setLines([{ productId: 0, quantity: 1 }]);
    },
    activeToId,
    setToId,
    destinations,
    fromStocks,
    lines,
    addLine: () => setLines((ls) => [...ls, { productId: 0, quantity: 1 }]),
    removeLine: (index: number) => setLines((ls) => ls.filter((_, i) => i !== index)),
    setLine: (index: number, patch: Partial<ProductLine>) =>
      setLines((ls) => ls.map((l, i) => (i === index ? { ...l, ...patch } : l))),
    lineError,
    note,
    setNote,
    error,
    downloadTemplate,
    onFile,
    canSend,
    pending: mutation.isPending,
    send,
    receiving,
    openReceive: (t: PendingTransfer) => {
      setError(null);
      setReceiving(t);
    },
    closeReceive: () => {
      setError(null);
      setReceiving(null);
    },
    confirmReceive,
  };
}
