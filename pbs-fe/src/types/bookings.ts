export interface SeatRequest {
  serviceIds: number[];
  barberId: number | null;
}

export interface SlotQueryRequest {
  branchId: number;
  date: string;
  seats: SeatRequest[];
}

export interface SlotItem {
  time: string;
  startAt: string;
  available: boolean;
  disabledReason: string | null;
  freeBarberIds?: number[];
}

export interface SlotQueryResponse {
  branchId: number;
  date: string;
  totalDurationMinutes: number;
  isClosed: boolean;
  closureReason: string | null;
  slots: SlotItem[];
}

export interface RefreshmentItemRequest {
  productId: number;
  quantity: number;
  prepNote?: string | null;
}

export interface CreateBookingRequest {
  branchId: number;
  startAt: string;
  seats: SeatRequest[];
  fullName?: string | null;
  mobilePhone?: string | null;
  customerNote?: string | null;
  turnstileToken?: string | null;
  honeypot?: string | null;
  refreshments?: RefreshmentItemRequest[] | null;
  confirmAge18?: boolean;
  allergyTags?: string | null;
  allergyNote?: string | null;
  chemicalAlertAck?: boolean;
}

export interface BookingServiceItem {
  serviceId: number;
  serviceName: string;
  durationMinutes: number;
  unitPrice: number;
  hasChemical: boolean;
}

export interface PreOrderItem {
  productId: number;
  productName: string;
  quantity: number;
  unitPrice: number;
  prepNote: string | null;
  requiresAge18: boolean;
}

export interface PreOrderSummary {
  orderId: number;
  orderCode: string;
  status: string;
  age18Confirmed: boolean;
  subtotal: number;
  finalAmount: number;
  items: PreOrderItem[];
}

export interface CustomerBooking {
  bookingId: number;
  bookingCode: string;
  groupCode: string | null;
  branchId: number;
  branchName: string;
  barberId: number | null;
  barberName: string | null;
  bookingSource: string;
  status: string;
  startAt: string;
  endAt: string;
  totalDurationMinutes: number;
  subtotal: number;
  discountAmount: number;
  finalAmount: number;
  rescheduleCount: number;
  customerNote: string | null;
  chemicalAlertAck: boolean;
  confirmedAt: string | null;
  checkedInAt: string | null;
  completedAt: string | null;
  cancelledAt: string | null;
  createdAt: string;
  canReschedule: boolean;
  canCancel: boolean;
  isLateCancelWarning: boolean;
  services: BookingServiceItem[];
  preOrder: PreOrderSummary | null;
}

export interface CreateBookingResponse {
  groupCode: string | null;
  bookings: CustomerBooking[];
  preOrder: PreOrderSummary | null;
}

export interface GuestLookupRequest {
  mobilePhone: string;
  code: string;
  turnstileToken?: string | null;
}

export interface PatchMyBookingRequest {
  action: 'CANCEL' | 'RESCHEDULE';
  cancelReasonId?: number | null;
  startAt?: string | null;
  barberId?: number | null;
}
