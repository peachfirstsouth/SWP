import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { searchConsoleCustomers } from '../../api/reception.api';
import { getErrorMessage } from '../../api/client';
import { useAuth } from '../../hooks/useAuth';
import type { ConsoleCustomerItem } from '../../types/reception';
import { ReportCustomerModal } from './ReportCustomerModal';
import styles from './ReceptionPage.module.css';

// Màn tra cứu (REC-06): khách theo SĐT/Tên, dị ứng, 3–5 ghi chú thợ gần nhất. Staff/BM báo cáo vi phạm (REC-08).
export function CustomersPage() {
  const { user } = useAuth();
  const canReport = user?.role === 'STAFF' || user?.role === 'BRANCH_MANAGER';
  const [reporting, setReporting] = useState<ConsoleCustomerItem | null>(null);
  const [input, setInput] = useState('');
  const [q, setQ] = useState('');
  const [openId, setOpenId] = useState<number | null>(null);

  const query = useQuery({
    queryKey: ['console-customers', q],
    queryFn: () => searchConsoleCustomers(q || undefined),
  });
  const customers = query.data ?? [];

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>CUSTOMERS · REC-06</p>
          <h1>Khách hàng</h1>
        </div>
      </header>

      <form
        onSubmit={(e) => {
          e.preventDefault();
          setQ(input.trim());
        }}
        style={{ display: 'flex', gap: 10 }}
      >
        <input
          type="search"
          placeholder="Tìm theo SĐT hoặc tên..."
          value={input}
          onChange={(e) => setInput(e.target.value)}
          style={{ flex: 1 }}
        />
        <button type="submit" className="btn btnCta btnSm">Tìm</button>
      </form>

      {query.isError && <p className={styles.errorText}>{getErrorMessage(query.error)}</p>}

      <div className="tableWrap">
        <table className="table">
          <thead>
            <tr>
              <th>Khách hàng</th>
              <th>SĐT</th>
              <th className="num">Lịch hoàn tất</th>
              <th>Trạng thái</th>
              <th>Dị ứng</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {query.isLoading ? (
              <tr><td colSpan={6}>Đang tải...</td></tr>
            ) : customers.length === 0 ? (
              <tr><td colSpan={6}>Không tìm thấy khách phù hợp.</td></tr>
            ) : (
              customers.flatMap((c) => {
                const open = openId === c.customerId;
                const rows = [
                  <tr key={c.customerId}>
                    <td>
                      <strong>{c.fullName}</strong>
                      {c.isRegularCustomer && <span className="badge badgeOk" style={{ marginLeft: 6 }}>Khách quen</span>}
                    </td>
                    <td className="tabular">{c.mobilePhone}</td>
                    <td className="num">{c.completedBookingCount}</td>
                    <td>
                      {c.blockedUntilAt ? (
                        <span className="badge badgeBad">
                          Khóa đến {new Date(c.blockedUntilAt).toLocaleDateString('vi-VN')}
                        </span>
                      ) : c.activeViolations90d > 0 ? (
                        <span className="badge badgeBad">{c.activeViolations90d} vi phạm / 90 ngày</span>
                      ) : (
                        <span className="badge badgeOk">Bình thường</span>
                      )}
                    </td>
                    <td>{c.allergyTags || '—'}</td>
                    <td style={{ whiteSpace: 'nowrap' }}>
                      <button type="button" className="btn btnSm" onClick={() => setOpenId(open ? null : c.customerId)}>
                        {open ? 'Ẩn' : 'Chi tiết'}
                      </button>
                      {canReport && (
                        <button type="button" className="btn btnSm" style={{ marginLeft: 6 }} onClick={() => setReporting(c)}>
                          Báo cáo
                        </button>
                      )}
                    </td>
                  </tr>,
                ];
                if (open) {
                  rows.push(
                    <tr key={`${c.customerId}-detail`}>
                      <td colSpan={6}>
                        {c.allergyNote && <p><strong>Ghi chú dị ứng:</strong> {c.allergyNote}</p>}
                        <p><strong>Ghi chú thợ gần nhất:</strong> {c.latestBarberNote || '—'}</p>
                        <p><strong>Lịch gần đây:</strong></p>
                        {c.recentBookings.length === 0 ? (
                          <p>Chưa có lịch.</p>
                        ) : (
                          <ul>
                            {c.recentBookings.map((b) => (
                              <li key={b.bookingId}>
                                {new Date(b.startAt).toLocaleString('vi-VN')} · {b.branchName} · {b.barberName ?? 'Tiệm sắp xếp'} · {b.status}
                                {b.barberNote ? ` — ${b.barberNote}` : ''}
                              </li>
                            ))}
                          </ul>
                        )}
                      </td>
                    </tr>,
                  );
                }
                return rows;
              })
            )}
          </tbody>
        </table>
      </div>

      {reporting && (
        <ReportCustomerModal
          customerId={reporting.customerId}
          customerName={`${reporting.fullName} · ${reporting.mobilePhone}`}
          onClose={() => setReporting(null)}
        />
      )}
    </div>
  );
}
