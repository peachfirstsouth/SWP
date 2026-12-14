-- Migration: thêm nguồn lịch PHONE (Staff đặt hộ khách qua tổng đài)
-- Idempotent: safe to re-run
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Bookings_BookingSource' AND parent_object_id = OBJECT_ID('dbo.Bookings')
      AND definition NOT LIKE '%PHONE%'
)
BEGIN
    ALTER TABLE dbo.Bookings DROP CONSTRAINT CK_Bookings_BookingSource;
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Bookings_BookingSource' AND parent_object_id = OBJECT_ID('dbo.Bookings')
)
BEGIN
    ALTER TABLE dbo.Bookings WITH CHECK ADD CONSTRAINT CK_Bookings_BookingSource
        CHECK (BookingSource IN ('ONLINE_GUEST', 'ONLINE_CUSTOMER', 'WALK_IN', 'PHONE'));
END;
GO
