import { useState } from 'react';
import { getErrorMessage } from '../../api/client';
import { getRevenueDetail } from '../../api/reports.api';
import type { RevenueDetailDto, RevenueLineDto } from '../../types/reports';

const MONEY = '#,##0';

interface Totals {
  service: number;
  pos: number;
  cogs: number;
}

// Excel không lưu múi giờ: dựng ngày theo UTC để ô hiển thị đúng ngày của máy chủ.
function toExcelDate(isoDate: string) {
  const [y, m, d] = isoDate.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d));
}

function daysBetween(from: string, to: string) {
  const days: string[] = [];
  for (const d = toExcelDate(from); d <= toExcelDate(to); d.setUTCDate(d.getUTCDate() + 1)) {
    days.push(d.toISOString().slice(0, 10));
  }
  return days;
}

function sum(lines: RevenueLineDto[]): Totals {
  const t = { service: 0, pos: 0, cogs: 0 };
  for (const l of lines) {
    if (l.source === 'SERVICE') t.service += l.revenue;
    else t.pos += l.revenue;
    t.cogs += l.cogs;
  }
  return t;
}

async function buildWorkbook(data: RevenueDetailDto) {
  const { default: ExcelJS } = await import('exceljs');
  const wb = new ExcelJS.Workbook();
  const addSheet = (name: string, columns: { header: string; width: number; numFmt?: string }[]) => {
    const ws = wb.addWorksheet(name, { views: [{ state: 'frozen', ySplit: 1 }] });
    ws.columns = columns.map((c) => ({ header: c.header, width: c.width, style: c.numFmt ? { numFmt: c.numFmt } : {} }));
    ws.getRow(1).font = { bold: true };
    return ws;
  };
  const money = (header: string) => ({ header, width: 18, numFmt: MONEY });

  // Chỉ có một dòng cho mỗi ngày của mỗi chi nhánh, kể cả ngày không có doanh thu.
  const branches = [...new Map(data.lines.map((l) => [l.branchId, l.branchName])).entries()].sort((a, b) => a[0] - b[0]);
  if (branches.length === 0) branches.push([data.branchId ?? 0, '']);

  const daily = addSheet('Theo ngày', [
    { header: 'Ngày', width: 14, numFmt: 'dd/mm/yyyy' },
    { header: 'Tháng', width: 10 },
    { header: 'Chi nhánh', width: 30 },
    money('Dịch vụ'),
    money('Bán lẻ'),
    money('Tổng doanh thu'),
    money('Giá vốn'),
    money('Lãi gộp'),
  ]);
  const byDayBranch = new Map<string, RevenueLineDto[]>();
  for (const l of data.lines) {
    const key = `${l.date}|${l.branchId}`;
    const list = byDayBranch.get(key);
    if (list) list.push(l);
    else byDayBranch.set(key, [l]);
  }
  const months = new Map<string, Totals>();
  for (const day of daysBetween(data.from, data.to)) {
    const month = `${day.slice(5, 7)}/${day.slice(0, 4)}`;
    const monthTotal = months.get(month) ?? { service: 0, pos: 0, cogs: 0 };
    months.set(month, monthTotal);
    for (const [branchId, branchName] of branches) {
      const t = sum(byDayBranch.get(`${day}|${branchId}`) ?? []);
      monthTotal.service += t.service;
      monthTotal.pos += t.pos;
      monthTotal.cogs += t.cogs;
      const r = daily.rowCount + 1;
      daily.addRow([
        toExcelDate(day), month, branchName, t.service, t.pos,
        { formula: `D${r}+E${r}`, result: t.service + t.pos },
        t.cogs,
        { formula: `F${r}-G${r}`, result: t.service + t.pos - t.cogs },
      ]);
    }
  }
  const lastDaily = daily.rowCount;

  const monthly = addSheet('Theo tháng', [
    { header: 'Tháng', width: 12 },
    money('Dịch vụ'),
    money('Bán lẻ'),
    money('Tổng doanh thu'),
    money('Giá vốn'),
    money('Lãi gộp'),
  ]);
  const sumIf = (col: string, r: number) => `SUMIF('Theo ngày'!$B$2:$B$${lastDaily},A${r},'Theo ngày'!${col}$2:${col}$${lastDaily})`;
  for (const [month, t] of months) {
    const r = monthly.rowCount + 1;
    monthly.addRow([
      month,
      { formula: sumIf('D', r), result: t.service },
      { formula: sumIf('E', r), result: t.pos },
      { formula: sumIf('F', r), result: t.service + t.pos },
      { formula: sumIf('G', r), result: t.cogs },
      { formula: sumIf('H', r), result: t.service + t.pos - t.cogs },
    ]);
  }
  const lastMonth = monthly.rowCount;
  const all = sum(data.lines);
  const totals = [all.service, all.pos, all.service + all.pos, all.cogs, all.service + all.pos - all.cogs];
  monthly.addRow([
    'Tổng cộng',
    ...['B', 'C', 'D', 'E', 'F'].map((c, i) => ({ formula: `SUM(${c}2:${c}${lastMonth})`, result: totals[i] })),
  ]).font = { bold: true };

  const detail = addSheet('Chi tiết', [
    { header: 'Ngày', width: 14, numFmt: 'dd/mm/yyyy' },
    { header: 'Chi nhánh', width: 30 },
    { header: 'Loại', width: 10 },
    { header: 'Mã lịch / đơn', width: 26 },
    money('Doanh thu'),
    money('Giá vốn'),
  ]);
  for (const l of data.lines) {
    detail.addRow([toExcelDate(l.date), l.branchName, l.source === 'SERVICE' ? 'Dịch vụ' : 'Bán lẻ', l.code, l.revenue, l.cogs]);
  }
  return wb;
}

export function useRevenueExport(params: { from: string; to: string; branchId?: number }) {
  const [exporting, setExporting] = useState(false);
  const [error, setError] = useState('');

  const exportExcel = async () => {
    setExporting(true);
    setError('');
    try {
      const data = await getRevenueDetail(params);
      const buffer = await (await buildWorkbook(data)).xlsx.writeBuffer();
      const url = URL.createObjectURL(new Blob([buffer], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' }));
      const a = document.createElement('a');
      a.href = url;
      a.download = `doanh-thu_${data.from}_${data.to}.xlsx`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      setError(getErrorMessage(err));
    } finally {
      setExporting(false);
    }
  };

  return { exporting, error, exportExcel };
}
