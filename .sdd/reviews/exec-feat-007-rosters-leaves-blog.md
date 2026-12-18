# Execution Completion Review — `feat-007-rosters-leaves-blog` (Phase 6 — API v2.1 / V4.3)

> **Feature Slug:** `feat-007-rosters-leaves-blog`
> **Spec Version:** `2.1.0` (`APPROVED & LOCKED`)
> **Executed At:** 2026-12-13T21:48:00+07:00
> **Database:** `.\P1MAN / PhantomBarberDb` (0 bảng mới — dùng sẵn 29 bảng V4.3)
> **Verification Status:** `PASS`

---

## 1. Deliverables

- **Backend (`pbs-be/`):**
  - `Features/Rosters/{RosterDtos,RosterService,ShiftSwapService,RostersController}.cs` (`// API_ID: HR-01..03, HR-07..08`):
    - Hợp nhất toàn bộ `HR-01` (`?view=shifts|weekly|schedules|swaps`) vào `RostersController` và gỡ route tạm khỏi `AdminTeamController`.
    - `HR-02` tạo bảng phân ca tuần (bắt buộc Thứ Hai, chặn trùng `(BranchId, WeekStartDate)`).
    - `HR-03` `REGISTER` (chặn quá hạn, ngày nghỉ lễ, ghi đè `ShiftRegistrations` trong 1 DB Transaction) và `PUBLISH` (kiểm tra overlap/nghỉ trưa >= 60p, cảnh báo `409 ROSTER_UNDER_MIN_SHIFTS` khi thiếu ca tối thiểu, ghi `WorkSchedules` + `Notifications`).
    - `HR-07` & `HR-08` quy trình đổi ca chéo 3 bước (`PENDING_PEER -> PENDING_MANAGER -> APPROVED`) cùng chi nhánh, cùng vai trò (`SWAP_ROLE_MISMATCH`), kiểm đủ 3 rào chắn (`SWAP_SHIFT_OVERLAP`, `SWAP_LUNCH_BREAK_VIOLATION`, `SWAP_BARBER_HAS_ASSIGNED_BOOKINGS`), và hoán đổi `WorkSchedules` nguyên tử (remove + `SaveChanges` + insert) trong 1 DB Transaction.
  - `Features/Leaves/{LeaveDtos,LeaveService,LeavesController}.cs` (`// API_ID: HR-04..06`): gửi đơn chống trùng ngày (`409 LEAVE_DATE_OVERLAP`), rút đơn (`WITHDRAW`), duyệt đơn có rào chắn lịch chỉ định (`LEAVE_BARBER_HAS_ASSIGNED_BOOKINGS`) + năng lực chi nhánh (`LEAVE_CAPACITY_CONFLICT`), tự động xóa `WorkSchedules` và gửi `Notifications`.
  - `Features/Blog/{BlogManageDtos,BlogManageService,BlogManageController}.cs` (`// API_ID: CNT-01..04`): quy trình Blog 2 bước (`DRAFT -> PENDING -> PUBLISHED/REJECTED`), tạo slug duy nhất, xóa ngay `IMemoryCache` (`CacheKeys.PublicPostsVersion` + `CacheKeys.PublicPostSlug`) khi duyệt/sửa/xóa bài `PUBLISHED`.
  - `Features/Notifications/{NotificationsService,NotificationsController}.cs` (`// API_ID: CNT-06..07`): xem thông báo riêng từng tài khoản + `unreadCount`, đánh dấu đã đọc 1 hoặc tất cả (`{ all: true }`).
  - `Pbs.Tests/Phase6Tests.cs`: `4` xUnit tests mới (tổng `27/27` PASS).
- **Frontend (`pbs-fe/`):**
  - `src/types/hr.ts`, `src/api/hr.api.ts` (`// API_ID: HR-01..08`), `src/api/content.api.ts` (`// API_ID: CNT-01..07`).
  - `src/features/rosters/{HrPages.module.css,MyShiftsPage.tsx,RosterManagePage.tsx}` (`/console/my-shifts`, `/console/rosters`).
  - `src/features/leaves/{MyLeavesPage.tsx,LeaveApprovalPage.tsx}` (`/console/my-leaves`, `/console/leaves`).
  - `src/features/blog-console/{BlogWritePage.tsx,BlogApprovalPage.tsx}` (`/console/blog/write`, `/console/blog/approval`).
  - `src/features/notifications/NotificationsPage.tsx` (`/console/notifications`).
  - Gắn đủ 7 route theo `RequireRole` trong `src/router.tsx` và menu sidebar trong `src/layouts/Layouts.tsx`.

## 2. Verification Evidence

| Kiểm định | Kết quả | Chi tiết |
| :--- | :--- | :--- |
| `dotnet build pbs-be/Pbs.sln` | `PASS` | `0` warnings, `0` errors. |
| `dotnet test pbs-be/Pbs.sln` | `PASS` | `27/27` xUnit tests PASS (`4` P1 + `4` P2 + `6` P3 + `5` P4 + `4` P5 + `4` P6). |
| `npm run lint` (`pbs-fe`) | `PASS` | `0` errors, `0` warnings. |
| `npx tsc --noEmit` (`pbs-fe`) | `PASS` | `0` errors. |
| `npm run build` (`pbs-fe`) | `PASS` | Vite build thành công (`dist/`). |

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: Nghiệm thu thực thi `feat-007-rosters-leaves-blog` (`v2.1.0` — `TASK-001..TASK-005`)
- Recommendation: Human Director ghi nhận `APPROVED` để đóng Phase 6 V4.3 (`feat-007-rosters-leaves-blog`) và sẵn sàng duyệt sang Phase 7 (`feat-008-reports-leaderboard`).
- Evidence: `dotnet build`, `dotnet test` (`27/27`), `npm run lint`, `npx tsc --noEmit`, `npm run build` đều đạt `PASS` 100%.
- Risks and assumptions: `ShiftSwapRequests` dùng đúng các cột hiện có trên schema 29 bảng V4.3; `ReviewNote` khi từ chối được truyền trực tiếp vào nội dung `Notifications`.
- Required human decision: Human Director nghiệm thu `APPROVED` cho `feat-007-rosters-leaves-blog` (`v2.1.0`).

## Human Final Review
- Status: APPROVED
- Decision: Nghiệm thu hoàn tất Phase 6 V4.3 (`feat-007-rosters-leaves-blog` v2.1.0: HR-01..08, CNT-01..04, CNT-06..07, 27/27 xUnit PASS & FE lint/tsc/build PASS) và mở khóa Phase 7 (`feat-008-reports-leaderboard`).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-13T23:00:26+07:00
- Follow-up: Duyệt SPEC/PLAN/TASKS `feat-008-reports-leaderboard` (v2.1.0) và triển khai Phase 7.
