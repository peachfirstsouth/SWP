import type { BookingServiceItem, PreOrderSummary } from './bookings';

export interface HandoverNote {
  note: string;
  handoverDate: string;
  handoverByUserId: number | null;
  handoverByName: string | null;
  handoverAckByUserId: number | null;
  handoverAckByName: string | null;
  isAcknowledged: boolean;
}

export interface BoardBarber {
  barberId: number;
  fullName: string;
  tierLevel: 'JUNIOR' | 'SENIOR' | 'MASTER';
  isBusy: boolean;
  currentBookingCode: string | null;
  serviceIds: number[];
}

export interface EarlyPullUpSuggestion {
  barberId: number;
  barberName: string;
  bookingId: number;
  bookingCode: string;
  customerName: string;
  checkedInAt: string;
  reason: string;
}

export interface ConsoleBookingCard {
  bookingId: number;
  bookingCode: string;
  groupCode: string | null;
  branchId: number;
  branchName: string;
  customerId: number;
  customerName: string;
  customerPhone: string;
  isRegularCustomer: boolean;
  activeViolations90d: number;
  lastViolationType: string | null;
  barberId: number | null;
  barberName: string | null;
  bookingSource: string;
  status: string;
  startAt: string;
  endAt: string;
  totalDurationMinutes: number;
  finalAmount: number;
  customerNote: string | null;
  barberNote: string | null;
  chemicalSafetyAlert: boolean;
  allergyTags: string | null;
  allergyNote: string | null;
  chemicalAlertAck: boolean;
  isOverdueConfirm: boolean;
  isOverdueGrace: boolean;
  confirmedAt: string | null;
  checkedInAt: string | null;
  completedAt: string | null;
  createdAt: string;
  services: BookingServiceItem[];
  preOrder: PreOrderSummary | null;
}

export interface ConflictBooking {
  bookingId: number;
  bookingCode: string;
  customerName: string;
  status: string;
  startAt: string;
  endAt: string;
}

export interface FreeBarberSuggestion {
  barberId: number;
  fullName: string;
  tierLevel: string;
}

/** Báo trùng giờ cho 1 lịch đang chờ duyệt (chỉ đọc). */
export interface PendingConflict {
  bookingId: number;
  locked: ConflictBooking[];
  pendingOthers: ConflictBooking[];
  freeBarbers: FreeBarberSuggestion[];
}

export interface ReceptionBoard {
  branchId: number;
  branchName: string;
  date: string;
  walkInPaused: boolean;
  handoverNote: HandoverNote | null;
  hangingCount: number;
  pendingConfirmation: ConsoleBookingCard[];
  checkedIn: ConsoleBookingCard[];
  inProgress: ConsoleBookingCard[];
  confirmed: ConsoleBookingCard[];
  barbers: BoardBarber[];
  earlyPullUpSuggestions: EarlyPullUpSuggestion[];
  pendingConflicts: PendingConflict[];
}

export interface BarberBoard {
  barberId: number;
  fromDate: string;
  toDate: string;
  bookings: ConsoleBookingCard[];
}

export interface ConsoleBoardResponse {
  view: 'RECEPTION' | 'BARBER';
  reception: ReceptionBoard | null;
  barber: BarberBoard | null;
}

export interface BarberNoteHistoryItem {
  bookingId: number;
  bookingCode: string;
  branchName: string;
  barberName: string | null;
  completedAt: string | null;
  barberNote: string;
}

export interface ConsoleBookingDetail {
  booking: ConsoleBookingCard;
  canEditBarberNote: boolean;
  customerBarberNoteHistory: BarberNoteHistoryItem[];
}

export interface WalkInBookingRequest {
  fullName: string;
  mobilePhone: string;
  serviceIds: number[];
  barberId?: number | null;
  startImmediately?: boolean;
  customerNote?: string | null;
}

export interface PatchConsoleBookingRequest {
  action:
    | 'CONFIRM'
    | 'REJECT'
    | 'CHECK_IN'
    | 'ASSIGN_BARBER'
    | 'START'
    | 'UPDATE_SERVICES'
    | 'MARK_LOUNGE_SERVED'
    | 'UPDATE_PREORDER'
    | 'RESCHEDULE_BY_SHOP'
    | 'NO_SHOW'
    | 'CANCEL_BY_SHOP'
    | 'UPDATE_NOTE';
  barberId?: number | null;
  startAt?: string | null;
  serviceIds?: number[] | null;
  items?: { productId: number; quantity: number }[] | null;
  rescheduleReason?: string | null;
  forceCapacityOverride?: boolean;
  cancelReasonId?: number | null;
  barberNote?: string | null;
}

export interface PatchConsoleBookingResponse {
  booking: ConsoleBookingCard;
  suggestedWalkInCandidates: ConsoleBookingCard[] | null;
}

export interface ConsoleCustomerItem {
  customerId: number;
  userId: number | null;
  fullName: string;
  mobilePhone: string;
  isRegularCustomer: boolean;
  completedBookingCount: number;
  activeViolations90d: number;
  blockedUntilAt: string | null;
  allergyTags: string | null;
  allergyNote: string | null;
  latestBarberNote: string | null;
  recentBookings: ConsoleBookingCard[];
}

export interface BranchOpsRequest {
  action: 'PAUSE_WALKIN' | 'SAVE_HANDOVER' | 'ACK_HANDOVER';
  branchId?: number | null;
  paused?: boolean;
  handoverNote?: string | null;
}

export interface BranchOpsResponse {
  branchId: number;
  walkInPaused: boolean;
  handoverNote: HandoverNote | null;
}

// REC-08: Staff/BM báo cáo khách vi phạm
export type CustomerReportReason = 'ABUSIVE' | 'FAKE_INFO' | 'SPAM_BOOKING' | 'OTHER';

export const CUSTOMER_REPORT_REASONS: { value: CustomerReportReason; label: string }[] = [
  { value: 'ABUSIVE', label: 'Thái độ xấu / quấy rối nhân viên' },
  { value: 'FAKE_INFO', label: 'Thông tin giả (tên, SĐT)' },
  { value: 'SPAM_BOOKING', label: 'Đặt lịch rác / không liên lạc được' },
  { value: 'OTHER', label: 'Khác' },
];

export interface CreateCustomerReportRequest {
  customerId: number;
  reasonCode: CustomerReportReason;
  note: string;
  bookingId?: number;
}

export interface CreateCustomerReportResponse {
  reportId: number;
  status: string;
  createdAt: string;
}
