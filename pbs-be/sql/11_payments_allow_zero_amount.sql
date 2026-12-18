-- Migration: cho phép khoản thu 0₫ (giảm giá 100% rồi thu tiền mặt).
-- Trước đây CK_Payments_AmountPositive (Amount > 0) làm lịch/đơn không hoàn tất được.
-- Idempotent: chạy lại nhiều lần an toàn.
SET NOCOUNT ON;
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Payments_AmountPositive' AND parent_object_id = OBJECT_ID(N'dbo.Payments'))
    ALTER TABLE dbo.Payments DROP CONSTRAINT CK_Payments_AmountPositive;
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Payments_AmountNonNegative' AND parent_object_id = OBJECT_ID(N'dbo.Payments'))
    ALTER TABLE dbo.Payments ADD CONSTRAINT CK_Payments_AmountNonNegative CHECK (Amount >= 0);
PRINT N'Payments.Amount cho phép 0.';
