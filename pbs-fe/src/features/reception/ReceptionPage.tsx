import { FormEvent, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bell, BellOff, AlertTriangle, ArrowRight, CheckCircle2, ChevronDown, ChevronRight, Clock, Lightbulb, Scissors, X } from 'lucide-react';
import { getPublicBootstrap } from '../../api/catalog.api';
import {
  createWalkInBooking,
  getConsoleBoard,
  patchBranchOps,
  patchConsoleBooking,
} from '../../api/reception.api';
import { getErrorMessage } from '../../api/client';
import { useAuth } from '../../hooks/useAuth';
import { useSignalRReception } from '../../hooks/useSignalRReception';
import { CollectBookingModal } from '../payments/CollectBookingModal';
import type { ConsoleBookingCard, PatchConsoleBookingRequest, PendingConflict } from '../../types/reception';
import styles from './ReceptionPage.module.css';

type BoardTab = 'pending' | 'checkedIn' | 'inProgress' | 'confirmed';

function formatVnd(v: number) {
  return `${v.toLocaleString('vi-VN')}₫`;
}

function fmtTime(iso: string) {
  return new Date(iso).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' });
}

const STATUS_LABEL: Record<string, string> = {
  PENDING_CONFIRMATION: 'Chờ xác nhận',
  CONFIRMED: 'Đã xác nhận',
  CHECKED_IN: 'Đã check-in',
  IN_PROGRESS: 'Đang cắt',
};

function toIsoDate(d: Date) {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

export function ReceptionPage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const isAdmin = user?.role === 'ADMIN';
  const isStaff = user?.role === 'STAFF';
  const isBm = user?.role === 'BRANCH_MANAGER';

  const [selectedBranchId, setSelectedBranchId] = useState<number | undefined>(undefined);
  const [date, setDate] = useState(() => toIsoDate(new Date()));
  const [tab, setTab] = useState<BoardTab>('pending');
  const [searchQuery, setSearchQuery] = useState('');
  const [muted, setMuted] = useState(false);
  const [err, setErr] = useState<string | null>(null);
  const [msg, setMsg] = useState<string | null>(null);

  // Handover & Walk-in states
  const [pickerBookingId, setPickerBookingId] = useState<number | null>(null);
  const [pullUpOverride, setPullUpOverride] = useState<boolean | null>(null);
  const [collectBooking, setCollectBooking] = useState<ConsoleBookingCard | null>(null);
  const [cancelBooking, setCancelBooking] = useState<ConsoleBookingCard | null>(null);
  const [cancelReasonId, setCancelReasonId] = useState<number | null>(null);
  const [walkInOpen, setWalkInOpen] = useState(false);
  const [wName, setWName] = useState('');
  const [wPhone, setWPhone] = useState('');
  const [wServiceIds, setWServiceIds] = useState<number[]>([]);
  const [wBarberId, setWBarberId] = useState<number | null>(null);
  const [wStartNow, setWStartNow] = useState(false);

  useEffect(() => {
    if (!walkInOpen && pickerBookingId === null) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        setWalkInOpen(false);
        setPickerBookingId(null);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [walkInOpen, pickerBookingId]);

  const bootstrapQ = useQuery({
    queryKey: ['public-bootstrap'],
    queryFn: () => getPublicBootstrap(false),
    staleTime: 60_000,
  });

  const boardQ = useQuery({
    queryKey: ['console-board', date, selectedBranchId],
    queryFn: () => getConsoleBoard({ date, branchId: isAdmin ? selectedBranchId : undefined }),
  });

  const board = boardQ.data?.reception;
  const activeBranchId = board?.branchId ?? selectedBranchId;

  const realtime = useSignalRReception({
    enabled: !!user,
    branchId: activeBranchId,
    isAdmin,
    muted,
  });

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ['console-board'] });
  };

  const patchMut = useMutation({
    mutationFn: ({ id, body }: { id: number; body: PatchConsoleBookingRequest }) => patchConsoleBooking(id, body),
    onSuccess: (res) => {
      setErr(null);
      setMsg(`Đã cập nhật lịch ${res.booking.bookingCode} (${res.booking.status}).`);
      setCancelBooking(null);
      refresh();
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  const opsMut = useMutation({
    mutationFn: patchBranchOps,
    onSuccess: () => {
      setErr(null);
      setMsg('Đã cập nhật vận hành chi nhánh.');
      refresh();
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  const walkInMut = useMutation({
    mutationFn: createWalkInBooking,
    onSuccess: (bk) => {
      setErr(null);
      setMsg(`Đã tiếp nhận Walk-in ${bk.bookingCode} (${bk.status}).`);
      setWalkInOpen(false);
      setWName('');
      setWPhone('');
      setWServiceIds([]);
      refresh();
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  const handleWalkIn = (e: FormEvent) => {
    e.preventDefault();
    walkInMut.mutate({
      fullName: wName.trim(),
      mobilePhone: wPhone.trim(),
      serviceIds: wServiceIds,
      barberId: wBarberId,
      startImmediately: wStartNow,
    });
  };

  const todayStr = toIsoDate(new Date());
  const isToday = date === todayStr;
  const isFutureDate = date > todayStr;

  // Lý do hủy phía tiệm do Admin cấu hình (SHOP/BOTH, đang bật); lý do có HasViolation sẽ ghi vi phạm cho khách
  const shopCancelReasons = (bootstrapQ.data?.cancelReasons ?? []).filter((r) => r.isActive && r.applicableTo !== 'CUSTOMER');
  const openCancel = (b: ConsoleBookingCard) => {
    setErr(null);
    setCancelReasonId(null);
    setCancelBooking(b);
  };

  const q = searchQuery.trim().toLowerCase();
  const matchesSearch = (b: ConsoleBookingCard) => {
    if (!q) return true;
    return (
      b.bookingCode.toLowerCase().includes(q)
      || (b.groupCode?.toLowerCase().includes(q) ?? false)
      || b.customerName.toLowerCase().includes(q)
      || b.customerPhone.toLowerCase().includes(q)
    );
  };

  const tabLists: Record<BoardTab, ConsoleBookingCard[]> = {
    pending: (board?.pendingConfirmation ?? []).filter(matchesSearch),
    confirmed: (board?.confirmed ?? []).filter(matchesSearch),
    checkedIn: (board?.checkedIn ?? []).filter(matchesSearch),
    inProgress: (board?.inProgress ?? []).filter(matchesSearch),
  };

  const conflictByBooking = new Map<number, PendingConflict>(
    (board?.pendingConflicts ?? []).map((c) => [c.bookingId, c]),
  );

  const inProgressByCode = new Map<string, ConsoleBookingCard>(
    (board?.inProgress ?? []).map((b) => [b.bookingCode, b]),
  );

  const sortedBarbers = [...(board?.barbers ?? [])].sort((a, b) => {
    if (a.isBusy !== b.isBusy) return a.isBusy ? 1 : -1;
    return a.fullName.localeCompare(b.fullName, 'vi');
  });
  const freeChairCount = sortedBarbers.filter((br) => !br.isBusy).length;

  const openWalkInForBarber = (barberId: number) => {
    setWBarberId(barberId);
    setWStartNow(true);
    setWalkInOpen(true);
  };

  // Khối "Kiểm tra trước khi duyệt": chỉ báo tình trạng gọn, hành động gom xuống actionRow
  const renderConflict = (b: ConsoleBookingCard) => {
    const c = conflictByBooking.get(b.bookingId);
    if (!c) return null;
    const hasLocked = c.locked.length > 0;
    const hasPendingDup = c.pendingOthers.length > 0;
    const unassigned = b.barberId === null;

    if (!hasLocked && !hasPendingDup && !unassigned) {
      return (
        <p className={styles.checkOk}>
          <CheckCircle2 size={14} className={styles.iconOk} />
          <span>Thợ {b.barberName} rảnh {fmtTime(b.startAt)}–{fmtTime(b.endAt)}</span>
        </p>
      );
    }

    const firstLocked = c.locked[0];
    const extraLocked = c.locked.slice(1);
    const firstPending = c.pendingOthers[0];
    const extraPending = c.pendingOthers.slice(1);

    return (
      <div className={hasLocked ? `${styles.checkBox} ${styles.checkBad}` : styles.checkBox}>
        {hasLocked && firstLocked && (
          <div className={styles.checkBlock}>
            <p className={styles.checkLine}>
              <AlertTriangle size={14} className={styles.iconBad} />
              <span>
                Trùng lịch {b.barberName}:{' '}
                <Link to={`/console/bookings/${firstLocked.bookingId}`} className={styles.checkLink}>
                  {fmtTime(firstLocked.startAt)}–{fmtTime(firstLocked.endAt)} · {firstLocked.customerName} ({firstLocked.bookingCode})
                </Link>
                <span className={styles.checkStatus}>{STATUS_LABEL[firstLocked.status] ?? firstLocked.status}</span>
              </span>
            </p>
            {extraLocked.length > 0 && (
              <details className={styles.checkDetails}>
                <summary>Xem thêm {extraLocked.length} lịch trùng</summary>
                <ul className={styles.checkList}>
                  {extraLocked.map((l) => (
                    <li key={l.bookingId}>
                      <Link to={`/console/bookings/${l.bookingId}`} className={styles.checkLink}>
                        {fmtTime(l.startAt)}–{fmtTime(l.endAt)} · {l.customerName} ({l.bookingCode})
                      </Link>
                      <span className={styles.checkStatus}>{STATUS_LABEL[l.status] ?? l.status}</span>
                    </li>
                  ))}
                </ul>
              </details>
            )}
          </div>
        )}

        {hasPendingDup && firstPending && (
          <div className={styles.checkBlock}>
            <p className={styles.checkLine}>
              <Clock size={14} className={styles.iconWarn} />
              <span>
                Trùng lịch chờ duyệt:{' '}
                <Link to={`/console/bookings/${firstPending.bookingId}`} className={styles.checkLink}>
                  {fmtTime(firstPending.startAt)}–{fmtTime(firstPending.endAt)} · {firstPending.customerName} ({firstPending.bookingCode})
                </Link>
                {' '}— chỉ duyệt được 1 lịch
              </span>
            </p>
            {extraPending.length > 0 && (
              <details className={styles.checkDetails}>
                <summary>Xem thêm {extraPending.length} lịch chờ trùng</summary>
                <ul className={styles.checkList}>
                  {extraPending.map((o) => (
                    <li key={o.bookingId}>
                      <Link to={`/console/bookings/${o.bookingId}`} className={styles.checkLink}>
                        {fmtTime(o.startAt)}–{fmtTime(o.endAt)} · {o.customerName} ({o.bookingCode})
                      </Link>
                    </li>
                  ))}
                </ul>
              </details>
            )}
          </div>
        )}

        {unassigned && !hasLocked && (
          <p className={styles.checkLine}>
            <Clock size={14} className={c.freeBarbers.length > 0 ? styles.iconWarn : styles.iconBad} />
            <span>
              {c.freeBarbers.length > 0
                ? `Chưa gán thợ — còn ${c.freeBarbers.length} thợ rảnh khung giờ này`
                : 'Chưa gán thợ — hết thợ rảnh đủ kỹ năng ở khung giờ này'}
            </span>
          </p>
        )}

        {hasLocked && c.freeBarbers.length === 0 && (
          <p className={styles.checkHint}>Hết thợ khác rảnh đủ kỹ năng — hãy đổi giờ hoặc từ chối.</p>
        )}
      </div>
    );
  };

  const renderCard = (b: ConsoleBookingCard) => {
    const isUrgent = b.chemicalSafetyAlert || b.isOverdueConfirm || b.isOverdueGrace;
    const isPickerOpen = pickerBookingId === b.bookingId;

    return (
      <article key={b.bookingId} className={isUrgent ? `${styles.card} ${styles.cardUrgent}` : styles.card}>
        <div className={styles.cardGrid}>
          {/* Vùng 1: Giờ hẹn + thời lượng + mã lịch */}
          <div className={styles.timeCol}>
            <span className={styles.timeMain}>{fmtTime(b.startAt)}</span>
            <span className={styles.timeSub}>{b.totalDurationMinutes} phút</span>
            <span className={styles.codeTag}>{b.bookingCode}</span>
            {b.isOverdueConfirm && <span className={styles.timeFlag}>Quá hạn &gt;30p</span>}
            {b.isOverdueGrace && <span className={styles.timeFlag}>Trễ giờ</span>}
          </div>

          {/* Vùng 2: Thông tin khách, dịch vụ, kiểm tra trùng lịch & Lounge */}
          <div className={styles.infoCol}>
            <div className={styles.cardHeadRow}>
              <div className={styles.customerLine}>
                <strong className={styles.customerName}>{b.customerName}</strong>
                <span className={styles.customerPhone}>{b.customerPhone}</span>
                {b.isRegularCustomer && <span className={styles.badgeOk}>Uy tín</span>}
                {b.activeViolations90d === 1 && <span className={styles.badgeWarn}>1 vi phạm</span>}
                {b.activeViolations90d >= 2 && <span className={styles.badgeBad}>{b.activeViolations90d} vi phạm</span>}
              </div>
              <Link to={`/console/bookings/${b.bookingId}`} className={styles.detailLink}>
                Chi tiết <ArrowRight size={12} />
              </Link>
            </div>

            {b.chemicalSafetyAlert && (
              <div className={styles.chemBanner}>
                <AlertTriangle size={14} className={styles.iconBad} />
                <span>
                  <strong>Dị ứng hóa chất:</strong> {b.allergyTags || 'Chưa gắn thẻ'} {b.allergyNote ? `— ${b.allergyNote}` : ''}
                </span>
              </div>
            )}

            <div className={styles.serviceLine}>
              <span className={styles.serviceNames}>{b.services.map((s) => s.serviceName).join(', ')}</span>
              <span className={styles.sep}>·</span>
              <span className={styles.barberTag}>Thợ: <strong>{b.barberName ?? 'Để tiệm xếp'}</strong></span>
              <span className={styles.sep}>·</span>
              <span className={styles.priceTag}>{formatVnd(b.finalAmount)}</span>
            </div>

            {b.status === 'PENDING_CONFIRMATION' && renderConflict(b)}

            {b.preOrder && (
              <div className={styles.loungeBox}>
                <span>
                  <strong>Lounge ({b.preOrder.orderCode}):</strong>{' '}
                  {b.preOrder.items.map((it) => `${it.productName} ×${it.quantity}${it.requiresAge18 ? ' (18+)' : ''}`).join(', ')}
                </span>
                {isStaff && b.preOrder.status === 'PREORDER_PENDING' && (b.status === 'CHECKED_IN' || b.status === 'IN_PROGRESS') && (
                  <button
                    type="button"
                    className="btn btnSm"
                    onClick={() => patchMut.mutate({ id: b.bookingId, body: { action: 'MARK_LOUNGE_SERVED' } })}
                  >
                    Đã phục vụ
                  </button>
                )}
              </div>
            )}
          </div>

          {/* Vùng 3: 1 CTA chính ngắn gọn + ghost actions nhẹ + Popover chọn thợ */}
          <div className={styles.actionCol}>
            {(isStaff || isAdmin) && b.status === 'PENDING_CONFIRMATION' && (() => {
              const c = conflictByBooking.get(b.bookingId);
              const hasLocked = (c?.locked.length ?? 0) > 0;
              const unassigned = b.barberId === null;
              const freeBarbers = c?.freeBarbers ?? [];
              const needsReassign = hasLocked || unassigned;
              const hasPendingDup = (c?.pendingOthers.length ?? 0) > 0;

              return (
                <>
                  <div className={styles.pickerAnchor}>
                    {needsReassign && freeBarbers.length > 0 ? (
                      <button
                        type="button"
                        className="btn btnCta btnSm"
                        aria-expanded={isPickerOpen}
                        disabled={patchMut.isPending}
                        onClick={() => setPickerBookingId(isPickerOpen ? null : b.bookingId)}
                      >
                        {unassigned ? 'Chọn thợ & Duyệt' : 'Đổi thợ & Duyệt'}
                      </button>
                    ) : needsReassign && freeBarbers.length === 0 ? (
                      <Link to={`/console/bookings/${b.bookingId}`} className="btn btnCta btnSm">
                        Đổi giờ <ArrowRight size={13} />
                      </Link>
                    ) : (
                      <button
                        type="button"
                        className="btn btnCta btnSm"
                        disabled={patchMut.isPending}
                        onClick={() => patchMut.mutate({ id: b.bookingId, body: { action: 'CONFIRM' } })}
                      >
                        Duyệt lịch
                      </button>
                    )}

                    {isPickerOpen && freeBarbers.length > 0 && (
                      <div className={styles.barberPopover} role="dialog" aria-label="Chọn thợ rảnh để duyệt">
                        <div className={styles.popoverHead}>
                          <span>{unassigned ? 'Chọn thợ để duyệt' : 'Đổi sang thợ rảnh'}</span>
                          <button
                            type="button"
                            className={styles.popoverClose}
                            aria-label="Đóng"
                            onClick={() => setPickerBookingId(null)}
                          >
                            <X size={13} />
                          </button>
                        </div>
                        <ul className={styles.popoverList}>
                          {freeBarbers.map((fb) => (
                            <li key={fb.barberId}>
                              <button
                                type="button"
                                className={styles.popoverItem}
                                disabled={patchMut.isPending}
                                onClick={() => {
                                  setPickerBookingId(null);
                                  patchMut.mutate({ id: b.bookingId, body: { action: 'CONFIRM', barberId: fb.barberId } });
                                }}
                              >
                                <span className={styles.popoverItemMain}>
                                  <strong>{fb.fullName}</strong>
                                  <span className={styles.chairTier}>{fb.tierLevel}</span>
                                </span>
                                <ArrowRight size={13} className={styles.popoverArrow} />
                              </button>
                            </li>
                          ))}
                        </ul>
                      </div>
                    )}
                  </div>

                  <div className={styles.ghostActions}>
                    {!needsReassign && hasPendingDup && freeBarbers.length > 0 && (
                      <button
                        type="button"
                        className={styles.ghostBtn}
                        disabled={patchMut.isPending}
                        onClick={() => setPickerBookingId(isPickerOpen ? null : b.bookingId)}
                      >
                        Đổi thợ
                      </button>
                    )}
                    {!(needsReassign && freeBarbers.length === 0) && (
                      <Link to={`/console/bookings/${b.bookingId}`} className={styles.ghostBtn}>
                        Đổi giờ
                      </Link>
                    )}
                    <button
                      type="button"
                      className={`${styles.ghostBtn} ${styles.ghostDanger}`}
                      disabled={patchMut.isPending}
                      onClick={() => patchMut.mutate({ id: b.bookingId, body: { action: 'REJECT' } })}
                    >
                      Từ chối
                    </button>
                  </div>
                </>
              );
            })()}

            {b.status === 'CONFIRMED' && (
              <>
                {isStaff && isToday && (
                  <button
                    type="button"
                    className="btn btnCta btnSm"
                    disabled={patchMut.isPending}
                    onClick={() => patchMut.mutate({ id: b.bookingId, body: { action: 'CHECK_IN' } })}
                  >
                    Check-in
                  </button>
                )}
                {(isStaff || isAdmin) && (
                  <div className={styles.ghostActions}>
                    {!isFutureDate && (
                      <button
                        type="button"
                        className={`${styles.ghostBtn} ${styles.ghostDanger}`}
                        disabled={patchMut.isPending}
                        onClick={() => patchMut.mutate({ id: b.bookingId, body: { action: 'NO_SHOW' } })}
                      >
                        No-Show
                      </button>
                    )}
                    <button
                      type="button"
                      className={styles.ghostBtn}
                      disabled={patchMut.isPending}
                      onClick={() => openCancel(b)}
                    >
                      Hủy
                    </button>
                  </div>
                )}
              </>
            )}

            {b.status === 'CHECKED_IN' && (() => {
              const assignedBarber = b.barberId ? sortedBarbers.find((br) => br.barberId === b.barberId) : undefined;
              const canStartDirectly = !!assignedBarber && !assignedBarber.isBusy;
              const freeChairs = sortedBarbers.filter((br) => !br.isBusy);

              return (
                <>
                  {isStaff && isToday && (
                    <div className={styles.pickerAnchor}>
                      {canStartDirectly ? (
                        <button
                          type="button"
                          className="btn btnCta btnSm"
                          disabled={patchMut.isPending}
                          onClick={() => patchMut.mutate({ id: b.bookingId, body: { action: 'START', barberId: assignedBarber.barberId } })}
                        >
                          Lên ghế
                        </button>
                      ) : (
                        <button
                          type="button"
                          className="btn btnCta btnSm"
                          aria-expanded={isPickerOpen}
                          disabled={freeChairs.length === 0 || patchMut.isPending}
                          onClick={() => setPickerBookingId(isPickerOpen ? null : b.bookingId)}
                        >
                          {freeChairs.length === 0 ? 'Chờ ghế trống' : 'Chọn thợ lên ghế'}
                        </button>
                      )}

                      {isPickerOpen && freeChairs.length > 0 && (
                        <div className={styles.barberPopover} role="dialog" aria-label="Chọn thợ đang trống ghế">
                          <div className={styles.popoverHead}>
                            <span>Chọn thợ lên ghế</span>
                            <button
                              type="button"
                              className={styles.popoverClose}
                              aria-label="Đóng"
                              onClick={() => setPickerBookingId(null)}
                            >
                              <X size={13} />
                            </button>
                          </div>
                          <ul className={styles.popoverList}>
                            {freeChairs.map((br) => (
                              <li key={br.barberId}>
                                <button
                                  type="button"
                                  className={styles.popoverItem}
                                  disabled={patchMut.isPending}
                                  onClick={() => {
                                    setPickerBookingId(null);
                                    patchMut.mutate({ id: b.bookingId, body: { action: 'START', barberId: br.barberId } });
                                  }}
                                >
                                  <span className={styles.popoverItemMain}>
                                    <strong>{br.fullName}</strong>
                                    <span className={styles.chairTier}>{br.tierLevel}</span>
                                  </span>
                                  <ArrowRight size={13} className={styles.popoverArrow} />
                                </button>
                              </li>
                            ))}
                          </ul>
                        </div>
                      )}
                    </div>
                  )}

                  <div className={styles.ghostActions}>
                    {isStaff && isToday && canStartDirectly && freeChairs.length > 1 && (
                      <button
                        type="button"
                        className={styles.ghostBtn}
                        disabled={patchMut.isPending}
                        onClick={() => setPickerBookingId(isPickerOpen ? null : b.bookingId)}
                      >
                        Đổi thợ
                      </button>
                    )}
                    {(isStaff || isAdmin) && (
                      <button
                        type="button"
                        className={styles.ghostBtn}
                        disabled={patchMut.isPending}
                        onClick={() => openCancel(b)}
                      >
                        Hủy
                      </button>
                    )}
                  </div>
                </>
              );
            })()}

            {b.status === 'IN_PROGRESS' && (
              <>
                {(isStaff || isBm) && (
                  <button type="button" className="btn btnCta btnSm" onClick={() => setCollectBooking(b)}>
                    Thu tiền &amp; Xong
                  </button>
                )}
                {(isStaff || isAdmin) && (
                  <div className={styles.ghostActions}>
                    <button
                      type="button"
                      className={styles.ghostBtn}
                      disabled={patchMut.isPending}
                      onClick={() => openCancel(b)}
                    >
                      Hủy
                    </button>
                  </div>
                )}
              </>
            )}
          </div>
        </div>
      </article>
    );
  };

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.kicker}>
            ĐIỀU PHỐI QUẦY · {realtime.connected ? 'TRỰC TUYẾN' : 'MẤT KẾT NỐI'}
          </p>
          <h1>Điều phối Quầy — {board?.branchName ?? '...'}</h1>
        </div>
        <div className={styles.actionRow}>
          {isAdmin && (
            <select
              className={styles.inlineSelect}
              value={activeBranchId ?? ''}
              onChange={(e) => setSelectedBranchId(Number(e.target.value))}
            >
              {(bootstrapQ.data?.branches ?? []).map((br) => (
                <option key={br.branchId} value={br.branchId}>{br.name}</option>
              ))}
            </select>
          )}
          <input type="date" className={styles.inlineSelect} value={date} onChange={(e) => setDate(e.target.value)} />
          <button type="button" className="btn btnSm" onClick={() => setMuted((m) => !m)}>
            {muted ? <BellOff size={15} /> : <Bell size={15} />}
          </button>
          {(isBm || isAdmin) && board && (
            <button
              type="button"
              className={board.walkInPaused ? 'btn btnDanger btnSm' : 'btn btnSm'}
              onClick={() => opsMut.mutate({ action: 'PAUSE_WALKIN', branchId: board.branchId, paused: !board.walkInPaused })}
            >
              {board.walkInPaused ? 'Đang tạm ngưng Walk-in (Bật lại)' : 'Tạm ngưng Walk-in'}
            </button>
          )}
          {isStaff && (
            <Link to="/book" className="btn btnSm">+ Đặt lịch qua điện thoại</Link>
          )}
          {isStaff && (
            <button
              type="button"
              className="btn btnCta btnSm"
              disabled={board?.walkInPaused}
              onClick={() => setWalkInOpen((v) => !v)}
            >
              {board?.walkInPaused ? 'Walk-in đang tạm ngưng' : '+ Tiếp nhận Walk-in'}
            </button>
          )}
        </div>
      </header>

      {/* Live SignalR Alerts */}
      {realtime.alerts.map((al) => (
        <div key={al.bookingId} className={styles.alertBar}>
          <span><strong>{al.alertType}:</strong> {al.message}</span>
          <button type="button" className="btn btnSm" onClick={() => realtime.dismissAlert(al.bookingId)}>Đóng</button>
        </div>
      ))}

      {err && <p className={styles.errorText}>{err}</p>}
      {msg && <p className={styles.okText}>{msg}</p>}

      {/* Bố cục 2 cột: Trái = Luồng lịch hẹn (70%), Phải = Ghế thợ trực tiếp + Gợi ý lên ghế sớm (30%) */}
      <div className={styles.mainGrid}>
        <section className={styles.mainCol} aria-label="Danh sách lịch hẹn">
          <div className={styles.tabsBar}>
            <div className={styles.tabs}>
              <button type="button" className={tab === 'pending' ? `${styles.tab} ${styles.tabActive}` : styles.tab} onClick={() => setTab('pending')}>
                Chờ xác nhận ({tabLists.pending.length})
              </button>
              <button type="button" className={tab === 'confirmed' ? `${styles.tab} ${styles.tabActive}` : styles.tab} onClick={() => setTab('confirmed')}>
                Đã xác nhận ({tabLists.confirmed.length})
              </button>
              <button type="button" className={tab === 'checkedIn' ? `${styles.tab} ${styles.tabActive}` : styles.tab} onClick={() => setTab('checkedIn')}>
                Đã Check-in ({tabLists.checkedIn.length})
              </button>
              <button type="button" className={tab === 'inProgress' ? `${styles.tab} ${styles.tabActive}` : styles.tab} onClick={() => setTab('inProgress')}>
                Đang cắt ({tabLists.inProgress.length})
              </button>
            </div>
            <div className={styles.searchWrap}>
              <input
                type="text"
                className={styles.searchInput}
                placeholder="Tìm mã lịch, tên hoặc SĐT..."
                value={searchQuery}
                onChange={(e) => setSearchQuery(e.target.value)}
              />
              {searchQuery && (
                <button type="button" className="btn btnSm" aria-label="Xóa tìm kiếm" onClick={() => setSearchQuery('')}>
                  <X size={14} />
                </button>
              )}
            </div>
          </div>

          <div className={styles.list}>
            {tabLists[tab].length === 0 ? (
              <p className={styles.emptyState}>Không có lịch nào trong mục này.</p>
            ) : (
              tabLists[tab].map(renderCard)
            )}
          </div>
        </section>

        <aside className={styles.sideCol} aria-label="Trạng thái ghế thợ và gợi ý">
          {/* Gợi ý lên ghế sớm (§3.10) chỉ hiển thị trong ngày hôm nay */}
          {isToday && (board?.earlyPullUpSuggestions ?? []).length > 0 && (() => {
            const suggestions = board!.earlyPullUpSuggestions;
            const isExpanded = pullUpOverride ?? (tab === 'checkedIn' || suggestions.length <= 2);
            return (
              <section className={styles.pullUpBox} aria-label="Gợi ý đưa khách lên ghế sớm">
                <button
                  type="button"
                  className={styles.pullUpToggle}
                  aria-expanded={isExpanded}
                  onClick={() => setPullUpOverride(!isExpanded)}
                >
                  <span className={styles.pullUpTitle}>
                    {isExpanded ? <ChevronDown size={14} /> : <ChevronRight size={14} />}
                    <Lightbulb size={14} className={styles.iconGold} />
                    <span>Gợi ý lên ghế sớm</span>
                    <span className={styles.pullUpCount}>{suggestions.length}</span>
                  </span>
                  <span className={styles.pullUpActionText}>{isExpanded ? 'Thu gọn' : 'Xem'}</span>
                </button>

                {isExpanded && (
                  <ul className={styles.pullUpList}>
                    {suggestions.map((sg) => {
                      const waited = Math.max(0, Math.round((Date.now() - new Date(sg.checkedInAt).getTime()) / 60000));
                      return (
                        <li key={`${sg.barberId}-${sg.bookingId}`} className={styles.pullUpCard}>
                          <div className={styles.pullUpFlow}>
                            <div className={styles.pullUpCustomer}>
                              <strong>{sg.customerName}</strong>
                              <small>{sg.bookingCode} · chờ {waited}p</small>
                            </div>
                            <ArrowRight size={13} className={styles.pullUpArrow} />
                            <div className={styles.pullUpBarber}>
                              <strong>{sg.barberName}</strong>
                              <small>Trống ghế</small>
                            </div>
                          </div>
                          <p className={styles.pullUpReason}>{sg.reason}</p>
                          {isStaff && (
                            <button
                              type="button"
                              className="btn btnCta btnSm"
                              disabled={patchMut.isPending}
                              onClick={() => patchMut.mutate({ id: sg.bookingId, body: { action: 'START', barberId: sg.barberId } })}
                            >
                              Cho lên ghế
                            </button>
                          )}
                        </li>
                      );
                    })}
                  </ul>
                )}
              </section>
            );
          })()}

          {/* Bảng Ghế Thợ trực tiếp */}
          <section className={styles.chairPanel} aria-label="Trạng thái ghế thợ">
            <header className={styles.chairHead}>
              <span className={styles.chairTitle}>
                <Scissors size={14} className={styles.iconGold} />
                <span>Ghế thợ trong ca</span>
              </span>
              <span className={styles.chairStat}>
                <strong>{freeChairCount}</strong> trống / {sortedBarbers.length}
              </span>
            </header>

            {sortedBarbers.length === 0 ? (
              <p className={styles.meta}>Chưa có dữ liệu thợ trong ca.</p>
            ) : (
              <ul className={styles.chairList}>
                {sortedBarbers.map((br) => {
                  const activeBk = br.currentBookingCode ? inProgressByCode.get(br.currentBookingCode) : undefined;
                  return (
                    <li key={br.barberId} className={styles.chairRow}>
                      <span
                        className={br.isBusy ? styles.chairDotBusy : styles.chairDotFree}
                        aria-hidden="true"
                      />
                      <div className={styles.chairInfo}>
                        <div className={styles.chairNameRow}>
                          <strong>{br.fullName}</strong>
                          <span className={styles.chairTier}>{br.tierLevel}</span>
                        </div>
                        <small className={styles.chairStatus}>
                          {br.isBusy
                            ? `Đang cắt${br.currentBookingCode ? ` · ${br.currentBookingCode}` : ''}`
                            : 'Đang trống ghế'}
                        </small>
                      </div>
                      {!br.isBusy && isStaff && !board?.walkInPaused && (
                        <button
                          type="button"
                          className="btn btnSm"
                          onClick={() => openWalkInForBarber(br.barberId)}
                        >
                          + Walk-in
                        </button>
                      )}
                      {br.isBusy && activeBk && (isStaff || isBm) && (
                        <button
                          type="button"
                          className="btn btnSm"
                          onClick={() => setCollectBooking(activeBk)}
                        >
                          Thu tiền
                        </button>
                      )}
                    </li>
                  );
                })}
              </ul>
            )}
          </section>
        </aside>
      </div>

      {/* Walk-in Modal */}
      {walkInOpen && isStaff && (
        <div className={styles.modalBackdrop} onClick={() => setWalkInOpen(false)}>
          <form
            className={styles.modalBox}
            onSubmit={handleWalkIn}
            onClick={(e) => e.stopPropagation()}
          >
            <div className={styles.cardTop}>
              <h3>Tiếp nhận Khách Walk-in</h3>
              <button
                type="button"
                className="btn btnSm"
                aria-label="Đóng"
                onClick={() => setWalkInOpen(false)}
              >
                <X size={15} />
              </button>
            </div>

            <div className={styles.twoCol}>
              <label className={styles.modalField}>
                <span>Họ tên khách *</span>
                <input type="text" required placeholder="Nguyễn Văn A" value={wName} onChange={(e) => setWName(e.target.value)} />
              </label>
              <label className={styles.modalField}>
                <span>Số điện thoại *</span>
                <input type="tel" required placeholder="0901234567" value={wPhone} onChange={(e) => setWPhone(e.target.value)} />
              </label>
            </div>

            <div className={styles.modalField}>
              <span>Chọn dịch vụ *</span>
              <div className={styles.actionRow}>
                {(bootstrapQ.data?.services ?? []).map((svc) => {
                  const on = wServiceIds.includes(svc.serviceId);
                  return (
                    <button
                      key={svc.serviceId}
                      type="button"
                      className={on ? 'btn btnCta btnSm' : 'btn btnSm'}
                      onClick={() => setWServiceIds((prev) => on ? prev.filter((id) => id !== svc.serviceId) : [...prev, svc.serviceId])}
                    >
                      {svc.name} ({svc.durationMinutes}p)
                    </button>
                  );
                })}
              </div>
            </div>

            <div className={styles.modalField}>
              <span>Phân công thợ</span>
              <select className={styles.inlineSelect} value={wBarberId ?? ''} onChange={(e) => setWBarberId(e.target.value ? Number(e.target.value) : null)}>
                <option value="">Hàng chờ (chưa gán thợ)</option>
                {sortedBarbers.map((br) => (
                  <option key={br.barberId} value={br.barberId}>{br.fullName} ({br.isBusy ? 'Bận' : 'Trống'})</option>
                ))}
              </select>
            </div>

            <label className={styles.checkRow}>
              <input type="checkbox" checked={wStartNow} onChange={(e) => setWStartNow(e.target.checked)} />
              <span>Đưa khách lên ghế cắt ngay (bắt buộc đã chọn thợ trống)</span>
            </label>

            {err && <p className={styles.errorText}>{err}</p>}

            <div className={styles.modalFooter}>
              <button type="button" className="btn btnSm" onClick={() => setWalkInOpen(false)}>Hủy</button>
              <button type="submit" className="btn btnCta btnSm" disabled={walkInMut.isPending || wServiceIds.length === 0}>
                {walkInMut.isPending ? 'Đang tạo...' : 'Xác nhận Walk-in'}
              </button>
            </div>
          </form>
        </div>
      )}

      {/* Cancel-by-shop Modal: nhân viên bắt buộc chọn lý do */}
      {cancelBooking && (
        <div className={styles.modalBackdrop} onClick={() => setCancelBooking(null)}>
          <form
            className={styles.modalBox}
            onClick={(e) => e.stopPropagation()}
            onSubmit={(e) => {
              e.preventDefault();
              if (!cancelReasonId) return;
              patchMut.mutate({ id: cancelBooking.bookingId, body: { action: 'CANCEL_BY_SHOP', cancelReasonId } });
            }}
          >
            <div className={styles.cardTop}>
              <h3>Hủy lịch {cancelBooking.bookingCode}</h3>
              <button type="button" className="btn btnSm" aria-label="Đóng" onClick={() => setCancelBooking(null)}>
                <X size={15} />
              </button>
            </div>
            <p>Khách: <strong>{cancelBooking.customerName}</strong></p>
            <label className={styles.modalField}>
              <span>Lý do hủy *</span>
              <select
                required
                value={cancelReasonId ?? ''}
                onChange={(e) => setCancelReasonId(e.target.value ? Number(e.target.value) : null)}
              >
                <option value="">— Chọn lý do —</option>
                {shopCancelReasons.map((r) => (
                  <option key={r.cancelReasonId} value={r.cancelReasonId}>
                    {r.label}{r.hasViolation ? ' (tính vi phạm)' : ''}
                  </option>
                ))}
              </select>
            </label>
            {shopCancelReasons.find((r) => r.cancelReasonId === cancelReasonId)?.hasViolation && cancelBooking.status === 'CONFIRMED' && (
              <p className={styles.errorText}>Lý do này sẽ ghi 1 vi phạm cho khách. Hệ thống không tự khóa — Admin xem số vi phạm để quyết định.</p>
            )}
            {err && <p className={styles.errorText}>{err}</p>}
            <div className={styles.modalFooter}>
              <button type="button" className="btn btnSm" onClick={() => setCancelBooking(null)}>Quay lại</button>
              <button type="submit" className="btn btnDanger btnSm" disabled={!cancelReasonId || patchMut.isPending}>
                {patchMut.isPending ? 'Đang hủy...' : 'Xác nhận hủy'}
              </button>
            </div>
          </form>
        </div>
      )}

      <CollectBookingModal
        booking={collectBooking}
        onClose={() => setCollectBooking(null)}
        onCompleted={(text) => setMsg(text)}
      />
    </div>
  );
}
