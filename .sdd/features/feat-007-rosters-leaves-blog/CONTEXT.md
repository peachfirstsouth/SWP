# CONTEXT.md — `feat-007-rosters-leaves-blog` (Phase 6: Weekly Rosters, Leaves with Capacity Guard, 2-Step Blog & Notifications)

> **SRS / SDS / API Registry Alignment (2026-12-18):** SRS `BF-09..10`, `UC-40..46`, `SCR-29..34, 46..48` · SDS Zone E (`Shifts`, `WeeklyRosters`, `RosterRequirements`, `ShiftRegistrations`, `WorkSchedules`, `ManagerAttendances`, `ShiftSwapRequests`, `LeaveRequests`) & Zone F (`BlogPosts`, `Notifications`) · `API_REGISTRY.md` `v2.4.0`: `HR-01..11`, `CNT-01..04`, `CNT-06..07`.

> **Feature Slug:** `feat-007-rosters-leaves-blog`
> **Phase Reference:** Phase 6 — `docs/IMPLEMENTATION_PLAN.md`
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` on `2026-12-09T00:33:13+07:00`)
> **API Scope:** `HR-01..11`, `CNT-01..04`, `CNT-06..07` (`docs/API_REGISTRY.md` `v2.4.0`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Architecture Profile Preflight

- **Governance & Constraints reviewed:** `CONSTITUTION.md`, `AGENTS.md`, `.sdd/architecture-profile.md` (`v1.0.0 APPROVED`), `.sdd/constraints/{global,business,safety}.md`, `docs/BUSINESS_SPEC_V4.3.md` (§2.2, §4.1, §7, §8), `docs/API_REGISTRY.md` (`HR-01..10`, `CNT-01..04`, `CNT-06..08`), `docs/FRONTEND_STANDARDS.md` (§6.3).
- **Approved bindings applied:**
  - Backend: `.NET 8 LTS` (`net8.0`), single-project Modular Monolith Feature Slice (`pbs-be/Pbs.Api`), EF Core (`Microsoft.EntityFrameworkCore.SqlServer`), `CurrentUser`, `xUnit` (`pbs-be/Pbs.Tests`).
  - Frontend: React 19 + TypeScript + Vite (`pbs-fe`), pure CSS Modules ("The Dark Room"), TanStack Query, Axios, `ponytail` (~400 lines/file).
  - Database: Existing `PhantomBarberDb` (**32 tables**, including `ShiftSwapRequests` with nullable `FromScheduleId`/`ToScheduleId`, `WorkSchedules.AttendedAt`/`AttendedByUserId` from migration `07`, and `ManagerAttendances` from migration `08`).

---

## 2. Problem Statement & Desired Behavior

### 2.1. Business Problem
- Online booking (`SlotCalculator`) currently falls back to all active `Shifts` when `WorkSchedules` has 0 rows for `(branchId, date)`. Branches need formal weekly roster registration (`WeeklyRosters`), staffing requirements (`RosterRequirements`), staff/barber shift registration (`ShiftRegistrations`), and published `WorkSchedules` for both `BARBER` and `STAFF` — directly driving booking capacity.
- Staff and barbers need self-service leave requests (`LeaveRequests`) with withdrawal while `PENDING`, while `BranchManager`/`Admin` approval MUST be blocked if approving a barber's leave leaves an open assigned booking stranded or drops remaining branch shift capacity below already-booked slots.
- Staff/barbers/admin need a 2-step editorial Blog workflow (`DRAFT` -> `PENDING` -> `PUBLISHED`/`REJECTED`) and an internal/customer Notification center (`CNT-06..08`).

### 2.2. Desired Behavior
- **Weekly Rosters (`HR-02..06`, reusing `HR-01`):**
  - `HR-03` (`BM`/`ADMIN`): create/open weekly roster (Monday `WeekStartDate`, `RegistrationDeadline`, `MinShiftsPerStaff`, optional `RosterRequirements[]`).
  - `HR-04` (`BARBER`/`STAFF`): register/update preferred `(WorkDate, ShiftId)` slots before `RegistrationDeadline` (`My Shift Registration`).
  - `HR-05` (`BM`/`ADMIN`): publish official `WorkSchedules (BranchId, RosterId, UserId, WorkDate, ShiftId)` for both `BARBER` and `STAFF`, skipping `BranchClosures` dates, warning on staff below `MinShiftsPerStaff` (unless `confirmUnderMin = true`), locking the roster (`Status = 'PUBLISHED'`) against further edits.
  - `HR-02` & `HR-06`: view weekly roster details/registrations & official `WorkSchedules`.
- **Leave Requests (`HR-07..10`):**
  - `HR-08` (`BARBER`/`STAFF`): create leave request (`StartDate <= EndDate`), blocking overlapping existing `PENDING`/`APPROVED` leave dates.
  - `HR-09` (`BARBER`/`STAFF`): withdraw own `PENDING` leave (`Status = 'WITHDRAWN'`).
  - `HR-10` (`BM`/`ADMIN`): approve (`APPROVED`) or reject (`REJECTED`) leave. When approving a `BARBER`'s leave inside a DB Transaction:
    1. **Block (`409 LEAVE_BARBER_HAS_ASSIGNED_BOOKINGS`)** if the barber has any open booking (`PENDING_CONFIRMATION`/`CONFIRMED`/`CHECKED_IN`/`IN_PROGRESS`) assigned to `BarberId` on `[StartDate..EndDate]`.
    2. **Block (`409 LEAVE_CAPACITY_CONFLICT`)** if removing that barber's `WorkSchedules` on `[StartDate..EndDate]` causes remaining working barbers in any active booking's time window to fall below the number of open bookings in that window.
    3. On `APPROVED`: remove affected `WorkSchedules` rows for `[StartDate..EndDate]` and insert `Notifications` for the requester.
- **Blog 2-Step Workflow (`CNT-01..04`) & Notifications (`CNT-06..08`):**
  - `CNT-01..03` (`BARBER`/`STAFF`/`ADMIN`): list/create/edit posts (`DRAFT` or `PENDING` for review; `ADMIN` may publish directly or approve via `CNT-04`; `BARBER`/`STAFF` can edit own `DRAFT`/`REJECTED` posts and resubmit).
  - `CNT-04` (`ADMIN`): approve (`PUBLISHED`, sets `PublishedAt = NOW`) or reject (`REJECTED`, mandatory `RejectReason`), sending `Notifications` to author.
  - `CNT-06..08` (`Auth`): list own notifications + `unreadCount`, mark one read, mark all read.
- **Attendance (`HR-09..11`, added `v2.2.0`):**
  - `HR-09` (`BM` only): marks attendance (`AttendedAt`, `AttendedByUserId`) on today's `WorkSchedules` in own branch (`ADMIN` read-only); attended shift blocks shift swap (`SHIFT_ATTENDED`).
  - `HR-10..11`: `BM` self-marks daily attendance in `ManagerAttendances`; `ADMIN` views all.
- **Frontend (`pbs-fe`):**
  - 3 screen pairs (`/console/my-shifts` vs `/console/rosters`, `/console/my-leaves` vs `/console/leaves`, `/console/blog/write` vs `/console/blog/approval`), `/console/attendance` (`AttendancePage.tsx`), and `/console/notifications`.

---

## 3. Stakeholders, Decision Maker & Constraints

- **Decision Maker:** `Nam, Human Director`.
- **Hard Constraints:**
  - Reuse existing `HR-01` (`AdminTeamController.cs`) — zero duplicate route registration.
  - Zero unregistered APIs; every BE action & FE function annotated with `// API_ID: HR-02..10`, `CNT-01..04`, `CNT-06..08`.
  - Branch isolation for `BARBER`/`STAFF`/`BM` on Rosters & Leaves; `ADMIN` exclusive on `CNT-04` (Blog Approval).

---

## 4. Open Questions & Transparent Assumptions

1. **Leave `WITHDRAWN` Status:** Verified in `01_schema_v4_3.sql` `LeaveRequests.Status` CHECK constraint (`PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN`).
2. **Slug Generation (`CNT-02`):** Auto-generate URL-safe kebab-case slug from Vietnamese title (stripping diacritics + appending short suffix if duplicate) when client omits `slug`.
3. **Roster Publish Warning (`HR-05`):** If any active branch `BARBER`/`STAFF` has fewer assigned shifts than `MinShiftsPerStaff` and `confirmUnderMin == false`, return `409 ROSTER_UNDER_MIN_SHIFTS` with the list of under-assigned staff names so `BM`/`ADMIN` can review or pass `confirmUnderMin = true` to publish.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-007-rosters-leaves-blog/CONTEXT.md` (Synced 2026-12-17: `HR-01..11` incl. attendance & `ManagerAttendances`, `CNT-01..04`, `CNT-06..07`)
- Recommendation: Human Director approve synced `CONTEXT.md`.
- Evidence: `pbs-be/Pbs.Api/Features/Rosters/`, `pbs-fe/src/features/attendance/AttendancePage.tsx`, `pbs-be/sql/07_attendance_simple.sql`, `08_manager_attendance.sql`, `11_shift_swap_nullable_schedules.sql`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Approve `CONTEXT.md` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (HR-01..11 điểm danh & ManagerAttendances, CNT-01..04, CNT-06..07).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Duyệt đồng bộ SPEC.md, PLAN.md và TASKS.md của feature.
