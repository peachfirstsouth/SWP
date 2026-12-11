# SPEC.md — `feat-007-rosters-leaves-blog` (Phase 6: Weekly Rosters, Cross-Shift Swaps, Attendance, Leaves with Capacity Guard, 2-Step Blog & Notifications)

> **Feature Slug:** `feat-007-rosters-leaves-blog`
> **Version:** `2.2.0` (SemVer — Minor Feature Expansion: added `HR-09..11` staff & manager attendance, `SHIFT_ATTENDED` swap guard, `AttendancePage.tsx`)
> **Status:** `DRAFT`
> **Spec Depth:** `Formal` (All 8 mandatory sections + State Diagrams — `HR-01..11`, `CNT-01..04`, `CNT-06..07` [17 REST endpoints], shift attendance & `ManagerAttendances`, 3-step shift swap, capacity-guarded leaves, 2-step blog + cache eviction, notifications)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Context Reference:** `.sdd/features/feat-007-rosters-leaves-blog/CONTEXT.md` (`DRAFT — PENDING HUMAN REVIEW`)
> **Single Source of Truth:** `docs/BUSINESS_SPEC_V4.3.md`, `docs/API_REGISTRY.md` (`v2.4.0` — `HR-01..11`, `CNT-01..04`, `CNT-06..07`), `pbs-be/sql/07_attendance_simple.sql`, `08_manager_attendance.sql`, `11_shift_swap_nullable_schedules.sql`

---

## 1. Context & Goal

### 1.1. Objective
Implement Phase 6 under the **API v2.1.0 contract (V4.3)** and **Ponytail lite-code maintainability** (~400 lines/file, smallest complete change, zero unnecessary wrappers/abstractions, explicit validation & error handling, 1 focused test per non-trivial rule) across `pbs-be/Pbs.Api` (`Features/Rosters/`, `Features/Leaves/`, `Features/Blog/`, `Features/Notifications/`) and `pbs-fe` (`/console/my-shifts`, `/console/rosters`, `/console/my-leaves`, `/console/leaves`, `/console/blog/write`, `/console/blog/approval`, `/console/notifications`) covering **`HR-01..08`**, **`CNT-01..04`**, and **`CNT-06..07`** (14 consolidated REST endpoints).

### 1.2. State Diagrams (API v2.1.0)
```mermaid
stateDiagram-v2
    [*] --> OPEN: BM/Admin Create Weekly Roster (HR-02)
    OPEN --> OPEN: Barber/Staff Register Shifts before Deadline (HR-03 action=REGISTER)
    OPEN --> PUBLISHED: BM/Admin Publish to WorkSchedules (HR-03 action=PUBLISH, locked)
```
```mermaid
stateDiagram-v2
    [*] --> PENDING_PEER: Requester Creates Shift Swap (HR-07)
    PENDING_PEER --> PENDING_MANAGER: Target Peer Accepts (HR-08 action=PEER_ACCEPT)
    PENDING_PEER --> REJECTED: Target Peer Rejects (HR-08 action=PEER_REJECT)
    PENDING_PEER --> CANCELLED: Requester Cancels (HR-08 action=CANCEL)
    PENDING_MANAGER --> CANCELLED: Requester Cancels (HR-08 action=CANCEL)
    PENDING_MANAGER --> APPROVED: BM/Admin Approves & Swaps WorkSchedules in DB Tx (HR-08 action=MANAGER_APPROVE)
    PENDING_MANAGER --> REJECTED: BM/Admin Rejects (HR-08 action=MANAGER_REJECT)
```
```mermaid
stateDiagram-v2
    [*] --> PENDING: Barber/Staff Submit Leave (HR-05)
    PENDING --> WITHDRAWN: Requester Withdraws (HR-06 action=WITHDRAW)
    PENDING --> APPROVED: BM/Admin Approve after Assigned-Booking & Capacity Check (HR-06 action=REVIEW)
    PENDING --> REJECTED: BM/Admin Reject with Mandatory Note (HR-06 action=REVIEW)
```
```mermaid
stateDiagram-v2
    [*] --> DRAFT: Save Draft (CNT-02)
    DRAFT --> PENDING: Submit for Review (CNT-02 / CNT-03 action=UPDATE)
    PENDING --> PUBLISHED: Admin Approve (CNT-03 action=REVIEW -> Evict CAT-05..06 Cache)
    PENDING --> REJECTED: Admin Reject with Mandatory Reason (CNT-03 action=REVIEW)
    REJECTED --> PENDING: Author Edits & Resubmits (CNT-03 action=UPDATE)
```

---

## 2. Actors & Roles

| Role | Permitted Endpoints | Scope & Restrictions |
| :--- | :--- | :--- |
| `Auth` *(All logged-in)* | `HR-01` (`?view=shifts`), `CNT-06`, `CNT-07` | Shifts reference list & own notifications only. |
| `BARBER`, `STAFF` | `HR-01` (`weekly`/`schedules`/`swaps`), `HR-03` (`REGISTER`), `HR-04`, `HR-05`, `HR-06` (`WITHDRAW`), `HR-07`, `HR-08` (`PEER_ACCEPT`/`PEER_REJECT`/`CANCEL`), `CNT-01..02`, `CNT-03` (`UPDATE`), `CNT-04` *(own non-published)*, `CNT-06..07` | Forced to own `BranchId` (`Rosters`/`Swaps`), own/target swaps, own leaves, and own blog posts (`AuthorUserId`). |
| `BRANCH_MANAGER` (`BM`) | `HR-01` (`shifts`/`weekly`/`schedules`/`swaps`), `HR-02`, `HR-03` (`PUBLISH`), `HR-04`, `HR-06` (`REVIEW`), `HR-08` (`MANAGER_APPROVE`/`MANAGER_REJECT`), `CNT-06..07` | Forced to own `BranchId`. Opens/publishes rosters, reviews branch leaves & shift swaps. |
| `ADMIN` | `HR-01..02`, `HR-03` (`PUBLISH`), `HR-04`, `HR-06` (`REVIEW`), `HR-08` (`MANAGER_APPROVE`/`MANAGER_REJECT`), `CNT-01..04`, `CNT-06..07` | Cross-branch rosters/leaves/swaps + exclusive `CNT-03` (`REVIEW`) Blog Approval & full `CNT-04` delete. |

---

## 3. Functional Requirements (EARS Notation)

### 3.1. Weekly Rosters & Shift Swaps (`HR-01`..`HR-03`, `HR-07`..`HR-08`)
- **REQ-001 (Event-driven — `HR-01` Unified Read):** WHEN an authorized user calls `GET /api/v1/hr/rosters` (`HR-01`) with `?view=`, the system SHALL return read-only (`AsNoTracking()`) data by view:
  - `view=shifts` (any `Auth`): active `Shifts` list.
  - `view=weekly` (`BARBER`, `STAFF`, `BM`, `ADMIN`): branch-scoped `WeeklyRosters` with `RosterRequirements` and `ShiftRegistrations`.
  - `view=schedules` (`BARBER`, `STAFF`, `BM`, `ADMIN`): official `WorkSchedules` filtered by `[from, to]`, `userId`, and branch scope.
  - `view=swaps` (`BARBER`, `STAFF`, `BM`, `ADMIN`): `ShiftSwapRequests` — `BARBER`/`STAFF` see only swaps where `RequesterUserId == currentUser.UserId` or `TargetUserId == currentUser.UserId`; `BM` sees own `BranchId`; `ADMIN` sees chain-wide (optional `branchId` filter).
- **REQ-002 (Event-driven — `HR-02` Create Weekly Roster):** WHEN `BM` or `ADMIN` calls `POST /api/v1/hr/rosters` (`HR-02`) with `branchId` (forced for `BM`), `weekStartDate` (must be Monday), `registrationDeadline` (must be strictly before `weekStartDate 00:00:00`, else `400 VALIDATION_ERROR`), `minShiftsPerStaff >= 0`, and optional `requirements[]`, the system SHALL reject duplicate `(BranchId, WeekStartDate)` (`409 ROSTER_EXISTS`), insert `WeeklyRosters (Status = 'OPEN')` + `RosterRequirements[]`, and return the created roster.
- **REQ-003 (Event-driven — `HR-03` `action = REGISTER`):** WHEN `BARBER` or `STAFF` calls `PATCH /api/v1/hr/rosters/{rosterId}` (`HR-03`) with `{ action: "REGISTER", items: [{ workDate, shiftId }] }`, the system SHALL verify roster belongs to caller's branch, `Status == 'OPEN'`, `NOW <= RegistrationDeadline`, all dates fall within `[WeekStartDate, WeekStartDate + 6]` and do not fall within any `BranchClosures` range (`ClosureDate <= workDate <= ClosureEndDate`), and all `shiftId`s are active; then replace caller's `ShiftRegistrations` for that `rosterId` inside 1 DB Transaction.
- **REQ-004 (Event-driven — `HR-03` `action = PUBLISH`):** WHEN `BM` or `ADMIN` calls `PATCH /api/v1/hr/rosters/{rosterId}` (`HR-03`) with `{ action: "PUBLISH", assignments: [{ userId, workDate, shiftId }], confirmUnderMin }`, the system SHALL verify `Status == 'OPEN'`, branch access, all users are active `BARBER`/`STAFF` in that branch, no assignment falls within a `BranchClosures` range (`ClosureDate <= workDate <= ClosureEndDate`), lunch break is preserved, and no user has duplicate `(WorkDate, ShiftId)`. IF any active branch `BARBER`/`STAFF` has fewer assigned shifts than `MinShiftsPerStaff` AND `!confirmUnderMin`, THEN return HTTP `409` (`ROSTER_UNDER_MIN_SHIFTS`) listing those staff. Otherwise, inside 1 DB Transaction, write `WorkSchedules`, set `WeeklyRosters.Status = 'PUBLISHED'`, `PublishedByUserId`, `PublishedAt = NOW`, and insert `Notifications` for assigned staff.
- **REQ-005 (Unwanted — `HR-03` Guards):** IF `HR-03` receives an unauthorized `action` for the caller's role, is called after `RegistrationDeadline` (`REGISTER`), targets a `PUBLISHED` roster, or references a closed date, THEN return HTTP `400` (`BRANCH_CLOSED` / `VALIDATION_ERROR`), `403` (`FORBIDDEN` / `FORBIDDEN_BRANCH`), or `409` (`ROSTER_LOCKED` / `REGISTRATION_DEADLINE_PASSED`).
- **REQ-015 (Event-driven — `HR-07` Create Cross-Shift Swap):** WHEN `BARBER` or `STAFF` calls `POST /api/v1/hr/shift-swaps` (`HR-07`) with `requesterScheduleId`, `targetScheduleId`, and mandatory `reason`, the system SHALL verify:
  1. Both `WorkSchedules` exist, belong to `PUBLISHED` rosters, are in the future (`WorkDate >= Today`), and belong to the **same `BranchId`** (matching `currentUser.BranchId`).
  2. `requesterSchedule.UserId == currentUser.UserId`, `targetSchedule.UserId != currentUser.UserId`, and both users share the **exact same `Role`** (`BARBER ↔ BARBER` or `STAFF ↔ STAFF`).
  3. Neither schedule already has an active (`PENDING_PEER` / `PENDING_MANAGER`) swap request (`409 SWAP_ALREADY_PENDING`).
  4. Insert `ShiftSwapRequests (Status = 'PENDING_PEER')` and insert a `Notifications` row for `TargetUserId`.
- **REQ-016 (Event-driven — `HR-08` Process Shift Swap):** WHEN an authorized user calls `PATCH /api/v1/hr/shift-swaps/{swapId}` (`HR-08`) with `action` (`PEER_ACCEPT`, `PEER_REJECT`, `CANCEL`, `MANAGER_APPROVE`, `MANAGER_REJECT`) and optional `reviewNote`, the system SHALL enforce strict role & state transitions:
  - `PEER_ACCEPT` (`TargetUserId` only, `Status == 'PENDING_PEER'`): set `Status = 'PENDING_MANAGER'`, `PeerRespondedAt = NOW`, and notify branch `BM` + `RequesterUserId`.
  - `PEER_REJECT` (`TargetUserId` only, `Status == 'PENDING_PEER'`): set `Status = 'REJECTED'`, `PeerRespondedAt = NOW`, `ReviewNote`, and notify `RequesterUserId`.
  - `CANCEL` (`RequesterUserId` only, `Status IN ('PENDING_PEER', 'PENDING_MANAGER')`): set `Status = 'CANCELLED'` and notify `TargetUserId`.
  - `MANAGER_REJECT` (`BM` of same `BranchId` or `ADMIN`, `Status == 'PENDING_MANAGER'`): require non-empty `reviewNote` (`400 REJECT_REASON_REQUIRED`), set `Status = 'REJECTED'`, `ReviewedByUserId`, `ReviewedAt = NOW`, and notify both requester and target.
  - `MANAGER_APPROVE` (`BM` of same `BranchId` or `ADMIN`, `Status == 'PENDING_MANAGER'`): inside **1 DB Transaction**, re-verify both `WorkSchedules` still exist and validate all 3 safety guards:
    1. **No shift overlap:** Neither user would hold overlapping shifts (or duplicate `(UserId, WorkDate, ShiftId)`) after the swap (`409 SWAP_SHIFT_OVERLAP`).
    2. **Lunch break preserved:** Swapping does not violate the branch/shift lunch break rule for either user on the swapped dates (`409 SWAP_LUNCH_BREAK_VIOLATION`).
    3. **No assigned `BarberId` bookings:** For `BARBER` swaps, neither user has any open booking (`PENDING_CONFIRMATION`/`CONFIRMED`/`CHECKED_IN`/`IN_PROGRESS`) with `BarberId == userId` falling inside the shift time window being given away (`409 SWAP_BARBER_HAS_ASSIGNED_BOOKINGS`).
    - If all guards pass: swap `UserId` across both `WorkSchedules` rows atomically, set `ShiftSwapRequests.Status = 'APPROVED'`, `ReviewedByUserId`, `ReviewedAt = NOW`, and insert `Notifications` for both `RequesterUserId` and `TargetUserId`.

- **REQ-017 (Event-driven — `HR-09` Shift Attendance):** WHEN `BRANCH_MANAGER` calls `PATCH /api/v1/hr/attendance/{scheduleId}` (`HR-09`) with `{ present: true | false }`, the system SHALL verify the `WorkSchedules` row belongs to `currentUser.BranchId` and `WorkDate == TODAY`, then set `AttendedAt = NOW`, `AttendedByUserId = currentUser.UserId` (or clear both when `present == false`). `ADMIN` is read-only (`403` on write). `HR-01?view=schedules` SHALL include `attendedAt` and `attendedByName`. Attended shifts (`AttendedAt != NULL`) SHALL be blocked from shift swaps (`409 SHIFT_ATTENDED`).
- **REQ-018 (Event-driven — `HR-10..11` Manager Attendance):** WHEN `BM` or `ADMIN` calls `GET /api/v1/hr/attendance/managers?date=&branchId=` (`HR-10`), return `ManagerAttendances` rows (forcing `BM` to own branch). WHEN `BM` calls `PATCH /api/v1/hr/attendance/managers` (`HR-11`) with `{ present: true | false }`, upsert or delete today's `ManagerAttendances` row for `currentUser.UserId` (`ADMIN` read-only, no `userId` parameter accepted).

### 3.2. Leave Requests & Capacity Guard (`HR-04`..`HR-06`)
- **REQ-006 (Event-driven — `HR-04` List Leaves):** WHEN `BARBER`, `STAFF`, `BM`, or `ADMIN` calls `GET /api/v1/hr/leaves` (`HR-04`), the system SHALL return own requests for `BARBER`/`STAFF`, branch requests for `BM`, and all/filtered requests for `ADMIN` (`AsNoTracking()`).
- **REQ-007 (Event-driven — `HR-05` Create Leave):** WHEN `BARBER` or `STAFF` calls `POST /api/v1/hr/leaves` (`HR-05`) with `startDate`, `endDate`, and mandatory `reason`, the system SHALL verify `StartDate >= TODAY` (`400 VALIDATION_ERROR`), `StartDate <= EndDate`, and zero overlapping `PENDING`/`APPROVED` `LeaveRequests` for that `UserId` (`409 LEAVE_DATE_OVERLAP`), insert `LeaveRequests (Status = 'PENDING')`, and return the created request.
- **REQ-008 (Event-driven — `HR-06` `action = WITHDRAW`):** WHEN `BARBER` or `STAFF` calls `PATCH /api/v1/hr/leaves/{leaveId}` (`HR-06`) with `{ action: "WITHDRAW" }`, the system SHALL verify ownership and `Status == 'PENDING'`, and set `Status = 'WITHDRAWN'`.
- **REQ-009 (Event-driven — `HR-06` `action = REVIEW`):** WHEN `BM` or `ADMIN` calls `PATCH /api/v1/hr/leaves/{leaveId}` (`HR-06`) with `{ action: "REVIEW", decision: "APPROVED" | "REJECTED", reviewNote? }`, the system SHALL inside 1 DB Transaction verify branch access and `Status == 'PENDING'`:
  - **If `APPROVED` and requester is `BARBER`:**
    1. Check for any open booking (`PENDING_CONFIRMATION`/`CONFIRMED`/`CHECKED_IN`/`IN_PROGRESS`) where `BarberId == leave.UserId` and `StartAt.Date` in `[StartDate..EndDate]`: IF found, THEN roll back and return `409 LEAVE_BARBER_HAS_ASSIGNED_BOOKINGS`.
    2. For each day in `[StartDate..EndDate]`, check every open booking in `leave.BranchId`: compute remaining available working barbers (excluding `leave.UserId`, using `WorkSchedules` if published for that day or active branch barbers otherwise) overlapping each booking's `[StartAt, EndAt)`. IF remaining working barbers `<` concurrent open bookings in that interval, THEN roll back and return `409 LEAVE_CAPACITY_CONFLICT`.
  - On `APPROVED`: if any `WorkSchedules` in `[StartDate..EndDate]` are referenced by an active `ShiftSwapRequests` (`PENDING_PEER`/`PENDING_MANAGER`), THEN roll back and return `409 LEAVE_SWAP_PENDING`; for finished swaps (`APPROVED`/`REJECTED`/`CANCELLED`), set the matching `FromScheduleId`/`ToScheduleId` to `NULL` before deleting requester's `WorkSchedules` on `[StartDate..EndDate]`, set `Status = 'APPROVED'`, `ReviewedByUserId`, `ReviewedAt = NOW`, `ReviewNote`, and insert `Notifications`.
  - On `REJECTED`: require non-empty `reviewNote` (`400 REJECT_REASON_REQUIRED`), set `Status = 'REJECTED'`, and insert `Notifications`.

### 3.3. 2-Step Blog Workflow (`CNT-01`..`CNT-04`) & Notifications (`CNT-06`..`CNT-07`)
- **REQ-010 (Event-driven — `CNT-01`, `CNT-02`):** WHEN `BARBER`, `STAFF`, or `ADMIN` calls `GET /api/v1/blog/manage` (`CNT-01`) or `POST /api/v1/blog/manage` (`CNT-02`), the system SHALL scope `BARBER`/`STAFF` strictly to own `AuthorUserId` (allowing `DRAFT` or `PENDING`; disallowing direct `PUBLISHED`) and auto-generate a unique `Slug` if omitted.
- **REQ-011 (Event-driven — `CNT-03` Unified Blog Patch + Cache Eviction):** WHEN `BARBER`, `STAFF`, or `ADMIN` calls `PATCH /api/v1/blog/manage/{postId}` (`CNT-03`):
  - `action = UPDATE` (`BARBER`, `STAFF`, `ADMIN`): edit content / resubmit for review (non-`ADMIN` restricted to own non-`PUBLISHED` posts). If `ADMIN` updates a `PUBLISHED` post, evict `IMemoryCache` keys for `CAT-05` and `CAT-06`.
  - `action = REVIEW` (`ADMIN` only): set `Status = 'PUBLISHED'` (`PublishedAt = NOW`, `ReviewedByUserId`, **evict `IMemoryCache` for `CAT-05` and `CAT-06`**) or `Status = 'REJECTED'` (mandatory `rejectReason`, `400 REJECT_REASON_REQUIRED`), and insert `Notifications` for `AuthorUserId`.
- **REQ-012 (Event-driven — `CNT-04` Delete Blog + Cache Eviction):** WHEN `BARBER`, `STAFF`, or `ADMIN` calls `DELETE /api/v1/blog/manage/{postId}` (`CNT-04`), the system SHALL allow `BARBER`/`STAFF` to delete only their own non-`PUBLISHED` posts (`403 FORBIDDEN` otherwise) and allow `ADMIN` to delete any post; IF the deleted post was `PUBLISHED`, THEN evict `IMemoryCache` keys for `CAT-05` and `CAT-06`.
- **REQ-013 (Event-driven — `CNT-06`, `CNT-07` Notifications):** WHEN any authenticated user calls `GET /api/v1/notifications` (`CNT-06`), the system SHALL return `{ items, unreadCount }` scoped strictly to `UserId == currentUser.UserId`. WHEN calling `PATCH /api/v1/notifications/read` (`CNT-07`) with `{ notificationId }` or `{ all: true }`, the system SHALL mark only that user's matching unread notification(s) as read.

### 3.4. Frontend (`pbs-fe`)
- **REQ-014 (Ubiquitous):** Implement `src/api/hr.api.ts` (`// API_ID: HR-01..08`), `src/api/content.api.ts` (`// API_ID: CNT-01..04`, `CNT-06..07`), and 3 distinct screen pairs (`/console/my-shifts` including Shift Swap request & peer accept/reject/cancel vs `/console/rosters` including BM/Admin 1-click Shift Swap approval, `/console/my-leaves` vs `/console/leaves`, `/console/blog/write` vs `/console/blog/approval`) plus `/console/notifications` under "The Dark Room" CSS Modules and Ponytail (~400 lines/file).

---

## 4. Non-Functional Requirements (Measurable — API v2.1 Performance & Resilience)

- **NFR-001 (Public Catalog Cache Eviction — API v2.1 Rule #3):** Approving/editing a `PUBLISHED` blog post via `CNT-03` or deleting a `PUBLISHED` post via `CNT-04` MUST immediately evict `IMemoryCache` entries backing `CAT-05` (`/api/v1/public/posts`) and `CAT-06` (`/api/v1/public/posts/{slug}`).
- **NFR-002 (Response Compression — API v2.1 Rule #2):** All JSON responses on `HR-01..08`, `CNT-01..04`, `CNT-06..07` are compressed via ASP.NET Core / Nginx Gzip/Brotli.
- **NFR-003 (Transactional, Scope & Ponytail Integrity):** Atomic DB Transactions on `HR-03` (`REGISTER`/`PUBLISH`), `HR-06` (`REVIEW`), and `HR-08` (`MANAGER_APPROVE`); strict `BranchId` / `Role` / `AuthorUserId` / `UserId` isolation; uses existing 29-table V4.3 schema (`ShiftSwapRequests` already in Phase 0); Ponytail lite-code (~400 lines/file, zero unnecessary wrappers, 1 small test per non-trivial rule).

---

## 5. Data & API Contract Summary (API v2.1.0)

### 5.1. Database Tables (Existing 29-Table V4.3 Schema — 0 Additional Tables)
Uses existing `Shifts`, `WeeklyRosters`, `RosterRequirements`, `ShiftRegistrations`, `WorkSchedules`, `ShiftSwapRequests`, `LeaveRequests`, `BlogPosts`, `Notifications`, `Bookings`, `BranchClosures`.

### 5.2. Registered API v2.1.0 Endpoints (14 REST Endpoints)
| API_ID | Method | Endpoint | Roles | Summary |
| :--- | :--- | :--- | :--- | :--- |
| `HR-01` | `GET` | `/api/v1/hr/rosters` | `Auth` *(shifts)* / Staff+ | Unified read via `?view=shifts\|weekly\|schedules\|swaps`. |
| `HR-02` | `POST` | `/api/v1/hr/rosters` | `BM`, `ADMIN` | Create/open weekly roster (Monday start). |
| `HR-03` | `PATCH` | `/api/v1/hr/rosters/{rosterId}` | `BARBER`, `STAFF`, `BM`, `ADMIN` | `action: REGISTER \| PUBLISH`. |
| `HR-04` | `GET` | `/api/v1/hr/leaves` | `BARBER`, `STAFF`, `BM`, `ADMIN` | List leave requests (role-scoped). |
| `HR-05` | `POST` | `/api/v1/hr/leaves` | `BARBER`, `STAFF` | Submit leave request (overlap guard). |
| `HR-06` | `PATCH` | `/api/v1/hr/leaves/{leaveId}` | `BARBER`, `STAFF`, `BM`, `ADMIN` | `action: WITHDRAW \| REVIEW` (capacity guard). |
| `HR-07` | `POST` | `/api/v1/hr/shift-swaps` | `BARBER`, `STAFF` | Create 3-step cross-shift swap (`PENDING_PEER`, same branch & role; blocked if `SHIFT_ATTENDED`). |
| `HR-08` | `PATCH` | `/api/v1/hr/shift-swaps/{swapId}` | `BARBER`, `STAFF`, `BM`, `ADMIN` | `action: PEER_ACCEPT \| PEER_REJECT \| CANCEL \| MANAGER_APPROVE \| MANAGER_REJECT`. |
| `HR-09` | `PATCH` | `/api/v1/hr/attendance/{scheduleId}` | `BM` | Mark/unmark attendance on today's `WorkSchedules` in own branch (`ADMIN` read-only). |
| `HR-10` | `GET` | `/api/v1/hr/attendance/managers` | `BM`, `ADMIN` | Read daily `ManagerAttendances` status. |
| `HR-11` | `PATCH` | `/api/v1/hr/attendance/managers` | `BM` | `BM` self-marks daily attendance (`{ present: true \| false }`). |
| `CNT-01` | `GET` | `/api/v1/blog/manage` | `BARBER`, `STAFF`, `ADMIN` | Manage blog list. |
| `CNT-02` | `POST` | `/api/v1/blog/manage` | `BARBER`, `STAFF`, `ADMIN` | Create blog (`DRAFT` / `PENDING`). |
| `CNT-03` | `PATCH` | `/api/v1/blog/manage/{postId}` | `BARBER`, `STAFF`, `ADMIN` | `action: UPDATE \| REVIEW` (evicts `CAT-05..06` cache). |
| `CNT-04` | `DELETE` | `/api/v1/blog/manage/{postId}` | `BARBER`, `STAFF`, `ADMIN` | Delete post (evicts `CAT-05..06` cache if published). |
| `CNT-06` | `GET` | `/api/v1/notifications` | `Auth` | List own notifications + `unreadCount`. |
| `CNT-07` | `PATCH` | `/api/v1/notifications/read` | `Auth` | Mark 1 (`{ notificationId }`) or all (`{ all: true }`) read. |

---

## 6. Error Handling Contract

| HTTP | Error Code | Trigger |
| :--- | :--- | :--- |
| `400` | `VALIDATION_ERROR`, `BRANCH_CLOSED`, `REJECT_REASON_REQUIRED`, `SWAP_ROLE_MISMATCH` | Non-Monday start, invalid `view`/`action`, blank reason, closed date, cross-role swap (`BARBER` ↔ `STAFF`). |
| `403` | `FORBIDDEN`, `FORBIDDEN_BRANCH` | Cross-branch mutation, wrong role/actor for `action`, non-owner edit/delete. |
| `404` | `NOT_FOUND` | Missing roster, schedule, swap, leave, post, or notification. |
| `409` | `ROSTER_EXISTS`, `ROSTER_LOCKED`, `REGISTRATION_DEADLINE_PASSED`, `ROSTER_UNDER_MIN_SHIFTS`, `LEAVE_DATE_OVERLAP`, `LEAVE_BARBER_HAS_ASSIGNED_BOOKINGS`, `LEAVE_CAPACITY_CONFLICT`, `SWAP_ALREADY_PENDING`, `SWAP_SHIFT_OVERLAP`, `SWAP_LUNCH_BREAK_VIOLATION`, `SWAP_BARBER_HAS_ASSIGNED_BOOKINGS`, `INVALID_STATUS` | Business rule conflict. |

---

## 7. Acceptance Criteria (BDD) & Definition of Done (DoD)

- **AC-01 (`HR-01`..`HR-03`):** Create Monday roster (`HR-02`) -> staff registers shifts (`HR-03 action=REGISTER`) -> publish warns `ROSTER_UNDER_MIN_SHIFTS` when under min -> publish with `confirmUnderMin = true` (`HR-03 action=PUBLISH`) writes `WorkSchedules`, locks roster, and is readable via `HR-01?view=schedules`.
- **AC-02 (`HR-01?view=swaps`, `HR-07`..`HR-08`):** Barber A creates swap with Barber B in same branch (`HR-07` -> `PENDING_PEER`, cross-role/cross-branch rejected) -> Barber B accepts (`HR-08 action=PEER_ACCEPT` -> `PENDING_MANAGER`) -> `BM` blocked (`409 SWAP_BARBER_HAS_ASSIGNED_BOOKINGS` / `SWAP_SHIFT_OVERLAP` / `SWAP_LUNCH_BREAK_VIOLATION`) when conflict exists -> when clean, `BM` approves (`HR-08 action=MANAGER_APPROVE`) atomically swapping both `WorkSchedules` in 1 DB Transaction + notifying both barbers; visible via `HR-01?view=swaps`.
- **AC-03 (`HR-04`..`HR-06`):** Barber submits leave (`HR-05`) -> duplicate dates rejected (`409 LEAVE_DATE_OVERLAP`) -> `BM` blocked (`409 LEAVE_BARBER_HAS_ASSIGNED_BOOKINGS`) while barber has open assigned booking -> after reassignment, `BM` approves (`HR-06 action=REVIEW`), removing `WorkSchedules` and creating notification; another pending leave can be withdrawn via `HR-06 action=WITHDRAW`.
- **AC-04 (`CNT-01`..`CNT-04`, `CNT-06`..`CNT-07`):** Staff submits blog `PENDING` (`CNT-02`) -> `ADMIN` rejects without reason (`400`) -> rejects with reason (`CNT-03 action=REVIEW`) + notification -> staff edits & resubmits (`CNT-03 action=UPDATE`) -> `ADMIN` approves (`PUBLISHED`, evicting `CAT-05..06` cache) -> author deletes a separate draft via `CNT-04` -> author reads (`CNT-06`) & marks notifications read (`CNT-07` single & `{ all: true }`).
- **DoD:** `dotnet build`, `dotnet test` (covering `AC-01..AC-04`), `npm run lint`, `npx tsc --noEmit`, `npm run build` all pass with 0 errors; every controller/API function tagged with `// API_ID:`; Ponytail file-size (~400 lines/file) respected.

---

## 8. Out of Scope

- Reports & Barber Leaderboard (`RPT-01..02` — Phase 7); AWS deployment (`Phase 8`).

---

## Migration, Rollback & Risk (v2.1.0 Minor Expansion)

- **Migration Strategy:** Extend `RosterService` / `RostersController` (or slim `ShiftSwapService` inside `Features/Rosters/`) with `?view=swaps` (`HR-01`), `HR-07`, and `HR-08` targeting the V4.3 `ShiftSwapRequests` table (29-table schema from Phase 0 `feat-001` v2.1.0). Extend `pbs-fe` `/console/my-shifts` and `/console/rosters` with swap panels.
- **Rollback Plan:** Revert `HR-07`/`HR-08` and `?view=swaps` while keeping `HR-01..06` and `CNT-01..04`, `CNT-06..07` intact.
- **Key Risks:**
  1. Unique index collision on `WorkSchedules(UserId, WorkDate, ShiftId)` during atomic swap — mitigated by updating via a temporary swap sequence or delete+reinsert within the same DB Transaction after overlap validation.
  2. Role-per-action authorization bypass on `HR-03`, `HR-06`, `HR-08`, `CNT-03` — mitigated by explicit per-`action` actor/role checks at the top of each Service method.
  3. Stale blog cache on `CAT-05`/`CAT-06` after `ADMIN` approves/deletes a post — mitigated by shared cache key helper (`PublicCatalogCacheKeys`) invoked inside `BlogManageService`.

---

## Changelog

### v2.2.0 (2026-12-17)
- **Attendance Expansion (`API_REGISTRY.md` `v2.2.0`–`v2.4.0`):** Added `HR-09` (BM marks today's `WorkSchedules` attendance; `SHIFT_ATTENDED` blocks swaps; `HR-01?view=schedules` exposes `attendedAt`/`attendedByName`), `HR-10` & `HR-11` (`ManagerAttendances` daily self-attendance for `BM`, read-only for `ADMIN`), and FE `AttendancePage.tsx` (`/console/attendance`). Total Phase 6 scope: **17 REST endpoints** (`HR-01..11`, `CNT-01..04`, `CNT-06..07`).

### v2.1.0 (2026-12-13)
- **V4.3 Cross-Shift Swap Expansion (`HR-01?view=swaps`, `HR-07`, `HR-08`):**
  - Extended `HR-01` with `?view=swaps` (`BARBER`/`STAFF` see own/target; `BM`/`ADMIN` see branch/chain).
  - Added `HR-07` (`POST /api/v1/hr/shift-swaps`) and `HR-08` (`PATCH /api/v1/hr/shift-swaps/{swapId}` with `PEER_ACCEPT`, `PEER_REJECT`, `CANCEL`, `MANAGER_APPROVE`, `MANAGER_REJECT`, atomic `WorkSchedules` swap + overlap/lunch/assigned-booking guards + `Notifications`).
  - Updated references to `BUSINESS_SPEC_V4.3.md` (29 tables, 27 PolicySettings), `API_REGISTRY.md` `v2.1.0` (14 endpoints in Phase 6), and Ponytail lite-code standards.

### v2.0.0 (2026-12-10)
- **Major Breaking Change (Minimal API Consolidation):** Consolidated `17` v1.0 endpoints into `12` v2.0 endpoints (`HR-01..06`, `CNT-01..04`, `CNT-06..07`) + `CAT-05..06` cache eviction & Response Compression.

### v1.0.0 (2026-12-09)
- Initial Phase 6 specification covering `HR-01..10`, `CNT-01..04`, `CNT-06..08`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-007-rosters-leaves-blog/SPEC.md` (`v2.2.0` — Added `HR-09..11` attendance, `SHIFT_ATTENDED` guard, `AttendancePage.tsx`)
- Recommendation: Human Director approve and lock `SPEC.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/Rosters/`, `pbs-fe/src/features/attendance/AttendancePage.tsx`, `pbs-be/sql/07_attendance_simple.sql`, `08_manager_attendance.sql`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Approve `SPEC.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (HR-01..11 điểm danh & ManagerAttendances, CNT-01..04, CNT-06..07).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: SPEC đã khóa APPROVED & LOCKED; dùng làm nguồn sự thật duy nhất cho PLAN/TASKS và kiểm định.
