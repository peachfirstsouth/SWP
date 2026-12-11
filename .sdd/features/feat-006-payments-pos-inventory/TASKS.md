# TASKS.md — `feat-006-payments-pos-inventory` (Phase 5: Payments, Combined Booking+Lounge Checkout, Physical Vouchers, POS & Branch Inventory — API v2.1)

> **Feature Slug:** `feat-006-payments-pos-inventory`
> **Spec Reference:** `.sdd/features/feat-006-payments-pos-inventory/SPEC.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Plan Reference:** `.sdd/features/feat-006-payments-pos-inventory/PLAN.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## Task Execution Overview

| Task ID | Title | Layer / Binding | Dependencies (`blockedBy`) | Status |
| :--- | :--- | :--- | :--- | :--- |
| `TASK-001` | Payments Slice (`PAY-01..03`, `HttpClient("PayOS")` 15s, HMAC-SHA256, Combined Booking+Lounge Finalization & 2 `Payments` Rows) | BE Feature Slice (`.NET 8`, EF Core, DB Tx, `IMemoryCache`, `IReceptionNotifier`) | `[]` | `DONE` |
| `TASK-002` | POS (`PAY-04` + POS Cash/PayOS helpers) & Inventory (`INV-01..03`) Feature Slices | BE Feature Slice (`.NET 8`, EF Core, DB Tx, `IMemoryCache` 15m TTL) | `[TASK-001]` | `DONE` |
| `TASK-003` | Focused Backend Verification Tests (`Phase5PaymentTests.cs`) | BE Test (`xUnit`) | `[TASK-002]` | `DONE` |
| `TASK-004` | FE `payments.api.ts`, `inventory.api.ts`, `CollectBookingModal` (Service + Lounge Breakdown) & `/console/payments` | FE API + UI (React 19, TS, CSS Modules, TanStack Query) | `[TASK-002]` | `DONE` |
| `TASK-005` | FE `/console/pos`, `/console/orders`, `/console/inventory*`, Router/Nav Wiring & Full Verification Gate | FE Feature UI + Verification Gate | `[TASK-003, TASK-004]` | `DONE` |
| `TASK-006` | `PayosPendingOrders` DB persistence (migration `12`), `0₫` cash payments (migration `11`), `INV-02` `lossSummary`/`pendingTransfers`, `INV-03` duplicate/transfer guards, `Phase5SqlConcurrencyTests.cs` | BE + SQL + xUnit | `[TASK-005]` | `DONE` |

---

## Detailed Task Breakdown (Ponytail: ~400 lines/file, smallest complete change, zero unnecessary wrappers)

### `TASK-001`: Payments Slice (`PAY-01..03`, Combined Booking+Lounge Finalization)
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Contract DTOs + Helper + Service + Thin Controller + Host DI
- **Profile Binding:** `.NET 8 LTS`, EF Core `BeginTransactionAsync`, named `HttpClient("PayOS")` (`15s` timeout), `IMemoryCache`, `IReceptionNotifier`
- **Dependencies:** `blockedBy: []`
- **Requirements:** `@ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-001`..`#REQ-009`
- **File Boundary:**
  - `pbs-be/Pbs.Api/Features/Payments/PaymentDtos.cs` (~150 lines)
  - `pbs-be/Pbs.Api/Features/Payments/PayosHelper.cs` (~150 lines): HMAC-SHA256 verifier, `ValidateVoucherDiscount`, `CreatePayosLinkAsync` (`HttpClient("PayOS")` `15s` timeout).
  - `pbs-be/Pbs.Api/Features/Payments/PaymentService.cs` (~380 lines): `PAY-01..03` including shared `FinalizeBookingAndPreOrderInTxAsync` (1 DB Tx finalizing Booking + 10% service-only commission + attached Lounge `Orders(COMPLETED)` + `BranchInventories` deduction + `InventoryTransactions(SALE)` + 2 `Payments` rows keeping `CHECK Exclusive Arc`; PayOS HTTP strictly outside DB Tx).
  - `pbs-be/Pbs.Api/Features/Payments/PaymentsController.cs` (~90 lines): `// API_ID: PAY-01..03`.
  - `pbs-be/Pbs.Api/Program.cs`: register named `HttpClient("PayOS")` (`15s`) and `PaymentService`.
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln
  ```

### `TASK-002`: POS (`PAY-04`) & Inventory (`INV-01..03`) Feature Slices
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Feature Slices (DTOs + Services + Thin Controllers)
- **Profile Binding:** `.NET 8 LTS`, EF Core `AsNoTracking()` + `BeginTransactionAsync`, `IMemoryCache` (15m POS cart)
- **Dependencies:** `blockedBy: [TASK-001]`
- **Requirements:** `@ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-004`, `#REQ-005`, `#REQ-009`..`#REQ-011`
- **File Boundary:**
  - `pbs-be/Pbs.Api/Features/Pos/{PosDtos,PosService,PosController}.cs` (`// API_ID: PAY-04` + POS Cash/PayOS helpers for `PAY-01`/`PAY-02`).
  - `pbs-be/Pbs.Api/Features/Inventory/{InventoryDtos,InventoryService,InventoryController}.cs` (`// API_ID: INV-01..03`, unified transactional `POST /inventory/transactions` + `imbalancedTransfers[]`).
  - `pbs-be/Pbs.Api/Program.cs`: register `PosService`, `InventoryService`.
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln
  ```

### `TASK-003`: Focused Backend Verification Tests (`Phase5PaymentTests.cs`)
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Test (`xUnit`)
- **Profile Binding:** `xUnit` (`pbs-be/Pbs.Tests`)
- **Dependencies:** `blockedBy: [TASK-002]`
- **Requirements:** `@ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#AC-01`..`#AC-04`
- **File Boundary:**
  - `pbs-be/Pbs.Tests/Phase5PaymentTests.cs` (~300 lines — 1 small test per non-trivial logic):
    1. `PAY-01` `BOOKING + CASH` with attached Lounge `preOrder`: voucher cap (`STAFF` `403`, `BM` override), 10% commission on service net ONLY, `Orders(COMPLETED)`, `StockQuantity` deducted + `InventoryTransactions(SALE)`, and 2 `Payments` rows (`BOOKING` + `POS`, Exclusive Arc).
    2. `PAY-01` + `PAY-02` `BOOKING + PAYOS` with attached `preOrder`: invalid HMAC -> `401`, valid HMAC twice -> idempotent 2nd call, 1st call completes both Booking & Order + inserts 2 `Payments` rows.
    3. `PAY-01` + `PAY-02` `POS + PAYOS`: `0` DB rows before webhook; webhook creates `Orders`, `OrderItems(UnitCost)`, `InventoryTransactions(SALE)`, `Payments(POS)`.
    4. `INV-03`: `STOCK_IN`, `DAMAGED` negative-stock guard (`409 INSUFFICIENT_STOCK`), `TRANSFER_OUT` with `TRANSFER-*` reference code.
- **Verification Command:**
  ```powershell
  dotnet test C:\Nam\PBS\pbs-be\Pbs.sln
  ```

### `TASK-004`: FE `payments.api.ts`, `inventory.api.ts`, `CollectBookingModal` & `/console/payments`
- **Owner:** Frontend Engineer (Agent)
- **Architecture Layer:** FE API Boundary + Feature UI
- **Profile Binding:** React 19 + TS + Vite, pure CSS Modules ("The Dark Room", zero transitions/animations), TanStack Query, Ponytail (~400 lines/file)
- **Dependencies:** `blockedBy: [TASK-002]`
- **Requirements:** `@ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-012`
- **File Boundary:**
  - `pbs-fe/src/types/payments.ts`, `pbs-fe/src/api/payments.api.ts` (`// API_ID: PAY-01`, `PAY-03`, `PAY-04`), `pbs-fe/src/api/inventory.api.ts` (`// API_ID: INV-01..03`).
  - `pbs-fe/src/features/payments/CollectBookingModal.tsx` (~280 lines: Service Subtotal − Voucher + Lounge Pre-order = Grand Total, `Cash` / `PayOS` QR + `PAY-03` status check) & `PaymentsPage.tsx` (~220 lines).
  - `pbs-fe/src/features/reception/ReceptionPage.tsx`: wire live `CollectBookingModal`.
- **Verification Command:**
  ```powershell
  Set-Location C:\Nam\PBS\pbs-fe; npx tsc --noEmit; npm run lint
  ```

### `TASK-005`: FE `/console/pos`, `/console/orders`, `/console/inventory*`, Router/Nav Wiring & Full Verification Gate
- **Owner:** Frontend Engineer (Agent)
- **Architecture Layer:** FE Feature UI + Navigation + Full Verification Gate
- **Profile Binding:** React 19 + TS + Vite, pure CSS Modules, Ponytail (~400 lines/file)
- **Dependencies:** `blockedBy: [TASK-003, TASK-004]`
- **Requirements:** `@ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-012`
- **File Boundary:**
  - `pbs-fe/src/features/pos/{PosPage.module.css,PosPage.tsx,OrdersPage.tsx}`.
  - `pbs-fe/src/features/inventory/{InventoryPage.tsx,StockInPage.tsx}`.
  - `pbs-fe/src/router.tsx` & `pbs-fe/src/layouts/Layouts.tsx`.
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln; dotnet test C:\Nam\PBS\pbs-be\Pbs.sln; Set-Location C:\Nam\PBS\pbs-fe; npm run lint; npx tsc --noEmit; npm run build
  ```

---

## Task Decomposition DoD

- [x] Every task is atomic, dependency-ordered (`blockedBy`), and independently verifiable.
- [x] Every file stays within Ponytail (~400 lines/file, smallest complete change, zero unnecessary wrappers).
- [x] Strictly bounded to `PAY-01..04` and `INV-01..03` (`docs/API_REGISTRY.md` `v2.1.0`).
- [x] `Human Final Review` `APPROVED` before `/add-execute --feature=feat-006-payments-pos-inventory`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-006-payments-pos-inventory/TASKS.md` (`v2.2.0` — `TASK-001..TASK-006` synced DONE)
- Recommendation: Human Director approve `TASKS.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/Payments/`, `Features/Inventory/`, `Phase5PaymentTests.cs`, `Phase5SqlConcurrencyTests.cs`.
- Required human decision: Approve `TASKS.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (PAY-01..04, PayosPendingOrders DB, thu tiền mặt 0₫, INV-01..03 lossSummary/pendingTransfers).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Hoàn tất duyệt SDD; chạy /sdd-trace --diff khi cần kiểm tra truy vết.
