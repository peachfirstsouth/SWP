export interface PosCartItemRequest {
  productId: number;
  quantity: number;
}

export interface CreatePaymentRequest {
  purpose: 'BOOKING' | 'POS';
  method: 'CASH' | 'PAYOS';
  bookingId?: number | null;
  items?: PosCartItemRequest[] | null;
  customerId?: number | null;
  discountAmount?: number;
  discountReason?: string | null;
}

export interface CreatePaymentResponse {
  purpose: 'BOOKING' | 'POS';
  method: 'CASH' | 'PAYOS';
  status: 'PAID' | 'PENDING';
  amount: number;
  serviceAmount: number;
  preOrderAmount: number;
  paymentId: number | null;
  preOrderPaymentId: number | null;
  bookingId: number | null;
  orderId: number | null;
  orderCode: string | null;
  commissionAmount: number | null;
  payosOrderCode: number | null;
  checkoutUrl: string | null;
  qrCode: string | null;
  expiresAt: string | null;
}

export interface PayosOrderStatus {
  orderCode: number;
  status: 'PAID' | 'PENDING' | 'EXPIRED';
  paymentId: number | null;
  bookingId: number | null;
  orderId: number | null;
  paidAt: string | null;
}

export interface PaymentItem {
  paymentId: number;
  branchId: number;
  branchName: string;
  bookingId: number | null;
  bookingCode: string | null;
  orderId: number | null;
  orderCode: string | null;
  purpose: 'BOOKING' | 'POS';
  method: 'CASH' | 'PAYOS';
  status: string;
  amount: number;
  payosOrderCode: number | null;
  paidAt: string | null;
  createdAt: string;
  discountAmount?: number;
  discountReason?: string | null;
  staffName?: string | null;
}

export interface OrderItemDetail {
  productId: number;
  productName: string;
  quantity: number;
  unitPrice: number;
  unitCost: number | null;
  prepNote: string | null;
}

export interface OrderListItem {
  orderId: number;
  orderCode: string;
  branchId: number;
  branchName: string;
  bookingId: number | null;
  staffUserId: number | null;
  staffName: string | null;
  customerId: number | null;
  status: string;
  age18Confirmed: boolean;
  subtotal: number;
  discountAmount: number;
  discountReason: string | null;
  finalAmount: number;
  createdAt: string;
  items: OrderItemDetail[];
}

export interface InventoryStockItem {
  branchId: number;
  branchName: string;
  productId: number;
  sku: string;
  productName: string;
  unitPrice: number;
  costPrice: number | null;
  isPreorderable: boolean;
  requiresAge18: boolean;
  stockQuantity: number;
  isLowStock: boolean;
  updatedAt: string;
}

export interface InventoryTransactionItem {
  transactionId: number;
  branchId: number;
  branchName: string;
  productId: number;
  sku: string;
  productName: string;
  type: string;
  quantityDelta: number;
  referenceCode: string | null;
  note: string;
  performedByUserId: number;
  performedByName: string;
  createdAt: string;
}

export interface ImbalancedTransfer {
  referenceCode: string;
  productId: number;
  productName: string;
  netQuantityDelta: number;
}

export interface PendingTransfer {
  referenceCode: string;
  fromBranchId: number;
  fromBranchName: string;
  toBranchId: number;
  toBranchName: string;
  sentAt: string;
  sentByName: string;
  note: string;
  items: { productId: number; sku: string; productName: string; quantity: number }[];
}

export interface LossSummary {
  branchId: number;
  branchName: string;
  userId: number;
  userName: string;
  internalUseQty: number;
  damagedQty: number;
  adjustDownQty: number;
  adjustUpQty: number;
  lossValue: number;
}

export interface InventoryTransactionsResponse {
  transactions: InventoryTransactionItem[];
  imbalancedTransfers: ImbalancedTransfer[];
  pendingTransfers: PendingTransfer[];
  lossSummary: LossSummary[];
}
