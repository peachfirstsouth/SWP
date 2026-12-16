import { FormEvent, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, Calendar, Check, Clock, MapPin, Scissors, User } from 'lucide-react';
import { getBranchBarbers, getPublicBootstrap } from '../../api/catalog.api';
import { getConsoleBookingDetail, patchConsoleBooking } from '../../api/reception.api';
import { getErrorMessage } from '../../api/client';
import { useAuth } from '../../hooks/useAuth';
import type { PatchConsoleBookingRequest } from '../../types/reception';
import { ReportCustomerModal } from '../reception/ReportCustomerModal';
import styles from './ConsoleBookingPages.module.css';

const STATUS_LABELS: Record<string, string> = {
  PENDING_CONFIRMATION: 'Chờ xác nhận',
  CONFIRMED: 'Đã xác nhận',
  CHECKED_IN: 'Đã check-in',
  IN_PROGRESS: 'Đang cắt',
  COMPLETED: 'Hoàn tất',
  CANCELLED: 'Đã hủy',
  NO_SHOW: 'Không đến',
};

function statusBadgeClass(status: string) {
  if (status === 'COMPLETED' || status === 'IN_PROGRESS') return 'badge badgeOk';
  if (status === 'CANCELLED' || status === 'NO_SHOW') return 'badge badgeBad';
  if (status === 'PENDING_CONFIRMATION' || status === 'CHECKED_IN') return 'badge badgeWarn';
  return 'badge';
}

function formatVnd(v: number) {
  return `${v.toLocaleString('vi-VN')}₫`;
}

function toDatetimeLocalValue(iso: string) {
  const d = new Date(iso);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

export function ConsoleBookingDetailPage() {
  const { id } = useParams();
  const navigate = useNavigate();
  const { user } = useAuth();
  const bookingId = Number(id ?? 0);
  const queryClient = useQueryClient();

  const isStaff = user?.role === 'STAFF';
  const isAdmin = user?.role === 'ADMIN';
  const canReport = isStaff || user?.role === 'BRANCH_MANAGER';
  const [reportOpen, setReportOpen] = useState(false);

  const detailQ = useQuery({
    queryKey: ['console-booking-detail', bookingId],
    queryFn: () => getConsoleBookingDetail(bookingId),
    enabled: bookingId > 0,
  });

  const b = detailQ.data?.booking;
  const canEditServices = isStaff && (b?.status === 'CHECKED_IN' || b?.status === 'IN_PROGRESS');
  const canAssignBarber = isStaff && (b?.status === 'CONFIRMED' || b?.status === 'CHECKED_IN' || b?.status === 'IN_PROGRESS');
  const canReschedule = (isStaff || isAdmin) && (b?.status === 'PENDING_CONFIRMATION' || b?.status === 'CONFIRMED');

  const [activeEditor, setActiveEditor] = useState<'barber' | 'reschedule' | 'services' | null>(null);
  const [selectedBarberId, setSelectedBarberId] = useState<number>(0);
  const [rescheduleAt, setRescheduleAt] = useState('');
  const [rescheduleReason, setRescheduleReason] = useState('');
  const [forceOverride, setForceOverride] = useState(false);
  const [pickedServiceIds, setPickedServiceIds] = useState<number[]>([]);
  const [opMsg, setOpMsg] = useState<string | null>(null);
  const [opErr, setOpErr] = useState<string | null>(null);

  const [noteDraft, setNoteDraft] = useState<string | null>(null);
  const [msg, setMsg] = useState<string | null>(null);
  const [err, setErr] = useState<string | null>(null);

  const bootstrapQ = useQuery({
    queryKey: ['public-bootstrap'],
    queryFn: () => getPublicBootstrap(false),
    enabled: activeEditor === 'services',
    staleTime: 60_000,
  });

  const barbersQ = useQuery({
    queryKey: ['branch-barbers', b?.branchId],
    queryFn: () => getBranchBarbers(b!.branchId),
    enabled: !!b?.branchId && activeEditor === 'barber',
    staleTime: 30_000,
  });

  const actionMut = useMutation({
    mutationFn: ({ body }: { body: PatchConsoleBookingRequest; successText: string }) =>
      patchConsoleBooking(bookingId, body),
    onSuccess: (_res, vars) => {
      setOpErr(null);
      setOpMsg(vars.successText);
      setActiveEditor(null);
      void queryClient.invalidateQueries({ queryKey: ['console-booking-detail', bookingId] });
      void queryClient.invalidateQueries({ queryKey: ['console-board'] });
    },
    onError: (e) => setOpErr(getErrorMessage(e)),
  });

  const noteMut = useMutation({
    mutationFn: (barberNote: string) =>
      patchConsoleBooking(bookingId, { action: 'UPDATE_NOTE', barberNote }),
    onSuccess: () => {
      setErr(null);
      setMsg('Đã lưu ghi chú kỹ thuật BarberNote.');
      void queryClient.invalidateQueries({ queryKey: ['console-booking-detail', bookingId] });
    },
    onError: (e) => setErr(getErrorMessage(e)),
  });

  if (detailQ.isLoading) return <p className={styles.muted}>Đang tải chi tiết lịch hẹn...</p>;
  const data = detailQ.data;
  if (!data || !b) return <div className="alert alertBad">Không tìm thấy lịch hẹn.</div>;

  const noteVal = noteDraft ?? b.barberNote ?? '';
  const loungeTotal = b.preOrder && b.preOrder.status !== 'CANCELLED' ? b.preOrder.finalAmount : 0;
  const grandTotal = b.finalAmount + loungeTotal;

  const openBarberEditor = () => {
    setOpErr(null);
    setSelectedBarberId(b.barberId ?? 0);
    setActiveEditor(activeEditor === 'barber' ? null : 'barber');
  };

  const openRescheduleEditor = () => {
    setOpErr(null);
    setRescheduleAt(toDatetimeLocalValue(b.startAt));
    setRescheduleReason('');
    setForceOverride(false);
    setActiveEditor(activeEditor === 'reschedule' ? null : 'reschedule');
  };

  const openServicesEditor = () => {
    setOpErr(null);
    setPickedServiceIds(b.services.map((s) => s.serviceId));
    setActiveEditor(activeEditor === 'services' ? null : 'services');
  };

  const handleRescheduleSubmit = (e: FormEvent) => {
    e.preventDefault();
    if (!rescheduleAt || !rescheduleReason.trim()) return;
    actionMut.mutate({
      body: {
        action: 'RESCHEDULE_BY_SHOP',
        startAt: rescheduleAt.length === 16 ? `${rescheduleAt}:00` : rescheduleAt,
        rescheduleReason: rescheduleReason.trim(),
        forceCapacityOverride: forceOverride,
      },
      successText: 'Đã dời lịch hẹn thành công.',
    });
  };

  const allServices = bootstrapQ.data?.services ?? [];
  const pickedSvcObjects = allServices.filter((s) => pickedServiceIds.includes(s.serviceId));
  const draftDuration = pickedSvcObjects.reduce((sum, s) => sum + s.durationMinutes, 0);
  const draftSubtotal = pickedSvcObjects.reduce((sum, s) => sum + s.price, 0);

  return (
    <div className={styles.page}>
      <div className={styles.backRow}>
        <button
          type="button"
          className="btn btnSm"
          onClick={() => (window.history.length > 1 ? navigate(-1) : navigate('/console/bookings'))}
        >
          ← Quay lại
        </button>
      </div>

      {b.chemicalSafetyAlert && (
        <div className={styles.chemBanner}>
          <AlertTriangle size={16} className={styles.iconBad} />
          <span>
            <strong>Cảnh báo dị ứng hóa chất:</strong> {b.allergyTags || 'Chưa gắn thẻ'} {b.allergyNote ? `— ${b.allergyNote}` : ''}
          </span>
        </div>
      )}

      {opErr && <div className="alert alertBad">{opErr}</div>}
      {opMsg && <div className="alert alertOk">{opMsg}</div>}

      <div className={styles.detailGrid}>
        {/* Left Column: Customer/Schedule Info + Services + Lounge */}
        <div className={styles.colStack}>
          <section className={styles.card}>
            <div className={styles.cardHead}>
              <div className={styles.headBadges}>
                <h3>Thông tin lịch hẹn</h3>
                <span className={statusBadgeClass(b.status)}>{STATUS_LABELS[b.status] ?? b.status}</span>
                <span className="badge">{b.bookingSource === 'WALK_IN' ? 'Khách Walk-in' : b.bookingSource === 'PHONE' ? 'Đặt qua tổng đài' : 'Đặt lịch Online'}</span>
                {b.isRegularCustomer && <span className="badge badgeOk">Khách quen</span>}
                {b.groupCode && <span className="badge mono">Nhóm: {b.groupCode}</span>}
              </div>
              <span className={styles.codeBadge}>{b.bookingCode}</span>
            </div>

            <div className={styles.infoGrid}>
              <div className={styles.infoItem}>
                <div className={styles.infoHead}>
                  <span className={styles.infoLabel}><User size={13} /> Khách hàng</span>
                  {canReport && (
                    <button type="button" className={styles.inlineActionBtn} onClick={() => setReportOpen(true)}>
                      Báo cáo vi phạm
                    </button>
                  )}
                </div>
                <span className={styles.infoVal}>{b.customerName}</span>
                <span className={`${styles.muted} tabular`}>{b.customerPhone}</span>
              </div>

              <div className={styles.infoItem}>
                <div className={styles.infoHead}>
                  <span className={styles.infoLabel}><Calendar size={13} /> Thời gian hẹn</span>
                  {canReschedule && (
                    <button type="button" className={styles.inlineActionBtn} onClick={openRescheduleEditor}>
                      {activeEditor === 'reschedule' ? 'Đóng' : 'Đổi giờ'}
                    </button>
                  )}
                </div>
                <span className={`${styles.infoVal} tabular`}>
                  {new Date(b.startAt).toLocaleString('vi-VN', {
                    day: '2-digit',
                    month: '2-digit',
                    year: 'numeric',
                    hour: '2-digit',
                    minute: '2-digit',
                  })}
                </span>
                <span className={styles.muted}>Tổng thời lượng: {b.totalDurationMinutes} phút</span>
              </div>

              <div className={styles.infoItem}>
                <span className={styles.infoLabel}><MapPin size={13} /> Chi nhánh</span>
                <span className={styles.infoVal}>{b.branchName}</span>
              </div>

              <div className={styles.infoItem}>
                <div className={styles.infoHead}>
                  <span className={styles.infoLabel}><Scissors size={13} /> Thợ phục vụ</span>
                  {canAssignBarber && (
                    <button type="button" className={styles.inlineActionBtn} onClick={openBarberEditor}>
                      {activeEditor === 'barber' ? 'Đóng' : b.barberId ? 'Đổi thợ' : 'Gán thợ'}
                    </button>
                  )}
                </div>
                <span className={styles.infoVal}>{b.barberName ?? 'Để tiệm xếp'}</span>
              </div>
            </div>

            {activeEditor === 'reschedule' && canReschedule && (
              <form className={styles.inlineEditor} onSubmit={handleRescheduleSubmit}>
                <div className={styles.editorHead}>
                  <strong>Dời ngày / giờ hẹn giúp khách</strong>
                  <span className={styles.muted}>Miễn vi phạm, bắt buộc ghi lý do</span>
                </div>
                <div className={styles.editorGrid}>
                  <label className={styles.editorField}>
                    <span>Thời gian mới *</span>
                    <input
                      type="datetime-local"
                      required
                      value={rescheduleAt}
                      onChange={(e) => setRescheduleAt(e.target.value)}
                    />
                  </label>
                  <label className={styles.editorField}>
                    <span>Lý do dời lịch *</span>
                    <input
                      type="text"
                      required
                      maxLength={200}
                      placeholder="VD: Khách xin lùi 30 phút, kẹt xe..."
                      value={rescheduleReason}
                      onChange={(e) => setRescheduleReason(e.target.value)}
                    />
                  </label>
                </div>
                <label className={styles.editorCheck}>
                  <input
                    type="checkbox"
                    checked={forceOverride}
                    onChange={(e) => setForceOverride(e.target.checked)}
                  />
                  <span>Ghi đè cảnh báo trùng lịch của thợ nếu cần</span>
                </label>
                <div className={styles.editorFooter}>
                  <button type="button" className="btn btnSm" onClick={() => setActiveEditor(null)}>Hủy</button>
                  <button
                    type="submit"
                    className="btn btnCta btnSm"
                    disabled={actionMut.isPending || !rescheduleAt || !rescheduleReason.trim()}
                  >
                    {actionMut.isPending ? 'Đang lưu...' : 'Lưu giờ mới'}
                  </button>
                </div>
              </form>
            )}

            {activeEditor === 'barber' && canAssignBarber && (
              <div className={styles.inlineEditor}>
                <div className={styles.editorHead}>
                  <strong>{b.barberId ? 'Đổi thợ phục vụ' : 'Gán thợ phục vụ'}</strong>
                  <span className={styles.muted}>Chọn thợ trong chi nhánh {b.branchName}</span>
                </div>
                {barbersQ.isLoading ? (
                  <p className={styles.muted}>Đang tải danh sách thợ...</p>
                ) : (barbersQ.data ?? []).length === 0 ? (
                  <p className={styles.muted}>Không có thợ đang làm việc tại chi nhánh này.</p>
                ) : (
                  <div className={styles.barberPickGrid}>
                    {(barbersQ.data ?? []).map((br) => {
                      const active = selectedBarberId === br.barberId;
                      return (
                        <button
                          key={br.barberId}
                          type="button"
                          className={active ? `${styles.pickCard} ${styles.pickCardActive}` : styles.pickCard}
                          onClick={() => setSelectedBarberId(br.barberId)}
                        >
                          <span className={styles.pickName}>{br.fullName}</span>
                          <span className={styles.pickMeta}>
                            <span className={styles.tierBadge}>{br.tierLevel}</span>
                            {br.barberId === b.barberId && <span className={styles.muted}>Hiện tại</span>}
                          </span>
                        </button>
                      );
                    })}
                  </div>
                )}
                <div className={styles.editorFooter}>
                  <button type="button" className="btn btnSm" onClick={() => setActiveEditor(null)}>Hủy</button>
                  <button
                    type="button"
                    className="btn btnCta btnSm"
                    disabled={!selectedBarberId || selectedBarberId === b.barberId || actionMut.isPending}
                    onClick={() => actionMut.mutate({
                      body: { action: 'ASSIGN_BARBER', barberId: selectedBarberId },
                      successText: 'Đã cập nhật thợ phục vụ.',
                    })}
                  >
                    {actionMut.isPending ? 'Đang lưu...' : 'Xác nhận đổi thợ'}
                  </button>
                </div>
              </div>
            )}

            {b.customerNote && (
              <div className={styles.customerNoteBox}>
                <strong>Ghi chú từ khách:</strong> {b.customerNote}
              </div>
            )}
          </section>

          <section className={styles.card}>
            <div className={styles.cardHead}>
              <h3>Dịch vụ đã đặt ({b.services.length})</h3>
              <div className={styles.headActions}>
                <span className={styles.headMeta}>
                  <Clock size={13} />
                  <span>{b.totalDurationMinutes} phút</span>
                </span>
                {canEditServices && (
                  <button type="button" className="btn btnSm" onClick={openServicesEditor}>
                    {activeEditor === 'services' ? 'Đóng' : 'Sửa dịch vụ'}
                  </button>
                )}
              </div>
            </div>

            {activeEditor === 'services' && canEditServices && (
              <div className={styles.inlineEditor}>
                <div className={styles.editorHead}>
                  <strong>Thêm / bớt dịch vụ tại ghế</strong>
                  <span className={styles.muted}>Chọn ít nhất 1 dịch vụ trước khi lưu</span>
                </div>
                {bootstrapQ.isLoading ? (
                  <p className={styles.muted}>Đang tải danh sách dịch vụ...</p>
                ) : (
                  <div className={styles.svcPickGrid}>
                    {allServices.map((svc) => {
                      const on = pickedServiceIds.includes(svc.serviceId);
                      return (
                        <button
                          key={svc.serviceId}
                          type="button"
                          className={on ? `${styles.pickCard} ${styles.pickCardActive}` : styles.pickCard}
                          onClick={() => setPickedServiceIds((prev) =>
                            on ? prev.filter((sid) => sid !== svc.serviceId) : [...prev, svc.serviceId],
                          )}
                        >
                          <span className={styles.pickTopRow}>
                            <span className={styles.pickName}>{svc.name}</span>
                            {on && <Check size={14} className={styles.iconGold} />}
                          </span>
                          <span className={styles.pickMeta}>
                            <span>{svc.durationMinutes}p</span>
                            <strong className="tabular">{formatVnd(svc.price)}</strong>
                          </span>
                        </button>
                      );
                    })}
                  </div>
                )}
                <div className={styles.editorFooterBetween}>
                  <span className={styles.muted}>
                    Đã chọn <strong>{pickedServiceIds.length}</strong> dịch vụ · {draftDuration}p ·{' '}
                    <strong className={styles.codeBadge}>{formatVnd(draftSubtotal)}</strong>
                  </span>
                  <div className={styles.headActions}>
                    <button type="button" className="btn btnSm" onClick={() => setActiveEditor(null)}>Hủy</button>
                    <button
                      type="button"
                      className="btn btnCta btnSm"
                      disabled={pickedServiceIds.length === 0 || actionMut.isPending}
                      onClick={() => actionMut.mutate({
                        body: { action: 'UPDATE_SERVICES', serviceIds: pickedServiceIds },
                        successText: 'Đã cập nhật danh sách dịch vụ.',
                      })}
                    >
                      {actionMut.isPending ? 'Đang lưu...' : 'Lưu dịch vụ'}
                    </button>
                  </div>
                </div>
              </div>
            )}

            <div className="tableWrap">
              <table className={`table ${styles.detailTable}`}>
                <thead>
                  <tr>
                    <th>Dịch vụ</th>
                    <th className={`num ${styles.colQty}`}>Thời lượng</th>
                    <th className={`num ${styles.colPrice}`}>Đơn giá</th>
                  </tr>
                </thead>
                <tbody>
                  {b.services.map((s) => (
                    <tr key={s.serviceId}>
                      <td>
                        <div className={styles.itemNameRow}>
                          <strong>{s.serviceName}</strong>
                          {s.hasChemical && <span className="badge badgeWarn">Hóa chất</span>}
                        </div>
                      </td>
                      <td className={`num ${styles.colQty}`}>{s.durationMinutes}p</td>
                      <td className={`num ${styles.colPrice}`}><strong>{formatVnd(s.unitPrice)}</strong></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>

          {b.preOrder && (
            <section className={styles.card}>
              <div className={styles.cardHead}>
                <div className={styles.cardHeadStack}>
                  <h3>Đồ uống Pre-order Lounge</h3>
                  <span className={styles.muted}>Mã đơn: <code className="mono">{b.preOrder.orderCode}</code></span>
                </div>
                <div className={styles.headActions}>
                  <span className="badge badgeWarn">{b.preOrder.status}</span>
                  <Link
                    to={`/console/orders?orderCode=${encodeURIComponent(b.preOrder.orderCode)}`}
                    className="btn btnSm"
                  >
                    Xem đơn Lounge →
                  </Link>
                </div>
              </div>

              <div className="tableWrap">
                <table className={`table ${styles.detailTable}`}>
                  <thead>
                    <tr>
                      <th>Món Lounge</th>
                      <th className={`num ${styles.colQty}`}>SL</th>
                      <th className={`num ${styles.colPrice}`}>Thành tiền</th>
                    </tr>
                  </thead>
                  <tbody>
                    {b.preOrder.items.map((it) => (
                      <tr key={it.productId}>
                        <td>
                          <div className={styles.itemNameRow}>
                            <strong>{it.productName}</strong>
                            {it.requiresAge18 && <span className="badge badgeBad">18+</span>}
                          </div>
                          {it.prepNote && <div className={styles.muted}>Ghi chú: {it.prepNote}</div>}
                        </td>
                        <td className={`num ${styles.colQty}`}>{it.quantity}</td>
                        <td className={`num ${styles.colPrice}`}><strong>{formatVnd(it.unitPrice * it.quantity)}</strong></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          )}
        </div>

        {/* Right Column: Payment Summary + BarberNote + History */}
        <div className={styles.sideStack}>
          <aside className={styles.summaryCard}>
            <div className={styles.cardHead}>
              <h3>Tổng kết chi phí</h3>
            </div>
            <div className={styles.summaryRow}>
              <span>Tiền dịch vụ ({b.services.length} DV)</span>
              <strong className="tabular">{formatVnd(b.finalAmount)}</strong>
            </div>
            {b.preOrder && (
              <div className={styles.summaryRow}>
                <span>Đồ uống Lounge ({b.preOrder.items.length} món)</span>
                <strong className="tabular">{formatVnd(loungeTotal)}</strong>
              </div>
            )}
            <div className={styles.summaryTotal}>
              <span>Tổng cộng</span>
              <strong>{formatVnd(grandTotal)}</strong>
            </div>
          </aside>

          <section className={styles.card}>
            <div className={styles.cardHead}>
              <h3>Ghi chú kỹ thuật (BarberNote)</h3>
            </div>
            {data.canEditBarberNote ? (
              <div className={styles.noteForm}>
                <textarea
                  className={styles.noteTextarea}
                  maxLength={500}
                  value={noteVal}
                  onChange={(e) => setNoteDraft(e.target.value)}
                  placeholder="Ghi chú form tóc, cỡ tông đơ, lưu ý xoáy tóc..."
                />
                {err && <div className="alert alertBad">{err}</div>}
                {msg && <div className="alert alertOk">{msg}</div>}
                <div className={styles.noteActions}>
                  <button
                    type="button"
                    className="btn btnCta btnSm"
                    disabled={noteMut.isPending}
                    onClick={() => noteMut.mutate(noteVal)}
                  >
                    {noteMut.isPending ? 'Đang lưu...' : 'Lưu BarberNote'}
                  </button>
                </div>
              </div>
            ) : (
              <p className={styles.historyBody}>
                {b.barberNote || 'Chưa có ghi chú kỹ thuật (chỉ thợ đứng tên lịch được sửa khi Đang cắt hoặc trong 24h sau Hoàn tất).'}
              </p>
            )}
          </section>

          <section className={styles.card}>
            <div className={styles.cardHead}>
              <h3>Lịch sử BarberNote toàn chuỗi</h3>
              <span className="badge">{data.customerBarberNoteHistory.length}</span>
            </div>
            {data.customerBarberNoteHistory.length === 0 ? (
              <p className={styles.muted}>Chưa có lịch sử ghi chú kỹ thuật trước đó.</p>
            ) : (
              <div className={styles.historyList}>
                {data.customerBarberNoteHistory.map((h) => (
                  <div key={h.bookingId} className={styles.historyItem}>
                    <div className={styles.historyHead}>
                      <strong className={styles.codeBadge}>{h.bookingCode}</strong>
                      <span className={styles.muted}>{h.branchName} · Thợ: {h.barberName ?? '—'}</span>
                    </div>
                    <p className={styles.historyBody}>{h.barberNote}</p>
                  </div>
                ))}
              </div>
            )}
          </section>
        </div>
      </div>

      {reportOpen && b && (
        <ReportCustomerModal
          customerId={b.customerId}
          customerName={`${b.customerName} · ${b.customerPhone}`}
          bookingId={b.bookingId}
          bookingCode={b.bookingCode}
          onClose={() => setReportOpen(false)}
        />
      )}
    </div>
  );
}
