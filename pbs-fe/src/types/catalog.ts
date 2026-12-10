export interface BookingConfig {
  slotBaseUnitMinutes: number;
  minBookingLeadMins: number;
  maxAdvanceBookingDays: number;
  maxGroupSize: number;
  guestMaxDurationMinutes: number;
  freeCancelMinutes: number;
}

export interface PublicBranchClosure {
  closureId: number;
  branchId: number | null;
  closureDate: string;
  reason: string;
}

export interface PublicBranch {
  branchId: number;
  code: string;
  name: string;
  address: string;
  phone: string;
  openTime: string;
  closeTime: string;
  upcomingClosures: PublicBranchClosure[];
}

export interface PublicServiceItem {
  serviceId: number;
  categoryId: number;
  name: string;
  description: string | null;
  imageUrl: string | null;
  durationMinutes: number;
  price: number;
}

export interface PublicServiceCategory {
  categoryId: number;
  name: string;
  displayOrder: number;
  services: PublicServiceItem[];
}

export interface PublicBarber {
  barberId: number;
  fullName: string;
  avatarUrl: string | null;
  tierLevel: 'JUNIOR' | 'SENIOR' | 'MASTER';
  bio: string | null;
  serviceIds: number[];
}

export interface PublicBranchStock {
  branchId: number;
  branchName: string;
  stockQuantity: number;
  inStock: boolean;
}

export interface PublicProduct {
  productId: number;
  categoryId: number;
  categoryName: string;
  sku: string;
  name: string;
  description: string | null;
  imageUrl: string | null;
  unitPrice: number;
  inStock: boolean;
  totalStock: number;
  branchStocks: PublicBranchStock[];
}

export interface PublicBlogPostListItem {
  postId: number;
  slug: string;
  title: string;
  summary: string | null;
  thumbnailUrl: string | null;
  authorName: string;
  publishedAt: string | null;
}

export interface PublicBlogPostDetail extends PublicBlogPostListItem {
  content: string;
}

export interface CancelReason {
  cancelReasonId: number;
  code: string;
  label: string;
  applicableTo: 'CUSTOMER' | 'SHOP' | 'BOTH';
  hasViolation: boolean;
  isActive: boolean;
}

export interface ApiMeta {
  page: number;
  pageSize: number;
  total: number;
}

export interface PagedResult<T> {
  items: T[];
  meta: ApiMeta;
}
