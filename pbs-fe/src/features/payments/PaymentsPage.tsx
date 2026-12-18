import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { listPayments } from '../../api/payments.api';
import styles from '../reception/ReceptionPage.module.css';

function formatVnd(v: number) {
  return `${v.toLocaleString('vi-VN')}₫`;
}

function toHm(iso: string) {
  const d = new Date(iso);
  return `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
}

export function PaymentsPage() {
  const [method, setMethod] = useState('');
  const [purpose, setPurpose] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [fromTime, setFromTime] = useState('');
  const [toTime, setToTime] = useState('');
  const [page, setPage] = useState(1);

  const hasTimeFilter = Boolean(fromTime || toTime);
  const q = useQuery({
    queryKey: ['console-payments', method, purpose, fromDate, toDate, page, hasTimeFilter],
    queryFn: () =>
      listPayments({
        method: method || undefined,
        purpose: purpose || undefined,
        fromDate: fromDate || undefined,
        toDate: toDate || undefined,
        page,
        pageSize: hasTimeFilter ? 50 : 20,
      }),
  });

  const rawItems = q.data?.items ?? [];
  const items = useMemo(() => {
    if (!fromTime && !toTime) return rawItems;
    return rawItems.filter((p) => {
      const hm = toHm(p.paidAt ?? p.createdAt);
      if (fromTime && hm < fromTime) return false;
      if (toTime && hm > toTime) return false;
      return true;
    });
  }, [rawItems, fromTime, toTime]);

  const total = hasTimeFilter ? items.length : (q.data?.meta?.total ?? items.length);
  const hasAnyFilter = Boolean(method || purpose || fromDate || toDate || fromTime || toTime);

  function resetFilters() {
    setMethod('');
    setPurpose('');
    setFromDate('');
    setToDate('');
    setFromTime('');
    setToTime('');
    setPage(1);
  }

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>PAYMENTS LEDGER · PAY-03</p>
          <h1>Lịch sử Giao dịch ({total})</h1>
        </div>
        {hasAnyFilter && (
          <button type="button" className="btn btnSm" onClick={resetFilters}>
            Xóa bộ lọc
          </button>
        )}
      </header>

      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))', gap: 10 }}>
        <div className="field">
          <label htmlFor="pay-from-date">Từ ngày</label>
          <input id="pay-from-date" type="date" value={fromDate} onChange={(e) => { setFromDate(e.target.value); setPage(1); }} />
        </div>
        <div className="field">
          <label htmlFor="pay-to-date">Đến ngày</label>
          <input id="pay-to-date" type="date" value={toDate} onChange={(e) => { setToDate(e.target.value); setPage(1); }} />
        </div>
        <div className="field">
          <label htmlFor="pay-from-time">Từ giờ</label>
          <input id="pay-from-time" type="time" value={fromTime} onChange={(e) => setFromTime(e.target.value)} />
        </div>
        <div className="field">
          <label htmlFor="pay-to-time">Đến giờ</label>
          <input id="pay-to-time" type="time" value={toTime} onChange={(e) => setToTime(e.target.value)} />
        </div>
        <div className="field">
          <label htmlFor="pay-purpose">Mục đích</label>
          <select id="pay-purpose" value={purpose} onChange={(e) => { setPurpose(e.target.value); setPage(1); }}>
            <option value="">Tất cả mục đích</option>
            <option value="BOOKING">BOOKING</option>
            <option value="POS">POS</option>
          </select>
        </div>
        <div className="field">
          <label htmlFor="pay-method">Phương thức</label>
          <select id="pay-method" value={method} onChange={(e) => { setMethod(e.target.value); setPage(1); }}>
            <option value="">Tất cả phương thức</option>
            <option value="CASH">CASH</option>
            <option value="PAYOS">PAYOS</option>
          </select>
        </div>
      </div>

      <div className="tableWrap">
        <table className="table">
          <thead>
            <tr>
              <th>Thời gian</th>
              <th>Chi nhánh</th>
              <th>Mục đích</th>
              <th>Mã tham chiếu</th>
              <th>Phương thức</th>
              <th className="num">Số tiền</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {items.length === 0 ? (
              <tr><td colSpan={7}>Không có giao dịch nào phù hợp bộ lọc.</td></tr>
            ) : (
              items.map((p) => {
                const detailTo = p.bookingId
                  ? `/console/bookings/${p.bookingId}`
                  : p.orderCode
                    ? `/console/orders?orderCode=${encodeURIComponent(p.orderCode)}`
                    : null;
                return (
                  <tr key={p.paymentId}>
                    <td className="tabular">{new Date(p.paidAt ?? p.createdAt).toLocaleString('vi-VN')}</td>
                    <td>{p.branchName}</td>
                    <td><span className="badge">{p.purpose}</span></td>
                    <td>
                      {detailTo ? (
                        <Link to={detailTo} style={{ color: 'var(--gold)', textDecoration: 'underline', textUnderlineOffset: 4 }}>
                          <code>{p.bookingCode ?? p.orderCode}</code>
                        </Link>
                      ) : (
                        <code>{p.bookingCode ?? p.orderCode ?? '—'}</code>
                      )}
                    </td>
                    <td><span className="badge">{p.method}</span></td>
                    <td className="num"><strong>{formatVnd(p.amount)}</strong></td>
                    <td>
                      {detailTo && (
                        <Link to={detailTo} className="btn btnSm">Xem</Link>
                      )}
                    </td>
                  </tr>
                );
              })
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}
