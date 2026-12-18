# SPEC.md — `feat-005-reception-barber-realtime` (Phase 4: Reception Board, Lounge Queue, Chemical Alert, Early Pull-Up, Branch Ops, SignalR, Violations & Customer Reports — API v2.4)

> **Feature Slug:** `feat-005-reception-barber-realtime`
> **Version:** `2.2.0` (SemVer — Minor Feature Expansion: merged `plans/261217-staff-report-customer-violation/` — `REC-08`, `ADM-19..20`, `pendingConflicts[]`, UPPER_SNAKE_CASE violation codes)
> **Status:** `DRAFT`
> **Spec Depth:** `Formal` (All 8 mandatory sections + State Diagram — `REC-01..08`, `ADM-17..20`, `HUB-01`, 12-action `REC-05`, `REC-07` "Ghi chú ca", `REC-08` Staff/BM customer violation report, `ADM-19..20` Admin review workflow, `MinuteCronWorker`, `BarberNote` 24h lock)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` on `2026-12-09T00:33:13+07:00`)
> **Context Reference:** `.sdd/features/feat-005-reception-barber-realtime/CONTEXT.md` (`DRAFT — PENDING HUMAN REVIEW`)
> **Single Source of Truth:** `docs/BUSINESS_SPEC_V4.3.md`, `docs/API_REGISTRY.md` (`v2.4.0` — `REC-01..08`, `HUB-01`, `ADM-17..20`), `plans/261217-staff-report-customer-violation/plan.md`

---

## Confirmed Assumptions (Carried & Updated for API v2.1)

1. **SignalR JWT Auth (`HUB-01`):** `JwtBearerEvents.OnMessageReceived` reads `access_token` from query string for `/hubs/reception`, matching `@microsoft/signalr` `accessTokenFactory`.
2. **Cron Alert Deduplication (`MinuteCronWorker`):** Deduplicate `ReceptionAlert` SignalR pushes per `(bookingId, alertType)` in `IMemoryCache` (TTL 30m) while `REC-01` computes live overdue flags directly from DB timestamps so page reload never loses alerts.
3. **Reception Bell Audio (FE):** Lightweight Web Audio API chime on `PendingBookingCreated` with a mute toggle button in `/console/reception`.
4. **Admin Branch Selector on `/console/reception`:** `STAFF` and `BM` are forced to `currentUser.BranchId`; `ADMIN` selects a target branch via dropdown (defaulting to first active branch) and joins `branch:{BranchId}`.
5. **Phase 5 Hand-off on `IN_PROGRESS`:** In Phase 4, bookings reach `IN_PROGRESS` cleanly (and can be cancelled via `REC-05 CANCEL_BY_SHOP`); *"Thu tiền & Hoàn tất"* is rendered as a disabled Phase-5 placeholder until `PAY-01..02` ship.

---

## 1. Context & Goal

### 1.1. Objective
Implement the complete Phase 4 operational console on **API v2.1** (**9 REST endpoints + 1 Hub**: `REC-01..07`, `ADM-17..18`, `HUB-01`) across `pbs-be/Pbs.Api` (`Features/Reception/`, `Hubs/ReceptionHub.cs`, `Jobs/MinuteCronWorker.cs`, `Features/Admin/` violations, and `BookingService` SignalR hookup) and `pbs-fe` (`/console/reception`, `/console/bookings/:id`, `/console/barber/today`, `/console/barber/calendar`, `/console/admin/violations`), adding V4.3 operational capabilities: Lounge Prep Queue (`MARK_LOUNGE_SERVED`, `UPDATE_PREORDER`), Chemical Safety Alert, human-in-the-loop Early Pull-Up suggestions, Pause Walk-in switch, and Shift Handover note.

### 1.2. State Diagram (Phase 4 Operational Transitions via `REC-04` & `REC-05`)

```mermaid
stateDiagram-v2
    PENDING_CONFIRMATION --> CONFIRMED: REC-05 CONFIRM (Staff/Admin, DB Tx capacity check)
    PENDING_CONFIRMATION --> CANCELLED: REC-05 REJECT (Staff/Admin, HasViolation=0, auto-cancel preOrder)
    [*] --> CHECKED_IN: REC-04 Walk-in Queue (Staff; blocked if WalkInPausedDate == Today)
    [*] --> IN_PROGRESS: REC-04 Walk-in Immediate Chair (Staff, BarberId NOT NULL)
    CONFIRMED --> CHECKED_IN: REC-05 CHECK_IN <= 60m prior or chair free (Staff)
    CONFIRMED --> CONFIRMED: REC-05 RESCHEDULE_BY_SHOP (Staff/Admin)
    CONFIRMED --> NO_SHOW: REC-05 NO_SHOW (Staff/Admin, +1 Violation, auto-cancel preOrder)
    CONFIRMED --> CANCELLED: REC-05 CANCEL_BY_SHOP (Staff/Admin, CancelReason.HasViolation, auto-cancel preOrder)
    CHECKED_IN --> IN_PROGRESS: REC-05 START (Staff, BarberId NOT NULL; confirms Early Pull-Up)
    CHECKED_IN --> CANCELLED: REC-05 CANCEL_BY_SHOP (Staff/Admin, auto-cancel preOrder)
    IN_PROGRESS --> CANCELLED: REC-05 CANCEL_BY_SHOP Force Majeure (Staff/Admin, Commission=0, auto-cancel preOrder)
```

---

## 2. Actors & Roles

| Actor / Role | Permitted Endpoints (API v2.1) | Scope & Restrictions |
| :--- | :--- | :--- |
| `STAFF` | `REC-01..07`, `HUB-01` | Forced to own `BranchId`. On `REC-05`: permitted `CONFIRM`, `REJECT`, `CHECK_IN`, `ASSIGN_BARBER`, `START`, `UPDATE_SERVICES`, `MARK_LOUNGE_SERVED`, `UPDATE_PREORDER`, `RESCHEDULE_BY_SHOP`, `NO_SHOW`, `CANCEL_BY_SHOP` (forbidden from `UPDATE_NOTE`). On `REC-07`: `SAVE_HANDOVER`, `ACK_HANDOVER` (forbidden from `PAUSE_WALKIN`). |
| `BRANCH_MANAGER` (`BM`) | `REC-01..03`, `REC-06`, `REC-07`, `HUB-01` | Forced to own `BranchId`. Read-only oversight on bookings/customers (including `BarberNote` history); full `REC-07` (`PAUSE_WALKIN`, `SAVE_HANDOVER`, `ACK_HANDOVER`). Forbidden on `REC-04`/`REC-05`. |
| `BARBER` | `REC-01` (barber schedule), `REC-03` (own bookings), `REC-05` (`UPDATE_NOTE` only), `HUB-01` | Forced to own `BranchId` & `BarberId`. Views own schedule (`REC-01` with `chemicalSafetyAlert`) and own detail (`REC-03`). Edits `BarberNote` via `REC-05 (UPDATE_NOTE)` ONLY while `IN_PROGRESS` or `<= 24h` after `CompletedAt`. |
| `ADMIN` | `REC-01..03`, `REC-05` (`CONFIRM`, `REJECT`, `RESCHEDULE_BY_SHOP`, `NO_SHOW`, `CANCEL_BY_SHOP`), `REC-06`, `REC-07` (`PAUSE_WALKIN`), `ADM-17..18`, `HUB-01` | Cross-branch read/override (selectable `branchId`). Exclusive access to chain-wide violations (`ADM-17..18`). |

---

## 3. Functional Requirements (EARS Notation)

### 3.1. Role-Based Board / Barber Schedule, Search, Detail, Walk-in & Branch Ops (`REC-01..04`, `REC-06..07`)
- **REQ-001 (Event-driven — `REC-01`):** WHEN `BARBER`, `STAFF`, `BM`, or `ADMIN` calls `GET /api/v1/console/board` (`REC-01`), the system SHALL query using **`AsNoTracking()` + explicit DTO projection** leveraging Composite Index `(BranchId, StartAt, Status)` and dispatch by role:
  - **WHERE `Role IN ('STAFF', 'BRANCH_MANAGER', 'ADMIN')`** (`?date=YYYY-MM-DD&branchId=...`, forcing `currentUser.BranchId` for `STAFF`/`BM`): return 4 tabs (`pendingConfirmation[]` ordered by `CreatedAt ASC` with `isRegularCustomer` & `isOverdueConfirm > 30m`; `checkedIn[]` ordered by `CheckedInAt ASC`; `inProgress[]`; `confirmed[]` ordered by `StartAt ASC` with `isOverdueGrace > 10m/15m`), `hangingCount` (open bookings with `EndAt < NOW`), `barbers[]` (active barbers with busy/free status and `serviceIds[]`), AND V4.3 operational payloads:
    1. **`preOrder` (Lounge Prep Queue §3.8):** attached `Orders` (`PREORDER_PENDING` / `LOUNGE_SERVED`) with items, `prepNote`, `age18Confirmed`, `subtotal` on each booking card.
    2. **`chemicalSafetyAlert` (§3.9):** boolean flag `true` whenever a booking includes any service with `Services.HasChemical == true` AND customer has non-empty `AllergyTags` or `AllergyNote`, accompanied by `allergyTags` and `allergyNote`.
    3. **`earlyPullUpSuggestions[]` (§3.10):** for each currently free working barber, suggest the highest-priority `CHECKED_IN` booking whose services match `BarberServices` (prioritizing bookings explicitly requesting that barber, then longest `CheckedInAt` wait). Pure read-only suggestion — **NEVER auto-mutates booking status**.
    4. **`walkInPaused` (§3.11):** boolean `Branches.WalkInPausedDate == Today`.
    5. **`handoverNote` (§3.12 — UI "Ghi chú ca"):** today's `Branches.HandoverNote` (`HandoverDate == Today`) with `handoverByName`, `handoverAckByName`, `isAcknowledged` (UI renders ACK button only for users other than the note author).
    6. **`pendingConflicts[]` (read-only conflict preview):** for each `PENDING_CONFIRMATION` booking, returns `locked[]` (overlapping hard-locked bookings on same barber), `pendingOthers[]` (overlapping pending bookings), and `freeBarbers[]` (qualified free barbers) to assist reception reassignment.
    7. **Traffic-light customer indicators:** `isRegularCustomer`, `activeViolations90d`, `lastViolationType`.
  - **WHERE `Role == 'BARBER'`** (`?fromDate=YYYY-MM-DD&toDate=YYYY-MM-DD`, defaulting to today): return only bookings assigned to `currentBarberId` ordered by `StartAt ASC` with `BarberNote`, customer regular/new badge, and **`chemicalSafetyAlert` + `allergyTags`/`allergyNote`**.
- **REQ-002 (Event-driven — `REC-02`, `REC-06`):** WHEN `STAFF`, `BM`, or `ADMIN` calls `GET /api/v1/console/bookings` (`REC-02`) or `GET /api/v1/console/customers?q=...` (`REC-06`), enforce branch scope and return paginated bookings or customer profiles including `isRegularCustomer`, `blockedUntilAt`, active violation count, **`allergyTags`, `allergyNote`**, recent bookings, and latest `BarberNote`.
- **REQ-003 (Event-driven — `REC-03`):** WHEN `BARBER`, `STAFF`, `BM`, or `ADMIN` calls `GET /api/v1/console/bookings/{bookingId}` (`REC-03`), enforce branch access (and for `BARBER`, require `Booking.BarberId == currentBarberId`) and return `ConsoleBookingDetail` including `barberNote`, `canEditBarberNote`, `customerBarberNoteHistory[]` (`3–5` most recent `COMPLETED` bookings chain-wide where `BarberNote IS NOT NULL`), **`preOrder`**, and **`chemicalSafetyAlert` / `allergyTags` / `allergyNote`**.
- **REQ-004 (Unwanted — `REC-03`):** IF a `BARBER` calls `REC-03` for another barber's or unassigned booking, or any branch-scoped role accesses another branch, THEN return HTTP `403` (`FORBIDDEN` / `BRANCH_ACCESS_DENIED`).
- **REQ-005 (Event-driven — `REC-04`):** WHEN `STAFF` calls `POST /api/v1/console/bookings` (`REC-04`) with `fullName`, `mobilePhone`, `serviceIds[]`, optional `barberId`, and `startImmediately`, verify inside 1 DB Transaction that: branch is active, not closed today (`BranchClosures` range `ClosureDate <= Today <= ClosureEndDate`), AND **`Branches.WalkInPausedDate != Today`** (§3.11); resolve/create `Customers` (`UserId = NULL`, allowing blocked customers); exempt from `MIN_BOOKING_LEAD_MINS` and open-booking caps; verify `BarberServices` and no active barber overlap; create `Bookings (BookingSource = 'WALK_IN')` in `IN_PROGRESS` (`barberId != NULL`) or `CHECKED_IN`, snapshot `BookingServices`, commit, and broadcast `ReceptionBoardChanged` (+ `BarberAssigned`) via `HUB-01`.
- **REQ-006 (Unwanted — `REC-04`):** IF `REC-04` is called by non-`STAFF`, `Branches.WalkInPausedDate == Today`, `startImmediately == true` with `barberId == NULL`, closed date, unqualified/busy barber, or empty `serviceIds`, THEN return HTTP `403` (`FORBIDDEN`), `400` (`BARBER_REQUIRED_FOR_START` / `BRANCH_CLOSED` / `BARBER_SKILL_MISMATCH` / `VALIDATION_ERROR`), or `409` (`WALKIN_PAUSED` / `BARBER_BUSY`).
- **REQ-007 (Event-driven — `REC-07` Branch Ops):** WHEN `STAFF`, `BM`, or `ADMIN` calls `PATCH /api/v1/console/branch-ops` (`REC-07`), enforce per-action RBAC and branch scope:
  1. **`PAUSE_WALKIN`** (`BM`, `ADMIN`): accept `paused` (`bool`) and optional `branchId` (`ADMIN` only); set `Branches.WalkInPausedDate = paused ? DateOnly.FromDateTime(DateTime.Now) : null`; broadcast `ReceptionBoardChanged`.
  2. **`SAVE_HANDOVER`** (`STAFF`, `BM`): require non-empty `handoverNote` (`<= 500` chars); set `Branches.HandoverNote`, `HandoverDate = Today`, `HandoverByUserId = currentUser.UserId`, `HandoverAckByUserId = NULL`; broadcast `ReceptionBoardChanged`.
  3. **`ACK_HANDOVER`** (`STAFF`, `BM`): verify today's `HandoverNote` exists (`HandoverDate == Today`); set `Branches.HandoverAckByUserId = currentUser.UserId`; broadcast `ReceptionBoardChanged`.
- **REQ-008 (Unwanted — `REC-07`):** IF `REC-07` receives unknown `action`, unauthorized role for the action (e.g., `STAFF` calling `PAUSE_WALKIN`, `ADMIN` calling `SAVE_HANDOVER`), blank/`> 500` `handoverNote`, or `ACK_HANDOVER` when no handover exists for today, THEN return HTTP `400` (`VALIDATION_ERROR`), `403` (`FORBIDDEN` / `BRANCH_ACCESS_DENIED`), or `409` (`NO_HANDOVER_TODAY`).

### 3.2. Unified Transactional Booking Mutation (`REC-05` — 12 Discriminated Actions)
- **REQ-009 (Event-driven):** WHEN `BARBER`, `STAFF`, or `ADMIN` calls `PATCH /api/v1/console/bookings/{bookingId}` (`REC-05`), the Service SHALL enforce **per-action RBAC** and branch access inside 1 DB Transaction before executing:
  1. **`CONFIRM`** (`STAFF`, `ADMIN`): `PENDING_CONFIRMATION -> CONFIRMED` (`ConfirmedAt = NOW`, re-check `BarberServices`/overlap/capacity via `SlotCalculator`), broadcast `ReceptionBoardChanged` (+ `BarberAssigned`).
  2. **`REJECT`** (`STAFF`, `ADMIN`): `PENDING_CONFIRMATION -> CANCELLED` (`HasViolation = 0`) + **auto-cancel attached `Orders` pre-order (`Status = 'CANCELLED'`, 0 stock deduct)**, broadcast `ReceptionBoardChanged`.
  3. **`CHECK_IN`** (`STAFF`): `CONFIRMED -> CHECKED_IN` (requires `StartAt.Date == TODAY` else `409 CHECKIN_WRONG_DATE`, and `StartAt - NOW <= 60m` or free barber), broadcast `ReceptionBoardChanged`.
  4. **`ASSIGN_BARBER`** (`STAFF`): update `BarberId` on `CONFIRMED`/`CHECKED_IN`/`IN_PROGRESS` (`BarberServices` & overlap check), insert `Notifications`, broadcast `ReceptionBoardChanged` + `BarberAssigned`.
  5. **`START`** (`STAFF`): `CHECKED_IN -> IN_PROGRESS` (requires `StartAt.Date == TODAY` else `409 START_WRONG_DATE`, mandatory `barberId != NULL`, `BarberServices` & free check; also confirms human-in-the-loop Early Pull-Up), notify barber & broadcast `ReceptionBoardChanged` + `BarberAssigned`.
  6. **`UPDATE_SERVICES`** (`STAFF`): replace `BookingServices` on `CHECKED_IN`/`IN_PROGRESS`, recalculate `TotalDurationMinutes`/`EndAt`/`Subtotal`/`FinalAmount`, broadcast `ReceptionBoardChanged`.
  7. **`MARK_LOUNGE_SERVED`** (`STAFF`): verify booking has attached `Orders` with `Status == 'PREORDER_PENDING'` (and booking `Status IN ('CHECKED_IN', 'IN_PROGRESS')`); set `Orders.Status = 'LOUNGE_SERVED'`; broadcast `ReceptionBoardChanged`.
  8. **`UPDATE_PREORDER`** (`STAFF`): verify booking (`Status IN ('CONFIRMED', 'CHECKED_IN', 'IN_PROGRESS')`) has attached `Orders` with `Status IN ('PREORDER_PENDING', 'LOUNGE_SERVED')`; accept updated `items[{ productId, quantity }]` (only reducing/removing existing items or removing out-of-stock items before payment); if resulting items list is empty, set `Orders.Status = 'CANCELLED'`, else update `OrderItems` and recalculate `Orders.Subtotal`/`FinalAmount` (0 stock deduction until payment); broadcast `ReceptionBoardChanged`.
  9. **`RESCHEDULE_BY_SHOP`** (`STAFF`, `ADMIN`): `PENDING_CONFIRMATION`/`CONFIRMED`, mandatory `rescheduleReason`, exempt from 120m & 2x caps (`409 CAPACITY_WARNING` unless `forceCapacityOverride == true`), `0` violations, preserve attached `preOrder`.
  10. **`NO_SHOW`** (`STAFF`, `ADMIN`): `CONFIRMED -> NO_SHOW` (requires `StartAt.Date <= TODAY` else `409 NOSHOW_FUTURE_DATE`), insert `Violations(ViolationType = 'NO_SHOW')` (UPPER_SNAKE_CASE matching `CK_Violations_Type`, **no automatic lockout**), **auto-cancel attached `Orders` pre-order (`Status = 'CANCELLED'`, 0 stock deduct)**, return suggested `CHECKED_IN` walk-in candidates.
  11. **`CANCEL_BY_SHOP`** (`STAFF`, `ADMIN`): `CONFIRMED`/`CHECKED_IN`/`IN_PROGRESS -> CANCELLED`, mandatory `cancelReasonId`, `CommissionAmount = 0`, apply `CancelReasons.HasViolation` (recording `LATE_CANCEL` in UPPER_SNAKE_CASE, no auto-lockout), **auto-cancel attached `Orders` pre-order (`Status = 'CANCELLED'`, 0 stock deduct)**.
  12. **`UPDATE_NOTE`** (`BARBER` assigned to booking): `barberNote.Length <= 500`, only while `IN_PROGRESS` or `<= 24h` after `CompletedAt`.
- **REQ-010 (Unwanted):** IF `REC-05` receives unknown `action`, unauthorized role for that `action`, invalid transition, missing mandatory field, `barberNote > 500`, `UPDATE_NOTE > 24h`, `MARK_LOUNGE_SERVED`/`UPDATE_PREORDER` without eligible `preOrder`, THEN roll back and return HTTP `400` (`VALIDATION_ERROR` / `BARBER_REQUIRED_FOR_START` / `BARBER_SKILL_MISMATCH` / `RESCHEDULE_REASON_REQUIRED` / `CANCEL_REASON_REQUIRED`), `403` (`FORBIDDEN` / `BRANCH_ACCESS_DENIED`), `404` (`BOOKING_NOT_FOUND` / `PREORDER_NOT_FOUND`), or `409` (`INVALID_BOOKING_STATUS` / `SLOT_UNAVAILABLE` / `BARBER_BUSY` / `CHECKIN_WRONG_DATE` / `START_WRONG_DATE` / `NOSHOW_FUTURE_DATE` / `CHECKIN_TOO_EARLY` / `CAPACITY_WARNING` / `BARBER_NOTE_LOCKED`).

### 3.3. SignalR Hub & 60-Second Background Cron (`HUB-01`, `MinuteCronWorker`)
- **REQ-011 (Event-driven):** WHEN `BARBER`, `STAFF`, `BM`, or `ADMIN` connects to `/hubs/reception` (`HUB-01`), join `user:{UserId}` and `branch:{BranchId}` (`ADMIN` may invoke `JoinBranch(int branchId)`). `BookingService` (`BOOK-02`, `BOOK-05`) and `ReceptionService` (`REC-04`, `REC-05`, `REC-07`) SHALL push `PendingBookingCreated`, `ReceptionBoardChanged`, and `BarberAssigned` strictly **after DB Transaction commit**.
- **REQ-012 (State-driven):** WHILE `Pbs.Api` is running, `MinuteCronWorker` SHALL execute every `60 seconds` (UTC+7 `DateTime.Now`): auto-unblock expired `BlockedUntilAt <= NOW`, emit 30m-deduplicated `ReceptionAlert` (`PENDING_CONFIRM_OVERDUE > 30m`, `GRACE_PERIOD_EXCEEDED > 10m/15m`), NEVER auto-cancel `CONFIRMED` bookings or auto-insert violations.

### 3.4. Admin Violations, Block Governance & Staff Customer Violation Reports (`REC-08`, `ADM-17..20`)
- **REQ-013 (Event-driven — `ADM-17..18`):** `ADMIN` reads chain-wide violations & blocked customers via `GET /api/v1/admin/violations` (`ADM-17`) and executes `EXCUSE` (recounts 90d window and auto-unblocks if `< BLOCK_VIOLATION_THRESHOLD`) or `SET_BLOCK` (manual block/unblock with reason) inside 1 DB Transaction via `PATCH /api/v1/admin/violations` (`ADM-18`).
- **REQ-013A (Event-driven — `REC-08`, merged from `plans/261217-staff-report-customer-violation/`):** WHEN `STAFF` or `BRANCH_MANAGER` calls `POST /api/v1/console/customer-reports` (`REC-08`) with `{ customerId, reasonCode: ABUSIVE|FAKE_INFO|SPAM_BOOKING|OTHER, note (1..500), bookingId? }`, the system SHALL force `BranchId = currentUser.BranchId`, validate `customerId` (and optional `bookingId` belonging to that customer & branch), enforce filtered unique pending guard (`409 REPORT_ALREADY_PENDING` if same reporter already has a `PENDING` report for that customer), insert `CustomerReports(Status = 'PENDING')`, and send `Notifications(Type = 'CUSTOMER_REPORT')` to all active `ADMIN` users without creating a `Violations` row or blocking the customer.
- **REQ-013B (Event-driven — `ADM-19..20`):** WHEN `ADMIN` calls `GET /api/v1/admin/customer-reports?status=PENDING|APPROVED|REJECTED|ALL&branchId=` (`ADM-19`), return up to 300 reports newest-first with customer info, 90d active violation count, `blockedUntilAt`, branch, reporter, booking code, and `pendingCount`. WHEN `ADMIN` calls `PATCH /api/v1/admin/customer-reports/{reportId}` (`ADM-20`) on a `PENDING` report inside 1 DB Transaction:
  - `decision == "APPROVE"`: insert 1 `Violations(ViolationType = 'STAFF_REPORT')`, link `CustomerReports.ViolationId`, optionally update `Customers.BlockedUntilAt = max(current, NOW + blockDays)` if `blockDays` (`1..365`) is provided, set `Status = 'APPROVED'`, and notify reporter (`CUSTOMER_REPORT_REVIEWED`).
  - `decision == "REJECT"`: require non-empty `reviewNote` (`400 REVIEW_NOTE_REQUIRED`), set `Status = 'REJECTED'`, and notify reporter (`CUSTOMER_REPORT_REVIEWED`).
- **REQ-013C (Unwanted — `REC-08`, `ADM-19..20`):** IF `BARBER` or `ADMIN` calls `REC-08` (`403`), duplicate pending report exists (`409 REPORT_ALREADY_PENDING`), `ADM-20` targets a non-`PENDING` report (`409 REPORT_NOT_PENDING`) or missing report (`404 REPORT_NOT_FOUND`) or `REJECT` omits `reviewNote` (`400 REVIEW_NOTE_REQUIRED`), THEN reject without mutating state.

### 3.5. Frontend Console Screens (`pbs-fe`)
- **REQ-014 (Ubiquitous):** `pbs-fe` SHALL implement `useSignalRReception.ts` (`HUB-01`), `reception.api.ts` (`// API_ID: REC-01..08`), `admin.api.ts` (`// API_ID: ADM-17..20`), `/console/reception` (4-tab board, `pendingConflicts[]` indicators, Lounge Prep Queue, red `Chemical Safety Alert`, Early Pull-Up, `Pause Walk-in`, *"Ghi chú ca"* banner with ACK only for non-author, bell chime + mute), `/console/customers` & `/console/bookings/:id` (with **"Báo cáo vi phạm"** modal calling `REC-08` for `STAFF`/`BM`), `/console/barber/today` & `/console/barber/calendar`, and `/console/admin/violations` (snake_case violation labels + tab **"Báo cáo từ nhân viên (n)"** calling `ADM-19..20`, default 30 blockDays on UI).

---

## 4. Non-Functional Requirements (Measurable)

- **NFR-001 (Query Performance):** `REC-01` MUST use `AsNoTracking()` + DTO projection over Composite Index `(BranchId, StartAt, Status)` and complete in `< 150ms` p95; responses support Gzip/Brotli compression.
- **NFR-002 (Realtime & Transaction Hygiene):** SignalR events (`HUB-01`) fire strictly after DB Transaction commit (`< 500ms` delivery).
- **NFR-003 (Concurrency & Per-Action RBAC):** `REC-04`, `REC-05`, `REC-07`, and `ADM-18` enforce explicit per-action RBAC and DB Transactions; `IN_PROGRESS` always satisfies `BarberId IS NOT NULL`.
- **NFR-004 (Security, Whitelist & Ponytail):** Cross-branch requests by `STAFF`/`BM`/`BARBER` return `403 BRANCH_ACCESS_DENIED`; `0` unregistered routes beyond **9 REST + 1 Hub** in Phase 4; every source file stays ~400 lines with zero unnecessary abstractions.

---

## 5. Data & API Contract Summary (API v2.1.0)

- **Database Tables Used (29-Table V4.3 Schema — 0 New Tables):** `Branches` (`WalkInPausedDate`, `HandoverNote`, `HandoverDate`, `HandoverByUserId`, `HandoverAckByUserId`), `BranchClosures`, `Bookings` (`ChemicalAlertAck`), `BookingServices`, `Orders`, `OrderItems`, `Customers` (`AllergyTags`, `AllergyNote`), `Barbers`, `BarberServices`, `Services` (`HasChemical`), `Users`, `Shifts`, `WorkSchedules`, `CancelReasons`, `Violations`, `Notifications`, `PolicySettings`.
- **Registered Endpoints (9 REST + 1 Hub):**
  - `REC-01` `GET /api/v1/console/board` (`BARBER`, `STAFF`, `BM`, `ADMIN`)
  - `REC-02` `GET /api/v1/console/bookings` (`STAFF`, `BM`, `ADMIN`)
  - `REC-03` `GET /api/v1/console/bookings/{bookingId}` (`BARBER`, `STAFF`, `BM`, `ADMIN`)
  - `REC-04` `POST /api/v1/console/bookings` (`STAFF` — Walk-in; blocked when `WalkInPausedDate == Today`)
  - `REC-05` `PATCH /api/v1/console/bookings/{bookingId}` (`BARBER`, `STAFF`, `ADMIN` — 12 actions with per-action RBAC)
  - `REC-06` `GET /api/v1/console/customers` (`STAFF`, `BM`, `ADMIN`)
  - `REC-07` `PATCH /api/v1/console/branch-ops` (`STAFF`, `BM`, `ADMIN` — `PAUSE_WALKIN`, `SAVE_HANDOVER`, `ACK_HANDOVER`)
  - `ADM-17` `GET /api/v1/admin/violations` (`ADMIN`)
  - `ADM-18` `PATCH /api/v1/admin/violations` (`ADMIN` — `EXCUSE` | `SET_BLOCK`)
  - `HUB-01` `/hubs/reception` (`STAFF`, `BM`, `BARBER`, `ADMIN`)

---

## 6. Error Handling Contract

| HTTP | Error Code | Trigger |
| :--- | :--- | :--- |
| `400` | `VALIDATION_ERROR`, `BARBER_REQUIRED_FOR_START`, `BARBER_SKILL_MISMATCH`, `BRANCH_CLOSED`, `RESCHEDULE_REASON_REQUIRED`, `CANCEL_REASON_REQUIRED` | Unknown `action`, missing barber/reason, skill mismatch, `barberNote`/`handoverNote > 500`, closed date. |
| `401` | `UNAUTHORIZED` | Missing/invalid JWT on REST or `/hubs/reception`. |
| `403` | `FORBIDDEN`, `BRANCH_ACCESS_DENIED` | Role not permitted for specific `REC-05`/`REC-07` action, cross-branch access, `BARBER` accessing another barber's booking. |
| `404` | `BOOKING_NOT_FOUND`, `PREORDER_NOT_FOUND`, `CUSTOMER_NOT_FOUND`, `VIOLATION_NOT_FOUND`, `BARBER_NOT_FOUND` | Missing target entity or missing attached pre-order. |
| `409` | `INVALID_BOOKING_STATUS`, `SLOT_UNAVAILABLE`, `BARBER_BUSY`, `CHECKIN_TOO_EARLY`, `CAPACITY_WARNING`, `BARBER_NOTE_LOCKED`, `ALREADY_EXCUSED`, `WALKIN_PAUSED`, `NO_HANDOVER_TODAY` | Invalid state transition, paused walk-in, missing handover for ack, 24h note lock, conflict. |

---

## 7. Acceptance Criteria (BDD)

- **AC-01 (`REC-05` Lounge Prep Queue & Pre-order Auto-Cancel):**
  - *Given* a `CHECKED_IN` booking with an attached `PREORDER_PENDING` Lounge order, *When* `STAFF` calls `REC-05 (MARK_LOUNGE_SERVED)`, *Then* `Orders.Status = 'LOUNGE_SERVED'`; *When* `STAFF` calls `REC-05 (UPDATE_PREORDER)` removing an out-of-stock item, *Then* `Orders.Subtotal`/`FinalAmount` recalculate with `0` stock deduction; *When* `REJECT`/`NO_SHOW`/`CANCEL_BY_SHOP` runs on a booking with a pre-order, *Then* `Orders.Status = 'CANCELLED'` automatically.
- **AC-02 (`REC-07` Pause Walk-in & `REC-04` Block + Shift Handover):**
  - *Given* `BM` calls `REC-07 (PAUSE_WALKIN, paused: true)`, *Then* `REC-01` returns `walkInPaused = true` and `REC-04` returns `409 WALKIN_PAUSED` (`STAFF` calling `PAUSE_WALKIN` gets `403 FORBIDDEN`); *When* `STAFF` calls `REC-07 (SAVE_HANDOVER)` and next-shift `STAFF` calls `REC-07 (ACK_HANDOVER)`, *Then* `REC-01` surfaces the handover note with `isAcknowledged = true`.
- **AC-03 (`REC-01`/`REC-03`/`REC-06` Chemical Safety Alert & Early Pull-Up):**
  - *Given* a booking with a `HasChemical = 1` service for a customer with `AllergyTags = "Thuốc uốn"`, *When* `REC-01`, `REC-03`, or `REC-06` is called, *Then* `chemicalSafetyAlert = true` with `allergyTags`/`allergyNote` is returned; *When* a barber is free and a compatible `CHECKED_IN` customer is waiting, *Then* `REC-01` returns `earlyPullUpSuggestions[]` without changing `Bookings.Status` until `STAFF` calls `REC-05 (START)`.
- **AC-04 (`REC-05` Per-Action RBAC, `BarberNote` 24h Lock, `ADM-18`, `MinuteCronWorker`):**
  - All 12 `REC-05` actions enforce exact role checks; `UPDATE_NOTE` enforces `<= 24h` post-`CompletedAt`; `ADM-18 (EXCUSE)` recalculates 90d window & auto-unblocks; `MinuteCronWorker` auto-unblocks expired locks and emits `ReceptionAlert` without auto-cancelling `CONFIRMED` bookings.

---

## 8. Out of Scope

- Payment collection (`Cash`/`PayOS`), combined Booking+PreOrder checkout & stock deduction (`PAY-01..04`, `INV-01..03` — Phase 5).
- Weekly shift registration/publish, shift swaps, leave requests, blog & notifications (`HR-01..08`, `CNT-01..04`, `CNT-06..07` — Phase 6).
- Reports & Barber Leaderboard (`RPT-01..02` — Phase 7).

---

## Changelog

### v2.2.0 (2026-12-17)
- **Merged `plans/261217-staff-report-customer-violation/` & Codebase Sync (`API_REGISTRY.md` `v2.4.0`):**
  - Fixed `Violations.ViolationType` to `UPPER_SNAKE_CASE` (`NO_SHOW`, `LATE_CANCEL`, `ABUSE_CANCEL`, `STAFF_REPORT`) in `ReceptionService.cs` & `AdminViolationsPage.tsx`; removed auto-lockout on `NO_SHOW`/`CANCEL_BY_SHOP`.
  - Added `REC-08` (`POST /api/v1/console/customer-reports`) for `STAFF`/`BM` and `ADM-19..20` (`GET/PATCH /api/v1/admin/customer-reports`) for `ADMIN` (`CustomerReports` table, `Notifications` `CUSTOMER_REPORT`/`CUSTOMER_REPORT_REVIEWED`, `Phase8CustomerReportTests.cs` 6 tests).
  - Added `pendingConflicts[]` & traffic-light customer badges on `REC-01`; renamed handover UI to *"Ghi chú ca"* with non-author ACK guard.

### v2.1.0 (2026-12-13)
- **V4.3 / API v2.1 Alignment:** Added `REC-07` (`PATCH /api/v1/console/branch-ops` with `PAUSE_WALKIN`, `SAVE_HANDOVER`, `ACK_HANDOVER`) and blocked `REC-04` when `Branches.WalkInPausedDate == Today`.
- **Lounge, Chemical Safety & Early Pull-Up:** Extended `REC-01`/`REC-03` with `preOrder`, `chemicalSafetyAlert` (`allergyTags`/`allergyNote`), `earlyPullUpSuggestions`, `walkInPaused`, `handoverNote`; added `MARK_LOUNGE_SERVED` & `UPDATE_PREORDER` to `REC-05` (12 actions total); auto-cancelled attached `preOrder` on `REJECT`/`NO_SHOW`/`CANCEL_BY_SHOP`; included `allergyTags`/`allergyNote` on `REC-06`.

### v2.0.0 (2026-12-10)
- Consolidated Phase 4 to `REC-01..06`, `ADM-17..18`, `HUB-01`.

### v1.0.0 (2026-12-09)
- Initial Phase 4 specification (`REC-01..16`, `HUB-01`, `ADM-25..27`).

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-005-reception-barber-realtime/SPEC.md` (`v2.2.0` — Merged `plans/261217-staff-report-customer-violation/`, `REC-01..08`, `ADM-17..20`, `pendingConflicts[]`, UPPER_SNAKE_CASE violations)
- Recommendation: Human Director approve and lock `SPEC.md` `v2.2.0` along with `PLAN.md` & `TASKS.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/Reception/`, `Features/Admin/AdminViolation*`, `pbs-be/Pbs.Tests/Phase8CustomerReportTests.cs`, `plans/261217-staff-report-customer-violation/plan.md`.
- Required human decision: Approve `SPEC.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (REC-01..08, ADM-17..20, HUB-01, ghép plan báo cáo khách vi phạm STAFF_REPORT).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: SPEC đã khóa APPROVED & LOCKED; dùng làm nguồn sự thật duy nhất cho PLAN/TASKS và kiểm định.
