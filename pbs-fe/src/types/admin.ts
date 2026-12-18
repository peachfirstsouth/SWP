export interface AdminBranch {
  branchId: number;
  code: string;
  name: string;
  address: string;
  phone: string;
  openTime: string;
  closeTime: string;
  isActive: boolean;
}

export interface AdminClosure {
  closureId: number;
  branchId: number | null;
  closureDate: string;
  closureEndDate: string;
  reason: string;
  createdAt: string;
}

export interface AdminCategory {
  categoryId: number;
  type: 'SERVICE' | 'PRODUCT';
  name: string;
  displayOrder: number;
  isActive: boolean;
}

export interface AdminService {
  serviceId: number;
  categoryId: number;
  name: string;
  description: string | null;
  imageUrl: string | null;
  durationMinutes: number;
  price: number;
  hasChemical: boolean;
  isActive: boolean;
}

export interface AdminProduct {
  productId: number;
  categoryId: number;
  sku: string;
  name: string;
  description: string | null;
  imageUrl: string | null;
  unitPrice: number;
  costPrice: number;
  requiresAge18: boolean;
  isPreorderable: boolean;
  isActive: boolean;
}

export interface ShiftItem {
  shiftId: number;
  name: string;
  startTime: string;
  endTime: string;
  isActive: boolean;
}

export interface AdminUser {
  userId: number;
  role: 'STAFF' | 'BARBER' | 'BRANCH_MANAGER' | 'ADMIN';
  branchId: number | null;
  fullName: string;
  mobilePhone: string;
  email: string | null;
  avatarUrl: string | null;
  isActive: boolean;
  tierLevel?: 'JUNIOR' | 'SENIOR' | 'MASTER' | null;
  bio?: string | null;
  isWorking?: boolean | null;
  serviceIds?: number[] | null;
}

export interface ViolationItem {
  violationId: number;
  customerId: number;
  customerName: string;
  customerPhone: string;
  bookingId: number | null;
  bookingCode: string | null;
  violationType: string;
  isExcused: boolean;
  excusedReason: string | null;
  excusedAt: string | null;
  createdAt: string;
}

export interface BlockedCustomer {
  customerId: number;
  customerName: string;
  customerPhone: string;
  activeViolations90d: number;
  blockedUntilAt: string;
}

export interface AdminCustomerSummary {
  customerId: number;
  customerName: string;
  customerPhone: string;
  email: string | null;
  isMember: boolean;
  completedBookingCount: number;
  allergyTags: string | null;
  allergyNote: string | null;
  activeViolations90d: number;
  totalViolations: number;
  blockedUntilAt: string | null;
  createdAt: string;
}

export interface AdminViolationsResponse {
  violations: ViolationItem[];
  blockedCustomers: BlockedCustomer[];
  customers: AdminCustomerSummary[];
}

// ADM-19 / ADM-20: báo cáo vi phạm từ Staff/BM
export type CustomerReportStatus = 'PENDING' | 'APPROVED' | 'REJECTED';

export interface CustomerReport {
  reportId: number;
  customerId: number;
  customerName: string;
  customerPhone: string;
  activeViolations90d: number;
  blockedUntilAt: string | null;
  bookingId: number | null;
  bookingCode: string | null;
  branchId: number;
  branchName: string;
  reportedByName: string;
  reasonCode: string;
  note: string;
  status: CustomerReportStatus;
  reviewedByName: string | null;
  reviewNote: string | null;
  reviewedAt: string | null;
  createdAt: string;
}

export interface CustomerReportsResponse {
  pendingCount: number;
  items: CustomerReport[];
}

export interface ReviewCustomerReportRequest {
  decision: 'APPROVE' | 'REJECT';
  reviewNote?: string;
  blockDays?: number;
}
