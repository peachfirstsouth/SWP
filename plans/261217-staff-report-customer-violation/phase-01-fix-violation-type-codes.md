---
phase: 1
title: "Sửa lệch mã loại vi phạm (code ↔ CHECK constraint)"
status: completed
priority: P1
dependencies: []
---

# Phase 1: Sửa lệch mã loại vi phạm

## Overview
Đưa mọi chỗ ghi/đọc `Violations.ViolationType` về đúng giá trị DB cho phép (`NO_SHOW`, `LATE_CANCEL`, `ABUSE_CANCEL`).
Không sửa thì No-Show / hủy muộn / tiệm hủy có vi phạm đang lỗi 500 trên SQL Server, và tính năng báo cáo (Phase 2) cũng không chạy được.

## Requirements
- Functional: ghi vi phạm thành công trên SQL Server thật; nhãn loại vi phạm hiện đúng cho cả dữ liệu seed lẫn dữ liệu mới.
- Non-functional: không đổi schema ở phase này (DB đã đúng), chỉ đổi code.

## Architecture
Một nguồn sự thật: giá trị SNAKE_CASE của `CK_Violations_Type`. Thêm hằng số trong backend để không gõ chuỗi lặp lại.

## Related Code Files
- Modify: `pbs-be/Pbs.Api/Features/Reception/ReceptionService.cs` — dòng 397 (`"NoShow"` → `"NO_SHOW"`), 427 (`"LateCancel"` → `"LATE_CANCEL"`)
- Modify: `pbs-be/Pbs.Api/Features/Bookings/BookingService.cs` — dòng 493 (`"LateCancel"` → `"LATE_CANCEL"`)
- Modify: `pbs-be/Pbs.Api/Data/Entities/PbsEntities.cs` — thêm `public static class ViolationTypes { NoShow = "NO_SHOW"; LateCancel = "LATE_CANCEL"; AbuseCancel = "ABUSE_CANCEL"; }` (Phase 2 thêm `StaffReport`)
- Modify: `pbs-fe/src/features/admin/AdminViolationsPage.tsx` — `VIOLATION_LABELS` đổi key sang `NO_SHOW`, `LATE_CANCEL`, `ABUSE_CANCEL`
- Modify: `pbs-be/Pbs.Tests/Phase3BookingTests.cs:395`, `Phase4ReceptionTests.cs:277-278` — fixture dùng giá trị SNAKE

## Implementation Steps
1. Thêm class hằng `ViolationTypes`; thay 3 chuỗi trong service bằng hằng.
2. Sửa map nhãn FE.
3. Sửa fixture test; thêm assert `ViolationType == "NO_SHOW"` sau thao tác NO_SHOW trong `Phase4ReceptionTests`.
4. Kiểm tra thật trên DB dev: tạo 1 lịch CONFIRMED quá giờ → bấm No-Show ở Điều phối → không lỗi, có dòng `Violations` mới.

## Success Criteria
- [ ] `grep "NoShow\"|LateCancel\"" pbs-be pbs-fe/src` không còn kết quả (trừ tên hàm/biến).
- [ ] `dotnet test` xanh.
- [ ] No-Show trên DB `.\P1MAN` chạy thành công, màn Vi phạm hiện nhãn "Không đến (No-Show)".

## Risk Assessment
- Dữ liệu cũ camelCase trong DB khác (nếu có) sẽ bị CHECK chặn ngay từ đầu nên thực tế không tồn tại → không cần migration dữ liệu. Kiểm bằng `SELECT DISTINCT ViolationType FROM Violations` trước khi đóng phase.
