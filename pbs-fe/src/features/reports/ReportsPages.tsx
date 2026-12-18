import { useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { getPublicBootstrap } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import { listPayments } from '../../api/payments.api';
import { getCashflowReport, getProductivityReport, getRevenueReport } from '../../api/reports.api';
import { useAuth } from '../../hooks/useAuth';
import styles from './ReportsPages.module.css';
import { usePayrollExport } from './usePayrollExport';
import { useRevenueExport } from './useRevenueExport';

function fmtVnd(v: number) {
  return `${Math.round(v).toLocaleString('vi-VN')}₫`;
}

function defaultRange() {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, '0');
  const d = String(now.getDate()).padStart(2, '0');
  return { from: `${y}-${m}-01`, to: `${y}-${m}-${d}` };
}

function ReportFilterBar({
  from,
  to,
  branchId,
  isAdmin,
  onChange,
}: {
  from: string;
  to: string;
  branchId: string;
  isAdmin: boolean;
  onChange: (next: { from: string; to: string; branchId: string }) => void;
}) {
  const bootstrapQuery = useQuery({
    queryKey: ['public-bootstrap'],
    queryFn: () => getPublicBootstrap(),
    enabled: isAdmin,
  });

  return (
    <div className={styles.filters}>
      <div className={styles.filterField}>
        <label htmlFor="rpt-from">Từ ngày</label>
        <input
          id="rpt-from"
          type="date"
          className="input"
          value={from}
          onChange={(e) => onChange({ from: e.target.value, to, branchId })}
        />
      </div>
      <div className={styles.filterField}>
        <label htmlFor="rpt-to">Đến ngày (tối đa 365 ngày)</label>
        <input
          id="rpt-to"
          type="date"
          className="input"
          value={to}
          onChange={(e) => onChange({ from, to: e.target.value, branchId })}
        />
      </div>
      {isAdmin && (
        <div className={styles.filterField}>
          <label htmlFor="rpt-branch">Chi nhánh</label>
          <select
            id="rpt-branch"
            className="input"
            value={branchId}
            onChange={(e) => onChange({ from, to, branchId: e.target.value })}
          >
            <option value="">Toàn chuỗi</option>
            {(bootstrapQuery.data?.branches ?? []).map((b) => (
              <option key={b.branchId} value={b.branchId}>
                {b.code} — {b.name}
              </option>
            ))}
          </select>
        </div>
      )}
    </div>
  );
}

export function CashflowReportPage() {
  const { user } = useAuth();
  const isAdmin = user?.role === 'ADMIN';
  const [filter, setFilter] = useState(() => ({ ...defaultRange(), branchId: '' }));
  const [search, setSearch] = useState('');
  const [methodFilter, setMethodFilter] = useState('');
  const [purposeFilter, setPurposeFilter] = useState('');

  const branchNum = isAdmin && filter.branchId ? Number(filter.branchId) : undefined;

  const q = useQuery({
    queryKey: ['reports-cashflow', filter.from, filter.to, branchNum],
    queryFn: () => getCashflowReport({ from: filter.from, to: filter.to, branchId: branchNum }),
  });

  const txQuery = useQuery({
    queryKey: ['reports-cashflow-tx', filter.from, filter.to, branchNum, methodFilter, purposeFilter],
    queryFn: () =>
      listPayments({
        branchId: branchNum,
        fromDate: filter.from,
        toDate: filter.to,
        method: methodFilter || undefined,
        purpose: purposeFilter || undefined,
        page: 1,
        pageSize: 50,
      }),
  });

  const filteredTx = useMemo(() => {
    const items = (txQuery.data?.items ?? []).filter((p) => p.status === 'PAID');
    const term = search.trim().toLowerCase();
    return items.filter((p) => {
      if (term) {
        const code = p.bookingCode ?? p.orderCode ?? `#${p.paymentId}`;
        const hay = `${code} ${p.method} ${p.purpose} ${p.staffName ?? ''}`.toLowerCase();
        if (!hay.includes(term)) return false;
      }
      return true;
    });
  }, [txQuery.data?.items, search]);

  const data = q.data;
  return (
    <div className={styles.page}>
      <div className={styles.header}>
        <div>
          <h1 className={styles.title}>Đối soát Két &amp; PayOS</h1>
          <p className={styles.subtitle}>Tổng hợp giao dịch đã thanh toán (PAID), truy vấn 0-JOIN trực tiếp trên Payments</p>
        </div>
      </div>

      <ReportFilterBar {...filter} isAdmin={isAdmin} onChange={setFilter} />

      {q.isError && <div className={styles.errorBox}>{getErrorMessage(q.error)}</div>}
      {q.isLoading && <p className={styles.empty}>Đang tải báo cáo dòng tiền...</p>}

      {data && (
        <>
          <div className={styles.kpiGrid}>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Tổng thực thu</span>
              <span className={`${styles.kpiValue} ${styles.kpiAccent}`}>{fmtVnd(data.totalAmount)}</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Tiền mặt (CASH)</span>
              <span className={styles.kpiValue}>{fmtVnd(data.cashTotal)}</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Chuyển khoản (PAYOS)</span>
              <span className={styles.kpiValue}>{fmtVnd(data.payosTotal)}</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Thu dịch vụ (BOOKING)</span>
              <span className={styles.kpiValue}>{fmtVnd(data.bookingTotal)}</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Thu bán lẻ &amp; Lounge (POS)</span>
              <span className={styles.kpiValue}>{fmtVnd(data.posTotal)}</span>
            </div>
          </div>

          <div className={styles.card}>
            <h2 className={styles.cardTitle}>Chi tiết giao dịch theo Phương thức &amp; Mục đích</h2>
            <div className={styles.subFilters}>
              <input
                type="search"
                className={`input ${styles.searchInput}`}
                placeholder="Tìm mã hóa đơn, phương thức, nhân viên..."
                value={search}
                onChange={(e) => setSearch(e.target.value)}
              />
              <select
                className="input"
                aria-label="Lọc phương thức"
                value={methodFilter}
                onChange={(e) => setMethodFilter(e.target.value)}
              >
                <option value="">Tất cả phương thức</option>
                <option value="CASH">CASH</option>
                <option value="PAYOS">PAYOS</option>
              </select>
              <select
                className="input"
                aria-label="Lọc mục đích"
                value={purposeFilter}
                onChange={(e) => setPurposeFilter(e.target.value)}
              >
                <option value="">Tất cả mục đích</option>
                <option value="BOOKING">BOOKING</option>
                <option value="POS">POS</option>
              </select>
            </div>

            {txQuery.isError && <div className={styles.errorBox}>{getErrorMessage(txQuery.error)}</div>}
            {txQuery.isLoading && <p className={styles.empty}>Đang tải danh sách giao dịch...</p>}

            {!txQuery.isLoading && filteredTx.length === 0 ? (
              <p className={styles.empty}>Không có giao dịch phù hợp bộ lọc.</p>
            ) : (
              !txQuery.isLoading && (
                <div className={styles.scrollList}>
                  <table className={styles.table}>
                    <thead>
                      <tr>
                        <th>Ngày</th>
                        <th>Mã</th>
                        <th>Phương thức</th>
                        <th>Mục đích</th>
                        <th className={styles.num}>Số tiền</th>
                        <th>Nhân viên</th>
                      </tr>
                    </thead>
                    <tbody>
                      {filteredTx.map((p) => {
                        return (
                          <tr key={p.paymentId}>
                            <td>{new Date(p.paidAt ?? p.createdAt).toLocaleString('vi-VN')}</td>
                            <td>{p.bookingCode ?? p.orderCode ?? `#${p.paymentId}`}</td>
                            <td>{p.method}</td>
                            <td>{p.purpose}</td>
                            <td className={styles.num}>{fmtVnd(p.amount)}</td>
                            <td>{p.staffName || '—'}</td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              )
            )}
          </div>
        </>
      )}
    </div>
  );
}

export function RevenueReportPage() {
  const { user } = useAuth();
  const isAdmin = user?.role === 'ADMIN';
  const [filter, setFilter] = useState(() => ({ ...defaultRange(), branchId: '' }));
  const branchNum = isAdmin && filter.branchId ? Number(filter.branchId) : undefined;

  const q = useQuery({
    queryKey: ['reports-revenue', filter.from, filter.to, branchNum],
    queryFn: () => getRevenueReport({ from: filter.from, to: filter.to, branchId: branchNum }),
  });

  const data = q.data;
  const excel = useRevenueExport({ from: filter.from, to: filter.to, branchId: branchNum });
  return (
    <div className={styles.page}>
      <div className={styles.header}>
        <div>
          <h1 className={styles.title}>Doanh thu &amp; Lãi gộp</h1>
          <p className={styles.subtitle}>Tổng hợp Dịch vụ hoàn tất, Đơn POS/Lounge COMPLETED, COGS &amp; Hoa hồng</p>
        </div>
        <button type="button" className="btn" style={{ marginLeft: 'auto' }} disabled={excel.exporting || !data} onClick={excel.exportExcel}>
          {excel.exporting ? 'Đang xuất...' : 'Xuất Excel'}
        </button>
      </div>
      {excel.error && <div className={styles.errorBox}>{excel.error}</div>}

      <ReportFilterBar {...filter} isAdmin={isAdmin} onChange={setFilter} />

      {q.isError && <div className={styles.errorBox}>{getErrorMessage(q.error)}</div>}
      {q.isLoading && <p className={styles.empty}>Đang tải báo cáo doanh thu...</p>}

      {data && (
        <>
          <div className={styles.kpiGrid3}>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Doanh thu dịch vụ</span>
              <span className={styles.kpiValue}>{fmtVnd(data.serviceRevenue)}</span>
              <span className={styles.kpiSub}>{data.completedBookings} lịch hoàn tất</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Doanh thu POS &amp; Lounge</span>
              <span className={styles.kpiValue}>{fmtVnd(data.posRevenue)}</span>
              <span className={styles.kpiSub}>{data.completedOrders} đơn hoàn tất</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Giá vốn hàng bán (COGS)</span>
              <span className={styles.kpiValue}>{fmtVnd(data.cogs)}</span>
              <span className={styles.kpiSub}>Tổng giá vốn sản phẩm</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Lợi nhuận gộp</span>
              <span className={`${styles.kpiValue} ${styles.kpiAccent}`}>{fmtVnd(data.grossProfit)}</span>
              <span className={styles.kpiSub}>Doanh thu − COGS</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Tổng hoa hồng thợ</span>
              <span className={styles.kpiValue}>{fmtVnd(data.totalCommission)}</span>
              <span className={styles.kpiSub}>Snapshot theo dịch vụ</span>
            </div>
          </div>
        </>
      )}
    </div>
  );
}

export function ProductivityReportPage() {
  const { user } = useAuth();
  const isAdmin = user?.role === 'ADMIN';
  const [filter, setFilter] = useState(() => ({ ...defaultRange(), branchId: '' }));
  const branchNum = isAdmin && filter.branchId ? Number(filter.branchId) : undefined;

  const q = useQuery({
    queryKey: ['reports-productivity', filter.from, filter.to, branchNum],
    queryFn: () => getProductivityReport({ from: filter.from, to: filter.to, branchId: branchNum }),
  });

  const payroll = usePayrollExport();
  const data = q.data;
  return (
    <div className={styles.page}>
      <div className={styles.header}>
        <div>
          <h1 className={styles.title}>Năng suất Thợ &amp; Tỷ lệ Giữ chân (Retention Rate)</h1>
          <p className={styles.subtitle}>Đọc snapshot CommissionAmount bất biến và đo % khách quay lại chọn cùng thợ từ lần 2 trở lên</p>
        </div>
        <div style={{ display: 'flex', gap: 8, marginLeft: 'auto', alignItems: 'center' }}>
          <input type="month" className="input" aria-label="Tháng tính lương" value={payroll.month} onChange={(e) => payroll.setMonth(e.target.value)} />
          <button type="button" className="btn" style={{ whiteSpace: 'nowrap' }} disabled={payroll.exporting || !payroll.month} onClick={payroll.exportExcel}>
            {payroll.exporting ? 'Đang xuất...' : 'Xuất bảng lương'}
          </button>
        </div>
      </div>
      {payroll.error && <div className={styles.errorBox}>{payroll.error}</div>}

      <ReportFilterBar {...filter} isAdmin={isAdmin} onChange={setFilter} />

      {q.isError && <div className={styles.errorBox}>{getErrorMessage(q.error)}</div>}
      {q.isLoading && <p className={styles.empty}>Đang tải báo cáo năng suất...</p>}

      {data && (
        <>
          <div className={styles.kpiGrid}>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Tổng lịch hoàn tất</span>
              <span className={styles.kpiValue}>{data.totalCompletedBookings}</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Tổng doanh thu dịch vụ</span>
              <span className={styles.kpiValue}>{fmtVnd(data.totalServiceRevenue)}</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Tổng hoa hồng snapshot</span>
              <span className={`${styles.kpiValue} ${styles.kpiAccent}`}>{fmtVnd(data.totalCommission)}</span>
            </div>
          </div>

          <div className={styles.card}>
            <h2 className={styles.cardTitle}>Chi tiết theo Thợ cắt</h2>
            {data.rows.length === 0 ? (
              <p className={styles.empty}>Chưa có lịch hoàn tất trong khoảng thời gian đã chọn.</p>
            ) : (
              <div className={styles.tableWrap}>
                <table className={styles.table}>
                  <thead>
                    <tr>
                      <th>Thợ cắt</th>
                      <th>Hạng</th>
                      <th>Chi nhánh</th>
                      <th className={styles.num}>Lịch hoàn tất</th>
                      <th className={styles.num}>Doanh thu DV</th>
                      <th className={styles.num}>Hoa hồng</th>
                      <th className={styles.num}>Khách riêng / Quay lại</th>
                      <th className={styles.num}>Retention (%)</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.rows.map((row) => (
                      <tr key={row.barberId}>
                        <td>{row.barberName}</td>
                        <td>{row.tierLevel}</td>
                        <td>{row.branchName}</td>
                        <td className={styles.num}>{row.completedBookings}</td>
                        <td className={styles.num}>{fmtVnd(row.serviceRevenue)}</td>
                        <td className={styles.num}>{fmtVnd(row.commissionAmount)}</td>
                        <td className={styles.num}>{row.uniqueCustomers} / {row.returningCustomers}</td>
                        <td className={styles.num}>{row.retentionRate.toFixed(1)}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      )}
    </div>
  );
}
