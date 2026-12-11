# TASKS.md — `feat-008-reports-leaderboard` (Phase 7: 2-Tier Reports, Barber Retention Rate & Leaderboard)

> **Feature Slug:** `feat-008-reports-leaderboard`
> **Version:** `2.2.0` (Merged `plans/261217-bang-luong-excel/` + `revenue-detail` Excel export)
> **Spec & Plan Reference:** `SPEC.md` (`v2.2.0 DRAFT`), `PLAN.md` (`v2.2.0 DRAFT`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17
> **Maintainability Standard:** Ponytail lite-code (~400 lines/file, smallest complete change, zero unnecessary wrappers, explicit validation/error codes, 1 focused test per non-trivial rule)

---

## Task Breakdown

| Task ID | Title | Owner / Scope | Dependencies | Verification Command | Status |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `TASK-001` | Implement BE `Features/Reports/{ReportDtos,ReportService,ReportsController}.cs` (`RPT-01` with 365-day guard, 3 fixed time axes, `Orders.Status == 'COMPLETED'` revenue filter, and `productivity.retentionRate`; `RPT-02` with commission-free `BarberLeaderboardRowDto`) + DI in `Program.cs` | `pbs-be/Pbs.Api/Features/Reports/*`, `Program.cs` | `[]` | `dotnet build pbs-be/Pbs.sln` | `DONE` |
| `TASK-002` | Write focused xUnit tests in `pbs-be/Pbs.Tests/Phase7Tests.cs` (1 small test per non-trivial rule: 366-day guard `400`, 0-JOIN `cashflow` on `PaidAt`, `revenue` `GrossProfit` excluding non-`COMPLETED` orders, `productivity` `StartAt` + `retentionRate` calculation, `RPT-02` commission privacy) | `pbs-be/Pbs.Tests/Phase7Tests.cs` | `[TASK-001]` | `dotnet test pbs-be/Pbs.sln` | `DONE` |
| `TASK-003` | Implement FE `src/types/reports.ts`, `src/api/reports.api.ts` (`// API_ID: RPT-01`, `RPT-02`), and report pages (`/console/dashboard`, `/reports/cashflow`, `/reports/revenue`, `/reports/productivity` with `retentionRate` `%` column + time-axis captions, `/leaderboard`, `/barber/commissions`) + wire `router.tsx` & `Layouts.tsx` (~400 lines/file) | `pbs-fe/src/{types/reports.ts,api/reports.api.ts,features/reports/*,router.tsx,layouts/Layouts.tsx}` | `[TASK-001]` | `npx tsc --noEmit` | `DONE` |
| `TASK-004` | Run full BE + FE verification gate (`dotnet test`, `npm run lint`, `npx tsc --noEmit`, `npm run build`) and record execution evidence in `.sdd/reviews/exec-feat-008-reports-leaderboard.md` | `pbs-be`, `pbs-fe` | `[TASK-002, TASK-003]` | `dotnet test pbs-be/Pbs.sln`; `npm run lint`; `npx tsc --noEmit`; `npm run build` | `DONE` |
| `TASK-005` | *(Merged `plans/261217-bang-luong-excel/` + Revenue Export)* Add `type=revenue-detail` & `type=payroll` to `RPT-01` (`ReportService.cs`, `ReportDtos.cs`, `Phase7Tests.cs`), FE `useRevenueExport.ts` (3 sheets) & `usePayrollExport.ts` (4 sheets + "TẠM TÍNH" warning), update `docs/API_REGISTRY.md` | `pbs-be/Pbs.Api/Features/Reports/*`, `pbs-fe/src/features/reports/{usePayrollExport,useRevenueExport}.ts` | `[TASK-004]` | `dotnet test pbs-be/Pbs.sln`; `npm run build` | `DONE` |

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-008-reports-leaderboard/TASKS.md` (`v2.2.0` — `TASK-001..TASK-005` synced DONE, merged `plans/261217-bang-luong-excel/`)
- Recommendation: Human Director approve `TASKS.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/Reports/`, `pbs-fe/src/features/reports/{usePayrollExport,useRevenueExport}.ts`, `plans/261217-bang-luong-excel/plan.md`.
- Required human decision: Approve `TASKS.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (RPT-01..02, ghép plan bảng lương Excel 4 sheet & xuất doanh thu 3 sheet).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Hoàn tất duyệt SDD; chạy /sdd-trace --diff khi cần kiểm tra truy vết.
