# CONTEXT.md — `feat-004-online-booking` (Phase 3: Online Booking, 20m Pre-slotting & Guest/Customer Tiers)

> **SRS / SDS / API Registry Alignment (2026-12-18):** SRS `BF-03..04`, `UC-16..22`, `SCR-12..13, 15..16` · SDS Zone C (`Bookings`, `BookingServices`, `Violations`) · `API_REGISTRY.md` `v2.4.0`: `BOOK-01..05` *(đã bỏ `BOOK-06` & `SLOT_HOLD_MINUTES` ở `v2.3.0`; hỗ trợ `PHONE` booking)*.

> **Feature Slug:** `feat-004-online-booking`
> **Phase Reference:** Phase 3 — `docs/IMPLEMENTATION_PLAN.md`
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` on `2026-12-09T00:33:13+07:00`)
> **API Scope:** `BOOK-01..05` (`docs/API_REGISTRY.md` `v2.4.0` — `BOOK-06` đã bỏ ở `v2.3.0`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Architecture Profile Preflight

- **Governance & Constraints reviewed:** `CONSTITUTION.md`, `AGENTS.md`, `.sdd/architecture-profile.md` (`v1.0.0 APPROVED`), `.sdd/constraints/{global,business,safety}.md`, `docs/BUSINESS_SPEC_V4.3.md` (§3.1–§3.3, §3.7, §4.1, §10, §11), `docs/API_REGISTRY.md` (`BOOK-01..10`), `docs/FRONTEND_STANDARDS.md`.
- **Approved bindings applied:**
  - Backend: `.NET 8 LTS` (`net8.0`), single-project Modular Monolith Feature Slice (`pbs-be/Pbs.Api`), EF Core (`Microsoft.EntityFrameworkCore.SqlServer`), `IMemoryCache`, `GuestCookieHelper` (ASP.NET Core Data Protection HttpOnly cookie `pbs_guest_token`), `PolicyService` (**21 cached keys**), `xUnit` (`pbs-be/Pbs.Tests`).
  - Frontend: React 19 + TypeScript + Vite (`pbs-fe`), pure CSS Modules ("The Dark Room"), TanStack Query, Axios (`withCredentials: true`), `ponytail` (~400 lines/file).
  - Database: Existing `PhantomBarberDb` (**32 tables**, `Bookings.BookingSource` includes `PHONE`, `Violations.ViolationType` UPPER_SNAKE_CASE).

---

## 2. Problem Statement & Desired Behavior

### 2.1. Business Problem
- Customers and guests currently can browse branches, services, barbers, and `/styles`, but cannot calculate available 20-minute slots, book appointments online (solo or 1–3 person group), look up or cancel guest bookings via HttpOnly Cookie / `/lookup`, or manage their own bookings (re-book, reschedule, cancel) in `/account/bookings`.
- Because Phantom Barber charges **zero booking deposits**, the online booking core must simultaneously prevent schedule fragmentation (dead 20-minute gaps), prevent bot/DDoS spam on guest bookings, enforce tiered privileges (`Guest` vs new `Customer` vs regular `Customer`), and deter no-shows/late cancels via the 90-day violation & 30-day online-booking lockout policy.

### 2.2. Business / User Pain if Implemented Incorrectly
- Exposing every 20-minute grid mark freely creates unbookable 20-minute dead gaps around 40-minute standard haircuts, destroying barber utilization.
- Allowing `Guest` to hard-lock `MASTER` barbers or >60-minute chemical combos without login enables zero-cost competitor sabotage.
- Failing to isolate `Bookings.BarberNote` on `BOOK-03`, `BOOK-04`, `BOOK-07`, `BOOK-08` leaks internal barber notes to customers.
- Failing to check overlap & capacity inside a DB Transaction allows double-booking the same barber or exceeding branch chair capacity under concurrent requests.

### 2.3. Desired Behavior
- **20-Minute Pre-slotting (`BOOK-01`):** Computes `:00 / :20 / :40` availability intersecting `[OpenTime, CloseTime]`, `BranchClosures` (date ranges), `Shifts`/`WorkSchedules`, `BarberServices`, and active bookings. Pre-slotting (`MIN_SLOT_GAP_MINUTES = 40`) applies to specific-barber seats (`barberId != null`); `barberId == null` (*"Để tiệm sắp xếp"*) opens all feasible slots. Temporary slot hold (`BOOK-06`) was removed in `v2.3.0`. Both `Guest` and `Customer` can select all services and barbers (including `MASTER`).
- **Unified Creation (`BOOK-02`):** Supports 1–3 seats + optional Lounge Pre-order (`Orders(PREORDER_PENDING)`, 18+ gate, 0 stock deduction) + Chemical Safety (`AllergyTags`/`AllergyNote`/`ChemicalAlertAck`):
  - **Guest:** Turnstile + Honeypot + Rate Limit → `PENDING_CONFIRMATION` (Soft Lock) + `pbs_guest_token` cookie.
  - **Customer:** No automatic open-booking cap; blocked only if Admin set `BlockedUntilAt > NOW` (`403 CUSTOMER_BLOCKED`); regular customers (`>= 1 COMPLETED` & `0` violations/90d) enter `CONFIRMED` directly when `REQUIRE_CONFIRM_FOR_CUSTOMERS = false`.
  - **Staff Phone Booking (`BookingSource = 'PHONE'`):** `STAFF` books on behalf of phone callers → `CONFIRMED` directly, forced to Staff's branch, skips Turnstile/rate-limit/GuestCookie/block check.
- **Self-Service (`BOOK-03..05`):** Guest F5 banner & `/lookup`, Customer `MyBookings` + 1-tap `Re-book`, `RESCHEDULE` (`>= 120m`, `<= 2x`, preserves `preOrder`), `CANCEL` (`>= 120m` free without 30d cap; `< 120m` records `LATE_CANCEL` violation without auto-lockout; auto-cancels `preOrder`). `BarberNote` is strictly hidden.

---

## 3. Domain Glossary & Scope

- **API Scope (5 registered endpoints in `docs/API_REGISTRY.md` `v2.4.0`):** `BOOK-01`..`BOOK-05` (`BOOK-06` removed in `v2.3.0`).
- **Key Terms:**
  - `Pre-slotting`: Locking intermediate 20m ticks so neither leading nor trailing gap around `[StartAt, EndAt)` is `< MIN_SLOT_GAP_MINUTES (40m)` unless `0` (exception: `D = 20m` may fill an existing exact 20m gap).
  - `Soft Lock` (`PENDING_CONFIRMATION`) vs `Hard Lock` (`CONFIRMED`): Soft Lock awaits Reception confirmation and does not exclusively block Hard Lock capacity until confirmed; Hard Lock occupies capacity immediately.
  - `GroupCode`: Shared group code (`GRP-YYYYMMDD-XXXX`) linking `N` (`1–3`) independent `Bookings` rows.
  - `Regular Customer`: `Customers.CompletedBookingCount >= 1` and `0` unexcused violations in `VIOLATION_WINDOW_DAYS (90d)`.

---

## 4. Stakeholders, Decision Maker & Constraints

- **Decision Maker:** `Nam, Human Director`.
- **Stakeholders:** `GUEST`, `CUSTOMER` (new & regular), and downstream `STAFF`/`BARBER` (Phase 4 Reception).
- **Hard Constraints:**
  - Zero unregistered APIs; every BE action & FE API function annotated with `// API_ID: BOOK-01..10`.
  - Zero new SQL tables or columns; `Bookings.BarberNote` MUST NEVER appear in any `BOOK-*` DTO.
  - `SlotCalculator.cs` separated cleanly inside `Features/Bookings/` so no service exceeds ~400 lines.
  - Booking creation (`BOOK-02`, `BOOK-06`), reschedule (`BOOK-09`), and cancel (`BOOK-05`, `BOOK-10`) execute inside DB Transactions.

---

## 5. Open Questions & Transparent Assumptions

1. **Schedule Fallback Before Phase 6 (`WorkSchedules`):** If a branch has published `WorkSchedules` on the requested `date`, use `WorkSchedules` strictly; if the branch has `0` `WorkSchedules` rows on that `date`, fall back to all active `Shifts` (clipped to `[Branch.OpenTime, Branch.CloseTime]`) for all active working barbers in that branch.
2. **Guest Rate Limit & Turnstile in Dev (`BOOK-02`, `BOOK-04`):** Store sliding-window counters (`3/15m`, `5/day` per IP and per `X-Device-Fingerprint`) in `IMemoryCache`; reject non-empty honeypot field; validate Turnstile (dev bypass only when `Turnstile:SecretKey` is empty in `Development`).
3. **SignalR Hookup (`BOOK-02`):** Phase 3 completes `BOOK-02` cleanly without `ReceptionHub`; Phase 4 (`HUB-01`) adds `PendingBookingCreated` broadcast.
4. **Per-Seat Reschedule/Cancel (`BOOK-05`, `BOOK-09`, `BOOK-10`):** Operate independently on the specified `bookingId`; `BOOK-03` and `BOOK-04` return all bookings sharing the matched `GuestAccessToken` / `GroupCode`.

---

## 6. Definition of Done (Context DoD)

- [x] Core booking, pre-slotting, anti-spam, and violation-lockout problems clearly stated.
- [x] Domain glossary and 10-endpoint API scope match `docs/API_REGISTRY.md` 100%.
- [x] Security, concurrency, and `BarberNote` isolation constraints documented.
- [x] Decision Maker (`Nam, Human Director`) identified and 4 open assumptions surfaced.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-004-online-booking/CONTEXT.md` (Synced 2026-12-17: `BOOK-01..05`, removed `BOOK-06` slot hold, added `STAFF` phone booking `Source='PHONE'`, removed Guest duration/MASTER/open-booking caps, `LATE_CANCEL` snake_case)
- Recommendation: Human Director approve synced `CONTEXT.md`.
- Evidence: `pbs-be/Pbs.Api/Features/Bookings/`, `docs/API_REGISTRY.md` (`v2.4.0`), `pbs-be/sql/09_booking_source_phone.sql`, `10_remove_slot_hold.sql`, `13_remove_unused_policies.sql`, `plans/261217-staff-report-customer-violation/phase-01-fix-violation-type-codes.md`.
- Required human decision: Approve `CONTEXT.md` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v3.0.0 (BOOK-01..05, bỏ BOOK-06 slot hold, thêm đặt hộ tổng đài PHONE, chuẩn hóa LATE_CANCEL).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Duyệt đồng bộ SPEC.md, PLAN.md và TASKS.md của feature.
