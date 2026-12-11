# Execution Completion Review — `feat-008-reports-leaderboard` (Phase 7 — API v2.1 / V4.3)

> **Feature Slug:** `feat-008-reports-leaderboard`
> **Spec Version:** `2.1.0` (`APPROVED & LOCKED`)
> **Executed At:** 2026-12-13T23:07:00+07:00
> **Database:** `.\P1MAN / PhantomBarberDb` (0 bảng mới — dùng sẵn 29 bảng V4.3)
> **Verification Status:** `PASS`

---

## 1. Deliverables

- **Backend (`pbs-be/`):**
  - `Features/Reports/ReportDtos.cs`: DTO phẳng cho `RPT-01` (`ManagementDashboardDto`, `CashflowReportDto`, `RevenueReportDto`, `ProductivityReportDto` kèm `UniqueCustomers`, `ReturningCustomers`, `RetentionRate`, `ManagementLeaderboardDto`) và `RPT-02` (`BarberCommissionsReportDto`, `BarberLeaderboardRowDto` hoàn toàn không có trường `CommissionAmount`).
  - `Features/Reports/ReportService.cs`:
    - Chặn khoảng ngày `> 365` ngày & `from > to` (`400 VALIDATION_ERROR`, `REQ-001`).
    - Ép lọc `BranchId` cho `BRANCH_MANAGER` (chặn truy cập chi nhánh khác `403 FORBIDDEN_BRANCH`), cho phép `ADMIN` lọc theo chi nhánh hoặc toàn chuỗi kèm breakdown.
    - Trục 1 (`cashflow`): 0-JOIN trực tiếp trên `Payments` lọc cứng theo `Payments.PaidAt` & `Payments.BranchId` (`Status == 'PAID'`).
    - Trục 2 (`revenue`): `Bookings.CompletedAt` + `Orders.CreatedAt` (`Orders.Status == 'COMPLETED'`) + COGS (`OrderItems.Quantity * UnitCost`) + `GrossProfit` + danh sách đối soát voucher.
    - Trục 3 (`productivity`): `Bookings.StartAt` + snapshot `CommissionAmount` + tính `RetentionRate` (`%` khách riêng biệt quay lại chọn cùng thợ `>= 2` lần).
    - `RPT-02` (`commissions`, `leaderboard`): ẩn tuyệt đối hoa hồng thợ khác bằng DTO riêng không chứa trường hoa hồng.
  - `Features/Reports/ReportsController.cs` (`// API_ID: RPT-01`, `// API_ID: RPT-02`) + đăng ký DI `ReportService` trong `Program.cs`.
  - `Pbs.Tests/Phase7Tests.cs`: `4` xUnit tests mới bao phủ `AC-01..AC-04` (tổng `31/31` PASS).
- **Frontend (`pbs-fe/`):**
  - `src/types/reports.ts`, `src/api/reports.api.ts` (`// API_ID: RPT-01`, `RPT-02`).
  - `src/features/reports/ReportsPages.module.css` (CSS Modules thuần, "The Dark Room", `lining-nums tabular-nums`, 0 animation).
  - `src/features/reports/DashboardPage.tsx` (`/console/dashboard`).
  - `src/features/reports/ReportsPages.tsx` (`/console/reports/cashflow`, `/console/reports/revenue`, `/console/reports/productivity` kèm cột `Retention (%)` và banner trục thời gian cố định).
  - `src/features/reports/LeaderboardAndCommissionsPages.tsx` (`/console/leaderboard` ẩn hoa hồng với `BARBER`, `/console/barber/commissions`).
  - Gắn route theo `RequireRole` trong `src/router.tsx` và menu sidebar trong `src/layouts/Layouts.tsx`.
  - Sửa lỗi pre-existing `react-hooks/rules-of-hooks` trong `src/features/admin/AdminBranchesPage.tsx` để `npm run lint` đạt `0` errors.

## 2. Verification Evidence

| Kiểm định | Kết quả | Chi tiết |
| :--- | :--- | :--- |
| `dotnet build pbs-be/Pbs.sln` | `PASS` | `0` warnings, `0` errors. |
| `dotnet test pbs-be/Pbs.sln --no-build` | `PASS` | `31/31` xUnit tests PASS (`0` failed, `0` skipped). |
| `npm run lint` (`pbs-fe`) | `PASS` | `0` errors (`0` warnings trên toàn bộ file mới/sửa Phase 7; `12` pre-existing `exhaustive-deps` warnings ở file cũ). |
| `npx tsc --noEmit` (`pbs-fe`) | `PASS` | `0` errors. |
| `npm run build` (`pbs-fe`) | `PASS` | Vite build thành công (`dist/`). |

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: Nghiệm thu thực thi `feat-008-reports-leaderboard` (`v2.1.0` — `TASK-001..TASK-004`)
- Recommendation: Human Director ghi nhận `APPROVED` để đóng Phase 7 V4.3 (`feat-008-reports-leaderboard`) và sẵn sàng duyệt sang Phase 8 (`feat-009-deploy-aws-uat`).
- Evidence: `dotnet build`, `dotnet test` (`31/31`), `npm run lint` (`0` errors), `npx tsc --noEmit` (`0` errors), `npm run build` đều đạt `PASS`.
- Risks and assumptions: `BARBER` leaderboard lọc trong phạm vi `BranchId` của thợ để nhất quán quy chuẩn cách ly chi nhánh (`AGENTS.md`).
- Alternatives considered: Không có.
- Required human decision: Human Director nghiệm thu `APPROVED` cho `feat-008-reports-leaderboard` (`v2.1.0`).

## Human Final Review
- Status: APPROVED
- Decision: Nghiệm thu hoàn tất Phase 7 V4.3 (`feat-008-reports-leaderboard` v2.1.0: `RPT-01..02`, 365-day guard, 3 trục thời gian, `retentionRate`, commission privacy, 31/31 xUnit PASS & FE lint/tsc/build PASS) và mở khóa Phase 8 (`feat-009-deploy-aws-uat`).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-13T23:07:39+07:00
- Follow-up: Duyệt SPEC/PLAN/TASKS `feat-009-deploy-aws-uat` (v2.1.0) và thực thi Phase 8.
