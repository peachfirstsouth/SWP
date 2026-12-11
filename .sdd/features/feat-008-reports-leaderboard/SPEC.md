# SPEC.md — `feat-008-reports-leaderboard` (Phase 7: 2-Tier Reports, Barber Retention Rate, Revenue/Payroll Excel Exports & Leaderboard)

> **Feature Slug:** `feat-008-reports-leaderboard`
> **Version:** `2.2.0` (SemVer — Minor Feature Expansion: merged `plans/261217-bang-luong-excel/` — `type=payroll` + 4-sheet Excel export, and `type=revenue-detail` + 3-sheet Excel export)
> **Status:** `DRAFT`
> **Spec Depth:** `Formal` (Financial accuracy across 3 fixed time axes, Barber Retention Rate, Revenue 3-sheet Excel export, Monthly Payroll 4-sheet Excel export, strict `BARBER` commission privacy on leaderboard, mandatory max 365-day query range guard, and 0-JOIN cashflow aggregation)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Single Source of Truth:** `docs/BUSINESS_SPEC_V4.3.md` (§8, §8.1, §8.2, §9), `docs/API_REGISTRY.md` (`v2.4.0` — `RPT-01..02`), `plans/261217-bang-luong-excel/plan.md`

---

## 1. Context & Goal

Implement Phase 7 management & barber reporting under the **API v2.1.0 contract (V4.3)** and **Ponytail lite-code maintainability** (~400 lines/file, smallest complete change, zero unnecessary wrappers/abstractions, explicit validation & error handling, 1 focused test per non-trivial rule) across `pbs-be/Pbs.Api/Features/Reports/` and `pbs-fe/src/features/reports/` covering **`RPT-01`** and **`RPT-02`** (2 consolidated REST endpoints).

---

## 2. Actors & Roles

| Role | Permitted Endpoints | Scope & Restrictions |
| :--- | :--- | :--- |
| `BRANCH_MANAGER` (`BM`) | `RPT-01` | Forced to own `BranchId` (ignores/rejects cross-branch `branchId`). Full access to `dashboard`, `cashflow`, `revenue`, `productivity` (with `retentionRate`), `leaderboard` (including barber `CommissionAmount`). |
| `ADMIN` | `RPT-01` | Chain-wide aggregation with optional `branchId` filter and per-branch breakdown. |
| `BARBER` | `RPT-02` | Strictly forbidden (`403`) on `RPT-01`. Sees only own `commissions` and `leaderboard` (**`CommissionAmount` of all other barbers MUST NEVER be returned**). |
| `STAFF` / `CUSTOMER` / `Public` | *(None)* | Strictly forbidden (`403` / `401`). |

---

## 3. Functional Requirements (EARS Notation)

### 3.1. Management Reports (`RPT-01` — `GET /api/v1/reports/management`)
- **REQ-001 (Ubiquitous — Max 365-Day Guard):** On every `RPT-01` and `RPT-02` request specifying a date range `[from, to]`, the system SHALL verify `from <= to` and `(to - from).TotalDays <= 365`; IF exceeded or invalid, THEN return HTTP `400` (`VALIDATION_ERROR`).
- **REQ-002 (Event-driven — `type=dashboard`):** WHEN `BM` or `ADMIN` calls `GET /api/v1/reports/management?type=dashboard` (`RPT-01`), the system SHALL return KPI totals for `today`/`week`/`month` scoped to `currentUser.BranchId` for `BM` or chain-wide with branch breakdown for `ADMIN`.
- **REQ-003 (Event-driven — `type=cashflow` — Axis 1: `Payments.PaidAt`):** WHEN `BM` or `ADMIN` calls `GET /api/v1/reports/management?type=cashflow&from=&to=` (`RPT-01`), the system SHALL aggregate `PAID` rows from `Payments` filtered strictly by **`Payments.PaidAt`** and **`Payments.BranchId`** with **0 JOIN** (broken down by `Method` `CASH`/`PAYOS` and `Purpose` `BOOKING`/`POS`).
- **REQ-004 (Event-driven — `type=revenue` — Axis 2: `Bookings.CompletedAt` & `Orders.CreatedAt`):** WHEN `BM` or `ADMIN` calls `GET /api/v1/reports/management?type=revenue&from=&to=` (`RPT-01`), the system SHALL compute service revenue (`Bookings.CompletedAt`), POS revenue (`Orders.CreatedAt`, `Status == 'COMPLETED'`), COGS (`SUM(OrderItems.Quantity * OrderItems.UnitCost)`), `GrossProfit = (ServiceRevenue + PosRevenue) - Cogs`, snapshot `CommissionAmount`, and voucher discount audit list (`DiscountAmount > 0` with `DiscountReason` and `DiscountByUserId`).
- **REQ-004A (Event-driven — `type=revenue-detail`):** WHEN `BM` or `ADMIN` calls `GET /api/v1/reports/management?type=revenue-detail&from=&to=` (`RPT-01`), the system SHALL return per-booking/order rows (date, branch, code, revenue, COGS) using the exact same date & branch filters as `type=revenue`, enabling FE `useRevenueExport.ts` to generate a 3-sheet Excel workbook (*Theo ngày*, *Theo tháng*, *Chi tiết*).
- **REQ-004B (Event-driven — `type=payroll`, merged from `plans/261217-bang-luong-excel/plan.md`):** WHEN `BM` (forced to own `BranchId`) or `ADMIN` calls `GET /api/v1/reports/management?type=payroll&from=&to=` (`RPT-01`), the system SHALL return `PayrollDto` (`People`, `Shifts` [present/absent/upcoming], `Commissions` filtered by `Bookings.CompletedAt` using snapshot `CommissionAmount`, and approved leave counts) for `BARBER` and `STAFF` only (excluding `BRANCH_MANAGER` and `ADMIN`; salaries are NOT persisted in DB). Approved leaves are not deducted (shifts already removed from `WorkSchedules`).
- **REQ-005 (Event-driven — `type=productivity` — Axis 3: `Bookings.StartAt` + `retentionRate`):** WHEN `BM` or `ADMIN` calls `GET /api/v1/reports/management?type=productivity&from=&to=` (`RPT-01`), the system SHALL aggregate `COMPLETED` bookings per barber filtered strictly by **`Bookings.StartAt`** using immutable snapshot `Bookings.CommissionAmount`, AND compute **`retentionRate`** (`decimal`, `0.0..100.0`, rounded to 1 decimal place) per barber (V4.3 §8):
  - Among distinct `CustomerId`s who had `COMPLETED` bookings with that `BarberId` in `[from, to]`, count customers who returned to explicitly book that same `BarberId` **`>= 2` times** (`COUNT(*) >= 2` in period).
  - `retentionRate = uniqueCustomers == 0 ? 0 : Math.Round(returningCustomers * 100m / uniqueCustomers, 1)`.
  - Also include `uniqueCustomers` and `returningCustomers` counts so management can evaluate barber craft and `JUNIOR -> SENIOR -> MASTER` promotions transparently.
- **REQ-006 (Event-driven — `type=leaderboard`):** WHEN `BM` or `ADMIN` calls `GET /api/v1/reports/management?type=leaderboard&period=week|month` (`RPT-01`), the system SHALL rank barbers by `COMPLETED` bookings (`Bookings.StartAt`) and `% KPI` against `BARBER_MONTHLY_KPI_BOOKINGS`, including `CommissionAmount` for management visibility.

### 3.2. Barber Personal Reports (`RPT-02` — `GET /api/v1/reports/barber`)
- **REQ-007 (Event-driven — `type=commissions`):** WHEN `BARBER` calls `GET /api/v1/reports/barber?type=commissions&from=&to=` (`RPT-02`), the system SHALL return only that barber's `COMPLETED` bookings (filtered by `Bookings.StartAt`) and immutable snapshot `CommissionAmount` totals.
- **REQ-008 (Event-driven — `type=leaderboard` — Strict Commission Privacy):** WHEN `BARBER` calls `GET /api/v1/reports/barber?type=leaderboard&period=week|month` (`RPT-02`), the system SHALL rank barbers by `COMPLETED` count and `% KPI` against `BARBER_MONTHLY_KPI_BOOKINGS` using a dedicated DTO that **omits `CommissionAmount` completely** (NEVER returning any other barber's commission amount).

### 3.3. Frontend Console Screens (`pbs-fe`)
- **REQ-009 (Ubiquitous):** Implement `src/types/reports.ts`, `src/api/reports.api.ts` (`// API_ID: RPT-01`, `RPT-02`), `/console/dashboard`, `/console/reports/cashflow`, `/console/reports/revenue` (with 3-sheet Excel export via `useRevenueExport.ts`), `/console/reports/productivity` (displaying `retentionRate` `%` column + time-axis caption + **"Xuất bảng lương"** button & month selector via `usePayrollExport.ts` producing a 4-sheet Excel workbook: **Bảng lương** with formula `lương cứng − (ca vắng × lương cứng / số ca được phân) + hoa hồng + thưởng chỉ tiêu + phụ cấp − tạm ứng − khấu trừ khác` & total row, **Mức lương** for user input, **Chấm công**, **Hoa hồng** matching total commission, labeled **"TẠM TÍNH"** if month has not ended), `/console/leaderboard`, and `/console/barber/commissions`.

---

## 4. Non-Functional Requirements (Measurable — API v2.1 Performance & Resilience)

- **NFR-001 (365-Day Range Guard & Read Efficiency):** All `RPT-01` and `RPT-02` queries enforce `(to - from) <= 365 days`, execute with `AsNoTracking()` + server-side SQL aggregation, and `type=cashflow` executes with **0 JOIN** on `Payments`.
- **NFR-002 (Response Compression — API v2.1 Rule #2):** All JSON responses from `/api/v1/reports/*` are compressed via ASP.NET Core / Nginx Gzip/Brotli.
- **NFR-003 (Privacy, Branch Isolation & Ponytail):** `RPT-02?type=leaderboard` DTO contains zero commission fields; `BM` is always forced to `currentUser.BranchId` on `RPT-01`; Ponytail lite-code (~400 lines/file, 0 unnecessary wrappers, 1 focused test per non-trivial rule).

---

## 5. Data & API Contract Summary (API v2.1.0)

### 5.1. Database Tables (Existing 29-Table V4.3 Schema — 0 New Tables)
Reads existing `Payments`, `Bookings`, `Orders`, `OrderItems`, `Users`, `Branches`, `PolicySettings` (27 keys).

### 5.2. Registered API v2.1.0 Endpoints (2 REST Endpoints)
| API_ID | Method | Endpoint | Roles | Summary |
| :--- | :--- | :--- | :--- | :--- |
| `RPT-01` | `GET` | `/api/v1/reports/management` | `BM`, `ADMIN` | `?type=dashboard\|cashflow\|revenue\|revenue-detail\|payroll\|productivity\|leaderboard` (max 365 days, 3 fixed time axes, `productivity` includes `retentionRate`, `revenue-detail` & `payroll` drive Excel exports). |
| `RPT-02` | `GET` | `/api/v1/reports/barber` | `BARBER` | `?type=commissions\|leaderboard` (max 365 days, strictly hides other barbers' commissions). |

---

## 6. Error Handling Contract

| HTTP | Error Code | Trigger |
| :--- | :--- | :--- |
| `400` | `VALIDATION_ERROR` | Unknown `type`, `from > to`, or date range `> 365` days. |
| `401` | `UNAUTHORIZED` | Missing/expired JWT. |
| `403` | `FORBIDDEN`, `FORBIDDEN_BRANCH` | `BARBER` calling `RPT-01`, non-`BARBER` calling `RPT-02`, or `BM` requesting another branch. |

---

## 7. Acceptance Criteria (BDD) & Definition of Done (DoD)

- **AC-01 (`RPT-01` `type=cashflow` & 365-day guard):** `type=cashflow` aggregates `Payments` strictly by `Payments.PaidAt` and `Payments.BranchId` (0 JOIN); requesting a `366`-day range returns `400 VALIDATION_ERROR`.
- **AC-02 (`RPT-01` `type=revenue`):** Computes `GrossProfit = (ServiceRevenue + PosRevenue) - Cogs` using `Bookings.CompletedAt` and `Orders.CreatedAt` (`Orders.Status == 'COMPLETED'`) and lists discounted bills with `DiscountReason`.
- **AC-03 (`RPT-01` `type=productivity` + `retentionRate`):** Filters strictly by `Bookings.StartAt`, reads snapshot `Bookings.CommissionAmount`, and computes exact `retentionRate` (e.g., 1 returning customer with 2 `COMPLETED` bookings + 1 one-time customer -> `uniqueCustomers = 2`, `returningCustomers = 1`, `retentionRate = 50.0`).
- **AC-04 (`RPT-02` `type=commissions|leaderboard` Privacy):** `RPT-02?type=leaderboard` strictly omits `CommissionAmount` for all barbers while returning `COMPLETED` count, `% KPI`, and `AchievedKpi`; `BM` on `RPT-01?type=leaderboard` sees own branch only with commissions.
- **DoD:** `dotnet build`, `dotnet test` (covering `AC-01..AC-04`), `npm run lint`, `npx tsc --noEmit`, `npm run build` all pass with 0 errors; `// API_ID: RPT-01` / `RPT-02` tagged on BE & FE; Ponytail (~400 lines/file) respected.

---

## 8. Out of Scope

- AWS EC2/RDS/Nginx deployment & full UAT (`feat-009-deploy-aws-uat` — Phase 8).

---

## Migration, Rollback & Risk (v2.1.0 Minor Expansion)

- **Migration Strategy:** Additive field expansion (`retentionRate`, `uniqueCustomers`, `returningCustomers`) on `RPT-01?type=productivity` DTO and productivity table UI; preserves 29-table V4.3 schema unchanged.
- **Rollback Plan:** Remove `retentionRate` fields from `ProductivityRowDto` and FE table column while keeping `RPT-01..02` intact.
- **Key Risks:**
  1. Accidentally serializing `CommissionAmount` in `RPT-02?type=leaderboard` — mitigated by using a separate `BarberLeaderboardRowDto` without any commission property.
  2. Mixing the 3 time axes (`PaidAt` vs `CompletedAt`/`CreatedAt` vs `StartAt`) or counting cancelled/pre-order `Orders` in revenue — mitigated by filtering `Orders.Status == 'COMPLETED'` and asserting all 3 axes + `retentionRate` in `Phase7Tests.cs`.

---

## Changelog

### v2.2.0 (2026-12-17)
- **Merged `plans/261217-bang-luong-excel/plan.md` & Revenue Export Sync (`API_REGISTRY.md` `v2.4.0`):**
  - Added `RPT-01?type=payroll` (BE `PayrollDto`, BM branch-scoped, excludes managers, commissions by `Bookings.CompletedAt`, salaries not stored in DB) and FE 4-sheet Excel export (`usePayrollExport.ts`: *Bảng lương*, *Mức lương*, *Chấm công*, *Hoa hồng*; *"TẠM TÍNH"* warning for ongoing month).
  - Added `RPT-01?type=revenue-detail` and FE 3-sheet Excel export (`useRevenueExport.ts`: *Theo ngày*, *Theo tháng*, *Chi tiết*).
  - Noted payroll risks: no check-in/out clock (no late/overtime), schedule/leave edits post-payout alter re-exports, BHXH/PIT out of scope.

### v2.1.0 (2026-12-13)
- **V4.3 Barber Retention Rate (`RPT-01?type=productivity`):** Added `retentionRate` (`%` of customers returning to explicitly book the same barber `>= 2` times among `COMPLETED` bookings in period, V4.3 §8) along with `uniqueCustomers` and `returningCustomers`.
- Aligned references with `BUSINESS_SPEC_V4.3.md` (29 tables, 27 PolicySettings), `API_REGISTRY.md` `v2.1.0`, `Orders.Status == 'COMPLETED'` filter in `type=revenue`, and Ponytail lite-code standards.

### v2.0.0 (2026-12-10)
- **Major Breaking Change (Minimal API Consolidation):** Consolidated `6` v1.0 endpoints (`RPT-01..06`) into `2` v2.0 endpoints (`RPT-01..02`) + 365-day guard & Response Compression.

### v1.0.0 (2026-12-09)
- Initial Phase 7 specification covering `RPT-01..06`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-008-reports-leaderboard/SPEC.md` (`v2.2.0` — Merged `plans/261217-bang-luong-excel/`, added `type=payroll` & `type=revenue-detail`)
- Recommendation: Human Director approve and lock `SPEC.md` `v2.2.0` along with `PLAN.md` & `TASKS.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/Reports/ReportService.cs`, `ReportDtos.cs`, `pbs-fe/src/features/reports/usePayrollExport.ts`, `useRevenueExport.ts`, `plans/261217-bang-luong-excel/plan.md`.
- Required human decision: Approve `SPEC.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (RPT-01..02, ghép plan bảng lương Excel 4 sheet & xuất doanh thu 3 sheet).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: SPEC đã khóa APPROVED & LOCKED; dùng làm nguồn sự thật duy nhất cho PLAN/TASKS và kiểm định.
