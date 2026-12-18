-- Migration: bỏ khóa tạm slot (Temporary Slot Hold) khi đặt lịch — xóa khóa chính sách SLOT_HOLD_MINUTES.
-- Idempotent: chạy lại nhiều lần an toàn.
SET NOCOUNT ON;
DELETE FROM dbo.PolicySettings WHERE PolicyKey = N'SLOT_HOLD_MINUTES';
PRINT N'Đã bỏ SLOT_HOLD_MINUTES (nếu có).';
