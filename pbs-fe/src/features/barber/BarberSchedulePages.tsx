import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { AlertTriangle, ChevronLeft, ChevronRight } from 'lucide-react';
import { getWorkSchedules } from '../../api/hr.api';
import { getConsoleBoard } from '../../api/reception.api';
import { useAuth } from '../../hooks/useAuth';
import { useSignalRReception } from '../../hooks/useSignalRReception';
import hrStyles from '../rosters/HrPages.module.css';
import styles from '../reception/ReceptionPage.module.css';

const DAY_NAMES = ['Chủ nhật', 'Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7'];

function toIsoDate(d: Date) {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

function getMonday(base: Date) {
  const d = new Date(base.getFullYear(), base.getMonth(), base.getDate());
  const diff = (d.getDay() + 6) % 7;
  d.setDate(d.getDate() - diff);
  return d;
}

function addDays(base: Date, offset: number) {
  const d = new Date(base.getFullYear(), base.getMonth(), base.getDate());
  d.setDate(d.getDate() + offset);
  return d;
}

function formatViDate(iso: string) {
  const [y, m, d] = iso.split('-').map(Number);
  const dt = new Date(y, m - 1, d);
  return `${DAY_NAMES[dt.getDay()]}, ${String(d).padStart(2, '0')}/${String(m).padStart(2, '0')}/${y}`;
}

function formatTime(iso: string) {
  return new Date(iso).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' });
}

function statusInfo(status: string): { label: string; cls: string } {
  switch (status) {
    case 'IN_PROGRESS':
      return { label: 'Đang cắt', cls: 'badge badgeWarn' };
    case 'CHECKED_IN':
      return { label: 'Đã đến · Chờ cắt', cls: 'badge badgeWarn' };
    case 'CONFIRMED':
      return { label: 'Đã xác nhận', cls: 'badge' };
    case 'PENDING_CONFIRMATION':
      return { label: 'Chờ xác nhận', cls: 'badge' };
    case 'COMPLETED':
      return { label: 'Hoàn tất', cls: 'badge badgeOk' };
    case 'CANCELLED':
    case 'NO_SHOW':
      return { label: status === 'NO_SHOW' ? 'Vắng mặt' : 'Đã hủy', cls: 'badge badgeBad' };
    default:
      return { label: status, cls: 'badge' };
  }
}

export function BarberTodayPage() {
  const { user } = useAuth();
  const today = toIsoDate(new Date());
  const [statusTab, setStatusTab] = useState<'ALL' | 'ACTIVE' | 'UPCOMING' | 'COMPLETED'>('ALL');
  const [search, setSearch] = useState('');
  const realtime = useSignalRReception({ enabled: !!user });

  const boardQ = useQuery({
    queryKey: ['console-board', 'barber-today', today],
    queryFn: () => getConsoleBoard({ fromDate: today, toDate: today }),
  });

  const allBookings = boardQ.data?.barber?.bookings ?? [];
  const counts = useMemo(() => ({
    active: allBookings.filter((b) => b.status === 'IN_PROGRESS' || b.status === 'CHECKED_IN').length,
    upcoming: allBookings.filter((b) => b.status === 'CONFIRMED' || b.status === 'PENDING_CONFIRMATION').length,
    completed: allBookings.filter((b) => b.status === 'COMPLETED').length,
  }), [allBookings]);

  const bookings = useMemo(() => {
    const q = search.trim().toLowerCase();
    return allBookings.filter((b) => {
      if (statusTab === 'ACTIVE' && b.status !== 'IN_PROGRESS' && b.status !== 'CHECKED_IN') return false;
      if (statusTab === 'UPCOMING' && b.status !== 'CONFIRMED' && b.status !== 'PENDING_CONFIRMATION') return false;
      if (statusTab === 'COMPLETED' && b.status !== 'COMPLETED') return false;
      if (q && !b.customerName.toLowerCase().includes(q) && !b.bookingCode.toLowerCase().includes(q)) return false;
      return true;
    });
  }, [allBookings, statusTab, search]);

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>BARBER TODAY · {realtime.connected ? 'LIVE' : 'OFFLINE'}</p>
          <h1>Lịch cắt hôm nay — {formatViDate(today)}</h1>
        </div>
        <Link to="/console/barber/calendar" className="btn btnSm">Xem lịch tuần</Link>
      </header>

      <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 10, alignItems: 'center' }}>
        <div className={hrStyles.tabs} style={{ marginBottom: 0 }}>
          <button type="button" className={statusTab === 'ALL' ? 'btn btnCta btnSm' : 'btn btnSm'} onClick={() => setStatusTab('ALL')}>
            Tất cả ({allBookings.length})
          </button>
          <button type="button" className={statusTab === 'ACTIVE' ? 'btn btnCta btnSm' : 'btn btnSm'} onClick={() => setStatusTab('ACTIVE')}>
            Đang cắt / Chờ cắt ({counts.active})
          </button>
          <button type="button" className={statusTab === 'UPCOMING' ? 'btn btnCta btnSm' : 'btn btnSm'} onClick={() => setStatusTab('UPCOMING')}>
            Sắp tới ({counts.upcoming})
          </button>
          <button type="button" className={statusTab === 'COMPLETED' ? 'btn btnCta btnSm' : 'btn btnSm'} onClick={() => setStatusTab('COMPLETED')}>
            Hoàn tất ({counts.completed})
          </button>
        </div>
        <input
          type="search"
          placeholder="Tìm tên khách, mã lịch..."
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          style={{ minWidth: 220 }}
        />
      </div>

      <div className="tableWrap">
        <table className="table">
          <thead>
            <tr>
              <th>Khung giờ</th>
              <th>Khách hàng</th>
              <th>Dịch vụ</th>
              <th>Trạng thái</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {bookings.length === 0 ? (
              <tr><td colSpan={5}>Không có lịch hẹn nào phù hợp hôm nay.</td></tr>
            ) : (
              bookings.map((b) => {
                const st = statusInfo(b.status);
                return (
                  <tr key={b.bookingId}>
                    <td className="tabular">
                      <strong>{formatTime(b.startAt)} – {formatTime(b.endAt)}</strong>
                      <div className={styles.meta}>{b.totalDurationMinutes} phút</div>
                    </td>
                    <td>
                      <strong>{b.customerName}</strong>
                      <div className={styles.meta}><code>{b.bookingCode}</code></div>
                    </td>
                    <td>
                      <div>{b.services.map((s) => s.serviceName).join(', ')}</div>
                      {b.chemicalSafetyAlert && (
                        <div className={styles.chemBanner} style={{ marginTop: 6 }}>
                          <AlertTriangle size={14} />
                          <span><strong>Dị ứng hóa chất:</strong> [{b.allergyTags}] {b.allergyNote ?? ''}</span>
                        </div>
                      )}
                    </td>
                    <td><span className={st.cls}>{st.label}</span></td>
                    <td>
                      <Link to={`/console/bookings/${b.bookingId}`} className="btn btnCta btnSm">
                        Chi tiết &amp; Ghi chú
                      </Link>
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

export function BarberCalendarPage() {
  const { user } = useAuth();
  const todayIso = toIsoDate(new Date());
  const [weekStart, setWeekStart] = useState(() => getMonday(new Date()));
  const [selectedDay, setSelectedDay] = useState<string>(() => todayIso);
  const [search, setSearch] = useState('');

  const weekDays = useMemo(() => Array.from({ length: 7 }, (_, i) => toIsoDate(addDays(weekStart, i))), [weekStart]);
  const fromDate = weekDays[0];
  const toDate = weekDays[6];

  const boardQ = useQuery({
    queryKey: ['console-board', 'barber-cal', fromDate, toDate],
    queryFn: () => getConsoleBoard({ fromDate, toDate }),
  });
  const schedulesQ = useQuery({
    queryKey: ['hr', 'barber-week-schedules', user?.userId, fromDate, toDate],
    queryFn: () => getWorkSchedules({ userId: user?.userId, from: fromDate, to: toDate }),
    enabled: !!user?.userId,
  });

  const bookings = boardQ.data?.barber?.bookings ?? [];
  const schedules = schedulesQ.data ?? [];

  function shiftWeek(deltaDays: number) {
    const next = addDays(weekStart, deltaDays);
    setWeekStart(next);
    setSelectedDay(toIsoDate(next));
  }

  function jumpThisWeek() {
    setWeekStart(getMonday(new Date()));
    setSelectedDay(todayIso);
  }

  const activeDay = selectedDay === 'ALL' || weekDays.includes(selectedDay) ? selectedDay : weekDays[0];
  const visibleDays = activeDay === 'ALL' ? weekDays : [activeDay];
  const qTerm = search.trim().toLowerCase();

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>BARBER WEEKLY SCHEDULE</p>
          <h1>
            Lịch tuần ({fromDate.slice(8, 10)}/{fromDate.slice(5, 7)} – {toDate.slice(8, 10)}/{toDate.slice(5, 7)}/{toDate.slice(0, 4)})
          </h1>
        </div>
        <div className={styles.actionRow}>
          <button type="button" className="btn btnSm" onClick={() => shiftWeek(-7)}>
            <ChevronLeft size={15} /> Tuần trước
          </button>
          <button type="button" className="btn btnSm" onClick={jumpThisWeek}>
            Tuần này
          </button>
          <button type="button" className="btn btnSm" onClick={() => shiftWeek(7)}>
            Tuần sau <ChevronRight size={15} />
          </button>
        </div>
      </header>

      <div className={hrStyles.weekStrip}>
        {weekDays.map((iso) => {
          const [y, m, d] = iso.split('-').map(Number);
          const dayLabel = DAY_NAMES[new Date(y, m - 1, d).getDay()];
          const cnt = bookings.filter((b) => toIsoDate(new Date(b.startAt)) === iso).length;
          const hasShift = schedules.some((s) => s.workDate === iso);
          const isSelected = activeDay === iso;
          return (
            <button
              key={iso}
              type="button"
              className={isSelected ? `${hrStyles.weekDayBtn} ${hrStyles.weekDayBtnActive}` : hrStyles.weekDayBtn}
              onClick={() => setSelectedDay(iso)}
            >
              <strong>{dayLabel}</strong>
              <span className="tabular">{String(d).padStart(2, '0')}/{String(m).padStart(2, '0')}</span>
              <span className={hrStyles.weekDayCount}>
                {cnt} lịch{hasShift ? ' · Có ca' : ''}
              </span>
            </button>
          );
        })}
      </div>

      <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 10, alignItems: 'center' }}>
        <button
          type="button"
          className={activeDay === 'ALL' ? 'btn btnCta btnSm' : 'btn btnSm'}
          onClick={() => setSelectedDay(activeDay === 'ALL' ? (weekDays.includes(todayIso) ? todayIso : weekDays[0]) : 'ALL')}
        >
          {activeDay === 'ALL' ? 'Đang xem cả 7 ngày' : `Xem toàn bộ 7 ngày (${bookings.length} lịch)`}
        </button>
        <input
          type="search"
          placeholder="Tìm tên khách, mã lịch..."
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          style={{ minWidth: 220 }}
        />
      </div>

      <div className={hrStyles.dayList}>
        {visibleDays.map((iso) => {
          const dayShifts = schedules.filter((s) => s.workDate === iso);
          const dayBookings = bookings
            .filter((b) => toIsoDate(new Date(b.startAt)) === iso)
            .filter((b) => !qTerm || b.customerName.toLowerCase().includes(qTerm) || b.bookingCode.toLowerCase().includes(qTerm))
            .sort((a, b) => a.startAt.localeCompare(b.startAt));
          const isToday = iso === todayIso;

          return (
            <div key={iso} className={hrStyles.card} style={isToday ? { borderColor: 'var(--cta)' } : undefined}>
              <div className={hrStyles.header} style={{ marginBottom: 10 }}>
                <div>
                  <strong>{formatViDate(iso)}</strong>{' '}
                  {isToday && <span className="badge badgeWarn">Hôm nay</span>}
                </div>
                <div className={hrStyles.actions}>
                  {dayShifts.length === 0 ? (
                    <span className={hrStyles.muted}>Chưa có ca trực</span>
                  ) : (
                    dayShifts.map((s) => (
                      <span key={s.scheduleId} className="badge badgeOk">
                        {s.shiftName} ({s.startTime}–{s.endTime})
                      </span>
                    ))
                  )}
                </div>
              </div>

              {dayBookings.length === 0 ? (
                <p className={hrStyles.muted}>Không có lịch hẹn trong ngày này.</p>
              ) : (
                <div className="tableWrap">
                  <table className="table">
                    <thead>
                      <tr>
                        <th>Giờ</th>
                        <th>Khách hàng</th>
                        <th>Dịch vụ</th>
                        <th>Trạng thái</th>
                        <th></th>
                      </tr>
                    </thead>
                    <tbody>
                      {dayBookings.map((b) => {
                        const st = statusInfo(b.status);
                        return (
                          <tr key={b.bookingId}>
                            <td className="tabular"><strong>{formatTime(b.startAt)}–{formatTime(b.endAt)}</strong></td>
                            <td>
                              <strong>{b.customerName}</strong>{' '}
                              <code className={styles.meta}>{b.bookingCode}</code>
                            </td>
                            <td>
                              {b.services.map((s) => s.serviceName).join(', ')}
                              {b.chemicalSafetyAlert && (
                                <span className="badge badgeBad" style={{ marginLeft: 8 }}>Dị ứng hóa chất</span>
                              )}
                            </td>
                            <td><span className={st.cls}>{st.label}</span></td>
                            <td>
                              <Link to={`/console/bookings/${b.bookingId}`} className="btn btnSm">Chi tiết</Link>
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          );
        })}
      </div>
    </div>
  );
}
