# PLAN.md — `feat-008-reports-leaderboard` (Phase 7: 2-Tier Reports, Barber Retention Rate & Leaderboard)

> **Feature Slug:** `feat-008-reports-leaderboard`
> **Spec Reference:** `.sdd/features/feat-008-reports-leaderboard/SPEC.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17
> **Downstream Impact:** `TASKS.md` has been regenerated as `v2.1.0 DRAFT (PENDING HUMAN REVIEW)` aligned with `BUSINESS_SPEC_V4.3.md`, `API_REGISTRY.md` `v2.1.0`, and Ponytail lite-code maintainability.

---

## 1. Architecture Profile, Ponytail Standards & Verified Commands

- **BE:** `.NET 8 LTS` (`pbs-be/Pbs.Api`), EF Core (`AsNoTracking()`, server-side SQL aggregation, 0-JOIN `Payments` query for `cashflow`), Response Compression (Gzip/Brotli), `PolicyService`, `xUnit` (`Pbs.Tests/Phase7Tests.cs` — 1 focused test per non-trivial rule).
- **FE:** React 19 + TypeScript + Vite (`pbs-fe`), pure CSS Modules ("The Dark Room", `lining-nums tabular-nums`), TanStack Query, **Ponytail** (~400 lines/file, smallest complete change, zero unnecessary wrappers/abstractions, explicit validation & error handling).
- **DB:** Existing `PhantomBarberDb` (Phase 0 `feat-001` v2.1.0 — 29 tables, 27 `PolicySettings`, zero schema changes in Phase 7).
- **Verified Commands (`ENG-03`):** `dotnet build pbs-be/Pbs.sln`, `dotnet test pbs-be/Pbs.sln`, `npm run lint`, `npx tsc --noEmit`, `npm run build` (`pbs-fe`).

---

## 2. Components & Exact File Paths (API v2.1.0 — Ponytail ~400 lines/file)

| Component | Layer / Role | Responsibility | File Path |
| :--- | :--- | :--- | :--- |
| Reports DTOs | BE Feature Slice | Flat DTO records for `RPT-01` (`dashboard`, `cashflow`, `revenue`, `revenue-detail`, `payroll` [`PayrollDto`/`PayrollPersonDto`/`PayrollShiftDto`/`PayrollCommissionDto`], `productivity` with `retentionRate`, `ManagementLeaderboardRowDto`) & `RPT-02` | `pbs-be/Pbs.Api/Features/Reports/ReportDtos.cs` |
| Reports Service | BE Feature Slice | `GetManagementReportAsync` (`RPT-01`: 7 report types incl. `revenue-detail` & `payroll`) & `GetBarberReportAsync` (`RPT-02`), 365-day guard, 3 fixed time axes, branch isolation | `pbs-be/Pbs.Api/Features/Reports/ReportService.cs` |
| Reports Controller | BE Feature Slice | Thin controller with `// API_ID: RPT-01` (`[Authorize(Roles = "BRANCH_MANAGER,ADMIN")]`) & `// API_ID: RPT-02` (`[Authorize(Roles = "BARBER")]`) | `pbs-be/Pbs.Api/Features/Reports/ReportsController.cs` |
| Host DI & Tests | BE Host + xUnit | Register `ReportService` in `Program.cs`; `Phase7Tests.cs` (`AC-01..AC-04`) | `pbs-be/Pbs.Api/Program.cs`<br>`pbs-be/Pbs.Tests/Phase7Tests.cs` |
| FE API Layer | FE API Boundary | Types + `reportsApi` (`// API_ID: RPT-01`, `RPT-02`) | `pbs-fe/src/types/reports.ts`<br>`pbs-fe/src/api/reports.api.ts` |
| FE Report Pages & Excel Exports | FE Feature UI + Nav | `/console/dashboard`, `/console/reports/cashflow`, `/console/reports/revenue` (+ `useRevenueExport.ts` 3-sheet Excel), `/console/reports/productivity` (+ `usePayrollExport.ts` 4-sheet Excel from `plans/261217-bang-luong-excel`), `/console/leaderboard`, `/console/barber/commissions` | `pbs-fe/src/features/reports/DashboardPage.tsx`<br>`pbs-fe/src/features/reports/ReportsPages.tsx`<br>`pbs-fe/src/features/reports/useRevenueExport.ts`<br>`pbs-fe/src/features/reports/usePayrollExport.ts`<br>`pbs-fe/src/features/reports/LeaderboardAndCommissionsPages.tsx`<br>`pbs-fe/src/features/reports/ReportsPages.module.css`<br>`pbs-fe/src/router.tsx`<br>`pbs-fe/src/layouts/Layouts.tsx` |

---

## 3. Data Flows (API v2.1.0)

```text
BM / ADMIN -> GET /api/v1/reports/management?type=...&from=&to=&branchId= (RPT-01)
  ├── Validate from <= to & (to - from) <= 365 days & BranchId scope (BM forced to JWT BranchId)
  ├── dashboard    -> Today/Week/Month KPIs (AsNoTracking)
  ├── cashflow     -> Payments filtered by PaidAt & BranchId (0 JOIN)
  ├── revenue      -> Bookings(CompletedAt) + Orders(CreatedAt, Status=COMPLETED) + COGS(OrderItems.UnitCost) + Vouchers
  ├── productivity -> Bookings(StartAt, COMPLETED) + snapshot CommissionAmount + retentionRate (% distinct customers booking same Barber >= 2 times)
  └── leaderboard  -> Bookings(StartAt, COMPLETED) vs BARBER_MONTHLY_KPI_BOOKINGS + CommissionAmount

BARBER -> GET /api/v1/reports/barber?type=...&from=&to= (RPT-02)
  ├── Validate from <= to & (to - from) <= 365 days
  ├── commissions -> Own COMPLETED Bookings + snapshot CommissionAmount
  └── leaderboard -> COMPLETED count & % KPI via commission-free BarberLeaderboardRowDto
```

---

## 4. Risks & Mitigations

| # | Risk Category | Risk Description | Mitigation |
| :--- | :--- | :--- | :--- |
| 1 | **Commission Leakage** | Barber leaderboard accidentally exposes peers' `CommissionAmount`. | Use dedicated `BarberLeaderboardRowDto` with zero commission properties on `RPT-02`; assert in `Phase7Tests.cs`. |
| 2 | **Unbounded Report Query** | Multi-year date range causes full-table scan / high memory usage. | Enforce `<= 365` days validation at the start of `ReportService` (`400 VALIDATION_ERROR`) and aggregate in SQL (`AsNoTracking()`). |
| 3 | **Time-Axis & Pre-Order Drift** | Cashflow/productivity filters on wrong timestamp, or `PREORDER_PENDING`/`CANCELLED` `Orders` inflate POS revenue. | Pin 3 distinct query helpers to `Payments.PaidAt`, `Bookings.CompletedAt`/`Orders.CreatedAt` (`Orders.Status == 'COMPLETED'`), and `Bookings.StartAt`; assert `retentionRate` math in `Phase7Tests.cs`. |

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-008-reports-leaderboard/PLAN.md` (`v2.2.0` — Merged `plans/261217-bang-luong-excel/`, `type=payroll` & `type=revenue-detail`)
- Recommendation: Human Director approve `PLAN.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/Reports/`, `pbs-fe/src/features/reports/{usePayrollExport,useRevenueExport}.ts`, `plans/261217-bang-luong-excel/plan.md`.
- Required human decision: Approve `PLAN.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (RPT-01..02, ghép plan bảng lương Excel 4 sheet & xuất doanh thu 3 sheet).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Dùng PLAN.md đã duyệt để đối chiếu TASKS.md và mã nguồn.
