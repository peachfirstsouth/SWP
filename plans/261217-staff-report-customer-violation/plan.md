---
title: "Staff báo cáo khách vi phạm → Admin xem & duyệt"
status: completed
priority: P1
created: 2026-12-17
blockedBy: []
blocks: []
---

# Staff báo cáo khách vi phạm → Admin xem & duyệt

## Mục tiêu
Staff/BM gửi báo cáo về một khách (thái độ xấu, thông tin giả, đặt lịch rác…) từ màn tra cứu khách hoặc chi tiết lịch.
Admin thấy danh sách "chờ duyệt" ở màn Vi phạm, rồi **Duyệt** (ghi 1 vi phạm `STAFF_REPORT`, tùy chọn khóa N ngày)
hoặc **Từ chối** (bắt buộc ghi lý do). Người báo cáo nhận thông báo kết quả. Hệ thống **không tự khóa** — giữ đúng nguyên tắc hiện tại.

## Phát hiện khi rà mã (phải sửa trước — Phase 1)
`CK_Violations_Type` trong DB chỉ nhận `NO_SHOW | LATE_CANCEL | ABUSE_CANCEL`, nhưng code ghi `"NoShow"` (`ReceptionService.cs:397`)
và `"LateCancel"` (`ReceptionService.cs:427`, `BookingService.cs:493`). Test dùng InMemory nên không bắt được.
Trên SQL Server thật: bấm **No-Show**, khách hủy muộn, tiệm hủy với lý do tính vi phạm → lỗi CHECK, cả thao tác rollback (500).
Seed `03` và DB dev dùng giá trị SNAKE; FE `AdminViolationsPage.tsx` map nhãn theo camelCase → nhãn dữ liệu seed đang hiện sai.

## Luồng nghiệp vụ
```
Staff/BM (/console/customers hoặc /console/bookings/:id)
  └─ "Báo cáo vi phạm" → chọn lý do + ghi chú (bắt buộc) → REC-08
        → CustomerReports(PENDING) + Notifications cho mọi ADMIN đang hoạt động
Admin (/console/admin/violations, tab "Báo cáo từ nhân viên (n)")
  ├─ Duyệt  → ADM-20 APPROVE (+ blockDays tùy chọn)
  │     → Violations(STAFF_REPORT) + [BlockedUntilAt = max(hiện tại, now+N)] + thông báo người báo cáo
  └─ Từ chối → ADM-20 REJECT (reviewNote bắt buộc) → thông báo người báo cáo
```

## Phases
| # | Phase | Ưu tiên | Trạng thái | Phụ thuộc |
|---|---|---|---|---|
| 1 | [Sửa lệch mã loại vi phạm](phase-01-fix-violation-type-codes.md) | P1 | completed | — |
| 2 | [DB + backend báo cáo khách](phase-02-db-backend-customer-reports.md) | P1 | completed | 1 |
| 3 | [Frontend Staff báo cáo & Admin duyệt](phase-03-frontend-report-and-review.md) | P1 | completed | 2 |
| 4 | [Test, tài liệu, Excel phân công](phase-04-tests-docs-split.md) | P2 | completed | 2, 3 |

## Quyết định thiết kế (KISS)
- **Bảng mới `CustomerReports`** thay vì nhét vào `Violations`: báo cáo chờ duyệt **không được tính** là vi phạm; chỉ khi Admin duyệt mới sinh 1 dòng `Violations` (đếm vào ngưỡng 90 ngày như mọi vi phạm khác). Bảng 31 → **32**.
- **3 endpoint mới** (70 → **73**), không tạo module mới (giữ luật ≤ 3 file/module):
  - `REC-08 POST /api/v1/console/customer-reports` — STAFF, BM (ép `BranchId` theo chi nhánh của người báo cáo) → `Features/Reception`.
  - `ADM-19 GET /api/v1/admin/customer-reports?status=` — ADMIN → `Features/Admin/AdminViolation*`.
  - `ADM-20 PATCH /api/v1/admin/customer-reports/{id}` — ADMIN, `decision = APPROVE | REJECT` → `Features/Admin/AdminViolation*`.
- Chống trùng: filtered unique index `(CustomerId, ReportedByUserId) WHERE Status = 'PENDING'` → lỗi `REPORT_ALREADY_PENDING`.
- Thông báo dùng bảng `Notifications` sẵn có (`Type = CUSTOMER_REPORT`, `CUSTOMER_REPORT_REVIEWED`).

## Câu hỏi còn mở (đã chọn mặc định, đổi được)
1. Danh mục lý do báo cáo: `ABUSIVE` (thái độ / quấy rối), `FAKE_INFO` (thông tin giả), `SPAM_BOOKING` (đặt rác / không liên lạc được), `OTHER`. → mặc định 4 lý do cố định trong code, **không** làm màn cấu hình.
2. Barber có được báo cáo không? → mặc định **không** (chỉ STAFF, BM — người tiếp khách ở quầy).
3. Khi duyệt có bắt buộc khóa không? → mặc định **không**: duyệt = ghi vi phạm; khóa là tùy chọn (ô số ngày, mặc định `BLOCK_DURATION_DAYS`).
4. Staff có màn xem lịch sử báo cáo của mình không? → mặc định **không** (YAGNI); nhận kết quả qua chuông thông báo.

## Ảnh hưởng phân công 5 người
`REC-08` + nút báo cáo → **M4 (NamDN, quầy)**. `ADM-19/20` + tab duyệt → **M5 (ThanhDT, hậu kiểm vi phạm)**. Phase 1 (sửa mã loại vi phạm) chạm cả M3, M4, M5.

## Kết quả triển khai (2026-12-17)
- `dotnet test`: 49 đạt, 0 lỗi, 4 bỏ qua (thêm `Phase8CustomerReportTests` — 6 test, gồm test NO_SHOW ghi đúng mã). `npx tsc -b`, `npm run build`, eslint các file sửa: sạch.
- Đã chạy `14_customer_reports.sql` trên DB dev; kiểm tra thật trên SQL Server: mã cũ `NoShow` bị CHECK chặn (xác nhận lỗi Phase 1 có thật), filtered unique index chặn báo cáo PENDING trùng.
- Khác plan: menu Admin không có mục Thông báo → tín hiệu chính là số "chờ duyệt" trên tab; số ngày khóa mặc định 30 trên UI (giống màn Khóa sẵn có) thay vì đọc `BLOCK_DURATION_DAYS`.
- Excel phân công: M4 900 → 930 LOC (màn Chi tiết lịch 15F/7T), M5 900 → 930 (màn Vi phạm 20F/9T); tổng 4.560; vẫn 36 bước.
