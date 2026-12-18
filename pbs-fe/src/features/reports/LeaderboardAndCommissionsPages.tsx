import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { getPublicBootstrap } from '../../api/catalog.api';
import { getErrorMessage } from '../../api/client';
import { getBarberCommissions, getBarberLeaderboard, getManagementLeaderboard } from '../../api/reports.api';
import { useAuth } from '../../hooks/useAuth';
import styles from './ReportsPages.module.css';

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

export function LeaderboardPage() {
  const { user } = useAuth();
  const isBarber = user?.role === 'BARBER';
  const isAdmin = user?.role === 'ADMIN';
  const [period, setPeriod] = useState<'week' | 'month'>('month');
  const [branchId, setBranchId] = useState<string>('');
  const branchNum = isAdmin && branchId ? Number(branchId) : undefined;

  const bootstrapQuery = useQuery({
    queryKey: ['public-bootstrap'],
    queryFn: () => getPublicBootstrap(),
    enabled: isAdmin,
  });

  const barberQuery = useQuery({
    queryKey: ['reports-barber-leaderboard', period],
    queryFn: () => getBarberLeaderboard(period),
    enabled: isBarber,
  });

  const mgmtQuery = useQuery({
    queryKey: ['reports-mgmt-leaderboard', period, branchNum],
    queryFn: () => getManagementLeaderboard({ period, branchId: branchNum }),
    enabled: !isBarber,
  });

  const activeQuery = isBarber ? barberQuery : mgmtQuery;

  return (
    <div className={styles.page}>
      <div className={styles.header}>
        <div>
          <h1 className={styles.title}>Bảng xếp hạng Thợ cắt</h1>
          <p className={styles.subtitle}>
            {isBarber
              ? 'Xếp hạng theo số lịch COMPLETED & % đạt KPI trong chi nhánh (ẩn hoa hồng đồng nghiệp)'
              : 'Xếp hạng thợ theo số lịch COMPLETED, % KPI và hoa hồng snapshot'}
          </p>
        </div>
        <div className={styles.tabs}>
          <button
            type="button"
            className={period === 'week' ? 'btn btnCta btnSm' : 'btn btnSm'}
            onClick={() => setPeriod('week')}
          >
            Tuần này
          </button>
          <button
            type="button"
            className={period === 'month' ? 'btn btnCta btnSm' : 'btn btnSm'}
            onClick={() => setPeriod('month')}
          >
            Tháng này
          </button>
        </div>
      </div>

      {isAdmin && (
        <div className={styles.filters}>
          <div className={styles.filterField}>
            <label htmlFor="lb-branch">Chi nhánh</label>
            <select
              id="lb-branch"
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
        </div>
      )}

      {activeQuery.isError && <div className={styles.errorBox}>{getErrorMessage(activeQuery.error)}</div>}
      {activeQuery.isLoading && <p className={styles.empty}>Đang tải bảng xếp hạng...</p>}

      {isBarber && barberQuery.data && (
        <div className={styles.card}>
          <h2 className={styles.cardTitle}>
            Kỳ {barberQuery.data.from} → {barberQuery.data.to} · KPI: {barberQuery.data.kpiTargetBookings} lịch
          </h2>
          <div className={styles.tableWrap}>
              <table className={styles.table}>
                <thead>
                  <tr>
                    <th>Hạng</th>
                    <th>Thợ cắt</th>
                    <th>Cấp bậc</th>
                    <th className={styles.num}>Lịch COMPLETED</th>
                    <th className={styles.num}>% KPI</th>
                    <th>Trạng thái KPI</th>
                  </tr>
                </thead>
                <tbody>
                  {barberQuery.data.rows.map((row) => (
                    <tr key={row.barberId} className={row.isCurrentUser ? styles.highlightRow : undefined}>
                      <td>#{row.rank}</td>
                      <td>{row.barberName}{row.isCurrentUser ? ' (Bạn)' : ''}</td>
                      <td>{row.tierLevel}</td>
                      <td className={styles.num}>{row.completedBookings}</td>
                      <td className={styles.num}>{row.kpiPercent.toFixed(1)}%</td>
                      <td>{row.achievedKpi ? 'ĐẠT KPI' : 'Đang phấn đấu'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
      )}

      {!isBarber && mgmtQuery.data && (
        <div className={styles.card}>
          <h2 className={styles.cardTitle}>
            Kỳ {mgmtQuery.data.from} → {mgmtQuery.data.to} · KPI: {mgmtQuery.data.kpiTargetBookings} lịch
          </h2>
          <div className={styles.tableWrap}>
              <table className={styles.table}>
                <thead>
                  <tr>
                    <th>Hạng</th>
                    <th>Thợ cắt</th>
                    <th>Cấp bậc</th>
                    <th>Chi nhánh</th>
                    <th className={styles.num}>Lịch COMPLETED</th>
                    <th className={styles.num}>% KPI</th>
                    <th>Trạng thái KPI</th>
                    <th className={styles.num}>Hoa hồng</th>
                  </tr>
                </thead>
                <tbody>
                  {mgmtQuery.data.rows.map((row) => (
                    <tr key={row.barberId}>
                      <td>#{row.rank}</td>
                      <td>{row.barberName}</td>
                      <td>{row.tierLevel}</td>
                      <td>{row.branchName}</td>
                      <td className={styles.num}>{row.completedBookings}</td>
                      <td className={styles.num}>{row.kpiPercent.toFixed(1)}%</td>
                      <td>{row.achievedKpi ? 'ĐẠT KPI' : 'Chưa đạt'}</td>
                      <td className={styles.num}>{fmtVnd(row.commissionAmount)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
      )}
    </div>
  );
}

export function BarberCommissionsPage() {
  const [range, setRange] = useState(() => defaultRange());

  const q = useQuery({
    queryKey: ['reports-barber-commissions', range.from, range.to],
    queryFn: () => getBarberCommissions(range),
  });

  const data = q.data;
  return (
    <div className={styles.page}>
      <div className={styles.header}>
        <div>
          <h1 className={styles.title}>Hoa hồng cá nhân</h1>
          <p className={styles.subtitle}>Tổng hợp từ các lịch COMPLETED của riêng bạn theo snapshot CommissionAmount</p>
        </div>
      </div>

      <div className={styles.filters}>
        <div className={styles.filterField}>
          <label htmlFor="comm-from">Từ ngày</label>
          <input
            id="comm-from"
            type="date"
            className="input"
            value={range.from}
            onChange={(e) => setRange((r) => ({ ...r, from: e.target.value }))}
          />
        </div>
        <div className={styles.filterField}>
          <label htmlFor="comm-to">Đến ngày (tối đa 365 ngày)</label>
          <input
            id="comm-to"
            type="date"
            className="input"
            value={range.to}
            onChange={(e) => setRange((r) => ({ ...r, to: e.target.value }))}
          />
        </div>
      </div>

      {q.isError && <div className={styles.errorBox}>{getErrorMessage(q.error)}</div>}
      {q.isLoading && <p className={styles.empty}>Đang tải dữ liệu hoa hồng...</p>}

      {data && (
        <>
          <div className={styles.kpiGrid}>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Lịch hoàn tất</span>
              <span className={styles.kpiValue}>{data.completedBookings}</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Doanh thu dịch vụ</span>
              <span className={styles.kpiValue}>{fmtVnd(data.totalServiceRevenue)}</span>
            </div>
            <div className={styles.kpiCard}>
              <span className={styles.kpiLabel}>Tổng hoa hồng</span>
              <span className={`${styles.kpiValue} ${styles.kpiAccent}`}>{fmtVnd(data.totalCommission)}</span>
            </div>
          </div>

          <div className={styles.card}>
            <h2 className={styles.cardTitle}>Chi tiết từng lịch hẹn</h2>
            {data.items.length === 0 ? (
              <p className={styles.empty}>Chưa có lịch hoàn tất trong khoảng thời gian này.</p>
            ) : (
              <div className={styles.tableWrap}>
                <table className={styles.table}>
                  <thead>
                    <tr>
                      <th>Mã lịch</th>
                      <th>Giờ hẹn (StartAt)</th>
                      <th className={styles.num}>Thực thu DV</th>
                      <th className={styles.num}>% Hoa hồng</th>
                      <th className={styles.num}>Tiền hoa hồng</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.items.map((item) => (
                      <tr key={item.bookingId}>
                        <td>{item.bookingCode}</td>
                        <td>{new Date(item.startAt).toLocaleString('vi-VN')}</td>
                        <td className={styles.num}>{fmtVnd(item.finalAmount)}</td>
                        <td className={styles.num}>{item.commissionPercentSnapshot}%</td>
                        <td className={styles.num}>{fmtVnd(item.commissionAmount)}</td>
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
