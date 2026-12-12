-- Migration: Chấm công theo ngày cho BRANCH_MANAGER (BM không có ca trong WorkSchedules)
-- Idempotent: safe to re-run
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID('dbo.ManagerAttendances', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ManagerAttendances (
        AttendanceId      INT          IDENTITY(1,1) NOT NULL,
        UserId            INT          NOT NULL,
        BranchId          INT          NOT NULL,
        WorkDate          DATE         NOT NULL,
        AttendedAt        DATETIME2(0) NOT NULL CONSTRAINT DF_ManagerAttendances_AttendedAt DEFAULT (SYSDATETIME()),
        AttendedByUserId  INT          NOT NULL,
        CONSTRAINT PK_ManagerAttendances PRIMARY KEY CLUSTERED (AttendanceId),
        CONSTRAINT UQ_ManagerAttendances_UserDate UNIQUE (UserId, WorkDate),
        CONSTRAINT FK_ManagerAttendances_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
        CONSTRAINT FK_ManagerAttendances_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
        CONSTRAINT FK_ManagerAttendances_AttendedBy FOREIGN KEY (AttendedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION
    );
END;
GO
