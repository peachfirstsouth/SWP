-- Migration: bỏ 5 khóa chính sách không có code nào đọc (2026-12-17).
-- MAX_OPEN_BOOKINGS_PER_DAY, MAX_TOTAL_OPEN_BOOKINGS, NEW_CUSTOMER_MAX_OPEN, MAX_FREE_CANCELS_30D,
-- GUEST_MAX_DURATION_MINUTES (spec §3.1: Guest không còn giới hạn thời lượng dịch vụ)
-- Trần lịch mở và trần hủy miễn phí 30 ngày đã bị bỏ khỏi nghiệp vụ; giữ khóa chỉ làm Admin tưởng có tác dụng.
-- Idempotent: chạy lại nhiều lần an toàn. Sau khi chạy: khởi động lại backend (cache chính sách 10 phút).
SET NOCOUNT ON;
DELETE FROM dbo.PolicySettings
WHERE PolicyKey IN (N'MAX_OPEN_BOOKINGS_PER_DAY', N'MAX_TOTAL_OPEN_BOOKINGS', N'NEW_CUSTOMER_MAX_OPEN', N'MAX_FREE_CANCELS_30D', N'GUEST_MAX_DURATION_MINUTES');
DECLARE @remaining INT = (SELECT COUNT(*) FROM dbo.PolicySettings);
PRINT N'Đã bỏ 5 khóa chính sách không dùng. Còn lại: ' + CAST(@remaining AS NVARCHAR(10)) + N' khóa.';
