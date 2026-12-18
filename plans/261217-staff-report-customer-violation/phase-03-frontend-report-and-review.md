---
phase: 3
title: "Frontend: Staff báo cáo & Admin duyệt"
status: completed
priority: P1
dependencies: [2]
---

# Phase 3: Frontend Staff báo cáo & Admin duyệt

## Overview
Nút "Báo cáo vi phạm" cho Staff/BM ở 2 chỗ tiếp xúc khách, và tab "Báo cáo từ nhân viên" có số đếm chờ duyệt ở màn Vi phạm của Admin.

## Requirements
- Functional:
  - **Staff/BM** — `/console/customers` (dòng khách mở rộng) và `/console/bookings/:id` (gắn sẵn `bookingId`): nút "Báo cáo vi phạm" → modal: chọn lý do (4 lựa chọn), ghi chú bắt buộc (đếm ký tự /500), nút Gửi. Thành công → toast "Đã gửi báo cáo, chờ Admin duyệt". Lỗi `REPORT_ALREADY_PENDING` hiện rõ.
  - **Admin** — `/console/admin/violations`: tab mới "Báo cáo từ nhân viên (n)" với n = số `PENDING`. Bộ lọc trạng thái (Chờ duyệt / Đã duyệt / Đã từ chối). Mỗi dòng: thời gian, khách + SĐT, vi phạm 90 ngày, đang khóa đến, chi nhánh, người báo cáo, lý do, ghi chú, link mã lịch.
  - Hành động dòng PENDING: **Duyệt** (checkbox "Khóa đặt online" + số ngày, mặc định `BLOCK_DURATION_DAYS` từ bootstrap; ghi chú tùy chọn) và **Từ chối** (ghi chú bắt buộc). Sau thao tác: refetch danh sách báo cáo + danh sách khách/vi phạm.
  - Admin vào từ chuông thông báo (`Type = CUSTOMER_REPORT`) → mở thẳng tab báo cáo.
- Non-functional: theo `FRONTEND_STANDARDS.md` — gọi API chỉ qua `src/api/*.api.ts` có `// API_ID`; mỗi màn ≤ 3 file; CSS Modules; dùng lại `AdminModal` / lớp modal sẵn có.

## Architecture
- `src/api/reception.api.ts`: `createCustomerReport()` `// REC-08`.
- `src/api/admin.api.ts`: `getCustomerReports()` `// ADM-19`, `reviewCustomerReport()` `// ADM-20`.
- `src/types/reception.ts` / `types/admin.ts`: `CustomerReportReason`, `CustomerReport`.
- Modal báo cáo dùng chung: `src/features/reception/ReportCustomerModal.tsx` (nhận `customerId`, `bookingId?`, `customerName`) — import từ CustomersPage và ConsoleBookingDetailPage.
- Tab Admin: thêm vào `AdminViolationsPage.tsx`; nếu file vượt ~450 dòng thì tách `AdminCustomerReportsTab.tsx` cùng thư mục.

## Related Code Files
- Create: `pbs-fe/src/features/reception/ReportCustomerModal.tsx`
- Create (nếu cần tách): `pbs-fe/src/features/admin/AdminCustomerReportsTab.tsx`
- Modify: `pbs-fe/src/features/reception/CustomersPage.tsx`, `pbs-fe/src/features/console-booking/ConsoleBookingDetailPage.tsx`
- Modify: `pbs-fe/src/features/admin/AdminViolationsPage.tsx` (+ `.module.css`)
- Modify: `pbs-fe/src/api/{reception.api.ts, admin.api.ts}`, `pbs-fe/src/types/{reception.ts, admin.ts}`
- Modify: `pbs-fe/src/features/notifications/NotificationsPage.tsx` — link theo `type` (`CUSTOMER_REPORT` → tab báo cáo)

## Implementation Steps
1. Thêm type + hàm API.
2. Viết `ReportCustomerModal` (react-query mutation, `getErrorMessage`).
3. Gắn nút vào CustomersPage (chỉ STAFF/BM) và ConsoleBookingDetailPage (chỉ STAFF/BM).
4. Thêm tab báo cáo + bộ lọc + 2 hành động ở AdminViolationsPage; đếm PENDING trên tiêu đề tab.
5. Liên kết thông báo.
6. `npm run build` + `eslint` các file đã sửa.

## Success Criteria
- [ ] Staff gửi được báo cáo từ cả 2 màn; Barber/Admin không thấy nút.
- [ ] Admin thấy số chờ duyệt, duyệt có/không khóa, từ chối bắt buộc ghi chú; danh sách khách cập nhật vi phạm & trạng thái khóa ngay.
- [ ] Build & lint sạch.

## Risk Assessment
- `AdminViolationsPage.tsx` đã 366 dòng → tách tab ra file riêng nếu cần để giữ dễ đọc.
- Admin không có `branchId` → modal báo cáo không hiển thị cho Admin (Admin xử lý trực tiếp bằng Khóa/Ân xá sẵn có).
