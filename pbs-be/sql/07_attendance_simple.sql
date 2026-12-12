-- Migration: Điểm danh đơn giản theo ca (BM đánh dấu "Đã có mặt")
-- Idempotent: safe to re-run
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH('dbo.WorkSchedules', 'AttendedAt') IS NULL
BEGIN
    ALTER TABLE dbo.WorkSchedules ADD AttendedAt DATETIME2(0) NULL;
END;
GO

IF COL_LENGTH('dbo.WorkSchedules', 'AttendedByUserId') IS NULL
BEGIN
    ALTER TABLE dbo.WorkSchedules ADD AttendedByUserId INT NULL;
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = 'FK_WorkSchedules_AttendedByUser'
      AND parent_object_id = OBJECT_ID('dbo.WorkSchedules')
)
BEGIN
    ALTER TABLE dbo.WorkSchedules
        ADD CONSTRAINT FK_WorkSchedules_AttendedByUser
        FOREIGN KEY (AttendedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION;
END;
GO
