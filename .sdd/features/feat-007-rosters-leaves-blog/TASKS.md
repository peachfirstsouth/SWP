# TASKS.md — `feat-007-rosters-leaves-blog` (Phase 6: Rosters, Cross-Shift Swaps, Leaves, Blog & Notifications)

> **Feature Slug:** `feat-007-rosters-leaves-blog`
> **Version:** `2.2.0` (Synced with `HR-09..11` Attendance & `ManagerAttendances`)
> **Spec & Plan Reference:** `SPEC.md` (`v2.2.0 DRAFT`), `PLAN.md` (`v2.2.0 DRAFT`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17
> **Maintainability Standard:** Ponytail lite-code (~400 lines/file, smallest complete change, zero unnecessary wrappers, explicit validation/error codes, 1 focused test per non-trivial rule)

---

## Task Breakdown

| Task ID | Title | Owner / Scope | Dependencies | Verification Command | Status |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `TASK-001` | Implement BE Rosters (`HR-01` `?view=shifts\|weekly\|schedules`, `HR-02`, `HR-03` `REGISTER\|PUBLISH`) & Cross-Shift Swaps (`HR-01?view=swaps`, `HR-07`, `HR-08` with 3 safety guards + atomic DB Tx) in `Features/Rosters/` (`RosterDtos.cs`, `RosterService.cs`, `ShiftSwapService.cs`, `RostersController.cs`) + DI in `Program.cs` | `pbs-be/Pbs.Api/Features/Rosters/*` | `[]` | `dotnet build pbs-be/Pbs.sln` | `DONE` |
| `TASK-002` | Implement BE Leaves (`HR-04..06` with assigned-booking & capacity guard in DB Tx), 2-Step Blog (`CNT-01..04` with `CAT-05..06` `IMemoryCache` eviction), and Notifications (`CNT-06..07`) + DI in `Program.cs` | `pbs-be/Pbs.Api/Features/{Leaves,Blog,Notifications}/*` | `[TASK-001]` | `dotnet build pbs-be/Pbs.sln` | `DONE` |
| `TASK-003` | Write focused xUnit tests in `pbs-be/Pbs.Tests/Phase6Tests.cs` (1 small test per non-trivial rule: `HR-03` under-min/publish, `HR-07..08` cross-role reject + overlap/lunch/assigned-booking guards + atomic swap, `HR-06` assigned-booking & capacity blocker, `CNT-03..04` cache eviction, `CNT-06..07` isolation) | `pbs-be/Pbs.Tests/Phase6Tests.cs` | `[TASK-001, TASK-002]` | `dotnet test pbs-be/Pbs.sln` | `DONE` |
| `TASK-004` | Implement FE API layer (`types/hr.ts`, `api/hr.api.ts` `HR-01..08`, `api/content.api.ts` `CNT-01..04, CNT-06..07`) & Rosters/Swaps/Leaves pages (`/console/my-shifts`, `/console/rosters`, `/console/my-leaves`, `/console/leaves`) keeping ~400 lines/file | `pbs-fe/src/{types,api,features/rosters,features/leaves}/*` | `[TASK-001, TASK-002]` | `npx tsc --noEmit` | `DONE` |
| `TASK-005` | Implement FE Blog & Notifications pages (`/console/blog/write`, `/console/blog/approval`, `/console/notifications`), wire `router.tsx` & `Layouts.tsx`, and run full BE + FE verification gate | `pbs-fe/src/{features/blog-console,features/notifications,router.tsx,layouts/Layouts.tsx}` | `[TASK-003, TASK-004]` | `dotnet test pbs-be/Pbs.sln`; `npm run lint`; `npx tsc --noEmit`; `npm run build` | `DONE` |
| `TASK-006` | Implement `HR-09..11` Staff & Manager Attendance (`WorkSchedules.AttendedAt`, `ManagerAttendances`, `SHIFT_ATTENDED` swap guard, nullable `ShiftSwapRequests` FKs on leave approval) + FE `AttendancePage.tsx` (`/console/attendance`) | `pbs-be/Pbs.Api/Features/{Rosters,Leaves}/*`, `pbs-fe/src/features/attendance/AttendancePage.tsx` | `[TASK-005]` | `dotnet test pbs-be/Pbs.sln`; `npm run build` | `DONE` |

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-007-rosters-leaves-blog/TASKS.md` (`v2.2.0` — `TASK-001..TASK-006` synced DONE)
- Recommendation: Human Director approve `TASKS.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/Rosters/`, `pbs-fe/src/features/attendance/AttendancePage.tsx`, `pbs-be/Pbs.Tests/Phase6Tests.cs`.
- Required human decision: Approve `TASKS.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (HR-01..11 điểm danh & ManagerAttendances, CNT-01..04, CNT-06..07).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Hoàn tất duyệt SDD; chạy /sdd-trace --diff khi cần kiểm tra truy vết.
