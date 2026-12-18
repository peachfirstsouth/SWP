import { useMemo, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { AlertCircle, Calendar, Check, ChevronLeft, ChevronRight, MapPin, Scissors, User, Wine } from 'lucide-react';
import {
  AllergySafetyPanel,
  BarberScrollPicker,
  LoungeDrinkMenu,
  ServiceCategoryScrollList,
} from './BookingPanels';
import { useBookingPage } from './useBookingPage';
import { TURNSTILE_ENABLED, TurnstileWidget } from '../../components/TurnstileWidget';
import styles from './BookingPage.module.css';

const STEPS = [
  { id: 1, label: 'Chi nhánh' },
  { id: 2, label: 'Thợ, Ngày & Giờ' },
  { id: 3, label: 'Dịch vụ' },
  { id: 4, label: 'Đồ uống' },
  { id: 5, label: 'Xác nhận' },
] as const;

const DAY_NAMES = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];

function formatVnd(v: number) {
  return `${v.toLocaleString('vi-VN')}₫`;
}

function buildDateStrip(days: number) {
  const maxDays = Math.min(7, Math.max(2, days));
  const list: { iso: string; top: string; sub: string; bottom: string; isWeekend: boolean }[] = [];
  const base = new Date();
  base.setHours(0, 0, 0, 0);
  for (let i = 0; i <= maxDays; i++) {
    const d = new Date(base.getTime() + i * 86_400_000);
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    const dow = d.getDay();
    const dayName = DAY_NAMES[dow];
    const top = i === 0 ? 'Hôm nay' : i === 1 ? 'Ngày mai' : i === 2 ? 'Ngày kia' : dayName;
    const bottom = `${day}/${m}`;
    const sub = `${dayName} (${bottom})`;
    list.push({ iso: `${y}-${m}-${day}`, top, sub, bottom, isWeekend: dow === 0 || dow === 6 });
  }
  return list;
}

function formatBookingStatus(status: string) {
  switch (status) {
    case 'PENDING_CONFIRMATION': return 'Chờ xác nhận';
    case 'CONFIRMED': return 'Đã xác nhận';
    case 'CHECKED_IN': return 'Đã nhận khách';
    case 'IN_PROGRESS': return 'Đang thực hiện';
    case 'COMPLETED': return 'Hoàn tất';
    case 'CANCELLED': return 'Đã hủy';
    case 'NO_SHOW': return 'Vắng mặt';
    default: return status;
  }
}

function formatSlotHourLabel(hhmm: string) {
  const [hStr, mStr] = hhmm.split(':');
  return `${Number(hStr)}h${mStr}`;
}

export function BookingPage() {
  const vm = useBookingPage();
  const [step, setStep] = useState(1);
  const [calendarOpen, setCalendarOpen] = useState(false);
  const slotMatrixRef = useRef<HTMLDivElement | null>(null);

  const dateStrip = useMemo(() => buildDateStrip(vm.maxAdvanceDays), [vm.maxAdvanceDays]);
  const quickDates = useMemo(() => dateStrip.slice(0, 3), [dateStrip]);
  const isExtraDateSelected = useMemo(
    () => !quickDates.some((d) => d.iso === vm.date) && dateStrip.some((d) => d.iso === vm.date),
    [quickDates, dateStrip, vm.date],
  );

  const scrollSlots = (delta: number) => {
    if (slotMatrixRef.current) {
      slotMatrixRef.current.scrollLeft += delta;
    }
  };
  const selectedBranch = useMemo(
    () => vm.branches.find((b) => b.branchId === vm.branchId),
    [vm.branches, vm.branchId],
  );
  const closureByDate = useMemo(() => {
    const map = new Map<string, string>();
    for (const c of selectedBranch?.upcomingClosures ?? []) {
      const startIso = c.closureDate.slice(0, 10);
      const endIso = (c.closureEndDate || c.closureDate).slice(0, 10);
      const cur = new Date(`${startIso}T00:00:00`);
      const end = new Date(`${endIso}T00:00:00`);
      for (let d = cur; d <= end; d = new Date(d.getTime() + 86_400_000)) {
        const y = d.getFullYear();
        const m = String(d.getMonth() + 1).padStart(2, '0');
        const day = String(d.getDate()).padStart(2, '0');
        map.set(`${y}-${m}-${day}`, c.reason);
      }
    }
    return map;
  }, [selectedBranch]);

  const slotColumns = useMemo(() => {
    const all = vm.slotsData?.slots ?? [];
    const minuteOrder = ['00', '20', '40'] as const;
    const byHour = new Map<string, Map<string, (typeof all)[number]>>();
    for (const slot of all) {
      const hour = slot.time.slice(0, 2);
      const min = slot.time.slice(3, 5);
      let rowMap = byHour.get(hour);
      if (!rowMap) {
        rowMap = new Map();
        byHour.set(hour, rowMap);
      }
      rowMap.set(min, slot);
    }

    return Array.from(byHour.entries())
      .sort(([a], [b]) => Number(a) - Number(b))
      .map(([hour, rowMap]) => ({
        hour,
        rows: minuteOrder.map((min) => ({
          min,
          slot: rowMap.get(min) ?? null,
        })),
      }));
  }, [vm.slotsData]);

  if (vm.bootstrapLoading) {
    return <p className={styles.muted}>Đang tải dữ liệu đặt lịch...</p>;
  }

  if (vm.createdResult) {
    return (
      <div className={styles.shell}>
        <div className={styles.cardBox}>
          <p className={styles.kicker}>ĐẶT LỊCH THÀNH CÔNG</p>
          <h1>Lịch hẹn của bạn đã được ghi nhận</h1>
          {vm.createdResult.groupCode && (
            <p className={styles.muted}>Mã nhóm: <strong>{vm.createdResult.groupCode}</strong></p>
          )}
          <div className={styles.reviewList}>
            {vm.createdResult.bookings.map((b) => (
              <div key={b.bookingId} className={styles.reviewItem}>
                <div className={styles.cardTop}>
                  <strong>{b.bookingCode}</strong>
                  <span className={styles.pickedPill}>{formatBookingStatus(b.status)}</span>
                </div>
                <p className={styles.muted}>
                  {b.branchName} · {new Date(b.startAt).toLocaleString('vi-VN')} ({b.totalDurationMinutes}p)
                </p>
                <p className={styles.muted}>
                  Thợ: {b.barberName ?? 'Để tiệm sắp xếp'} · {b.services.map((s) => s.serviceName).join(', ')} —{' '}
                  <strong className={styles.price}>{formatVnd(b.finalAmount)}</strong>
                </p>
              </div>
            ))}
          </div>

          {vm.createdResult.preOrder && (
            <div className={styles.reviewItem}>
              <strong>Pre-order Lounge ({vm.createdResult.preOrder.orderCode})</strong>
              <p className={styles.muted}>
                {vm.createdResult.preOrder.items.map((it) => `${it.productName} ×${it.quantity}`).join(', ')} —{' '}
                <strong className={styles.price}>{formatVnd(vm.createdResult.preOrder.finalAmount)}</strong>
              </p>
            </div>
          )}

          <div className={styles.footerActions}>
            {vm.isStaff ? (
              <Link to="/console/reception" className="btn btnCta">Về Điều phối Quầy</Link>
            ) : vm.isCustomer ? (
              <Link to="/account/bookings" className="btn btnCta">Xem Lịch hẹn của tôi</Link>
            ) : (
              <Link to="/lookup" className="btn btnCta">Tra cứu / Quản lý lịch</Link>
            )}
            <Link to="/" className="btn">Về trang chủ</Link>
          </div>
        </div>
      </div>
    );
  }

  const activeSeat = vm.seats[vm.activeSeatIdx] ?? vm.seats[0];
  const activeSeatDuration = activeSeat.serviceIds.reduce(
    (sum, id) => sum + (vm.serviceMap.get(id)?.durationMinutes ?? 0),
    0,
  );
  const selectedDateClosure = closureByDate.get(vm.date) ?? null;
  const selectedDateObj = dateStrip.find((d) => d.iso === vm.date);

  const allSeatsHaveServices = vm.seats.every((s) => s.serviceIds.length > 0);

  const setSeatCount = (target: number) => {
    if (target === vm.seats.length) return;
    if (target > vm.seats.length) {
      for (let i = vm.seats.length; i < target; i++) vm.addSeat();
    } else {
      for (let i = vm.seats.length - 1; i >= target; i--) vm.removeSeat(i);
    }
    vm.setActiveSeatIdx(0);
  };

  const activeSeatBarber = activeSeat.barberId !== null
    ? vm.barbers.find((b) => b.barberId === activeSeat.barberId) ?? null
    : null;

  const { allowedServiceIds, disabledServiceLabel, hasSlotDisabledServices } = (() => {
    if (activeSeatBarber) {
      return {
        allowedServiceIds: activeSeatBarber.serviceIds,
        disabledServiceLabel: 'Thợ đã chọn không làm DV này',
        hasSlotDisabledServices: false,
      };
    }

    const freeIds = vm.selectedSlotInfo?.freeBarberIds;
    if (!freeIds || vm.barbers.length === 0) {
      return {
        allowedServiceIds: null as number[] | null,
        disabledServiceLabel: undefined,
        hasSlotDisabledServices: false,
      };
    }

    const freeSet = new Set(freeIds);
    const usedByOtherSeats = new Set(
      vm.seats
        .filter((_, idx) => idx !== vm.activeSeatIdx)
        .map((s) => s.barberId)
        .filter((id): id is number => id !== null),
    );
    const eligibleBarbers = vm.barbers.filter(
      (b) => freeSet.has(b.barberId)
        && !usedByOtherSeats.has(b.barberId)
        && activeSeat.serviceIds.every((sid) => b.serviceIds.includes(sid)),
    );
    const allowed = Array.from(new Set(eligibleBarbers.flatMap((b) => b.serviceIds)));
    const hasDisabled = vm.services.some(
      (svc) => !activeSeat.serviceIds.includes(svc.serviceId) && !allowed.includes(svc.serviceId),
    );
    return {
      allowedServiceIds: allowed,
      disabledServiceLabel: `Hết thợ lúc ${vm.selectedSlotInfo?.time ?? ''}`,
      hasSlotDisabledServices: hasDisabled,
    };
  })();

  const canNext =
    (step === 1 && vm.branchId > 0)
    || (step === 2 && !!vm.date && !selectedDateClosure && !!vm.selectedStartAt)
    || (step === 3 && allSeatsHaveServices && !vm.slotConflictForServices)
    || (step === 4 && (vm.totalCocktailQty === 0 || vm.confirmAge18));

  const needsGuestTurnstile = !vm.isCustomer && !vm.isStaff && TURNSTILE_ENABLED;

  const canSubmit =
    !vm.submitting
    && vm.branchId > 0
    && !selectedDateClosure
    && !vm.slotConflictForServices
    && allSeatsHaveServices
    && !!vm.selectedStartAt
    && (vm.isCustomer || (vm.fullName.trim().length > 0 && vm.mobilePhone.trim().length >= 9))
    && (!needsGuestTurnstile || !!vm.turnstileToken)
    && (vm.totalCocktailQty === 0 || vm.confirmAge18)
    && (!vm.needsChemicalAck || vm.chemicalAlertAck);

  const selectedServiceNames = vm.seats
    .flatMap((s) => s.serviceIds)
    .map((id) => vm.serviceMap.get(id)?.name)
    .filter((name): name is string => Boolean(name));

  const selectedBarberLabel = vm.seats
    .map((s) =>
      s.barberId
        ? vm.barbers.find((b) => b.barberId === s.barberId)?.fullName ?? 'Tiệm sắp xếp'
        : 'Tiệm sắp xếp',
    )
    .join(', ');

  const totalDurationAllSeats = vm.seats.reduce(
    (sum, s) => sum + s.serviceIds.reduce((a, id) => a + (vm.serviceMap.get(id)?.durationMinutes ?? 0), 0),
    0,
  );

  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>PHANTOM BARBER</p>
          <h1>Đặt lịch hẹn</h1>
        </div>
        <Link to="/lookup" className="btn btnSm">Tra cứu lịch</Link>
      </header>

      {vm.isStaff && (
        <div className={styles.banner}>
          <span>
            <strong>Đặt lịch hộ khách qua tổng đài.</strong> Nhập tên và SĐT khách. Lịch sẽ được xác nhận ngay.
          </span>
          <Link to="/console/reception" className="btn btnSm">← Về Điều phối</Link>
        </div>
      )}

      {!vm.isCustomer && !vm.isStaff && vm.guestOpenBookings.length > 0 && (
        <div className={styles.banner}>
          <span>
            Bạn đang có lịch mở: <strong>{vm.guestOpenBookings[0].bookingCode}</strong> lúc{' '}
            {new Date(vm.guestOpenBookings[0].startAt).toLocaleString('vi-VN')}.
          </span>
          <Link to="/lookup" className="btn btnSm">Quản lý</Link>
        </div>
      )}

      {/* Connected Progress Stepper */}
      <ol className={styles.stepper}>
        {STEPS.map((st) => {
          const isCurrent = st.id === step;
          const isDone = st.id < step;
          return (
            <li
              key={st.id}
              className={
                isDone
                  ? `${styles.stepNode} ${styles.stepNodeDone}`
                  : isCurrent
                    ? `${styles.stepNode} ${styles.stepNodeCurrent}`
                    : styles.stepNode
              }
            >
              <button
                type="button"
                className={
                  isCurrent
                    ? `${styles.stepItem} ${styles.stepCurrent}`
                    : isDone
                      ? `${styles.stepItem} ${styles.stepDone}`
                      : styles.stepItem
                }
                disabled={st.id > step}
                onClick={() => setStep(st.id)}
              >
                <span className={styles.stepDot}>{isDone ? <Check size={12} /> : st.id}</span>
                <span className={styles.stepLabel}>{st.label}</span>
              </button>
            </li>
          );
        })}
      </ol>

      {/* 2-Column Booking Layout */}
      <div className={styles.bookingLayout}>
        {/* Left: Main Step Card */}
        <div className={styles.cardBox}>
        {/* STEP 1: Chi nhánh */}
        {step === 1 && (
          <>
            <h2 className={styles.stepTitle}>Chọn chi nhánh &amp; số khách</h2>
            <div className={styles.guestCountRow}>
              <span className={styles.muted}>Số người đi cắt:</span>
              <div className={styles.pillGroup}>
                {[1, 2, 3].filter((n) => n <= vm.maxGroupSize).map((n) => (
                  <button
                    key={n}
                    type="button"
                    className={vm.seats.length === n ? `${styles.pillBtn} ${styles.pillBtnActive}` : styles.pillBtn}
                    onClick={() => setSeatCount(n)}
                  >
                    {n} người
                  </button>
                ))}
              </div>
            </div>

            <div className={styles.branchGrid}>
              {vm.branches.filter((b) => !vm.isStaff || b.branchId === vm.user?.branchId).map((b) => {
                const picked = b.branchId === vm.branchId;
                return (
                  <button
                    key={b.branchId}
                    type="button"
                    className={picked ? `${styles.card} ${styles.cardPicked}` : styles.card}
                    onClick={() => vm.updateBranch(b.branchId)}
                  >
                    <div className={styles.cardTop}>
                      <span className={styles.cardName}>{b.name}</span>
                      {picked && <span className={styles.pickedPill}><Check size={12} /> Đã chọn</span>}
                    </div>
                    <p className={styles.cardDesc}>{b.address}</p>
                    <div className={styles.cardFoot}>
                      <span className={styles.muted}>{b.phone}</span>
                      <span className={styles.muted}>{b.openTime.slice(0, 5)} – {b.closeTime.slice(0, 5)}</span>
                    </div>
                  </button>
                );
              })}
            </div>
          </>
        )}

        {/* STEP 2: Chọn Thợ, Ngày & Khung giờ */}
        {step === 2 && (
          <>
            <div className={styles.stepHead}>
              <h2 className={styles.stepTitle}>Chọn thợ, ngày &amp; khung giờ</h2>
              {selectedBranch && (
                <span className={styles.muted}>
                  Giờ mở cửa: {selectedBranch.openTime.slice(0, 5)} – {selectedBranch.closeTime.slice(0, 5)}
                </span>
              )}
            </div>

            {vm.seats.length > 1 && (
              <div className={styles.pillGroup}>
                {vm.seats.map((s, idx) => {
                  const bName = s.barberId
                    ? vm.barbers.find((b) => b.barberId === s.barberId)?.fullName ?? 'Đã chọn thợ'
                    : 'Tiệm sắp xếp';
                  return (
                    <button
                      key={idx}
                      type="button"
                      className={idx === vm.activeSeatIdx ? `${styles.pillBtn} ${styles.pillBtnActive}` : styles.pillBtn}
                      onClick={() => vm.setActiveSeatIdx(idx)}
                    >
                      Khách {idx + 1} · {bName}
                    </button>
                  );
                })}
              </div>
            )}

            <BarberScrollPicker
              barbers={vm.barbers}
              selectedBarberId={activeSeat.barberId}
              requiredServiceIds={activeSeat.serviceIds}
              isCustomer={vm.isCustomer}
              onSelect={(bId) => vm.setSeatBarber(vm.activeSeatIdx, bId)}
            />

            <div className={styles.slotSection}>
              <div className={styles.dateBarWrap}>
                <div className={styles.dateBar}>
                  {quickDates.map((d) => {
                    const active = vm.date === d.iso;
                    const closureReason = closureByDate.get(d.iso);
                    return (
                      <button
                        key={d.iso}
                        type="button"
                        disabled={!!closureReason}
                        title={closureReason ? `Chi nhánh nghỉ: ${closureReason}` : undefined}
                        className={
                          closureReason
                            ? `${styles.dateTab} ${styles.dateCardClosed}`
                            : active
                              ? `${styles.dateTab} ${styles.dateTabActive}`
                              : styles.dateTab
                        }
                        onClick={() => {
                          vm.updateDate(d.iso);
                          setCalendarOpen(false);
                        }}
                      >
                        <strong className={styles.dateTabTitle}>{d.top}</strong>
                        <span className={styles.dateTabSub}>{d.sub}</span>
                        {closureReason && <span className={styles.dateClosedBadge}>Nghỉ</span>}
                      </button>
                    );
                  })}

                  <button
                    type="button"
                    aria-expanded={calendarOpen}
                    aria-label="Chọn ngày khác trong 7 ngày tới"
                    title={isExtraDateSelected && selectedDateObj ? selectedDateObj.sub : 'Chọn ngày khác (tối đa 7 ngày)'}
                    className={
                      isExtraDateSelected || calendarOpen
                        ? `${styles.dateCalendarIconBtn} ${styles.dateTabActive}`
                        : styles.dateCalendarIconBtn
                    }
                    onClick={() => setCalendarOpen((v) => !v)}
                  >
                    <Calendar size={18} />
                    {isExtraDateSelected && selectedDateObj && (
                      <span className={styles.dateCalendarPicked}>{selectedDateObj.bottom}</span>
                    )}
                  </button>
                </div>

                {calendarOpen && (
                  <div className={styles.dateDropdown}>
                    {dateStrip.map((d, idx) => {
                      const active = vm.date === d.iso;
                      const closureReason = closureByDate.get(d.iso);
                      const rowLabel = idx < 3 ? `${d.top}, ${d.sub}` : d.sub;
                      return (
                        <button
                          key={d.iso}
                          type="button"
                          disabled={!!closureReason}
                          title={closureReason ? `Chi nhánh nghỉ: ${closureReason}` : undefined}
                          className={
                            closureReason
                              ? `${styles.dateDropdownRow} ${styles.dateDropdownRowClosed}`
                              : active
                                ? `${styles.dateDropdownRow} ${styles.dateDropdownRowActive}`
                                : styles.dateDropdownRow
                          }
                          onClick={() => {
                            vm.updateDate(d.iso);
                            setCalendarOpen(false);
                          }}
                        >
                          <span className={styles.dateDropdownLabel}>{rowLabel}</span>
                          {closureReason ? (
                            <span className={styles.dateClosedBadge}>Nghỉ</span>
                          ) : (
                            <span className={d.isWeekend ? styles.dayTypeWeekend : styles.dayTypeWeekday}>
                              {d.isWeekend ? 'Cuối tuần' : 'Ngày thường'}
                            </span>
                          )}
                        </button>
                      );
                    })}
                  </div>
                )}
              </div>

              <div className={styles.dayTypeRow}>
                {selectedDateObj && (
                  <span className={selectedDateObj.isWeekend ? styles.dayTypeWeekend : styles.dayTypeWeekday}>
                    {selectedDateObj.isWeekend ? 'Cuối tuần' : 'Ngày thường'}
                  </span>
                )}
              </div>

              {selectedDateClosure ? (
                <p className={styles.errorText}>
                  Chi nhánh nghỉ ngày này: {selectedDateClosure}. Vui lòng chọn ngày khác.
                </p>
              ) : vm.slotsLoading ? (
                <p className={styles.muted}>Đang kiểm tra khung giờ trống...</p>
              ) : vm.slotsData?.isClosed ? (
                <p className={styles.errorText}>Chi nhánh nghỉ ngày này: {vm.slotsData.closureReason}</p>
              ) : slotColumns.length === 0 ? (
                <p className={styles.muted}>Không còn khung giờ trống phù hợp trong ngày này. Hãy thử đổi thợ hoặc ngày khác.</p>
              ) : (
                <div className={styles.slotCarouselWrap}>
                  <button
                    type="button"
                    className={`${styles.slotNavBtn} ${styles.slotNavPrev}`}
                    aria-label="Xem khung giờ trước"
                    onClick={() => scrollSlots(-320)}
                  >
                    <ChevronLeft size={18} />
                  </button>

                  <div ref={slotMatrixRef} className={styles.slotMatrix}>
                    {slotColumns.map((col) => (
                      <div key={col.hour} className={styles.slotCol}>
                        {col.rows.map(({ min, slot }) => {
                          if (!slot) {
                            return <span key={`${col.hour}:${min}`} className={styles.slotEmpty} aria-hidden="true" />;
                          }
                          const selected = vm.selectedStartAt === slot.startAt;
                          return (
                            <button
                              key={slot.startAt}
                              type="button"
                              disabled={!slot.available}
                              className={selected ? `${styles.slotCell} ${styles.slotCellActive}` : styles.slotCell}
                              onClick={() => vm.selectSlot(slot.startAt)}
                            >
                              {formatSlotHourLabel(slot.time)}
                            </button>
                          );
                        })}
                      </div>
                    ))}
                  </div>

                  <button
                    type="button"
                    className={`${styles.slotNavBtn} ${styles.slotNavNext}`}
                    aria-label="Xem khung giờ tiếp theo"
                    onClick={() => scrollSlots(320)}
                  >
                    <ChevronRight size={18} />
                  </button>
                </div>
              )}

              {!selectedDateClosure && !vm.slotsLoading && !vm.slotsData?.isClosed && slotColumns.length > 0 && !vm.selectedStartAt && (
                <p className={styles.slotPrompt}>
                  <AlertCircle size={15} />
                  <span>Mời bạn chọn giờ cắt trước khi chọn dịch vụ nhé!</span>
                </p>
              )}
            </div>
          </>
        )}

        {/* STEP 3: Chọn dịch vụ */}
        {step === 3 && (
          <>
            <div className={styles.stepHead}>
              <h2 className={styles.stepTitle}>Chọn dịch vụ</h2>
              <span className={styles.muted}>Tổng thời lượng: {activeSeatDuration} phút</span>
            </div>

            {vm.seats.length > 1 && (
              <div className={styles.pillGroup}>
                {vm.seats.map((s, idx) => (
                  <button
                    key={idx}
                    type="button"
                    className={idx === vm.activeSeatIdx ? `${styles.pillBtn} ${styles.pillBtnActive}` : styles.pillBtn}
                    onClick={() => vm.setActiveSeatIdx(idx)}
                  >
                    Khách {idx + 1} ({s.serviceIds.length} DV)
                  </button>
                ))}
              </div>
            )}

            {vm.slotConflictForServices && (
              <div className={styles.dangerBox}>
                <span>
                  Khung giờ đã chọn ở Bước 2 không còn thợ phù hợp cho các dịch vụ này. Điều chỉnh dịch vụ hoặc{' '}
                  <button type="button" className="btn btnSm" onClick={() => setStep(2)}>
                    Chọn lại khung giờ
                  </button>
                </span>
              </div>
            )}

            {!vm.slotConflictForServices && hasSlotDisabledServices && vm.selectedSlotInfo && (
              <div className={styles.slotHintBar}>
                <span>Một số dịch vụ tạm hết thợ phù hợp lúc <strong>{vm.selectedSlotInfo.time}</strong>.</span>
                <button type="button" className={styles.slotHintBtn} onClick={() => setStep(2)}>
                  Đổi khung giờ
                </button>
              </div>
            )}

            <ServiceCategoryScrollList
              categories={vm.serviceCategories}
              services={vm.services}
              selectedIds={activeSeat.serviceIds}
              allowedServiceIds={allowedServiceIds}
              disabledLabel={disabledServiceLabel}
              onToggle={(svcId) => vm.toggleService(vm.activeSeatIdx, svcId)}
            />
          </>
        )}

        {/* STEP 4: Chọn đồ uống Lounge */}
        {step === 4 && (
          <>
            <div className={styles.stepHead}>
              <h2 className={styles.stepTitle}>Thực đơn đồ uống Lounge</h2>
              <span className={styles.muted}>Không bắt buộc</span>
            </div>
            <LoungeDrinkMenu
              products={vm.loungeItems}
              refreshments={vm.refreshments}
              onQtyChange={vm.setRefreshmentQty}
              onNoteChange={vm.setRefreshmentNote}
              seatCount={vm.seats.length}
              maxCocktailsPerGuest={vm.maxCocktailsPerGuest}
              maxLoungeItems={vm.maxLoungeItems}
              totalLoungeQty={vm.totalLoungeQty}
              totalCocktailQty={vm.totalCocktailQty}
              loungeSubtotal={vm.loungeSubtotal}
              confirmAge18={vm.confirmAge18}
              onConfirmAge18={vm.setConfirmAge18}
            />
          </>
        )}

        {/* STEP 5: Thông tin & Xác nhận */}
        {step === 5 && (
          <>
            <h2 className={styles.stepTitle}>Thông tin &amp; Xác nhận đặt lịch</h2>

            <div className={styles.reviewBox}>
              <div><span>Chi nhánh</span><strong>{selectedBranch?.name}</strong></div>
              <div><span>Thời gian</span><strong>{vm.selectedStartAt ? new Date(vm.selectedStartAt).toLocaleString('vi-VN') : '—'}</strong></div>
              <div>
                <span>Barber</span>
                <strong>
                  {vm.seats
                    .map((s) =>
                      s.barberId
                        ? vm.barbers.find((b) => b.barberId === s.barberId)?.fullName ?? 'Tiệm sắp xếp'
                        : 'Tiệm sắp xếp',
                    )
                    .join(' · ')}
                </strong>
              </div>
              <div><span>Dịch vụ ({vm.seats.length} khách)</span><strong>{formatVnd(vm.serviceSubtotal)}</strong></div>
              {vm.loungeSubtotal > 0 && (
                <div><span>Đồ uống Lounge ({vm.totalLoungeQty} món)</span><strong>{formatVnd(vm.loungeSubtotal)}</strong></div>
              )}
              <div className={styles.reviewTotal}><span>Tổng dự kiến</span><strong className={styles.price}>{formatVnd(vm.estimatedTotal)}</strong></div>
            </div>

            {vm.isCustomer && vm.user ? (
              <div className={styles.banner}>
                <span>
                  <strong>{vm.user.fullName}</strong> · {vm.user.mobilePhone}
                </span>
              </div>
            ) : (
              <div className={styles.twoCol}>
                <label className={styles.field}>
                  <span>Họ và tên *</span>
                  <input
                    type="text"
                    required
                    value={vm.fullName}
                    onChange={(e) => vm.setFullName(e.target.value)}
                    placeholder="Nguyễn Văn A"
                  />
                </label>
                <label className={styles.field}>
                  <span>Số điện thoại *</span>
                  <input
                    type="tel"
                    required
                    value={vm.mobilePhone}
                    onChange={(e) => vm.setMobilePhone(e.target.value)}
                    placeholder="0901234567"
                  />
                </label>
                <input
                  type="text"
                  tabIndex={-1}
                  autoComplete="off"
                  className={styles.honeypot}
                  value={vm.honeypot}
                  onChange={(e) => vm.setHoneypot(e.target.value)}
                  aria-hidden="true"
                />
              </div>
            )}

            <label className={styles.field}>
              <span>Ghi chú cho thợ / tiệm (tùy chọn)</span>
              <input
                type="text"
                maxLength={300}
                value={vm.customerNote}
                onChange={(e) => vm.setCustomerNote(e.target.value)}
                placeholder="VD: Cắt gọn 2 bên, giữ độ dài mái..."
              />
            </label>

            <AllergySafetyPanel
              allergyTags={vm.allergyTags}
              onAllergyTags={vm.setAllergyTags}
              allergyNote={vm.allergyNote}
              onAllergyNote={vm.setAllergyNote}
              needsChemicalAck={vm.needsChemicalAck}
              chemicalAlertAck={vm.chemicalAlertAck}
              onChemicalAlertAck={vm.setChemicalAlertAck}
            />
          </>
        )}

        {vm.errorMsg && <p className={styles.errorText}>{vm.errorMsg}</p>}
        </div>

        {/* Right: Sticky Live Booking Receipt Sidebar */}
        <aside className={styles.receiptCard} aria-label="Tóm tắt lịch hẹn">
          <div className={styles.receiptHead}>
            <div>
              <p className={styles.kicker}>PHIẾU ĐẶT LỊCH</p>
              <strong className={styles.receiptTitle}>Tóm tắt lịch hẹn</strong>
            </div>
          </div>

          <div className={styles.receiptRows}>
            <div className={styles.receiptRow}>
              <span className={styles.receiptLabel}><MapPin size={14} /> Chi nhánh</span>
              <strong className={styles.receiptVal}>
                {selectedBranch ? `${selectedBranch.name} (${vm.seats.length} khách)` : 'Chưa chọn'}
              </strong>
            </div>

            <div className={styles.receiptRow}>
              <span className={styles.receiptLabel}><Calendar size={14} /> Ngày &amp; giờ</span>
              <strong className={styles.receiptVal}>
                {vm.selectedStartAt
                  ? new Date(vm.selectedStartAt).toLocaleString('vi-VN', {
                      day: '2-digit',
                      month: '2-digit',
                      hour: '2-digit',
                      minute: '2-digit',
                    })
                  : selectedDateObj
                    ? `${selectedDateObj.top}, ${selectedDateObj.bottom}`
                    : 'Chưa chọn'}
              </strong>
            </div>

            <div className={styles.receiptRow}>
              <span className={styles.receiptLabel}><Scissors size={14} /> Dịch vụ</span>
              <div className={styles.receiptVal}>
                {selectedServiceNames.length > 0 ? (
                  <>
                    <strong>{selectedServiceNames.join(', ')}</strong>
                    <span className={styles.receiptSub}>{totalDurationAllSeats} phút · {formatVnd(vm.serviceSubtotal)}</span>
                  </>
                ) : (
                  <span className={styles.muted}>Chưa chọn</span>
                )}
              </div>
            </div>

            <div className={styles.receiptRow}>
              <span className={styles.receiptLabel}><User size={14} /> Barber</span>
              <strong className={styles.receiptVal}>{selectedBarberLabel}</strong>
            </div>

            {vm.totalLoungeQty > 0 && (
              <div className={styles.receiptRow}>
                <span className={styles.receiptLabel}><Wine size={14} /> Đồ uống</span>
                <div className={styles.receiptVal}>
                  <strong>{vm.totalLoungeQty} món Lounge</strong>
                  <span className={styles.receiptSub}>{formatVnd(vm.loungeSubtotal)}</span>
                </div>
              </div>
            )}
          </div>

          <div className={styles.receiptTotalRow}>
            <span>Tổng dự kiến</span>
            <strong className={styles.bottomTotal}>{formatVnd(vm.estimatedTotal)}</strong>
          </div>

          <div className={styles.receiptActions}>
            {step === 5 && !vm.isCustomer && !vm.isStaff && (
              <TurnstileWidget onToken={vm.setTurnstileToken} resetKey={vm.turnstileResetKey} />
            )}
            {step < 5 ? (
              <button
                type="button"
                className="btn btnCta"
                disabled={!canNext}
                onClick={() => setStep((s) => Math.min(5, s + 1))}
              >
                {step === 4 && vm.totalLoungeQty === 0 ? 'Bỏ qua →' : 'Tiếp tục →'}
              </button>
            ) : (
              <button
                type="button"
                className="btn btnCta"
                disabled={!canSubmit}
                onClick={vm.submitBooking}
              >
                {vm.submitting ? 'Đang đặt...' : 'Xác nhận đặt lịch'}
              </button>
            )}
            {step > 1 && (
              <button type="button" className="btn" onClick={() => setStep((s) => Math.max(1, s - 1))}>
                ← Quay lại
              </button>
            )}
          </div>
        </aside>
      </div>

      {/* Mobile Sticky Bottom Action Bar */}
      <div className={styles.bottomBar}>
        <div className={styles.bottomSummary}>
          <span className={styles.muted}>
            {selectedBranch?.name ?? 'Chưa chọn chi nhánh'}
          </span>
          <strong className={styles.bottomTotal}>{formatVnd(vm.estimatedTotal)}</strong>
        </div>

        <div className={styles.footerActions}>
          {step > 1 && (
            <button type="button" className="btn" onClick={() => setStep((s) => Math.max(1, s - 1))}>
              ← Quay lại
            </button>
          )}
          {step < 5 ? (
            <button
              type="button"
              className="btn btnCta"
              disabled={!canNext}
              onClick={() => setStep((s) => Math.min(5, s + 1))}
            >
              {step === 4 && vm.totalLoungeQty === 0 ? 'Bỏ qua →' : 'Tiếp tục →'}
            </button>
          ) : (
            <button
              type="button"
              className="btn btnCta"
              disabled={!canSubmit}
              onClick={vm.submitBooking}
            >
              {vm.submitting ? 'Đang đặt...' : 'Xác nhận đặt lịch'}
            </button>
          )}
        </div>
      </div>
    </div>
  );
}
