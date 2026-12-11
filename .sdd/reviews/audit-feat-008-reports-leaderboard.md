# SDD Audit Report — `feat-008-reports-leaderboard` (Phase 7)

> **Feature Slug:** `feat-008-reports-leaderboard`
> **Spec Version:** `1.0.0`
> **Audited At:** `2026-12-09T16:08:00+07:00`
> **Overall Audit Verdict:** `PASS` (0 Layer 1 `FAIL`; toàn bộ kỹ thuật `ENG-03` & test coverage đạt `PASS`; chỉ còn cổng `GOV-01` chờ `Human Final Review`)

---

## 1. Tóm tắt Kết quả theo 3 Tầng Hiến pháp (`CONSTITUTION.md`)

| Tầng / Quy tắc | Trạng thái | Bằng chứng chính |
| :--- | :--- | :--- |
| **Layer 1 — `SEC-01`** (Secret & Ẩn dữ liệu nhạy cảm) | `PASS` | Không hardcode secret; `BarberNote` không xuất hiện; `ReportService.cs` (L353, L372) trả `CommissionAmount = null` cho `BARBER` trên `RPT-06` và `LeaderboardAndCommissionsPages.tsx` (L118, L146) ẩn cột Hoa hồng. |
| **Layer 1 — `SEC-02`** (Phân quyền & Cô lập chi nhánh) | `PASS` | `ReportsController.cs` gắn `[Authorize(Roles = ...)]` khớp `API_REGISTRY.md`; `ResolveScopedBranchId` ép `currentUser.BranchId` cho `BRANCH_MANAGER` ở `RPT-01..04`; `RPT-05` lọc `b.BarberId == currentUser.UserId`; `RPT-06` khóa `BRANCH_MANAGER` vào chi nhánh mình. |
| **Layer 1 — `GOV-02`** (Single Source of Truth & Anti-Hallucination) | `PASS` | Đúng 6 endpoint `RPT-01..06` ở cả `ReportsController.cs` và `pbs-fe/src/api/reports.api.ts`, đều gắn `// API_ID: RPT-01..06`. 0 bảng/cột SQL mới. |
| **Layer 1 — `GOV-01`** (Human Final Review) | `PENDING HUMAN REVIEW` | Chờ Human Director ghi nhận `APPROVED` cho Phase 7 (`exec-feat-008-reports-leaderboard.md` và báo cáo audit này). |
| **Layer 2 — `ARC-01`** (BE Modular Monolith Feature Slice) | `PASS` | 3 file phẳng trong `pbs-be/Pbs.Api/Features/Reports/` (`ReportDtos.cs`, `ReportService.cs`, `ReportsController.cs`), Controller mỏng, đăng ký DI trong `Program.cs` (L63), không dùng MediatR/AutoMapper/Generic Repository. |
| **Layer 2 — `ARC-02`** (FE CSS Modules, Ponytail, Dark Room) | `PASS` | Mọi HTTP call đi qua `src/api/reports.api.ts`; mọi file ≤ 319 dòng (đạt ngưỡng ≤ 400); đúng token "The Dark Room", `lining-nums tabular-nums`, `prefers-reduced-motion: reduce`; có banner chú thích gốc thời gian cố định trên 3 báo cáo chính, Leaderboard và MyCommissions. |
| **Layer 3 — `ENG-01` & `ENG-02`** (Error contract & EARS trace) | `PASS` | Trả `ApiResponse<T>.Ok(...)`, ném `BusinessException` (`INVALID_DATE_RANGE` 400, `FORBIDDEN` 403), có `@ears` và `// API_ID:` trace, đặt tên trường khớp `BUSINESS_SPEC_V4.2.md`. |
| **Layer 3 — `ENG-03`** (Verification Commands) | `PASS` | `dotnet build Pbs.sln` (Debug): `0 warnings, 0 errors`; `dotnet test Pbs.sln --no-build`: `30/30 PASS` (đã bao phủ đủ `RPT-01..06`); `npm run lint`: `0 errors`; `npx tsc --noEmit`: `0 errors`; `npm run build`: `PASS` (`2.96s`). |

---

## 2. Lịch sử Khắc phục Findings

1. **Finding 1 (`ENG-03` Debug file lock) — `RESOLVED`:** Đã dừng tiến trình cũ `Pbs.Api (PID 11120)` và chạy lại `dotnet build Pbs.sln` (Debug) đạt `0 warnings, 0 errors`.
2. **Finding 2 (Test coverage `RPT-01` & `RPT-04`) — `RESOLVED`:** Đã bổ sung 2 xUnit test trong `pbs-be/Pbs.Tests/Phase7Tests.cs`:
   - `RPT01_Dashboard_AdminComparesBranches_And_BmIsScopedToOwnBranch`
   - `RPT04_BarberProductivity_FiltersByStartAt_And_ReadsSnapshotCommission` (kiểm chứng lọc đúng theo `Bookings.StartAt` khi `StartAt` và `CompletedAt` khác ngày, đồng thời đọc đúng cột snapshot `CommissionAmount`).
   Tổng bộ test tăng từ `28/28` lên `30/30 PASS`.
3. **Finding 3 (`GOV-01` Human Final Review) — `OPEN (Waiting on Human)`:** Chờ Human Director xác nhận duyệt Phase 7 qua `/sdd-review`.

---

## 3. Kiểm tra Độc lập 3 Gốc Thời gian (§8.1) & Bảo mật Leaderboard (§8.2)

- **`RPT-01` Dashboard:** `ReportService.cs` L52–L110 tính đúng `today`/`week`/`month`, so sánh chi nhánh cho `ADMIN`, ép phạm vi chi nhánh cho `BRANCH_MANAGER`. Đã có unit test.
- **`RPT-02` Cashflow:** `ReportService.cs` L119–L124 chỉ truy vấn `db.Payments` (0 JOIN), lọc `Status == "PAID"`, `PaidAt >= fromDt && PaidAt < toExcl`, và `BranchId == scopedBranch`. Đã có unit test.
- **`RPT-03` Revenue/COGS:** `ReportService.cs` L157–L186 lọc dịch vụ theo `Bookings.CompletedAt` (`Status == "COMPLETED"`), POS theo `Orders.CreatedAt`, tính `COGS = SUM(OrderItems.Quantity * UnitCost)`, `GrossProfit = TotalRevenue - Cogs`, đọc snapshot `CommissionAmount`, liệt kê `DiscountedBills` (`DiscountAmount > 0`). Đã có unit test.
- **`RPT-04` Barber Productivity:** `ReportService.cs` L228–L240 lọc `Status == "COMPLETED"` theo `Bookings.StartAt`, cộng dồn snapshot `CommissionAmount`. Đã có unit test.
- **`RPT-05` My Commissions:** `ReportService.cs` L283–L290 lọc `BarberId == currentUser.UserId && Status == "COMPLETED"` theo `Bookings.CompletedAt`, trả `CommissionPercentSnapshot` và `CommissionAmount`. Đã có unit test.
- **`RPT-06` Leaderboard:** `ReportService.cs` L328–L384 đọc `BARBER_MONTHLY_KPI_BOOKINGS` từ `PolicySettings`, lọc `Status == "COMPLETED"` theo `Bookings.StartAt`, ẩn `CommissionAmount` (`null`) khi `Role == "BARBER"`, khóa `BRANCH_MANAGER` vào chi nhánh mình. Đã có unit test.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/reviews/audit-feat-008-reports-leaderboard.md` (Phase 7 SDD Audit)
- Recommendation: Phê duyệt đóng Phase 7 (`feat-008-reports-leaderboard`) và chuyển sang Phase 8 (đóng gói & triển khai AWS EC2 + AWS RDS + Cloudflare).
- Evidence: `dotnet build Pbs.sln` (Debug, 0 warnings/0 errors), `dotnet test Pbs.sln --no-build` (`30/30 PASS`), `npm run lint` (`0 errors`), `npx tsc --noEmit` (`0 errors`), `npm run build` (`PASS`).
- Risks and assumptions: Unit test chạy trên EF Core InMemory; bước nghiệm thu UAT trên SQL Server thật nằm trong phạm vi Phase 8.
- Alternatives considered: Không có.
- Required human decision: Human Director ghi nhận `APPROVED` trong `Human Final Review` để đóng Phase 7.

## Human Final Review
- Status: APPROVED
- Decision: Đã duyệt báo cáo audit Phase 7 (feat-008-reports-leaderboard), 0 Layer 1 FAIL, 30/30 xUnit tests PASS, cho phép đóng Phase 7.
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-09T21:59:51+07:00
- Follow-up: Đóng Phase 7, cập nhật Master Feature Registry thành DONE và bắt đầu Phase 8 (Deploy AWS EC2 + AWS RDS + Cloudflare + UAT).
