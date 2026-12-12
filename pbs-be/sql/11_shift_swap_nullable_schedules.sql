SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

-- ============================================================================
-- Migration 11: Cho phép FromScheduleId / ToScheduleId của ShiftSwapRequests
-- nhận NULL để khi duyệt nghỉ phép (HR-06) gỡ ca WorkSchedules, lịch sử đổi ca
-- đã kết thúc (APPROVED / REJECTED / CANCELLED) không gây lỗi FK_ShiftSwapRequests_*.
-- (SQL Server không hỗ trợ 2 nhánh ON DELETE SET NULL tới cùng 1 bảng nên
-- LeaveService chủ động set NULL trong Transaction trước khi xóa WorkSchedules.)
-- ============================================================================

IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_ShiftSwapRequests_DiffSchedules'
      AND parent_object_id = OBJECT_ID('dbo.ShiftSwapRequests')
)
BEGIN
    ALTER TABLE dbo.ShiftSwapRequests DROP CONSTRAINT CK_ShiftSwapRequests_DiffSchedules;
END
GO

ALTER TABLE dbo.ShiftSwapRequests ALTER COLUMN FromScheduleId INT NULL;
ALTER TABLE dbo.ShiftSwapRequests ALTER COLUMN ToScheduleId   INT NULL;
GO

ALTER TABLE dbo.ShiftSwapRequests
    ADD CONSTRAINT CK_ShiftSwapRequests_DiffSchedules
    CHECK (FromScheduleId IS NULL OR ToScheduleId IS NULL OR FromScheduleId <> ToScheduleId);
GO
