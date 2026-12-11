# CONTEXT.md — `feat-006-payments-pos-inventory` (Phase 5: Payments, Physical Vouchers, POS & Branch Inventory)

> **SRS / SDS / API Registry Alignment (2026-12-18):** SRS `BF-07..08`, `UC-33..39`, `SCR-24..28`, `EXT-01..02` · SDS Zone D (`Orders`, `OrderItems`, `Payments`, `PayosPendingOrders`, `BranchInventories`, `InventoryTransactions`) · `API_REGISTRY.md` `v2.4.0`: `PAY-01..04`, `INV-01..03`.

> **Feature Slug:** `feat-006-payments-pos-inventory`
> **Phase Reference:** Phase 5 — `docs/IMPLEMENTATION_PLAN.md`
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` on `2026-12-09T00:33:13+07:00`)
> **API Scope:** `PAY-01..04`, `INV-01..03` (`docs/API_REGISTRY.md` `v2.4.0`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Architecture Profile Preflight

- **Governance & Constraints reviewed:** `CONSTITUTION.md`, `AGENTS.md`, `.sdd/architecture-profile.md` (`v1.0.0 APPROVED`), `.sdd/constraints/{global,business,safety}.md`, `docs/BUSINESS_SPEC_V4.3.md` (§5.1–§5.3, §6.1–§6.2, §9, §10, §11), `docs/API_REGISTRY.md` (`PAY-01..05`, `POS-01..04`, `INV-01..05`), `docs/FRONTEND_STANDARDS.md` (§6.3, §7).
- **Approved bindings applied:**
  - Backend: `.NET 8 LTS` (`net8.0`), single-project Modular Monolith Feature Slice (`pbs-be/Pbs.Api`), EF Core (`Microsoft.EntityFrameworkCore.SqlServer`), DB table `PayosPendingOrders` (replaces `IMemoryCache` for pending PayOS checkouts so state survives API restarts), `IReceptionNotifier`, `PolicyService` (21 cached keys), `xUnit` (`Phase5PaymentTests.cs`, `Phase5SqlConcurrencyTests.cs`).
  - Frontend: React 19 + TypeScript + Vite (`pbs-fe`), pure CSS Modules ("The Dark Room"), TanStack Query, Axios (`withCredentials: true`), `ponytail` (~400 lines/file).
  - Database: `PhantomBarberDb` (**32 tables**, including `PayosPendingOrders` from migration `12` and `Payments.Amount >= 0` from migration `11`).

---

## 2. Problem Statement & Desired Behavior

### 2.1. Business Problem
- Phase 4 brings bookings up to `IN_PROGRESS`, but shops cannot yet collect service payments (`Cash` or `PayOS` VietQR), apply controlled physical paper vouchers, transition `IN_PROGRESS -> COMPLETED` with an immutable 10% barber commission snapshot, sell retail products via POS, or maintain the immutable branch inventory ledger (`StockIn`, adjustments, manual inter-branch transfers).
- Without strict server-side voucher caps (`STAFF <= MIN(30%, 100.000₫)`, `BM` override), HMAC-SHA256 idempotent PayOS webhook handling, and transactional `StockQuantity >= qty` checks, the business risks revenue leakage, double-charged/double-deducted orders, negative stock, and inaccurate barber commission or COGS reports.

### 2.2. Business / User Pain if Implemented Incorrectly
- Failing to enforce `DiscountAmount <= MIN(30% * Subtotal, 100.000₫)` for `STAFF` or omitting mandatory `DiscountReason` allows unchecked manual discounts and shrinks barber commission unfairly.
- Failing to make `PAY-03` (PayOS webhook) idempotent causes duplicate `Payments` rows, double stock deduction, or duplicate `Orders` when PayOS retries delivery.
- Creating `Orders` and deducting stock *before* PayOS confirms `Paid` pollutes `Orders` with unpaid junk records and locks inventory on abandoned QR scans.
- Directly editing `BranchInventories.StockQuantity` without writing `InventoryTransactions` breaks the single-source-of-truth ledger and destroys `Admin` auditability.

### 2.3. Desired Behavior
- **Service Payments & Physical Vouchers (`PAY-01..05`):**
  - `PAY-01` (`collect-cash`, `STAFF`/`BM`): validates `IN_PROGRESS`, voucher cap (`STAFF <= MIN(30%, 100k₫)`; `BM` may exceed cap up to `Subtotal`), mandatory `DiscountReason` when `DiscountAmount > 0`, records `Payments (Method = 'CASH', Purpose = 'BOOKING', BranchId = Booking.BranchId, BookingId != NULL, OrderId = NULL)`, transitions `IN_PROGRESS -> COMPLETED`, increments `Customers.CompletedBookingCount`, snapshots `CommissionPercentSnapshot` & `CommissionAmount = FLOOR((Subtotal - DiscountAmount) * BARBER_COMMISSION_PERCENT / 100)` inside 1 DB Transaction, and broadcasts `ReceptionBoardChanged`.
  - `PAY-02` (`create-payos-link`, `STAFF`/`BM`): validates voucher cap & saves discount preview on `IN_PROGRESS` booking, creates PayOS VietQR payment link (`checkoutUrl`, `qrCode`, `orderCode`) without completing the booking yet.
  - `PAY-03` (`webhooks/payos`, `Public` Signed): verifies PayOS HMAC-SHA256 checksum, enforces strict idempotency by `ProviderTransactionId` / `PayosOrderCode` (2nd call returns 200 OK no-op). For `BOOKING`: completes booking + commission snapshot + `Payments(PAYOS, BOOKING)`. For `POS`: pops cached cart from `IMemoryCache` (15m TTL), deducts `StockQuantity >= qty`, creates `Orders` + `OrderItems` (`UnitCost = Products.CostPrice`), writes `InventoryTransactions(SALE)`, and records `Payments(PAYOS, POS)` in 1 DB Transaction.
  - `PAY-04` (`payos-status/{orderCode}`) & `PAY-05` (`GET /payments`): counter polling/fallback check & branch payment ledger list.
- **Retail POS (`POS-01..04`):**
  - `POS-01` (`orders/cash`, `STAFF`/`BM`): atomic check & deduct `StockQuantity >= qty`, snapshot `OrderItems.UnitCost = Products.CostPrice`, apply voucher rules, write `Orders`, `OrderItems`, `InventoryTransactions(SALE)`, `Payments(CASH, POS)` (zero barber commission).
  - `POS-02` (`orders/payos-link`, `STAFF`/`BM`): validates stock & voucher rules, stores pending cart in `IMemoryCache` (TTL 15m) keyed by `payosOrderCode`, returns QR link without creating `Orders` or deducting stock until `PAY-03`.
  - `POS-03` & `POS-04`: branch orders list & detail.
- **Branch Inventory Ledger (`INV-01..05`):**
  - `INV-01` (`stocks`, `STAFF`/`BM`/`ADMIN`): branch stocks with `isLowStock` (`StockQuantity <= LOW_STOCK_THRESHOLD`).
  - `INV-02` (`transactions`, `BM`/`ADMIN`): filterable ledger (`branchId`, `productId`, `type`, `referenceCode`) including transfer imbalance visibility for `ADMIN`.
  - `INV-03` (`stock-in`, `BM`/`ADMIN`): dedicated batch `StockIn` screen sharing `ReferenceCode`, `QuantityDelta > 0`, mandatory `Note`, atomic `StockQuantity += delta`.
  - `INV-04` (`adjust`, `BM`/`ADMIN`): `INTERNAL_USE`, `DAMAGED`, `ADJUSTMENT` with mandatory `Note` and `StockQuantity >= 0` guard.
  - `INV-05` (`transfer`, `BM`/`ADMIN`): manual `TRANSFER_OUT` (negative) / `TRANSFER_IN` (positive) with `ReferenceCode = TRANSFER-<From>-<To>-<YYYYMMDD>` and mandatory `Note`.

---

## 3. Domain Glossary & Scope

- **API Scope (7 registered endpoints in `docs/API_REGISTRY.md` `v2.4.0`):** `PAY-01..04` (4 — unified `Features/Payments`), `INV-01..03` (3 — `Features/Inventory`).
- **Key Terms:**
  - `Exclusive Arc` on `Payments`: `(BookingId IS NOT NULL AND OrderId IS NULL) OR (BookingId IS NULL AND OrderId IS NOT NULL)` with denormalized `BranchId NOT NULL`.
  - `Commission Snapshot`: `FLOOR((Subtotal - DiscountAmount) * BARBER_COMMISSION_PERCENT / 100)`, immutable once `COMPLETED`; POS products earn `0` commission.
  - `StockIn`: Dedicated batch intake screen writing `InventoryTransactions(STOCK_IN)` + incrementing `BranchInventories.StockQuantity` in one transaction (`UnitCost` is NOT stored on `InventoryTransactions`).

---

## 4. Stakeholders, Decision Maker & Constraints

- **Decision Maker:** `Nam, Human Director`.
- **Stakeholders:** `STAFF` (collect cash/PayOS within discount cap, POS, view stocks), `BRANCH_MANAGER` (override discount cap, StockIn/adjust/transfer for own branch, view payments/orders/ledger), `ADMIN` (cross-branch StockIn/adjust/transfer/ledger/orders/payments). `BARBER` has zero access to `PAY-*`, `POS-*`, `INV-*`.
- **Hard Constraints:**
  - Zero unregistered APIs; every BE action & FE API function annotated with `// API_ID: PAY-01..05`, `POS-01..04`, `INV-01..05`.
  - Zero new SQL tables or columns; respect SQL `CHECK` constraints (`Payments` Exclusive Arc, `BranchInventories.StockQuantity >= 0`, `DiscountAmount > 0 => DiscountReason NOT NULL`).
  - All financial & stock mutations execute inside EF Core DB Transactions.
  - `ReceptionPage.tsx` replaces the Phase-4 disabled *"Thu tiền & Hoàn tất (Phase 5)"* button with the live Phase-5 Collect & Complete modal (`PAY-01`, `PAY-02`, `PAY-04`).

---

## 5. Open Questions & Transparent Assumptions

1. **PayOS Sandbox / Dev Fallback (`PAY-02`, `POS-02`, `PAY-03`):** When `PayOS:ClientId`/`ApiKey`/`ChecksumKey` are configured, call real PayOS REST API (`https://api-merchant.payos.vn/v2/payment-requests`) and validate webhook HMAC-SHA256 with `PayOS:ChecksumKey`. When `PayOS:ChecksumKey` is empty in `Development`, generate a deterministic local mock QR payload + `checkoutUrl` and validate webhook HMAC against a dev key (configurable in `appsettings.Development.json`) so local testing & xUnit tests verify real HMAC-SHA256 signature validation end-to-end without live bank credentials.
2. **PayOS `orderCode` Mapping (`PAY-02` / `PAY-03`):** PayOS requires a numeric `orderCode` (`long`). Store a lightweight `IMemoryCache` entry (TTL 30m for booking, 15m for POS) mapping `orderCode -> { Purpose: "BOOKING" | "POS", BookingId / PosCart, BranchId, StaffUserId, Discount* }` so `PAY-03` webhook resolves the target immediately and `PAY-04` reports `PENDING` / `PAID` / `EXPIRED`.
3. **Branch Closed Guard:** Enforce `BranchClosures` check on `POS-01` and `POS-02` (closed days do not open POS per §4.1).
4. **POS `StockQuantity` Concurrency:** Perform atomic stock check & decrement inside DB Transaction (`StockQuantity >= item.Quantity`, throwing `409 INSUFFICIENT_STOCK` if short).

---

## 6. Definition of Done (Context DoD)

- [x] Payment, physical voucher, 10% commission snapshot, POS cache-15m, and immutable inventory ledger problems clearly stated.
- [x] Domain glossary and 14-endpoint API scope match `docs/API_REGISTRY.md` 100%.
- [x] Role boundaries (`STAFF` vs `BM` discount cap, `BARBER` excluded), Exclusive Arc, and idempotent webhook constraints documented.
- [x] Decision Maker (`Nam, Human Director`) identified and 4 open assumptions surfaced.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-006-payments-pos-inventory/CONTEXT.md` (Synced 2026-12-17: `PAY-01..04`, `INV-01..03`, `PayosPendingOrders` DB table, `Payments.Amount >= 0`, `INV-02` `lossSummary`/`pendingTransfers`, `INV-03` duplicate/transfer guards)
- Recommendation: Human Director approve synced `CONTEXT.md`.
- Evidence: `pbs-be/Pbs.Api/Features/Payments/`, `Features/Inventory/`, `pbs-be/sql/11_payments_allow_zero_amount.sql`, `12_payos_pending_orders.sql`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Approve `CONTEXT.md` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (PAY-01..04, PayosPendingOrders DB, thu tiền mặt 0₫, INV-01..03 lossSummary/pendingTransfers).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Duyệt đồng bộ SPEC.md, PLAN.md và TASKS.md của feature.
