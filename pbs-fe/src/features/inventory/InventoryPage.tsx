import { FormEvent, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  createInventoryTransactions,
  getInventoryStocks,
  getInventoryTransactions,
} from '../../api/inventory.api';
import { getErrorMessage } from '../../api/client';
import { getPublicBootstrap } from '../../api/catalog.api';
import { useAuth } from '../../hooks/useAuth';
import { AdminModal } from '../admin/AdminModal';
import styles from '../reception/ReceptionPage.module.css';
import { ProductLine, useInventoryExport, useStockImport, useStockTransfer } from './useInventoryPage';
import type { InventoryStockItem } from '../../types/payments';

// Chuyển kho có luồng riêng (gửi / nhận), không đi qua form bút toán thủ công.
type TxType = 'STOCK_IN' | 'INTERNAL_USE' | 'DAMAGED' | 'ADJUSTMENT';

function generateAutoRefCode(type: TxType): string {
  const d = new Date();
  const ymd = `${d.getFullYear()}${String(d.getMonth() + 1).padStart(2, '0')}${String(d.getDate()).padStart(2, '0')}`;
  const prefixMap: Record<TxType, string> = { STOCK_IN: 'IN', INTERNAL_USE: 'USE', DAMAGED: 'DMG', ADJUSTMENT: 'ADJ' };
  return `${prefixMap[type]}-${ymd}-${Math.random().toString(36).slice(2, 6).toUpperCase()}`;
}

interface ProductLinesProps {
  lines: ProductLine[];
  stocks: InventoryStockItem[];
  lineError: (line: ProductLine) => string | null;
  onChange: (index: number, patch: Partial<ProductLine>) => void;
  onRemove: (index: number) => void;
  onAdd: () => void;
}

function ProductLines({ lines, stocks, lineError, onChange, onRemove, onAdd }: ProductLinesProps) {
  return (
    <>
      <div style={{ display: 'grid', gap: 8, maxHeight: 280, overflowY: 'auto' }}>
        {lines.map((line, index) => (
          <div className="field" key={index}>
            <div style={{ display: 'grid', gridTemplateColumns: 'minmax(0, 1fr) 90px auto', gap: 8 }}>
              <select aria-label="Sản phẩm" value={line.productId} onChange={(e) => onChange(index, { productId: Number(e.target.value) })}>
                <option value={0}>Chọn sản phẩm</option>
                {stocks.map((s) => (
                  <option key={s.productId} value={s.productId}>{s.productName} — Tồn: {s.stockQuantity}</option>
                ))}
              </select>
              <input aria-label="Số lượng" type="number" min={1} value={line.quantity} onChange={(e) => onChange(index, { quantity: Number(e.target.value) })} />
              <button type="button" className="btn btnSm" disabled={lines.length === 1} onClick={() => onRemove(index)}>Xóa</button>
            </div>
            {line.productId > 0 && lineError(line) && <small>{lineError(line)}</small>}
          </div>
        ))}
      </div>
      <button type="button" className="btn btnSm" onClick={onAdd}>+ Thêm sản phẩm</button>
    </>
  );
}

export function InventoryPage() {
  const { user } = useAuth();
  const qc = useQueryClient();
  const canLedger = user?.role === 'BRANCH_MANAGER' || user?.role === 'ADMIN';

  const [tab, setTab] = useState<'stocks' | 'ledger' | 'transfers' | 'loss'>('stocks');
  const [stockSearch, setStockSearch] = useState('');
  const [branchFilter, setBranchFilter] = useState('');
  const [stockStatus, setStockStatus] = useState('');
  const [ledgerSearch, setLedgerSearch] = useState('');
  const [ledgerType, setLedgerType] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [txType, setTxType] = useState<TxType>('STOCK_IN');
  const [modalBranchId, setModalBranchId] = useState<number>(0);
  const [productId, setProductId] = useState<number>(0);
  const [qty, setQty] = useState<number>(1);
  const [refCode, setRefCode] = useState('');
  const [note, setNote] = useState('');
  const [msg, setMsg] = useState<string | null>(null);
  const [err, setErr] = useState<string | null>(null);

  const stocksQ = useQuery({
    queryKey: ['inventory-stocks'],
    queryFn: () => getInventoryStocks(),
  });

  const ledgerFilter = { fromDate: fromDate || undefined, toDate: toDate || undefined, type: ledgerType || undefined };
  const ledgerQ = useQuery({
    queryKey: ['inventory-transactions', ledgerFilter],
    queryFn: () => getInventoryTransactions({ ...ledgerFilter, page: 1, pageSize: 30 }),
    enabled: canLedger,
  });

  const txMut = useMutation({
    mutationFn: createInventoryTransactions,
    onSuccess: () => {
      setErr(null);
      setModalOpen(false);
      setNote('');
      setRefCode('');
      setMsg('Đã ghi bút toán kho thành công.');
      void qc.invalidateQueries({ queryKey: ['inventory-stocks'] });
      void qc.invalidateQueries({ queryKey: ['inventory-transactions'] });
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  const stocks = stocksQ.data ?? [];
  const branchOptions = useMemo(() => {
    const map = new Map<number, string>();
    for (const s of stocks) map.set(s.branchId, s.branchName);
    return Array.from(map.entries());
  }, [stocks]);

  const filteredStocks = useMemo(() => {
    const q = stockSearch.trim().toLowerCase();
    return stocks.filter((s) => {
      if (q && !s.productName.toLowerCase().includes(q) && !s.sku.toLowerCase().includes(q) && !s.branchName.toLowerCase().includes(q)) {
        return false;
      }
      if (branchFilter && String(s.branchId) !== branchFilter) return false;
      if (stockStatus === 'OUT' && s.stockQuantity !== 0) return false;
      if (stockStatus === 'LOW' && (!s.isLowStock || s.stockQuantity === 0)) return false;
      if (stockStatus === 'OK' && s.isLowStock) return false;
      return true;
    });
  }, [stocks, stockSearch, branchFilter, stockStatus]);

  const ledgerRows = ledgerQ.data?.data.transactions ?? [];
  const excel = useInventoryExport();
  const lossRows = ledgerQ.data?.data.lossSummary ?? [];
  const stockImport = useStockImport(stocks, user?.role === 'ADMIN', (message) => {
    setMsg(message);
    setModalOpen(false);
  });

  const filteredLedger = useMemo(() => {
    const q = ledgerSearch.trim().toLowerCase();
    return ledgerRows.filter((t) => {
      if (q && !t.productName.toLowerCase().includes(q) && !(t.referenceCode ?? '').toLowerCase().includes(q) && !t.note.toLowerCase().includes(q) && !t.branchName.toLowerCase().includes(q)) {
        return false;
      }
      return true;
    });
  }, [ledgerRows, ledgerSearch]);

  const activeModalBranchId = modalBranchId || branchOptions[0]?.[0] || 1;

  const bootstrapQ = useQuery({ queryKey: ['public-bootstrap-branches'], queryFn: () => getPublicBootstrap(), staleTime: 5 * 60_000 });
  const transfer = useStockTransfer(stocks, bootstrapQ.data?.branches ?? [], user?.role === 'ADMIN', setMsg);
  const pendingTransfers = ledgerQ.data?.data.pendingTransfers ?? [];
  const incomingCount = pendingTransfers.filter((t) => user?.role === 'ADMIN' || t.toBranchId === user?.branchId).length;
  const modalStocks = useMemo(
    () => (user?.role === 'ADMIN' && branchOptions.length > 1 ? stocks.filter((s) => s.branchId === activeModalBranchId) : stocks),
    [stocks, user?.role, branchOptions.length, activeModalBranchId],
  );

  // STOCK_IN nhập nhiều sản phẩm theo phiếu; các loại khác ghi từng sản phẩm.
  const isStockIn = txType === 'STOCK_IN';

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    const pid = productId || modalStocks[0]?.productId;
    if (!pid) return;
    txMut.mutate({
      type: txType,
      branchId: user?.role === 'ADMIN' ? activeModalBranchId : null,
      referenceCode: refCode.trim() || null,
      note: note.trim(),
      items: [{ productId: pid, quantityDelta: Number(qty) }],
    });
  };

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>BRANCH INVENTORY · INV-01..03</p>
          <h1>Kho hàng &amp; Sổ cái Chi nhánh</h1>
        </div>
        <div style={{ display: 'flex', flexWrap: 'wrap', justifyContent: 'flex-end', gap: 8, marginLeft: 'auto' }}>
          {canLedger && (
            <button
              type="button"
              className="btn btnSm"
              disabled={excel.exporting || (tab === 'stocks' && filteredStocks.length === 0) || (tab === 'loss' && lossRows.length === 0)}
              onClick={() =>
                void (tab === 'stocks'
                  ? excel.exportStocks(filteredStocks, user?.role === 'ADMIN')
                  : tab === 'loss'
                    ? excel.exportLoss(lossRows)
                    : excel.exportLedger(ledgerFilter))
              }
            >
              {excel.exporting ? 'Đang xuất...' : tab === 'stocks' ? 'Xuất Excel tồn kho' : tab === 'loss' ? 'Xuất Excel thất thoát' : 'Xuất Excel sổ cái'}
            </button>
          )}
          {canLedger && (
            <button
              type="button"
              className="btn btnSm"
              disabled={stocks.length === 0}
              onClick={() => {
                setMsg(null);
                transfer.openModal();
              }}
            >
              Chuyển hàng sang cơ sở khác
            </button>
          )}
          {canLedger && (
            <button
              type="button"
              className="btn btnCta btnSm"
              onClick={() => {
                setErr(null);
                setMsg(null);
                stockImport.reset();
                setRefCode(generateAutoRefCode(txType));
                setModalOpen(true);
              }}
            >
              + Nhập / Điều chỉnh
            </button>
          )}
        </div>
      </header>

      {msg && <p className={styles.okText}>{msg}</p>}
      {excel.exportError && <div className="alert alertBad">{excel.exportError}</div>}

      <div className={styles.tabs}>
        <button type="button" className={tab === 'stocks' ? `${styles.tab} ${styles.tabActive}` : styles.tab} onClick={() => setTab('stocks')}>
          Tồn kho hiện tại ({stocks.length})
        </button>
        {canLedger && (
          <button type="button" className={tab === 'ledger' ? `${styles.tab} ${styles.tabActive}` : styles.tab} onClick={() => setTab('ledger')}>
            Sổ cái giao dịch kho
          </button>
        )}
        {canLedger && (
          <button type="button" className={tab === 'transfers' ? `${styles.tab} ${styles.tabActive}` : styles.tab} onClick={() => setTab('transfers')}>
            Hàng đang chuyển ({incomingCount} chờ nhận)
          </button>
        )}
        {user?.role === 'ADMIN' && (
          <button type="button" className={tab === 'loss' ? `${styles.tab} ${styles.tabActive}` : styles.tab} onClick={() => setTab('loss')}>
            Thất thoát
          </button>
        )}
      </div>

      {tab === 'stocks' && (
        <>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))', gap: 10 }}>
            <input
              type="search"
              placeholder="Tìm SKU, tên sản phẩm, chi nhánh..."
              value={stockSearch}
              onChange={(e) => setStockSearch(e.target.value)}
            />
            {branchOptions.length > 1 && (
              <select value={branchFilter} onChange={(e) => setBranchFilter(e.target.value)}>
                <option value="">Tất cả chi nhánh</option>
                {branchOptions.map(([bid, bname]) => (
                  <option key={bid} value={bid}>{bname}</option>
                ))}
              </select>
            )}
            <select value={stockStatus} onChange={(e) => setStockStatus(e.target.value)}>
              <option value="">Tất cả trạng thái tồn</option>
              <option value="OUT">Hết hàng</option>
              <option value="LOW">Sắp hết hàng</option>
              <option value="OK">Ổn định</option>
            </select>
          </div>
          <div className="tableWrap">
            <table className="table">
              <thead>
                <tr><th>Chi nhánh</th><th>SKU</th><th>Sản phẩm</th><th className="num">Tồn kho</th><th>Trạng thái</th></tr>
              </thead>
              <tbody>
                {filteredStocks.length === 0 ? (
                  <tr><td colSpan={5}>Không tìm thấy sản phẩm tồn kho phù hợp.</td></tr>
                ) : (
                  filteredStocks.map((s) => (
                    <tr key={`${s.branchId}-${s.productId}`}>
                      <td>{s.branchName}</td>
                      <td><code>{s.sku}</code></td>
                      <td>{s.productName}</td>
                      <td className="num"><strong>{s.stockQuantity}</strong></td>
                      <td>
                        {s.stockQuantity === 0 ? <span className="badge badgeBad">Hết hàng</span> : s.isLowStock ? <span className="badge badgeBad">Sắp hết hàng</span> : <span className="badge badgeOk">Ổn định</span>}
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </>
      )}

      {tab === 'ledger' && canLedger && (
        <div className={styles.page}>
          {(ledgerQ.data?.data.imbalancedTransfers.length ?? 0) > 0 && (
            <div className={styles.alertBar}>
              <strong>Cảnh báo cặp TRANSFER_OUT / TRANSFER_IN lệch số lượng:</strong>{' '}
              {ledgerQ.data!.data.imbalancedTransfers.map((i) => `${i.referenceCode} (${i.productName}: ${i.netQuantityDelta})`).join(', ')}
            </div>
          )}
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', gap: 10 }}>
            <input
              type="search"
              placeholder="Tìm sản phẩm, mã tham chiếu, ghi chú..."
              value={ledgerSearch}
              onChange={(e) => setLedgerSearch(e.target.value)}
            />
            <select value={ledgerType} onChange={(e) => setLedgerType(e.target.value)}>
              <option value="">Tất cả loại bút toán</option>
              <option value="STOCK_IN">STOCK_IN</option>
              <option value="SALE">SALE</option>
              <option value="INTERNAL_USE">INTERNAL_USE</option>
              <option value="DAMAGED">DAMAGED</option>
              <option value="ADJUSTMENT">ADJUSTMENT</option>
              <option value="TRANSFER_OUT">TRANSFER_OUT</option>
              <option value="TRANSFER_IN">TRANSFER_IN</option>
            </select>
            <input type="date" aria-label="Từ ngày" title="Từ ngày" value={fromDate} max={toDate || undefined} onChange={(e) => setFromDate(e.target.value)} />
            <input type="date" aria-label="Đến ngày" title="Đến ngày" value={toDate} min={fromDate || undefined} onChange={(e) => setToDate(e.target.value)} />
          </div>
          <small>Xuất Excel lấy toàn bộ bút toán theo loại và khoảng ngày; không áp dụng ô tìm kiếm.</small>
          <div className="tableWrap">
            <table className="table">
              <thead>
                <tr><th>Thời gian</th><th>Chi nhánh</th><th>Loại</th><th>Sản phẩm</th><th className="num">Delta</th><th>Mã tham chiếu</th><th>Ghi chú</th><th>Người thực hiện</th></tr>
              </thead>
              <tbody>
                {filteredLedger.length === 0 ? (
                  <tr><td colSpan={8}>Không có giao dịch kho phù hợp.</td></tr>
                ) : (
                  filteredLedger.map((t) => (
                    <tr key={t.transactionId}>
                      <td className="tabular">{new Date(t.createdAt).toLocaleString('vi-VN')}</td>
                      <td>{t.branchName}</td>
                      <td><span className="badge">{t.type}</span></td>
                      <td>{t.productName}</td>
                      <td className="num"><strong>{t.quantityDelta > 0 ? `+${t.quantityDelta}` : t.quantityDelta}</strong></td>
                      <td><code>{t.referenceCode ?? '—'}</code></td>
                      <td>{t.note}</td>
                      <td>{t.performedByName}</td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'loss' && user?.role === 'ADMIN' && (
        <div className={styles.page}>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', gap: 10 }}>
            <input type="date" aria-label="Từ ngày" title="Từ ngày" value={fromDate} max={toDate || undefined} onChange={(e) => setFromDate(e.target.value)} />
            <input type="date" aria-label="Đến ngày" title="Đến ngày" value={toDate} min={fromDate || undefined} onChange={(e) => setToDate(e.target.value)} />
          </div>
          <small>Hàng ghi giảm ngoài bán hàng, xếp theo giá trị. Giá trị tính theo giá vốn hiện tại.</small>
          <div className="tableWrap">
            <table className="table">
              <thead>
                <tr><th>Chi nhánh</th><th>Người ghi</th><th className="num">Dùng nội bộ</th><th className="num">Hỏng</th><th className="num">Kiểm kê giảm</th><th className="num">Kiểm kê tăng</th><th className="num">Giá trị giảm</th></tr>
              </thead>
              <tbody>
                {lossRows.length === 0 ? (
                  <tr><td colSpan={7}>Không có bút toán giảm kho trong khoảng ngày này.</td></tr>
                ) : (
                  lossRows.map((r) => (
                    <tr key={`${r.branchId}-${r.userId}`}>
                      <td>{r.branchName}</td>
                      <td>{r.userName}</td>
                      <td className="num">{r.internalUseQty}</td>
                      <td className="num">{r.damagedQty}</td>
                      <td className="num">{r.adjustDownQty}</td>
                      <td className="num">{r.adjustUpQty}</td>
                      <td className="num"><strong>{r.lossValue.toLocaleString('vi-VN')}₫</strong></td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'transfers' && canLedger && (
        <div className={styles.page}>
          {!transfer.open && !transfer.receiving && transfer.error && <div className="alert alertBad">{transfer.error}</div>}
          <div className="tableWrap">
            <table className="table">
              <thead>
                <tr><th>Gửi lúc</th><th>Từ</th><th>Đến</th><th>Hàng</th><th>Người gửi / ghi chú</th><th>Mã phiếu</th><th></th></tr>
              </thead>
              <tbody>
                {pendingTransfers.length === 0 ? (
                  <tr><td colSpan={7}>Không có hàng đang chuyển.</td></tr>
                ) : (
                  pendingTransfers.map((t) => (
                    <tr key={t.referenceCode}>
                      <td className="tabular">{new Date(t.sentAt).toLocaleString('vi-VN')}</td>
                      <td>{t.fromBranchName}</td>
                      <td>{t.toBranchName}</td>
                      <td>{t.items.map((i) => `${i.productName} × ${i.quantity}`).join(', ')}</td>
                      <td>{t.sentByName}: {t.note}</td>
                      <td><code>{t.referenceCode}</code></td>
                      <td>
                        {user?.role === 'ADMIN' || t.toBranchId === user?.branchId ? (
                          <button type="button" className="btn btnCta btnSm" disabled={transfer.pending} onClick={() => transfer.openReceive(t)}>Nhận</button>
                        ) : (
                          <span className="badge">Chờ nhận</span>
                        )}
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      <AdminModal open={transfer.receiving !== null} title="Xác nhận nhận hàng" onClose={transfer.closeReceive}>
        {transfer.receiving && (
          <div className="formStack">
            {transfer.error && <div className="alert alertBad">{transfer.error}</div>}
            <p>
              <strong>{transfer.receiving.fromBranchName}</strong> → <strong>{transfer.receiving.toBranchName}</strong>
              <br />
              {transfer.receiving.sentByName} gửi lúc {new Date(transfer.receiving.sentAt).toLocaleString('vi-VN')}
              <br />
              Ghi chú: {transfer.receiving.note}
              <br />
              <code>{transfer.receiving.referenceCode}</code>
            </p>
            <div className="tableWrap" style={{ maxHeight: 260, overflow: 'auto' }}>
              <table className="table">
                <thead>
                  <tr><th>SKU</th><th>Sản phẩm</th><th className="num">Số lượng</th></tr>
                </thead>
                <tbody>
                  {transfer.receiving.items.map((i) => (
                    <tr key={i.productId}>
                      <td><code>{i.sku}</code></td>
                      <td>{i.productName}</td>
                      <td className="num"><strong>{i.quantity}</strong></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <small>Chỉ xác nhận khi đã đếm đủ. Hàng thiếu hoặc hỏng: xác nhận rồi ghi DAMAGED hoặc ADJUSTMENT.</small>
            <button type="button" className="btn btnCta" disabled={transfer.pending} onClick={transfer.confirmReceive}>
              {transfer.pending ? 'Đang ghi...' : `Đã nhận đủ ${transfer.receiving.items.reduce((sum, i) => sum + i.quantity, 0)} món`}
            </button>
            <button type="button" className="btn btnSm" onClick={transfer.closeReceive}>Để sau</button>
          </div>
        )}
      </AdminModal>

      <AdminModal open={transfer.open} title="Chuyển hàng sang cơ sở khác" onClose={transfer.close}>
        <form className="formStack" onSubmit={transfer.send}>
          {transfer.error && <div className="alert alertBad">{transfer.error}</div>}
          {user?.role === 'ADMIN' && branchOptions.length > 1 && (
            <div className="field">
              <label htmlFor="tr-from">Từ chi nhánh</label>
              <select id="tr-from" value={transfer.activeFromId} onChange={(e) => transfer.setFromId(Number(e.target.value))}>
                {branchOptions.map(([bid, bname]) => (
                  <option key={bid} value={bid}>{bname}</option>
                ))}
              </select>
            </div>
          )}
          <div className="field">
            <label htmlFor="tr-to">Đến chi nhánh</label>
            <select id="tr-to" value={transfer.activeToId} onChange={(e) => transfer.setToId(Number(e.target.value))}>
              {transfer.destinations.map((b) => (
                <option key={b.branchId} value={b.branchId}>{b.name}</option>
              ))}
            </select>
          </div>
          <button type="button" className="btn btnSm" onClick={() => void transfer.downloadTemplate()}>Tải file mẫu</button>
          <div className="field">
            <label htmlFor="tr-file">Điền nhanh từ Excel (không bắt buộc)</label>
            <input id="tr-file" type="file" accept=".xlsx" onChange={(e) => void transfer.onFile(e)} />
          </div>
          <ProductLines
            lines={transfer.lines}
            stocks={transfer.fromStocks}
            lineError={transfer.lineError}
            onChange={transfer.setLine}
            onRemove={transfer.removeLine}
            onAdd={transfer.addLine}
          />
          <div className="field">
            <label htmlFor="tr-note">Ghi chú *</label>
            <input id="tr-note" value={transfer.note} maxLength={300} required onChange={(e) => transfer.setNote(e.target.value)} placeholder="Lý do chuyển hàng" />
          </div>
          <button type="submit" className="btn btnCta" disabled={!transfer.canSend}>Gửi hàng</button>
        </form>
      </AdminModal>

      <AdminModal open={modalOpen} title="Ghi bút toán kho" onClose={() => setModalOpen(false)}>
        <form className="formStack" onSubmit={isStockIn ? stockImport.submit : handleSubmit}>
          {(isStockIn ? stockImport.error : err) && <div className="alert alertBad">{isStockIn ? stockImport.error : err}</div>}
          <div className="field">
            <label htmlFor="inv-type">Loại bút toán</label>
            <select
              id="inv-type"
              value={txType}
              onChange={(e) => {
                const nextType = e.target.value as TxType;
                setTxType(nextType);
                setRefCode(generateAutoRefCode(nextType));
              }}
            >
              <option value="STOCK_IN">STOCK_IN (Nhập kho)</option>
              <option value="INTERNAL_USE">INTERNAL_USE (Xuất nội bộ)</option>
              <option value="DAMAGED">DAMAGED (Hỏng / Hủy)</option>
              <option value="ADJUSTMENT">ADJUSTMENT (Kiểm kê +/-)</option>
            </select>
          </div>
          {user?.role === 'ADMIN' && branchOptions.length > 1 && (
            <div className="field">
              <label htmlFor="inv-br">Chi nhánh</label>
              <select
                id="inv-br"
                value={activeModalBranchId}
                onChange={(e) => {
                  const nextBr = Number(e.target.value);
                  setModalBranchId(nextBr);
                  stockImport.setBranchId(nextBr);
                  setProductId(0);
                }}
              >
                {branchOptions.map(([bid, bname]) => (
                  <option key={bid} value={bid}>{bname}</option>
                ))}
              </select>
            </div>
          )}
          {isStockIn ? (
            <>
              <button type="button" className="btn btnSm" onClick={() => void stockImport.downloadTemplate()}>Tải file mẫu</button>
              <div className="field">
                <label htmlFor="imp-file">Điền nhanh từ Excel (không bắt buộc)</label>
                <input id="imp-file" type="file" accept=".xlsx" onChange={(e) => void stockImport.onFile(e)} />
              </div>
              <ProductLines
                lines={stockImport.lines}
                stocks={stockImport.branchStocks}
                lineError={stockImport.lineError}
                onChange={stockImport.setLine}
                onRemove={stockImport.removeLine}
                onAdd={stockImport.addLine}
              />
              <div className="field">
                <label htmlFor="imp-ref">Số phiếu nhập *</label>
                <input id="imp-ref" className="mono" value={stockImport.refCode} maxLength={60} required onChange={(e) => stockImport.setRefCode(e.target.value.toUpperCase())} />
              </div>
              <div className="field">
                <label htmlFor="imp-note">Ghi chú *</label>
                <input id="imp-note" value={stockImport.note} maxLength={300} required onChange={(e) => stockImport.setNote(e.target.value)} placeholder="Nhà cung cấp, lý do nhập" />
              </div>
              <button type="submit" className="btn btnCta" disabled={!stockImport.canSubmit}>Xác nhận nhập kho</button>
            </>
          ) : (
            <>
            <div className="field">
              <label htmlFor="inv-prod">Sản phẩm</label>
              <select id="inv-prod" value={productId || modalStocks[0]?.productId || ''} onChange={(e) => setProductId(Number(e.target.value))}>
                {modalStocks.map((s) => (
                  <option key={`${s.branchId}-${s.productId}`} value={s.productId}>
                    {s.productName} — Tồn: {s.stockQuantity}
                  </option>
                ))}
              </select>
            </div>
            <div className="field">
              <label htmlFor="inv-qty">Số lượng</label>
              <input id="inv-qty" type="number" value={qty} onChange={(e) => setQty(Number(e.target.value))} required />
            </div>
            <div className="field">
              <label htmlFor="inv-ref">Mã tham chiếu</label>
              <input id="inv-ref" className="mono" value={refCode} readOnly aria-readonly />
            </div>
            <div className="field">
              <label htmlFor="inv-note">Ghi chú *</label>
              <input id="inv-note" value={note} onChange={(e) => setNote(e.target.value)} required placeholder="Nhập lý do bút toán kho" />
            </div>
            <button type="submit" className="btn btnCta" disabled={txMut.isPending}>Lưu bút toán</button>
            </>
          )}
        </form>
      </AdminModal>
    </div>
  );
}
