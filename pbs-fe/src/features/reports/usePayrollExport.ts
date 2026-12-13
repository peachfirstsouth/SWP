import { useState } from 'react';
import { getErrorMessage } from '../../api/client';
import { getPayroll } from '../../api/reports.api';
import type { PayrollDto, PayrollPersonDto } from '../../types/reports';

const MONEY = '#,##0';
const ROLE = { BARBER: 'Thợ cắt', STAFF: 'Lễ tân' };
const STATUS = { PRESENT: 'Có mặt', ABSENT: 'Vắng', UPCOMING: 'Chưa tới' };
const INPUT_FILL = { type: 'pattern' as const, pattern: 'solid' as const, fgColor: { argb: 'FFFFF2CC' } };

function toExcelDate(isoDate: string) {
  const [y, m, d] = isoDate.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d));
}

function lastMonth() {
  const now = new Date();
  const d = new Date(now.getFullYear(), now.getMonth() - 1, 1);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`;
}

async function buildWorkbook(data: PayrollDto) {
  const { default: ExcelJS } = await import('exceljs');
  const wb = new ExcelJS.Workbook();
  const addSheet = (name: string, columns: { header: string; width: number; numFmt?: string }[]) => {
    const ws = wb.addWorksheet(name, { views: [{ state: 'frozen', ySplit: 1 }] });
    ws.columns = columns.map((c) => ({ header: c.header, width: c.width, style: c.numFmt ? { numFmt: c.numFmt } : {} }));
    ws.getRow(1).font = { bold: true };
    ws.getRow(1).alignment = { wrapText: true, vertical: 'middle' };
    return ws;
  };
  const money = (header: string) => ({ header, width: 16, numFmt: MONEY });

  const pay = addSheet('Bảng lương', [
    { header: 'Họ tên', width: 24 },
    { header: 'Vị trí', width: 10 },
    { header: 'Chi nhánh', width: 26 },
    { header: 'Ca được phân', width: 10 },
    { header: 'Có mặt', width: 9 },
    { header: 'Vắng', width: 9 },
    { header: 'Ngày nghỉ phép', width: 10 },
    { header: 'Lịch hoàn tất', width: 10 },
    money('Lương cứng'),
    money('Trừ mỗi ca vắng'),
    money('Trừ vắng'),
    money('Hoa hồng'),
    money('Thưởng chỉ tiêu'),
    money('Phụ cấp'),
    money('Tạm ứng'),
    money('Khấu trừ khác'),
    money('THỰC NHẬN'),
  ]);

  const rates = wb.addWorksheet('Mức lương');
  rates.columns = [{ width: 36 }, { width: 18 }];
  rates.addRows([
    ['Khoản (điền ô màu vàng)', 'Số tiền'],
    ['Lương cứng tháng của thợ', 0],
    ['Lương cứng tháng của lễ tân', 0],
    ['Thưởng thợ đạt chỉ tiêu', 0],
    ['Chỉ tiêu (lịch hoàn tất / tháng)', data.kpiTargetBookings],
  ]);
  rates.getRow(1).font = { bold: true };
  rates.getColumn(2).numFmt = MONEY;
  for (let r = 2; r <= 5; r++) rates.getCell(`B${r}`).fill = INPUT_FILL;

  const addPerson = (p: PayrollPersonDto) => {
    const r = pay.rowCount + 1;
    const isBarber = p.role === 'BARBER';
    const row = pay.addRow([
      p.fullName, ROLE[p.role], p.branchName,
      p.scheduledShifts, p.presentShifts, p.absentShifts, p.leaveDays,
      isBarber ? p.completedBookings : null,
      { formula: `'Mức lương'!$B$${isBarber ? 2 : 3}`, result: 0 },
      // Chia theo tổng số ca được phân trong tháng; không có ca thì không trừ.
      { formula: `IF(D${r}>0,ROUND(I${r}/D${r},0),0)`, result: 0 },
      { formula: `MIN(I${r},F${r}*J${r})`, result: 0 },
      p.commission,
      isBarber ? { formula: `IF(H${r}>='Mức lương'!$B$5,'Mức lương'!$B$4,0)`, result: 0 } : 0,
      0, 0, 0,
      { formula: `I${r}-K${r}+L${r}+M${r}+N${r}-O${r}-P${r}`, result: p.commission },
    ]);
    for (const col of ['I', 'N', 'O', 'P']) row.getCell(col).fill = INPUT_FILL;
    row.getCell('Q').font = { bold: true };
  };
  data.people.forEach(addPerson);

  const last = pay.rowCount;
  if (data.people.length > 0) {
    const total = pay.addRow(['Tổng cộng']);
    for (const col of ['I', 'K', 'L', 'M', 'N', 'O', 'P', 'Q']) total.getCell(col).value = { formula: `SUM(${col}2:${col}${last})` };
    total.font = { bold: true };
  }
  if (data.asOf <= data.to) {
    pay.addRow([]);
    pay.addRow([`TẠM TÍNH: tháng chưa kết thúc, số liệu đến ngày ${data.asOf.split('-').reverse().join('/')}.`]).font = {
      bold: true,
      color: { argb: 'FFC00000' },
    };
  }

  const names = new Map(data.people.map((p) => [p.userId, p.fullName]));
  const attendance = addSheet('Chấm công', [
    { header: 'Họ tên', width: 24 },
    { header: 'Ngày', width: 14, numFmt: 'dd/mm/yyyy' },
    { header: 'Ca', width: 20 },
    { header: 'Trạng thái', width: 12 },
  ]);
  for (const s of data.shifts) attendance.addRow([names.get(s.userId) ?? '', toExcelDate(s.date), s.shiftName, STATUS[s.status]]);

  const commission = addSheet('Hoa hồng', [
    { header: 'Họ tên', width: 24 },
    { header: 'Ngày', width: 14, numFmt: 'dd/mm/yyyy' },
    { header: 'Mã lịch', width: 26 },
    money('Tiền dịch vụ'),
    money('Hoa hồng'),
  ]);
  for (const c of data.commissions) commission.addRow([names.get(c.userId) ?? '', toExcelDate(c.date), c.code, c.revenue, c.commission]);

  return wb;
}

export function usePayrollExport() {
  const [month, setMonth] = useState(lastMonth);
  const [exporting, setExporting] = useState(false);
  const [error, setError] = useState('');

  const exportExcel = async () => {
    setExporting(true);
    setError('');
    try {
      const [y, m] = month.split('-').map(Number);
      const data = await getPayroll({ from: `${month}-01`, to: `${month}-${new Date(y, m, 0).getDate()}` });
      const buffer = await (await buildWorkbook(data)).xlsx.writeBuffer();
      const url = URL.createObjectURL(new Blob([buffer], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' }));
      const a = document.createElement('a');
      a.href = url;
      a.download = `bang-luong_${month}.xlsx`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      setError(getErrorMessage(err));
    } finally {
      setExporting(false);
    }
  };

  return { month, setMonth, exporting, error, exportExcel };
}
