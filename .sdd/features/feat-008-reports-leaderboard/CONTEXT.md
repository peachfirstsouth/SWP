# Context — `feat-008-reports-leaderboard` (Phase 7)

> **SRS / SDS / API Registry Alignment (2026-12-18):** SRS `BF-11`, `UC-47..50`, `SCR-49` · SDS Reporting & Payroll Export (Excel 3-sheet revenue-detail & 4-sheet payroll) · `API_REGISTRY.md` `v2.4.0`: `RPT-01..02`.

> **Feature Slug:** `feat-008-reports-leaderboard`
> **API Scope:** `RPT-01..02` (`docs/API_REGISTRY.md` `v2.4.0`) — hợp nhất `plans/261217-bang-luong-excel/plan.md`
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

## Scope
Implement 2-tier reporting (Branch Manager vs Admin), Barber Leaderboard, Revenue Excel export (`type=revenue-detail`), and Monthly Payroll Excel export (`type=payroll`, merged from `plans/261217-bang-luong-excel/plan.md`) via `RPT-01` and `RPT-02`.

## Key Constraints
- **0 new SQL tables, 0 new columns** (uses existing `Payments`, `Bookings`, `Orders`, `OrderItems`, `WorkSchedules`, `LeaveRequests`, `Barbers`, `Users`, `Branches`, `PolicySettings`; salaries/bonuses are **not** stored in DB — entered in Excel).
- **3 fixed time-basis rules:**
  - `cashflow`: `Payments.PaidAt` + `Payments.BranchId` (0 JOIN to `Bookings`/`Orders`).
  - `revenue`, `revenue-detail`, `payroll` (commissions): `Bookings.CompletedAt` + `Orders.CreatedAt`.
  - `productivity` (with `retentionRate`) & `leaderboard`: `Bookings.StartAt`.
- **Snapshot Commission:** Always sum `Bookings.CommissionAmount` snapshot; never re-multiply percentage.
- **Security:** `RPT-02?type=leaderboard` MUST omit `CommissionAmount` for `BARBER`; `BRANCH_MANAGER` is strictly scoped to own `BranchId` on `RPT-01` (including `payroll` & `revenue-detail`); managers are excluded from `payroll`.

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-008-reports-leaderboard/CONTEXT.md` (Synced 2026-12-17: `RPT-01..02`, `revenue-detail`, merged `plans/261217-bang-luong-excel/plan.md`)
- Recommendation: Human Director approve synced `CONTEXT.md`.
- Evidence: `pbs-be/Pbs.Api/Features/Reports/`, `pbs-fe/src/features/reports/usePayrollExport.ts`, `useRevenueExport.ts`, `plans/261217-bang-luong-excel/plan.md`.
- Required human decision: Approve `CONTEXT.md` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (RPT-01..02, ghép plan bảng lương Excel 4 sheet & xuất doanh thu 3 sheet).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Duyệt đồng bộ SPEC.md, PLAN.md và TASKS.md của feature.
