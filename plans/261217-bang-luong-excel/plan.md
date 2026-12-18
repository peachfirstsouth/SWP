---
title: "Bảng lương tháng xuất Excel"
status: completed
priority: P2
created: 2026-12-17
---

# Bảng lương tháng xuất Excel

## Mục tiêu
Quản lý chi nhánh (hoặc Admin) chọn một tháng, bấm một nút, được file Excel tính lương.
Không lưu lương vào DB: đơn giá, thưởng, tạm ứng nhập ngay trong Excel.

## Công thức (đã chốt 2026-12-17)
Thợ và lễ tân: lương cứng tháng − (ca vắng × lương cứng / số ca được phân) + hoa hồng + thưởng chỉ tiêu + phụ cấp − tạm ứng − khấu trừ khác.
Nghỉ phép đã duyệt không bị trừ (ca đã bị xóa khỏi lịch). Quản lý không nằm trong file.

## File Excel
1. **Bảng lương**: mỗi người một dòng, công thức Excel, dòng tổng.
2. **Mức lương**: lương cứng, mức thưởng, chỉ tiêu. Người dùng điền.
3. **Chấm công**: từng ca có mặt / vắng / chưa tới.
4. **Hoa hồng**: từng lịch hoàn tất, lọc theo `Bookings.CompletedAt`, lấy `CommissionAmount` đã chốt.

## Việc cần làm
1. Backend: thêm `type=payroll` vào RPT-01 (BM chỉ chi nhánh mình), trả người, ca, đơn nghỉ, lịch hoàn tất. Test tổng hoa hồng khớp chi tiết và quyền BM.
2. Frontend: nút "Xuất bảng lương" và chọn tháng ở trang Năng suất (`features/reports/usePayrollExport.ts`).
3. Cập nhật `docs/API_REGISTRY.md`.

## Tiêu chí xong
- Tổng cột hoa hồng bằng tổng sheet Hoa hồng.
- Điền sheet Mức lương thì cột Thực nhận tự tính.
- Tháng chưa kết thúc: file ghi rõ "TẠM TÍNH".

## Rủi ro
- Không có giờ vào ra, chỉ tính được theo ca; không tính được đi trễ, tăng ca.
- Đổi lịch ca hoặc duyệt nghỉ sau khi đã trả lương làm file xuất lại khác bản đã trả: lưu file đã chốt.
- BHXH, thuế TNCN ngoài phạm vi, kế toán tự tính.

## Còn để người dùng điền
Mức lương cứng và thưởng, nhập trong sheet `Mức lương`.
