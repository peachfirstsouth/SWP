# PLAN.md — `feat-007-rosters-leaves-blog` (Phase 6: Weekly Rosters, Cross-Shift Swaps, Leaves, 2-Step Blog & Notifications)

> **Feature Slug:** `feat-007-rosters-leaves-blog`
> **Spec Reference:** `.sdd/features/feat-007-rosters-leaves-blog/SPEC.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17
> **Downstream Impact:** `TASKS.md` has been regenerated as `v2.1.0 DRAFT (PENDING HUMAN REVIEW)` aligned with `BUSINESS_SPEC_V4.3.md`, `API_REGISTRY.md` `v2.1.0`, and Ponytail lite-code maintainability.

---

## 1. Architecture Profile, Ponytail Standards & Verified Commands

- **BE:** `.NET 8 LTS` (`pbs-be/Pbs.Api`), EF Core (`AsNoTracking()` on reads, DB Transactions on `HR-03`, `HR-06`, `HR-08`), `IMemoryCache` eviction for `CAT-05..06` on `CNT-03`/`CNT-04`, Response Compression (Gzip/Brotli), `xUnit` (`Pbs.Tests/Phase6Tests.cs` — 1 focused test per non-trivial rule).
- **FE:** React 19 + TypeScript + Vite (`pbs-fe`), pure CSS Modules ("The Dark Room"), TanStack Query, **Ponytail** (~400 lines/file, smallest complete change, zero unnecessary wrappers/abstractions, explicit validation & error handling).
- **DB:** Existing `PhantomBarberDb` (Phase 0 `feat-001` v2.1.0 — 29 tables including `ShiftSwapRequests`, 27 `PolicySettings`, zero new tables in Phase 6).
- **Verified Commands (`ENG-03`):** `dotnet build pbs-be/Pbs.sln`, `dotnet test pbs-be/Pbs.sln`, `npm run lint`, `npx tsc --noEmit`, `npm run build` (`pbs-fe`).

---

## 2. Components & Exact File Paths (API v2.1.0 — Ponytail ~400 lines/file)

| Component | Layer / Role | Responsibility | File Path |
| :--- | :--- | :--- | :--- |
| Rosters, Swaps & Attendance Slice | BE Feature Slice | `HR-01` (`?view=shifts\|weekly\|schedules\|swaps`, `schedules` includes `attendedAt`/`attendedByName`), `HR-02`, `HR-03`, `HR-07..08` (`SHIFT_ATTENDED` guard), **`HR-09` (today's `WorkSchedules` attendance, BM only)**, **`HR-10..11` (`ManagerAttendances` daily self-attendance)** | `pbs-be/Pbs.Api/Features/Rosters/RosterDtos.cs`<br>`pbs-be/Pbs.Api/Features/Rosters/RosterService.cs`<br>`pbs-be/Pbs.Api/Features/Rosters/ShiftSwapService.cs`<br>`pbs-be/Pbs.Api/Features/Rosters/RostersController.cs` |
| Leaves Slice | BE Feature Slice | `HR-04`, `HR-05`, `HR-06` (`WITHDRAW\|REVIEW` with assigned-booking & capacity blocker in DB Tx) | `pbs-be/Pbs.Api/Features/Leaves/LeaveDtos.cs`<br>`pbs-be/Pbs.Api/Features/Leaves/LeaveService.cs`<br>`pbs-be/Pbs.Api/Features/Leaves/LeavesController.cs` |
| Blog Manage Slice | BE Feature Slice | `CNT-01`, `CNT-02`, `CNT-03` (`UPDATE\|REVIEW` + `CAT-05..06` cache eviction), `CNT-04` (`DELETE` + cache eviction) | `pbs-be/Pbs.Api/Features/Blog/BlogManageDtos.cs`<br>`pbs-be/Pbs.Api/Features/Blog/BlogManageService.cs`<br>`pbs-be/Pbs.Api/Features/Blog/BlogManageController.cs` |
| Notifications Slice | BE Feature Slice | `CNT-06`, `CNT-07` (`{ notificationId }` or `{ all: true }`) | `pbs-be/Pbs.Api/Features/Notifications/NotificationsService.cs`<br>`pbs-be/Pbs.Api/Features/Notifications/NotificationsController.cs` |
| Host DI & Tests | BE Host + xUnit | Register `RosterService`, `ShiftSwapService`, `LeaveService`, `BlogManageService`, `NotificationsService` in `Program.cs`; `Phase6Tests.cs` (`AC-01..AC-04`) | `pbs-be/Pbs.Api/Program.cs`<br>`pbs-be/Pbs.Tests/Phase6Tests.cs` |
| FE API Layer | FE API Boundary | `hrApi` (`// API_ID: HR-01..11`) & `contentApi` (`// API_ID: CNT-01..04`, `CNT-06..07`) | `pbs-fe/src/types/hr.ts`<br>`pbs-fe/src/api/hr.api.ts`<br>`pbs-fe/src/api/content.api.ts` |
| FE UI (3 pairs + Attendance + Notifications) | FE Feature UI + Nav | `/console/my-shifts`, `/console/rosters`, **`/console/attendance` (`AttendancePage.tsx`)**, `/console/my-leaves`, `/console/leaves`, `/console/blog/write`, `/console/blog/approval`, `/console/notifications` | `pbs-fe/src/features/rosters/*`<br>`pbs-fe/src/features/attendance/AttendancePage.tsx`<br>`pbs-fe/src/features/leaves/*`<br>`pbs-fe/src/features/blog-console/*`<br>`pbs-fe/src/features/notifications/NotificationsPage.tsx`<br>`pbs-fe/src/router.tsx`<br>`pbs-fe/src/layouts/Layouts.tsx` |

*(Note: Splitting `ShiftSwapService.cs` out of `RosterService.cs` keeps both services well under ~400 lines per Ponytail without introducing any extra abstraction or repository layer.)*

---

## 3. Data Flows (API v2.1.0)

```text
Rosters & Cross-Shift Swaps:
  GET  /api/v1/hr/rosters?view=shifts|weekly|schedules|swaps (HR-01, AsNoTracking)
  POST /api/v1/hr/rosters (HR-02) -> WeeklyRosters(OPEN) + RosterRequirements
  PATCH /api/v1/hr/rosters/{id} (HR-03)
    ├── action=REGISTER -> DB Tx (replace ShiftRegistrations before deadline)
    └── action=PUBLISH  -> DB Tx (warn under-min -> WorkSchedules + PUBLISHED + Notifications)
  POST /api/v1/hr/shift-swaps (HR-07) -> validate Published, same BranchId & Role -> ShiftSwapRequests(PENDING_PEER) + Notify Target
  PATCH /api/v1/hr/shift-swaps/{swapId} (HR-08)
    ├── action=PEER_ACCEPT|PEER_REJECT (Target) -> PENDING_MANAGER | REJECTED + Notify
    ├── action=CANCEL (Requester) -> CANCELLED + Notify Target
    ├── action=MANAGER_REJECT (BM/ADMIN, mandatory note) -> REJECTED + Notify Both
    └── action=MANAGER_APPROVE (BM/ADMIN) -> DB Tx:
          validate no shift overlap + lunch break preserved + no assigned BarberId bookings
          -> swap both WorkSchedules atomically -> APPROVED + Notify Both

Leaves:
  GET/POST /api/v1/hr/leaves (HR-04, HR-05)
  PATCH /api/v1/hr/leaves/{id} (HR-06)
    ├── action=WITHDRAW -> PENDING -> WITHDRAWN
    └── action=REVIEW   -> DB Tx (check assigned bookings & branch capacity -> APPROVED/REJECTED + delete WorkSchedules + Notifications)

Blog & Notifications:
  GET/POST /api/v1/blog/manage (CNT-01, CNT-02)
  PATCH /api/v1/blog/manage/{id} (CNT-03: UPDATE|REVIEW) -> Evict IMemoryCache(CAT-05, CAT-06) on PUBLISHED + Notifications
  DELETE /api/v1/blog/manage/{id} (CNT-04) -> Evict IMemoryCache(CAT-05, CAT-06) if PUBLISHED
  GET /api/v1/notifications (CNT-06) & PATCH /api/v1/notifications/read (CNT-07: single | all)
```

---

## 4. Risks & Mitigations

| # | Risk Category | Risk Description | Mitigation |
| :--- | :--- | :--- | :--- |
| 1 | **Action Privilege Escalation** | `BARBER`/`STAFF` sends `PUBLISH` (`HR-03`), `REVIEW` (`HR-06`/`CNT-03`), or `MANAGER_APPROVE` (`HR-08`). | Validate `currentUser.Role` and actor ownership (`RequesterUserId`/`TargetUserId`) per `action` at the top of each Service method (`403 FORBIDDEN`). |
| 2 | **Atomic Swap Unique-Key Collision** | Swapping `UserId` directly on two `WorkSchedules` rows violates `UNIQUE (UserId, WorkDate, ShiftId)` mid-update. | Inside 1 DB Transaction, remove the 2 old `WorkSchedules` rows, `SaveChangesAsync()`, then insert the 2 swapped rows and `SaveChangesAsync()` before commit. |
| 3 | **Stale Public Blog Cache** | Published or deleted blog post remains cached on `CAT-05`/`CAT-06`. | Call shared `PublicCatalogCacheInvalidator.EvictBlogCache()` inside `BlogManageService` after `CNT-03` (`PUBLISHED`) and `CNT-04`. |
| 4 | **Leave / Swap Booking Conflict** | Approving a leave or shift swap strands an open assigned `BarberId` booking or breaks capacity/lunch break. | Execute all safety checks inside the approval DB Transaction (`HR-06`, `HR-08`) before mutating `WorkSchedules`. |

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-007-rosters-leaves-blog/PLAN.md` (`v2.2.0` — Synced `HR-09..11` attendance + `AttendancePage.tsx`)
- Recommendation: Human Director approve `PLAN.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/Rosters/`, `pbs-fe/src/features/attendance/AttendancePage.tsx`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Approve `PLAN.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (HR-01..11 điểm danh & ManagerAttendances, CNT-01..04, CNT-06..07).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Dùng PLAN.md đã duyệt để đối chiếu TASKS.md và mã nguồn.
