import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { getPublicBootstrap } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import { getManagementDashboard } from '../../api/reports.api';
import { useAuth } from '../../hooks/useAuth';
import styles from './ReportsPages.module.css';

type DashboardPeriod = 'today' | 'week' | 'month';

const PERIOD_OPTIONS: { key: DashboardPeriod; label: string }[] = [
  { key: 'today', label: 'Hôm nay' },
  { key: 'week', label: 'Tuần này' },
  { key: 'month', label: 'Tháng này' },
];

function fmtVnd(v: number) {
  return `${Math.round(v).toLocaleString('vi-VN')}₫`;
}

export function DashboardPage() {
  const { user } = useAuth();
  const isAdmin = user?.role === 'ADMIN';
  const [period, setPeriod] = useState<DashboardPeriod>('today');
  const [branchId, setBranchId] = useState<string>('');
  const parsedBranchId = isAdmin && branchId ? Number(branchId) : undefined;

  const bootstrapQuery = useQuery({
    queryKey: ['public-bootstrap'],
    queryFn: () => getPublicBootstrap(),
    enabled: isAdmin,
  });

  const dashboardQuery = useQuery({
    queryKey: ['reports-dashboard', parsedBranchId],
    queryFn: () => getManagementDashboard(parsedBranchId),
  });

  const data = dashboardQuery.data;
  const activeKpi = data ? data[period] : null;
  const activePeriodLabel = PERIOD_OPTIONS.find((p) => p.key === period)?.label ?? '';

  return (
    <div className={styles.page}>
      <div className={styles.header}>
        <div>
          <h1 className={styles.title}>Tổng quan Kinh doanh</h1>
          <p className={styles.subtitle}>
            {isAdmin ? 'Toàn chuỗi hoặc lọc theo chi nhánh' : 'Phạm vi chi nhánh quản lý'}
            {data ? ` · Tính đến ${data.asOfDate} · Chờ duyệt: ${data.pendingConfirmations}` : ''}
          </p>
        </div>
        <div className={styles.tabs}>
          <Link to="/console/reports/cashflow" className="btn btnSm">Đối soát két</Link>
          <Link to="/console/reports/revenue" className="btn btnSm">Doanh thu &amp; Lợi nhuận</Link>
          <Link to="/console/reports/productivity" className="btn btnSm">Năng suất &amp; Retention</Link>
          <Link to="/console/leaderboard" className="btn btnSm">Bảng xếp hạng</Link>
        </div>
      </div>

      <div className={styles.filters}>
        <div className={styles.filterField}>
          <label>Kỳ thống kê</label>
          <div className={styles.tabs}>
            {PERIOD_OPTIONS.map((opt) => (
              <button
                key={opt.key}
                type="button"
                className={period === opt.key ? 'btn btnCta btnSm' : 'btn btnSm'}
                onClick={() => setPeriod(opt.key)}
              >
                {opt.label}
              </button>
            ))}
          </div>
        </div>

        {isAdmin && (
          <div className={styles.filterField}>
            <label htmlFor="dash-branch">Chi nhánh</label>
            <select
              id="dash-branch"
              className="input"
              value={branchId}
              onChange={(e) => setBranchId(e.target.value)}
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

      {dashboardQuery.isError && (
        <div className={styles.errorBox}>{getErrorMessage(dashboardQuery.error)}</div>
      )}

      {dashboardQuery.isLoading && <p className={styles.empty}>Đang tải dữ liệu tổng quan...</p>}

      {data && activeKpi && (
        <>
          <div className={styles.card}>
            <h2 className={styles.cardTitle}>Chỉ số — {activePeriodLabel}</h2>
            <div className={styles.kpiGrid}>
              <div className={styles.kpiCard}>
                <span className={styles.kpiLabel}>Lịch hoàn tất</span>
                <span className={styles.kpiValue}>{activeKpi.completedBookings}</span>
              </div>
              <div className={styles.kpiCard}>
                <span className={styles.kpiLabel}>Doanh thu dịch vụ</span>
                <span className={styles.kpiValue}>{fmtVnd(activeKpi.serviceRevenue)}</span>
              </div>
              <div className={styles.kpiCard}>
                <span className={styles.kpiLabel}>Doanh thu POS &amp; Lounge</span>
                <span className={styles.kpiValue}>{fmtVnd(activeKpi.posRevenue)}</span>
              </div>
              <div className={styles.kpiCard}>
                <span className={styles.kpiLabel}>Tổng doanh thu</span>
                <span className={`${styles.kpiValue} ${styles.kpiAccent}`}>{fmtVnd(activeKpi.totalRevenue)}</span>
              </div>
              <div className={styles.kpiCard}>
                <span className={styles.kpiLabel}>Thực thu dòng tiền</span>
                <span className={styles.kpiValue}>{fmtVnd(activeKpi.cashflowTotal)}</span>
              </div>
            </div>
          </div>

          {isAdmin && data.branches.length > 0 && (
            <div className={styles.card}>
              <h2 className={styles.cardTitle}>Chi tiết theo chi nhánh</h2>
              <div className={styles.tableWrap}>
                <table className={styles.table}>
                  <thead>
                    <tr>
                      <th>Mã CN</th>
                      <th>Chi nhánh</th>
                      <th className={styles.num}>Lịch hôm nay</th>
                      <th className={styles.num}>Doanh thu hôm nay</th>
                      <th className={styles.num}>Lịch tháng này</th>
                      <th className={styles.num}>Doanh thu tháng này</th>
                      <th className={styles.num}>Chờ duyệt</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.branches.map((br) => (
                      <tr key={br.branchId}>
                        <td>{br.branchCode}</td>
                        <td>{br.branchName}</td>
                        <td className={styles.num}>{br.todayBookings}</td>
                        <td className={styles.num}>{fmtVnd(br.todayRevenue)}</td>
                        <td className={styles.num}>{br.monthBookings}</td>
                        <td className={styles.num}>{fmtVnd(br.monthRevenue)}</td>
                        <td className={styles.num}>{br.pendingConfirmations}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </>
      )}
    </div>
  );
}
