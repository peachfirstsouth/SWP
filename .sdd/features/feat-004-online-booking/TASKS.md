# TASKS.md — `feat-004-online-booking` (Phase 3: Online Booking, 20m Pre-slotting, Staff Phone Booking, Lounge Pre-order & Chemical Safety — API v2.4)

> **Feature Slug:** `feat-004-online-booking`
> **Spec Reference:** `.sdd/features/feat-004-online-booking/SPEC.md` (`v3.0.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Plan Reference:** `.sdd/features/feat-004-online-booking/PLAN.md` (`v3.0.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## Task Execution Overview

| Task ID | Title | Layer / Binding | Dependencies (`blockedBy`) | Status |
| :--- | :--- | :--- | :--- | :--- |
| `TASK-001` | Booking DTOs & Pure RAM 20m Pre-slotting (`barberId != null` only; `BOOK-06` removed) | BE Pure Domain (`.NET 8`) | `[]` | `DONE` |
| `TASK-002` | `BookingService` & `BookingsController` (`BOOK-01..05`, `STAFF` phone booking `Source='PHONE'`, Lounge Pre-order, Chemical Safety, `LATE_CANCEL` snake_case) | BE Feature Slice (`.NET 8`, EF Core, DB Tx, `"booking-strict"`, `HttpClient("Turnstile")`) | `[TASK-001]` | `DONE` |
| `TASK-003` | Focused Backend Verification Tests (`Phase3BookingTests.cs`) | BE Test (`xUnit`) | `[TASK-002]` | `DONE` |
| `TASK-004` | FE `bookings.api.ts` (`BOOK-01..05`) & `/book` (Category Panels `←`/`→`, Lounge 18+, Chemical Safety, Fast-Track; no slot-hold timer) | FE API + UI (React 19, TS, CSS Modules, TanStack Query) | `[TASK-002]` | `DONE` |
| `TASK-005` | FE `/lookup`, `/account/bookings*`, Router/Nav Wiring & Full Verification Gate | FE Feature UI + Verification Gate | `[TASK-003, TASK-004]` | `DONE` |

---

## Detailed Task Breakdown (Ponytail: ~400 lines/file, smallest complete change, zero unnecessary wrappers)

### `TASK-001`: Booking DTOs, Pure RAM 20m Pre-slotting & `SlotHoldStore` (`IMemoryCache` 5m)
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Contract DTOs + Pure Domain Algorithm
- **Profile Binding:** `.NET 8 LTS` (`net8.0`), single-project `pbs-be/Pbs.Api`, `IMemoryCache`
- **Dependencies:** `blockedBy: []`
- **Requirements:** `@ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-001`..`#REQ-005`
- **File Boundary:**
  - `pbs-be/Pbs.Api/Features/Bookings/BookingDtos.cs` (~150 lines): DTOs for `BOOK-01..06` (`SlotRequest`, `SlotHoldRequest/Response`, `CreateBookingRequest` with `holdToken`, `refreshments[]`, `confirmAge18`, `allergyTags`, `allergyNote`, `chemicalAlertAck`, `PreOrderDto`, `PatchMyBookingRequest`; strictly zero `BarberNote`).
  - `pbs-be/Pbs.Api/Features/Bookings/SlotCalculator.cs` (~300 lines): Pure RAM 20m grid (`MIN_SLOT_GAP_MINUTES = 40`, exact `20m` gap exception, 1–3 seat matching, merging active `SlotHoldRecord[]`) + compact `SlotHoldStore` backed by `IMemoryCache` (TTL `SLOT_HOLD_MINUTES = 5`).
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln
  ```

### `TASK-002`: `BookingService` & `BookingsController` (`BOOK-01..06`, Lounge Pre-order, Chemical Safety, Violations)
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Service + Thin Controller + Host DI
- **Profile Binding:** `.NET 8 LTS`, EF Core `BeginTransactionAsync`, `AddRateLimiter("booking-strict")`, named `HttpClient("Turnstile")` (`15s` timeout), `GuestCookieHelper`, `PolicyService`
- **Dependencies:** `blockedBy: [TASK-001]`
- **Requirements:** `@ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-001`..`#REQ-013`
- **File Boundary:**
  - `pbs-be/Pbs.Api/Features/Bookings/BookingService.cs` (~380 lines): `BOOK-01` (single `AsNoTracking()` day load + active holds), `BOOK-06` (`HOLD`/`RELEASE`), `BOOK-02` (Turnstile outside Tx, Guest/Customer caps, Chemical Safety ack & `Customers.Allergy*`, Lounge `Orders(PREORDER_PENDING)` with 18+ gate & caps & 0 stock deduct, consume `holdToken`), `BOOK-03`/`04` (with `preOrder`, zero `BarberNote`), `BOOK-05` (`CANCEL` auto-cancels `preOrder` + violation/30d lockout; `RESCHEDULE` preserves `preOrder`).
  - `pbs-be/Pbs.Api/Features/Bookings/BookingsController.cs` (~120 lines): `// API_ID: BOOK-01..06`, `[EnableRateLimiting("booking-strict")]` on `BOOK-01`, `BOOK-02` (Guest), `BOOK-04`, `BOOK-06`.
  - `pbs-be/Pbs.Api/Program.cs`: register `SlotHoldStore` (Singleton) & `BookingService` (Scoped).
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln
  ```

### `TASK-003`: Focused Backend Verification Tests (`Phase3BookingTests.cs`)
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Test (`xUnit`)
- **Profile Binding:** `xUnit` (`pbs-be/Pbs.Tests`)
- **Dependencies:** `blockedBy: [TASK-002]`
- **Requirements:** `@ears .sdd/features/feat-004-online-booking/SPEC.md#AC-01`..`#AC-04`
- **File Boundary:**
  - `pbs-be/Pbs.Tests/Phase3BookingTests.cs` (~300 lines — 1 small test per non-trivial logic):
    1. `SlotCalculator`: 40m jump, 60m unlock, 20m gap exception, 2-seat group matching.
    2. `BOOK-06` + `BOOK-01`: 5m hold blocks other users, `excludeHoldToken` allows self, `RELEASE` frees slot immediately.
    3. `BOOK-02` Lounge Pre-order: 18+ ack required, `2`/guest & `5`/booking caps enforced, `Orders(PREORDER_PENDING)` created with `0` stock deduction.
    4. `BOOK-02` Chemical Safety: `HasChemical` + allergy requires `chemicalAlertAck`, saves `Customers.AllergyTags`/`AllergyNote`.
    5. `BOOK-02`/`03`: Guest restrictions (`<= 60m`, no `MASTER`), Customer Hard Lock, strict absence of `barberNote`.
    6. `BOOK-05`: `RESCHEDULE` preserves `preOrder` & enforces `>= 120m` / `<= 2x`; `CANCEL` auto-cancels `preOrder` (0 stock deduct) & applies `LateCancel` / 30d lockout.
- **Verification Command:**
  ```powershell
  dotnet test C:\Nam\PBS\pbs-be\Pbs.sln
  ```

### `TASK-004`: FE `bookings.api.ts` (`BOOK-01..06`) & `/book` (Category Panels `←`/`→`, 5m Hold, Lounge 18+, Chemical Safety, Fast-Track)
- **Owner:** Frontend Engineer (Agent)
- **Architecture Layer:** FE API Boundary + Feature UI
- **Profile Binding:** React 19 + TS + Vite, pure CSS Modules ("The Dark Room", zero transitions/animations), TanStack Query, Ponytail (~400 lines/file)
- **Dependencies:** `blockedBy: [TASK-002]`
- **Requirements:** `@ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-014`, `#AC-05`
- **File Boundary:**
  - `pbs-fe/src/types/bookings.ts` & `pbs-fe/src/api/bookings.api.ts` (`// API_ID: BOOK-01..06` + `X-Device-Fingerprint`).
  - `pbs-fe/src/features/booking/useBookingPage.ts` (~300 lines): `CAT-01..03`, `AUTH-06` Fast-Track auto-fill, `BOOK-01`, `BOOK-06` 5m hold countdown + release, `BOOK-02`, `BOOK-03` Guest F5 banner.
  - `pbs-fe/src/features/booking/BookingPanels.tsx` (~250 lines): per-category Service & Lounge panels (`Cocktail 18+`, `Mocktail & Coffee`, `Bánh nhẹ`) with `←`/`→` buttons + `index / total` preserving selections, 18+ ack, allergy tags/note & Chemical Safety ack.
  - `pbs-fe/src/features/booking/BookingPage.tsx` (~280 lines) & `BookingPage.module.css`.
- **Verification Command:**
  ```powershell
  Set-Location C:\Nam\PBS\pbs-fe; npx tsc --noEmit; npm run lint
  ```

### `TASK-005`: FE `/lookup`, `/account/bookings*`, Router/Nav Wiring & Full Verification Gate
- **Owner:** Frontend Engineer (Agent)
- **Architecture Layer:** FE Feature UI + Navigation + Full Verification Gate
- **Profile Binding:** React 19 + TS + Vite, pure CSS Modules, Ponytail (~400 lines/file)
- **Dependencies:** `blockedBy: [TASK-003, TASK-004]`
- **Requirements:** `@ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-014`
- **File Boundary:**
  - `pbs-fe/src/features/booking-lookup/LookupPage.tsx` (`BOOK-04` + `preOrder` summary + `BOOK-05 CANCEL`).
  - `pbs-fe/src/features/my-bookings/MyBookingsPages.tsx` & `MyBookingsPages.module.css` (`BOOK-03`, `BOOK-05 CANCEL|RESCHEDULE`, `preOrder` summary, 1-tap `Re-book`, zero `BarberNote`).
  - `pbs-fe/src/router.tsx` & `pbs-fe/src/layouts/Layouts.tsx`.
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln; dotnet test C:\Nam\PBS\pbs-be\Pbs.sln; Set-Location C:\Nam\PBS\pbs-fe; npm run lint; npx tsc --noEmit; npm run build
  ```

---

## Task Decomposition DoD

- [x] Every task is atomic, dependency-ordered (`blockedBy`), and independently verifiable.
- [x] Every file stays within Ponytail (~400 lines/file, smallest complete change, zero unnecessary wrappers).
- [x] Strictly bounded to `BOOK-01..06` (`docs/API_REGISTRY.md` `v2.1.0`).
- [x] `Human Final Review` `APPROVED` before `/add-execute --feature=feat-004-online-booking`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-004-online-booking/TASKS.md` (`v3.0.0` — `TASK-001..TASK-005` synced DONE with `BOOK-01..05`, `STAFF` phone booking, `LATE_CANCEL` snake_case)
- Recommendation: Human Director approve `TASKS.md` `v3.0.0`.
- Evidence: `pbs-be/Pbs.Api/Features/Bookings/`, `pbs-be/Pbs.Tests/Phase3BookingTests.cs`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Approve `TASKS.md` `v3.0.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v3.0.0 (BOOK-01..05, bỏ BOOK-06 slot hold, thêm đặt hộ tổng đài PHONE, chuẩn hóa LATE_CANCEL).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Hoàn tất duyệt SDD; chạy /sdd-trace --diff khi cần kiểm tra truy vết.
