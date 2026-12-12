export interface PublicClosure {
  closureId: number;
  branchId: number | null;
  closureDate: string;
  closureEndDate: string;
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
  upcomingClosures: PublicClosure[];
}

export interface PublicCategory {
  categoryId: number;
  type: 'SERVICE' | 'PRODUCT';
  name: string;
  displayOrder: number;
}

export interface PublicService {
  serviceId: number;
  categoryId: number;
  name: string;
  description: string | null;
  imageUrl: string | null;
  durationMinutes: number;
  price: number;
  hasChemical: boolean;
}

export interface PublicCancelReason {
  cancelReasonId: number;
  code: string;
  label: string;
  applicableTo: 'CUSTOMER' | 'SHOP' | 'BOTH';
  hasViolation: boolean;
  isActive: boolean;
}

export interface PublicBootstrap {
  bookingConfig: Record<string, string>;
  branches: PublicBranch[];
  categories: PublicCategory[];
  services: PublicService[];
  cancelReasons: PublicCancelReason[];
}

export interface PublicBarber {
  barberId: number;
  fullName: string;
  avatarUrl: string | null;
  tierLevel: 'JUNIOR' | 'SENIOR' | 'MASTER';
  bio: string | null;
  serviceIds: number[];
}

export interface BranchStock {
  branchId: number;
  branchName: string;
  stockQuantity: number;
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
  requiresAge18: boolean;
  isPreorderable: boolean;
  inStock: boolean;
  totalStockQuantity: number;
  branchStocks: BranchStock[];
  soldCount?: number;
}

export interface PublicPostSummary {
  postId: number;
  slug: string;
  title: string;
  summary: string | null;
  thumbnailUrl: string | null;
  publishedAt: string | null;
}

export interface PublicPostDetail extends PublicPostSummary {
  content: string;
}
