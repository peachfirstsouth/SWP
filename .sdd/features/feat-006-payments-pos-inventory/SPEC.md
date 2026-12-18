# SPEC.md — `feat-006-payments-pos-inventory` (Phase 5: Payments, Combined Booking+Lounge Checkout, Physical Vouchers, POS & Branch Inventory — API v2.1)

> **Feature Slug:** `feat-006-payments-pos-inventory`
> **Version:** `2.2.0` (SemVer — Minor Sync: `PayosPendingOrders` DB persistence, 0₫ cash payments, `INV-02` `lossSummary`/`pendingTransfers`, `INV-03` duplicate & transfer matching guards)
> **Status:** `DRAFT`
> **Spec Depth:** `Formal` (All 8 mandatory sections + State Diagram — combined Booking + Lounge Pre-order atomic finalization, `Payments.Amount >= 0`, `PayosPendingOrders` DB persistence, 10% service-only commission, `STAFF` vs `BM` voucher cap, HMAC-SHA256 idempotent PayOS webhook, `15s` PayOS HTTP timeout outside DB Tx, inventory ledger with loss audit & transfer matching)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` on `2026-12-09T00:33:13+07:00`)
> **Context Reference:** `.sdd/features/feat-006-payments-pos-inventory/CONTEXT.md` (`DRAFT — PENDING HUMAN REVIEW`)
> **Single Source of Truth:** `docs/BUSINESS_SPEC_V4.3.md`, `docs/API_REGISTRY.md` (`v2.4.0` — `PAY-01..04`, `INV-01..03`), `pbs-be/sql/11_payments_allow_zero_amount.sql`, `12_payos_pending_orders.sql`

---

## Clarification-First: Confirmed Assumptions

1. **PayOS Dev Fallback (`PAY-01`, `PAY-02`, `PAY-03`):** Use live PayOS REST API via named `HttpClient("PayOS")` (`Timeout = 15s`) when `PayOS:ClientId`/`ApiKey`/`ChecksumKey` are configured; when empty in `Development`, return a deterministic mock QR + `checkoutUrl` while still validating real HMAC-SHA256 signatures in `PAY-02`.
2. **PayOS `orderCode` Persistence (`PAY-01`, `PAY-02`, `PAY-03`):** Persist numeric `orderCode` metadata in DB table **`PayosPendingOrders`** (migration `12_payos_pending_orders.sql`, NOT `IMemoryCache`) with `{ OrderCode, Purpose, BranchId, PayloadJson, ExpiresAt }` so pending PayOS checkouts survive API restarts; expired rows are pruned on insert.
2A. **Zero-Amount Cash Payments (`PAY-01`):** `Payments.Amount >= 0` (migration `11_payments_allow_zero_amount.sql`) permits 100%-discounted cash bookings/POS orders (`FinalAmount = 0₫`) to finalize cleanly (`PAYOS` still requires `totalCharge > 0`).
3. **Combined Booking + Lounge Pre-order Checkout (§3.8):** Voucher discounts submitted on `PAY-01 (purpose: "BOOKING")` apply to the Booking's service `Subtotal` (determining `CommissionAmount = FLOOR(Booking.FinalAmount * BARBER_COMMISSION_PERCENT / 100)` strictly on service net). Attached Lounge `Orders (Status IN ('PREORDER_PENDING', 'LOUNGE_SERVED'))` finalize atomically in the same DB Transaction with `0%` barber commission and a separate `Payments (Purpose = 'POS', OrderId = Order.OrderId, BookingId = NULL)` row to preserve SQL `CHECK Exclusive Arc` and COGS accounting.
4. **Closed-Day POS Guard (`PAY-01` `purpose: "POS"`):** Block standalone POS checkout when `Today` falls within any active `BranchClosures` range (`ClosureDate <= Today <= ClosureEndDate`) per §4.1.
5. **Atomic Stock Deduction (`PAY-01`, `PAY-02`, `INV-03`):** Enforce `StockQuantity >= qty` inside EF Core DB Transactions (`409 INSUFFICIENT_STOCK`).

---

## 1. Context & Goal

### 1.1. Objective
Implement the complete Phase 5 financial, retail POS, and branch inventory ledger modules on **API v2.1** (`PAY-01..04`, `INV-01..03` — **7 REST endpoints**) across `pbs-be/Pbs.Api` (`Features/Payments/`, `Features/Pos/`, `Features/Inventory/`) and `pbs-fe` (Collect & Complete modal in `/console/reception` showing separated Service + Lounge Pre-order totals, `/console/pos`, `/console/orders`, `/console/payments`, `/console/inventory`, `/console/inventory/stock-in`).

### 1.2. State Diagram (Payment, Combined Lounge Pre-order, POS & Inventory Flows — API v2.1)

```mermaid
stateDiagram-v2
    IN_PROGRESS --> COMPLETED: PAY-01 BOOKING+CASH (1 DB Tx: Booking COMPLETED + 10% Service Commission + Payments[BOOKING]; if preOrder: Order COMPLETED + Stock-- + InventoryTx[SALE] + Payments[POS])
    IN_PROGRESS --> IN_PROGRESS: PAY-01 BOOKING+PAYOS (Save discount, HTTP PayOS <=15s outside DB Tx for Service + preOrder total)
    IN_PROGRESS --> COMPLETED: PAY-02 PayOS Webhook Paid (HMAC verified, idempotent 1 DB Tx: finalize Booking + attached preOrder + 2 Payments rows)
    [*] --> POS_CASH_ORDER: PAY-01 POS+CASH (1 DB Tx: Stock-- + InventoryTx SALE + Orders + Payments[POS])
    [*] --> POS_CACHE_15M: PAY-01 POS+PAYOS (IMemoryCache TTL 15m, HTTP PayOS <=15s outside DB Tx, 0 DB Order)
    POS_CACHE_15M --> POS_PAID_ORDER: PAY-02 PayOS Webhook Paid (1 DB Tx: Stock-- + InventoryTx SALE + Orders + Payments[POS])
    POS_CACHE_15M --> [*]: TTL 15m Expired / Abandoned (0 junk orders)
```

---

## 2. Actors & Roles

| Actor / Role | Permitted Endpoints (API v2.1) | Scope & Restrictions |
| :--- | :--- | :--- |
| `STAFF` | `PAY-01`, `PAY-03`, `PAY-04`, `INV-01` | Forced to own `BranchId`. Discount strictly capped at `MIN(MAX_DISCOUNT_PERCENT * Subtotal / 100, MAX_DISCOUNT_AMOUNT)` (`MIN(30%, 100.000₫)`). Read-only on inventory (`INV-01`). |
| `BRANCH_MANAGER` (`BM`) | `PAY-01`, `PAY-03`, `PAY-04`, `INV-01..03` | Forced to own `BranchId`. May override discount cap up to `Subtotal` (`DiscountByUserId = BM`). Full `STOCK_IN`, `INTERNAL_USE`/`DAMAGED`/`ADJUSTMENT`, and `TRANSFER` via `INV-03`; cannot edit `Products.CostPrice`. |
| `ADMIN` | `PAY-03` *(list only)*, `PAY-04`, `INV-01..03` | Cross-branch read & inventory operations (selectable `branchId`), including transfer imbalance review on `INV-02`. |
| `Public (PayOS Signed)` | `PAY-02` | Authenticated exclusively via PayOS HMAC-SHA256 signature verification. |
| `BARBER` | *(None)* | Strictly forbidden (`403`) on all `PAY-*` and `INV-*` endpoints. |

---

## 3. Functional Requirements (EARS Notation)

### 3.1. Unified Payments, Combined Booking+Lounge Checkout & PayOS (`PAY-01`..`PAY-04`)
- **REQ-001 (Ubiquitous — Voucher Validation):** On any voucher discount input in `PAY-01` (`BOOKING` or `POS`, `CASH` or `PAYOS`), validate:
  1. `0 <= DiscountAmount <= Subtotal`.
  2. IF `DiscountAmount > 0`, THEN `DiscountReason` SHALL be non-empty (trimmed, `<= 300` chars) and `DiscountByUserId = currentUser.UserId`.
  3. IF `currentUser.Role == "STAFF"` AND `DiscountAmount > Math.Min(Math.Floor(Subtotal * MAX_DISCOUNT_PERCENT / 100m), MAX_DISCOUNT_AMOUNT)`, THEN return HTTP `403` (`DISCOUNT_LIMIT_EXCEEDED`).
  4. IF `currentUser.Role == "BRANCH_MANAGER"`, THEN allow `DiscountAmount <= Subtotal` with mandatory `DiscountReason`.
- **REQ-002 (Event-driven — `PAY-01` `BOOKING + CASH`, Combined with Lounge Pre-order):** WHEN `STAFF` or `BM` calls `POST /api/v1/payments` (`PAY-01`) with `{ purpose: "BOOKING", method: "CASH", bookingId, discountAmount?, discountReason? }`, the system SHALL inside **1 EF Core DB Transaction**:
  1. Verify `Booking.Status == 'IN_PROGRESS'`, `Booking.BarberId != NULL`, branch access, and voucher rules (REQ-001) against `Booking.Subtotal`.
  2. Finalize Booking: set `DiscountAmount`, `DiscountReason`, `DiscountByUserId`, `FinalAmount = Subtotal - DiscountAmount`, `Status = 'COMPLETED'`, `CompletedAt = NOW`, `CommissionPercentSnapshot = BARBER_COMMISSION_PERCENT`, `CommissionAmount = Math.Floor(FinalAmount * BARBER_COMMISSION_PERCENT / 100m)` (**10% on service net only**); increment `Customers.CompletedBookingCount`; insert `Payments (BranchId = Booking.BranchId, BookingId = Booking.BookingId, OrderId = NULL, Purpose = 'BOOKING', Method = 'CASH', Status = 'PAID', Amount = Booking.FinalAmount, PaidAt = NOW, CreatedByUserId = currentUser.UserId)`.
  3. **IF an attached Lounge `Orders` row exists (`BookingId == booking.BookingId` AND `Status IN ('PREORDER_PENDING', 'LOUNGE_SERVED')`):**
     - Verify `BranchInventories.StockQuantity >= item.Quantity` for every `OrderItems` row (if any insufficient, roll back and return `409 INSUFFICIENT_STOCK` so staff removes it via `REC-05 UPDATE_PREORDER`).
     - Deduct `BranchInventories.StockQuantity -= item.Quantity` and insert `InventoryTransactions (Type = 'SALE', QuantityDelta = -item.Quantity, ReferenceCode = Order.OrderCode, Note = "Bán lẻ Lounge pre-order", PerformedByUserId = currentUser.UserId)`.
     - Set `Orders.Status = 'COMPLETED'` and `Orders.StaffUserId = currentUser.UserId`.
     - Insert a **2nd `Payments` row** (`BranchId = Order.BranchId, BookingId = NULL, OrderId = Order.OrderId, Purpose = 'POS', Method = 'CASH', Status = 'PAID', Amount = Order.FinalAmount, PaidAt = NOW, CreatedByUserId = currentUser.UserId`) — strictly preserving SQL `CHECK Exclusive Arc` (`BookingId` XOR `OrderId`).
  4. Commit and broadcast `ReceptionBoardChanged` via `HUB-01`.
- **REQ-003 (Event-driven — `PAY-01` `BOOKING + PAYOS`, Combined with Lounge Pre-order):** WHEN `STAFF` or `BM` calls `POST /api/v1/payments` (`PAY-01`) with `{ purpose: "BOOKING", method: "PAYOS", bookingId, discountAmount?, discountReason? }`, verify `Status == 'IN_PROGRESS'`, branch access, voucher rules (REQ-001), read-only stock check (`StockQuantity >= qty`) for any attached active `preOrder`, and `totalCharge = Booking.FinalAmount + (preOrder?.FinalAmount ?? 0) > 0`; persist the booking's discount preview and close any DB write BEFORE calling PayOS; invoke PayOS HTTP API **strictly outside any DB Transaction** via named `HttpClient("PayOS")` (`15s` hard timeout) for `totalCharge`; cache `{ Purpose = "BOOKING", BookingId, PreOrderId?, BranchId, StaffUserId }` in `IMemoryCache` (TTL 30m); return `{ orderCode, amount: totalCharge, serviceAmount, preOrderAmount, checkoutUrl, qrCode, expiresAt }`.
- **REQ-004 (Event-driven — `PAY-01` `POS + CASH`):** WHEN `STAFF` or `BM` calls `POST /api/v1/payments` (`PAY-01`) with `{ purpose: "POS", method: "CASH", items[], customerId?, discountAmount?, discountReason? }`, inside 1 DB Transaction verify branch not closed today, active products, voucher rules (REQ-001), and `StockQuantity >= qty`; deduct `BranchInventories`, create `Orders (Status = 'COMPLETED', BookingId = NULL)` + `OrderItems (UnitPrice, UnitCost = Products.CostPrice)`, insert `InventoryTransactions (Type = 'SALE', QuantityDelta = -qty)`, and insert `Payments (Purpose = 'POS', Method = 'CASH', OrderId = Order.OrderId, BookingId = NULL)`.
- **REQ-005 (Event-driven — `PAY-01` `POS + PAYOS`):** WHEN `STAFF` or `BM` calls `POST /api/v1/payments` (`PAY-01`) with `{ purpose: "POS", method: "PAYOS", items[], customerId?, discountAmount?, discountReason? }`, validate branch not closed, active products, read-only `StockQuantity >= qty`, voucher rules, and `FinalAmount > 0` WITHOUT opening a DB Transaction or writing `Orders`/`BranchInventories`; call PayOS HTTP API **strictly outside any DB Transaction** (`HttpClient("PayOS")`, `15s` timeout); cache cart in `IMemoryCache` (TTL 15m); return `{ orderCode, amount, checkoutUrl, qrCode, expiresAt }`.
- **REQ-006 (Unwanted — `PAY-01` Guards & Timeout):** IF `PAY-01` fails status/voucher/stock/closed-day validation, has `totalCharge <= 0` for `PAYOS`, targets another branch, or PayOS HTTP exceeds `15s`, THEN roll back any active Tx (none held during PayOS HTTP) and return HTTP `400` (`VALIDATION_ERROR` / `DISCOUNT_REASON_REQUIRED` / `PAYOS_ZERO_AMOUNT` / `BRANCH_CLOSED`), `403` (`DISCOUNT_LIMIT_EXCEEDED` / `FORBIDDEN_BRANCH`), `404` (`BOOKING_NOT_FOUND` / `PRODUCT_NOT_FOUND`), `409` (`INVALID_BOOKING_STATUS` / `ALREADY_PAID` / `INSUFFICIENT_STOCK`), or `504` (`EXTERNAL_SERVICE_TIMEOUT`).
- **REQ-007 (Event-driven — `PAY-02` Webhook):** WHEN PayOS calls `POST /api/v1/payments/webhooks/payos` (`PAY-02`), verify HMAC-SHA256 signature over sorted `data` fields using `PayOS:ChecksumKey`. If valid and `code == "00"` / `success == true`:
  - Check `Payments.AnyAsync(p => p.PayosOrderCode == orderCode)`: IF already recorded, return HTTP `200` (`{ processed: false, duplicate: true }`) modifying zero rows.
  - Resolve cached metadata by `orderCode`:
    - **If `BOOKING`:** inside **1 DB Transaction**, finalize Booking (`IN_PROGRESS -> COMPLETED`, `CompletedAt = NOW`, 10% commission on service net only, `CompletedBookingCount++`), insert `Payments (Purpose = 'BOOKING', BookingId = Booking.BookingId, OrderId = NULL, Method = 'PAYOS', Status = 'PAID', PayosOrderCode = orderCode, Amount = Booking.FinalAmount)`, AND **if an attached active `preOrder` (`Status IN ('PREORDER_PENDING', 'LOUNGE_SERVED')`) exists**, verify & deduct `BranchInventories.StockQuantity >= qty`, insert `InventoryTransactions (Type = 'SALE', QuantityDelta = -qty)`, set `Orders.Status = 'COMPLETED'` & `Orders.StaffUserId = entry.StaffUserId`, and insert a **2nd `Payments` row** (`Purpose = 'POS', BookingId = NULL, OrderId = Order.OrderId, Method = 'PAYOS', Status = 'PAID', Amount = Order.FinalAmount`, keeping `CHECK Exclusive Arc`). Commit and broadcast `ReceptionBoardChanged` via `HUB-01`.
    - **If `POS`:** inside **1 DB Transaction**, verify & deduct `BranchInventories.StockQuantity >= qty`, insert `Orders (COMPLETED)` + `OrderItems (UnitCost)`, insert `InventoryTransactions (Type = 'SALE', QuantityDelta = -qty)`, insert `Payments (Purpose = 'POS', Method = 'PAYOS', PayosOrderCode = orderCode)`, commit, and remove cart from `IMemoryCache`.
- **REQ-008 (Unwanted — `PAY-02` Security):** IF `PAY-02` has an invalid/missing HMAC-SHA256 signature, THEN return HTTP `401` (`INVALID_WEBHOOK_SIGNATURE`) and modify zero rows.
- **REQ-009 (Event-driven — `PAY-03`, `PAY-04`):**
  - `GET /api/v1/payments` (`PAY-03`): `?payosOrderCode={code}` (`STAFF`, `BM`) returns `{ orderCode, status: "PAID" | "PENDING" | "EXPIRED", paymentId?, bookingId?, orderId?, paidAt? }`; otherwise returns branch-scoped paginated `Payments` (`AsNoTracking()`, `PaidAt DESC`).
  - `GET /api/v1/pos/orders` (`PAY-04`): `?orderId={id}` returns single order detail (including `bookingId`, `status`, `prepNote`, `OrderItems`, payment/discount); otherwise returns branch-scoped paginated `Orders` (`AsNoTracking()`, `CreatedAt DESC`).

### 3.2. Branch Inventory Ledger (`INV-01`..`INV-03`)
- **REQ-010 (Event-driven — `INV-01`, `INV-02`):** `GET /api/v1/inventory/stocks` (`INV-01`, `STAFF`/`BM`/`ADMIN`) returns branch stocks with `isLowStock = StockQuantity <= LOW_STOCK_THRESHOLD` (`CostPrice` only for `ADMIN`, `AsNoTracking()`); `GET /api/v1/inventory/transactions` (`INV-02`, `BM`/`ADMIN`, supporting `fromDate`/`toDate` `yyyy-MM-dd`, `branchId`, `productId`, `type`, `referenceCode`) returns branch ledger + **`lossSummary`** (for `ADMIN`: non-sale stock reductions grouped by branch & actor) + **`pendingTransfers`** (unreceived sent transfers; `BM` sees transfers sent to their own branch).
- **REQ-011 (Event-driven — `INV-03`):** `POST /api/v1/inventory/transactions` (`BM`/`ADMIN`, mandatory non-empty `note`) executes inside 1 DB Transaction:
  - `STOCK_IN`: batch intake sharing `ReferenceCode` (`<= 60` chars; duplicate `ReferenceCode` in same branch returns `409 DUPLICATE_REFERENCE`), `QuantityDelta > 0`.
  - `INTERNAL_USE` / `DAMAGED` / `ADJUSTMENT`: enforces `StockQuantity + delta >= 0` (`409 INSUFFICIENT_STOCK`).
  - `TRANSFER`: `TRANSFER_OUT` / `TRANSFER_IN` using `ReferenceCode = TRANSFER-CN<send>-CN<recv>-<YYYYMMDD>[-<suffix>]`; `TRANSFER_IN` requires a matching existing `TRANSFER_OUT`, exact quantity, and single receipt (`TRANSFER_NOT_FOUND`, `TRANSFER_MISMATCH`, `DUPLICATE_REFERENCE`).

### 3.3. Frontend Console Screens (`pbs-fe`)
- **REQ-012 (Ubiquitous):** `pbs-fe` SHALL implement `src/api/payments.api.ts` (`// API_ID: PAY-01`, `PAY-03`, `PAY-04`), `src/api/inventory.api.ts` (`// API_ID: INV-01..03`), live **Collect & Complete modal** in `/console/reception` (showing separated Service Subtotal − Voucher Discount + Attached Lounge Pre-order Total = Grand Total, `Thu tiền mặt` `PAY-01 CASH`, `Tạo mã QR PayOS` `PAY-01 PAYOS` + `PAY-03?payosOrderCode=` polling), `/console/pos`, `/console/orders`, `/console/payments`, `/console/inventory`, and `/console/inventory/stock-in` (Ponytail ~400 lines/file, pure CSS Modules, zero animations).

---

## 4. Non-Functional Requirements (Measurable)

- **NFR-001 (Financial Integrity & Exclusive Arc):** Every `Payments` row satisfies SQL `CHECK Exclusive Arc` (`BookingId` XOR `OrderId`) and `BranchId NOT NULL`; combined Booking+Lounge checkout always produces exactly 2 `Payments` rows (1 `BOOKING`, 1 `POS`) inside 1 DB Transaction; `CommissionAmount = FLOOR((Booking.Subtotal - Booking.DiscountAmount) * BARBER_COMMISSION_PERCENT / 100)` excludes Lounge/POS items and is immutable after `COMPLETED`.
- **NFR-002 (Webhook Security & Idempotency):** `PAY-02` rejects invalid HMAC-SHA256 with `401` and processes duplicate `PayosOrderCode` deliveries strictly once.
- **NFR-003 (HttpClient Hard Timeout & Zero DB Tx Blocking):** Outbound PayOS HTTP calls in `PAY-01` MUST use named `HttpClient("PayOS")` (`Timeout = 15s`) strictly outside any DB Transaction.
- **NFR-004 (Compression, Zero Negative Stock & Ponytail):** Gzip/Brotli enabled; `BranchInventories.StockQuantity` never drops `< 0`; every source file stays ~400 lines with zero unnecessary abstractions; `0` dotnet/ESLint/TS/Vite errors.

---

## 5. Data & API Contract Summary (API v2.1.0)

- **Database Tables Used (29-Table V4.3 Schema — 0 New Tables):** `Bookings`, `BookingServices`, `Customers`, `Orders` (`BookingId`, `Status`, `Age18Confirmed`, `StaffUserId`), `OrderItems` (`PrepNote`, `UnitCost`), `Payments` (`CHECK Exclusive Arc`), `Products`, `BranchInventories`, `InventoryTransactions`, `Branches`, `BranchClosures`, `PolicySettings`.
- **Registered Endpoints (7 REST Endpoints):**
  - `PAY-01` `POST /api/v1/payments` (`STAFF`, `BM` — `BOOKING|POS` × `CASH|PAYOS`; combined Booking+PreOrder atomic finalization)
  - `PAY-02` `POST /api/v1/payments/webhooks/payos` (`Public` Signed — idempotent HMAC-SHA256; combined Booking+PreOrder or POS)
  - `PAY-03` `GET /api/v1/payments` (`STAFF`, `BM`, `ADMIN` — list or `?payosOrderCode=`)
  - `PAY-04` `GET /api/v1/pos/orders` (`STAFF`, `BM`, `ADMIN` — list or `?orderId=`)
  - `INV-01` `GET /api/v1/inventory/stocks` (`STAFF`, `BM`, `ADMIN`)
  - `INV-02` `GET /api/v1/inventory/transactions` (`BM`, `ADMIN`)
  - `INV-03` `POST /api/v1/inventory/transactions` (`BM`, `ADMIN` — `STOCK_IN`, `INTERNAL_USE`, `DAMAGED`, `ADJUSTMENT`, `TRANSFER`)

---

## 6. Error Handling Contract

| HTTP | Error Code | Trigger |
| :--- | :--- | :--- |
| `400` | `VALIDATION_ERROR`, `DISCOUNT_REASON_REQUIRED`, `PAYOS_ZERO_AMOUNT`, `BRANCH_CLOSED` | Negative/excess discount, missing `DiscountReason`/`Note`, invalid `type`/`TRANSFER-*`, closed date. |
| `401` | `UNAUTHORIZED`, `INVALID_WEBHOOK_SIGNATURE` | Missing JWT or invalid PayOS HMAC-SHA256 on `PAY-02`. |
| `403` | `FORBIDDEN`, `FORBIDDEN_BRANCH`, `DISCOUNT_LIMIT_EXCEEDED` | `STAFF` exceeding `MIN(30%, 100.000₫)`, `BARBER` accessing payment/POS/inventory, cross-branch mutation. |
| `404` | `BOOKING_NOT_FOUND`, `ORDER_NOT_FOUND`, `PRODUCT_NOT_FOUND` | Missing target entity. |
| `409` | `INVALID_BOOKING_STATUS`, `ALREADY_PAID`, `INSUFFICIENT_STOCK` | Completing non-`IN_PROGRESS` booking, double payment, stock `< qty` (including attached `preOrder`). |
| `504` | `EXTERNAL_SERVICE_TIMEOUT` | Outbound PayOS HTTP call exceeds `15s` hard timeout. |

---

## 7. Acceptance Criteria (BDD)

- **AC-01 (Combined Booking + Lounge Pre-order Cash Checkout — `PAY-01`):**
  - *Given* an `IN_PROGRESS` booking (`Subtotal = 500.000₫`) with an attached `LOUNGE_SERVED` `preOrder` (`2` Cocktails, `Order.Subtotal = 240.000₫`, `StockQuantity = 5`), *When* `BM` calls `PAY-01 (BOOKING, CASH, DiscountAmount = 150.000₫, DiscountReason = "Voucher VIP")`, *Then* inside 1 DB Transaction: Booking becomes `COMPLETED` (`FinalAmount = 350.000₫`, `CommissionAmount = 35.000₫` = 10% on service net ONLY), Order becomes `COMPLETED`, `StockQuantity` becomes `3` with `InventoryTransactions(SALE, -2)`, and exactly **2 `Payments` rows** are inserted (1 `BOOKING = 350.000₫`, 1 `POS = 240.000₫`, both satisfying `CHECK Exclusive Arc`).
- **AC-02 (Combined Booking + Lounge Pre-order PayOS Webhook & Idempotency — `PAY-01`/`PAY-02`/`PAY-03`):**
  - *Given* `PAY-01 (BOOKING, PAYOS)` generates a PayOS link outside DB Tx (`15s` timeout) for `350.000₫ + 240.000₫ = 590.000₫`, *When* `PAY-02` receives invalid signature, *Then* `401`; *When* `PAY-02` receives valid HMAC-SHA256 twice, *Then* 1st call atomically completes Booking + Order, deducts stock, and inserts 2 `Payments` rows (1 `BOOKING`, 1 `POS`), and 2nd call returns `200 { processed: false, duplicate: true }`.
- **AC-03 (Standalone POS Cash & PayOS 15m Cache — `PAY-01`/`PAY-02`/`PAY-04`):**
  - `PAY-01 (POS, PAYOS)` writes `0` `Orders` and deducts `0` stock until `PAY-02` webhook fires, after which `Orders(COMPLETED)`, `OrderItems(UnitCost)`, `InventoryTransactions(SALE)`, and `Payments(POS)` commit atomically.
- **AC-04 (Unified Inventory Ledger — `INV-03`):**
  - `STOCK_IN` (+10), `DAMAGED` (-20 -> `409 INSUFFICIENT_STOCK`), and `TRANSFER_OUT` (`TRANSFER-CG-DD-20261213`) enforce non-negative stock and mandatory `Note`.

---

## 8. Out of Scope

- Weekly shift registration/publish, shift swaps, leave requests, blog & notifications (`HR-01..08`, `CNT-01..04`, `CNT-06..07` — Phase 6).
- Financial/Cashflow/Revenue/Productivity reports & Barber Leaderboard (`RPT-01..02` — Phase 7).

---

## Changelog

### v2.2.0 (2026-12-17)
- **Codebase Sync (`API_REGISTRY.md` `v2.4.0`):**
  - Persisted pending PayOS orders in DB table `PayosPendingOrders` (migration `12`) instead of `IMemoryCache` so checkouts survive API restarts; consolidated `PAY-01..04` in `Features/Payments`.
  - Allowed `0₫` cash payments via `Payments.Amount >= 0` (migration `11`).
  - Added `lossSummary` & `pendingTransfers` (`fromDate`/`toDate`) to `INV-02` and `DUPLICATE_REFERENCE` / `TRANSFER_NOT_FOUND` / `TRANSFER_MISMATCH` guards to `INV-03`; added `Phase5SqlConcurrencyTests.cs`.

### v2.1.0 (2026-12-13)
- **V4.3 / API v2.1 Alignment:** Extended `PAY-01` & `PAY-02` (`purpose: "BOOKING"`) to atomically finalize any attached Lounge `preOrder` (`Orders.Status IN ('PREORDER_PENDING', 'LOUNGE_SERVED')` -> `COMPLETED`, deduct `BranchInventories`, record `InventoryTransactions(SALE)`, insert 2 `Payments` rows: 1 `BOOKING` + 1 `POS` preserving `CHECK Exclusive Arc`, while keeping 10% `CommissionAmount` strictly on service net).

### v2.0.0 (2026-12-10)
- Consolidated Phase 5 to `PAY-01..04` and `INV-01..03` with `15s` named PayOS `HttpClient` outside DB Tx and Gzip/Brotli compression.

### v1.0.0 (2026-12-09)
- Initial Phase 5 specification (`PAY-01..05`, `POS-01..04`, `INV-01..05`).

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-006-payments-pos-inventory/SPEC.md` (`v2.2.0` — `PayosPendingOrders` DB table, 0₫ cash payments, `INV-02` `lossSummary`/`pendingTransfers`, `INV-03` guards)
- Recommendation: Human Director approve and lock `SPEC.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/Payments/PaymentService.cs`, `Features/Inventory/InventoryService.cs`, `pbs-be/sql/11_payments_allow_zero_amount.sql`, `12_payos_pending_orders.sql`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Approve `SPEC.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (PAY-01..04, PayosPendingOrders DB, thu tiền mặt 0₫, INV-01..03 lossSummary/pendingTransfers).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: SPEC đã khóa APPROVED & LOCKED; dùng làm nguồn sự thật duy nhất cho PLAN/TASKS và kiểm định.
