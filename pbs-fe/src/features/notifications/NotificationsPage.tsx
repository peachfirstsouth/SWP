import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getErrorMessage } from '../../api/client';
import { getNotifications, markNotificationsRead } from '../../api/content.api';
import styles from '../rosters/HrPages.module.css';

export function NotificationsPage() {
  const qc = useQueryClient();
  const notifQ = useQuery({ queryKey: ['notifications'], queryFn: () => getNotifications(50) });

  const markMut = useMutation({
    mutationFn: (payload: { notificationId?: number; all?: boolean }) => markNotificationsRead(payload),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['notifications'] }),
  });

  const items = notifQ.data?.items ?? [];
  const unread = notifQ.data?.unreadCount ?? 0;

  return (
    <section>
      <div className={styles.header}>
        <h1>Thông báo ({unread} chưa đọc)</h1>
        {unread > 0 && (
          <button type="button" className="btn btnCta btnSm" disabled={markMut.isPending} onClick={() => markMut.mutate({ all: true })}>
            Đánh dấu tất cả đã đọc
          </button>
        )}
      </div>

      {notifQ.error && <div className="alert alertBad">{getErrorMessage(notifQ.error)}</div>}

      <div className="tableWrap">
        <table className="table">
          <thead>
            <tr>
              <th>Tiêu đề</th>
              <th>Nội dung</th>
              <th>Thời gian</th>
              <th>Trạng thái</th>
            </tr>
          </thead>
          <tbody>
            {items.length === 0 ? (
              <tr><td colSpan={4}>Chưa có thông báo nào.</td></tr>
            ) : (
              items.map((n) => (
                <tr key={n.notificationId} className={!n.isRead ? styles.unreadRow : undefined}>
                  <td><strong>{n.title}</strong></td>
                  <td>
                    {n.body}
                    {n.type === 'CUSTOMER_REPORT' && (
                      <Link to="/console/admin/violations?tab=reports" className={styles.inlineLink}>Xem báo cáo →</Link>
                    )}
                  </td>
                  <td>{new Date(n.createdAt).toLocaleString('vi-VN')}</td>
                  <td>
                    {n.isRead ? (
                      <span className="badge">Đã đọc</span>
                    ) : (
                      <button type="button" className="btn btnSm" onClick={() => markMut.mutate({ notificationId: n.notificationId })}>
                        Đánh dấu đã đọc
                      </button>
                    )}
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>
    </section>
  );
}
