# CONTEXT.md — `feat-005-reception-barber-realtime` (Phase 4: Reception Board, Walk-in, SignalR, Cron 60s, Barber Screens & Violations)

> **SRS / SDS / API Registry Alignment (2026-12-18):** SRS `BF-05..06`, `UC-23..32`, `SCR-17..23, 45`, `HUB-01`, `JOB-01..03` · SDS Zone C (`Bookings`, `Violations`, `CustomerReports`) · `API_REGISTRY.md` `v2.4.0`: `REC-01..08`, `HUB-01`, `ADM-17..20`.

> **Feature Slug:** `feat-005-reception-barber-realtime`
> **Phase Reference:** Phase 4 — `docs/IMPLEMENTATION_PLAN.md` (+ hợp nhất `plans/261217-staff-report-customer-violation/`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` on `2026-12-09T00:33:13+07:00`)
> **API Scope:** `REC-01..08`, `HUB-01`, `ADM-17..20` (`docs/API_REGISTRY.md` `v2.4.0`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Architecture Profile Preflight

- **Governance & Constraints reviewed:** `CONSTITUTION.md`, `AGENTS.md`, `.sdd/architecture-profile.md` (`v1.0.0 APPROVED`), `.sdd/constraints/{global,business,safety}.md`, `docs/BUSINESS_SPEC_V4.3.md` (§3.2–§3.7, §4.1, §10, §11), `docs/API_REGISTRY.md` (`REC-01..16`, `HUB-01`, `ADM-25..27`), `docs/FRONTEND_STANDARDS.md` (§5, §6.3, §7).
- **Approved bindings applied:**
  - Backend: `.NET 8 LTS` (`net8.0`), single-project Modular Monolith Feature Slice (`pbs-be/Pbs.Api`), EF Core (`Microsoft.EntityFrameworkCore.SqlServer`), ASP.NET Core SignalR in-memory (`/hubs/reception`), `BackgroundService` (`MinuteCronWorker`), `PolicyService` (24 cached keys), `xUnit` (`pbs-be/Pbs.Tests`).
  - Frontend: React 19 + TypeScript + Vite (`pbs-fe`), pure CSS Modules ("The Dark Room"), TanStack Query, Axios (`withCredentials: true`), `@microsoft/signalr`, `ponytail` (~400 lines/file).
  - Database: Existing `PhantomBarberDb` (**32 tables**, including `CustomerReports` and `Violations.ViolationType IN ('NO_SHOW','LATE_CANCEL','ABUSE_CANCEL','STAFF_REPORT')` from migration `14_customer_reports.sql`).

---

## 2. Problem Statement & Desired Behavior

### 2.1. Business Problem
- Phase 3 enabled customers and guests to create, look up, reschedule, and cancel bookings online, but shop staff and barbers currently have no operational console to confirm/reject `PENDING_CONFIRMATION` bookings, register `WALK_IN` customers, manage the `CHECKED_IN` queue, assign/reassign barbers, handle late arrivals or no-shows, edit chair-side services, record internal `BarberNote`s, or manage customer violations/blocks.
- Without realtime SignalR alerts and a 60-second cron monitor, reception staff must manually refresh screens to notice new guest bookings (risking missed calls past `30m`), late arrivals (past `10m`/`15m` grace period), or expired online-booking blocks (`BlockedUntilAt <= NOW`).

### 2.2. Business / User Pain if Implemented Incorrectly
- Allowing reception to confirm `PENDING_CONFIRMATION` or start `IN_PROGRESS` without DB-transaction capacity/barber checks causes double-booked chairs.
- Auto-cancelling `CONFIRMED` bookings on late arrival or penalizing rejected `PENDING_CONFIRMATION` spam bookings breaks core business rules (§3.2, §3.4).
- Allowing `BARBER` to view other barbers' bookings or edit `BarberNote` > 24 hours after `CompletedAt`, or leaking `BarberNote` to `Guest`/`Customer`, violates strict data isolation rules.
- Allowing `STAFF`/`BM`/`BARBER` to query or mutate another branch's bookings violates multi-branch isolation (`currentUser.EnsureBranchAccess(branchId)`).

### 2.3. Desired Behavior
- **Reception Board & Realtime (`REC-01..13`, `HUB-01`):**
  - Branch-scoped board grouped into tabs: *Chờ xác nhận* (`PENDING_CONFIRMATION` with *"Khách quen"* badge), *Hàng chờ* (`CHECKED_IN`), *Đang phục vụ* (`IN_PROGRESS`), *Lịch hẹn* (`CONFIRMED`), plus today's barbers, overdue-confirmation (`> 30m`) & grace-period (`> 10m` Guest / `> 15m` Customer) alerts, and end-of-day hanging-booking filter.
  - 1-tap `Confirm` (with optional group confirm + slot/barber adjustment inside DB Tx), `Reject` (`HasViolation = 0`), `Walk-in` (`CHECKED_IN` or `IN_PROGRESS`, exempt from 30m lead time & open caps), `Check-in` (opens 60m prior or earlier if chair free), `Assign/Reassign Barber` (skill check + notification), `Start` (`BarberId NOT NULL`, updates actual `StartAt` when pulling Walk-in up early), `Edit Services` (`CHECKED_IN`/`IN_PROGRESS` + skill check), `Reschedule by Shop` (`byShop = true`, exempt from 120m & 2-reschedule cap, mandatory reason, capacity warning for on-time customers behind), `Manual No-Show` (records violation + auto-blocks 30d at `>= 2` in 90d), `Cancel by Shop` (uses `CancelReasons.HasViolation`), plus branch booking/customer search.
  - SignalR Hub `/hubs/reception` (`HUB-01`): auto-joins `branch:{BranchId}` and `user:{UserId}`; emits `PendingBookingCreated` (with audible bell on Reception), `ReceptionBoardChanged`, `BarberAssigned`, `ReceptionAlert`. Wire `BookingService` (`BOOK-02`, `BOOK-05`, `BOOK-06`, `BOOK-09`, `BOOK-10`) to push realtime events.
- **60-Second Background Cron (`MinuteCronWorker`):**
  - Scans every 60s (using `UTC+7` local time): alerts `PENDING_CONFIRMATION` older than `GUEST_CONFIRM_EXPIRE_MINUTES (30m)` during branch open hours, alerts `CONFIRMED` past grace period (`10m` Guest / `15m` Customer), and auto-clears `Customers.BlockedUntilAt = NULL` when `BlockedUntilAt <= NOW`.
- **Barber Screens & `BarberNote` (`REC-14..16`):**
  - `BarberToday` & `BarberCalendar` (`REC-15`) scoped strictly to logged-in `BARBER`.
  - `ConsoleBookingDetail` (`REC-14`) displays 3–5 most recent chain-wide `COMPLETED` bookings with non-null `BarberNote` for that `CustomerId` (`BARBER` restricted to own assigned bookings).
  - `PUT /api/v1/barber/bookings/{bookingId}/note` (`REC-16`, max 500 chars): only assigned `BARBER` while `IN_PROGRESS` or within `24h` after `CompletedAt`.
- **Admin Violations & Block Management (`ADM-25..27`):**
  - Chain-wide violations & blocked customers list (`ADM-25`), `excuseViolation` (`IsExcused = 1` + mandatory note + recalculate 90d window & auto-unblock if `< 2`, `ADM-26`), and manual `setBlocked` with reason (`ADM-27`).

---

## 3. Domain Glossary & Scope

- **API Scope (12 REST + 1 Hub in `docs/API_REGISTRY.md` `v2.4.0`):** `REC-01..08` (8 REST, including `REC-08` Staff/BM report customer violation), `ADM-17..20` (4 REST, including `ADM-19..20` Admin review customer reports), `HUB-01` (1 SignalR Hub).
- **Merged Plan (`plans/261217-staff-report-customer-violation/`):**
  - Standardized `Violations.ViolationType` to `UPPER_SNAKE_CASE` (`NO_SHOW`, `LATE_CANCEL`, `ABUSE_CANCEL`, `STAFF_REPORT`) across BE (`ReceptionService`, `BookingService`) and FE (`AdminViolationsPage`), fixing SQL `CK_Violations_Type` mismatch.
  - Added `CustomerReports` workflow: `STAFF`/`BM` report customer (`REC-08`) → `PENDING` (no violation/block yet) → `ADMIN` reviews (`ADM-19`, `ADM-20` `APPROVE`/`REJECT`) → on `APPROVE` writes `Violations(STAFF_REPORT)` + optional `blockDays` (1–365) and notifies reporter. System **never auto-blocks** customers.
- **Key Terms:**
  - `Grace Period`: `NOSHOW_ALERT_MINUTES = 10m` for `Guest`; `GRACE_PERIOD_CUSTOMER_MINUTES = 15m` for authenticated `Customer`. Triggers alert only — never auto-cancels or auto-penalizes.
  - `byShop = true`: Shop-initiated reschedule (`REC-09`), exempt from `FREE_CANCEL_MINUTES (120m)` and `MAX_RESCHEDULES_PER_BOOKING (2)`, zero violation, persists `RescheduledByUserId`, `RescheduledAt`, `RescheduleReason` on `Bookings`.
  - `BarberNote`: Internal 500-char plain-text haircut note on `Bookings`, shared chain-wide across internal roles, strictly hidden from `Guest`/`Customer`.
  - `Hanging Booking`: Open booking (`PENDING_CONFIRMATION`/`CONFIRMED`/`CHECKED_IN`/`IN_PROGRESS`) from today or earlier whose `EndAt < NOW` (or near closing) not yet closed.

---

## 4. Stakeholders, Decision Maker & Constraints

- **Decision Maker:** `Nam, Human Director`.
- **Stakeholders:** `STAFF` (reception operations), `BARBER` (chair-side schedule & notes), `BRANCH_MANAGER` (branch oversight), `ADMIN` (chain oversight & violation/block governance).
- **Hard Constraints:**
  - Zero unregistered APIs; every BE action & FE API function annotated with `// API_ID: REC-01..16` / `ADM-25..27` / `HUB-01`.
  - Zero new SQL tables or columns; `Bookings.BarberNote` NEVER leaked to `BOOK-*` DTOs.
  - Strict branch isolation: `STAFF`, `BM`, `BARBER` are always forced to `currentUser.BranchId` on Reception endpoints (except chain-wide `BarberNote` history read inside `REC-14`/`REC-13`). `ADMIN` may pass `branchId` query filter.
  - Concurrency safety: `REC-02` (confirm), `REC-04` (walk-in), `REC-06` (assign barber), `REC-07` (start), `REC-09` (reschedule-by-shop), `REC-10` (no-show), `REC-11` (cancel-by-shop), `ADM-26` (excuse) execute inside DB Transactions.
  - `IN_PROGRESS` transitions (`REC-04` immediate start, `REC-07`) MUST guarantee `BarberId IS NOT NULL` (matching SQL `CHECK` constraint).
  - Payment/completion (`IN_PROGRESS -> COMPLETED`, `PAY-01..05`) is **Out of Scope** for Phase 4 (belongs to Phase 5).

---

## 5. Open Questions & Transparent Assumptions

1. **SignalR JWT Auth (`HUB-01`):** Browser WebSocket cannot send custom `Authorization` headers; `Program.cs` will configure `JwtBearerEvents.OnMessageReceived` to read `access_token` from query string for `/hubs/reception`, matching standard `@microsoft/signalr` `accessTokenFactory`.
2. **Cron Alert Deduplication (`MinuteCronWorker`):** To avoid spamming `ReceptionAlert` every 60s for the same overdue booking, track alerted `(bookingId, alertType)` keys in `IMemoryCache` (TTL 30m) while `REC-01` board always computes live alert flags from DB timestamps.
3. **Reception Bell Audio (FE):** Generate a lightweight Web Audio API chime (zero external MP3 asset dependency) when `PendingBookingCreated` arrives, with a mute toggle button in the Reception header (respecting browser autoplay policy after first user interaction).
4. **Admin Branch Selector on `/console/reception`:** `STAFF` and `BM` are locked to their own `BranchId`; `ADMIN` sees a branch dropdown at the top of `/console/reception` (defaulting to first active branch) and joins the selected `branch:{BranchId}` group.
5. **Phase 5 Hand-off on `IN_PROGRESS`:** In Phase 4, bookings reach `IN_PROGRESS` cleanly (and can be cancelled via `REC-11` if needed); the *"Thu tiền & Hoàn tất"* button will show a disabled/Phase-5 placeholder until `PAY-01..02` are implemented in Phase 5.

---

## 6. Definition of Done (Context DoD)

- [x] Operational reception, walk-in, realtime, cron, barber screen, and violation problems clearly stated.
- [x] Domain glossary and 20-item API/Hub scope match `docs/API_REGISTRY.md` 100%.
- [x] Branch isolation, `BarberNote` security, transaction concurrency, and Phase 5 boundary constraints documented.
- [x] Decision Maker (`Nam, Human Director`) identified and 5 open assumptions surfaced.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-005-reception-barber-realtime/CONTEXT.md` (Synced 2026-12-17: `REC-01..08`, `ADM-17..20`, `HUB-01`, merged `plans/261217-staff-report-customer-violation/`)
- Recommendation: Human Director approve synced `CONTEXT.md`.
- Evidence: `pbs-be/Pbs.Api/Features/Reception/`, `Features/Admin/AdminViolations*`, `docs/API_REGISTRY.md` (`v2.4.0`), `plans/261217-staff-report-customer-violation/plan.md`.
- Required human decision: Approve `CONTEXT.md` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (REC-01..08, ADM-17..20, HUB-01, ghép plan báo cáo khách vi phạm STAFF_REPORT).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Duyệt đồng bộ SPEC.md, PLAN.md và TASKS.md của feature.
