-- Migration: Staff/BM báo cáo khách vi phạm, Admin duyệt (2026-12-17).
-- 1) Thêm loại vi phạm STAFF_REPORT vào CK_Violations_Type.
-- 2) Tạo bảng CustomerReports + 2 index.
-- Idempotent: chạy lại nhiều lần an toàn. DB dựng mới từ 01 đã có sẵn, không cần chạy.
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;  -- bắt buộc cho filtered index
SET ANSI_NULLS ON;

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Violations_Type'
           AND definition NOT LIKE N'%STAFF_REPORT%')
BEGIN
    ALTER TABLE dbo.Violations DROP CONSTRAINT CK_Violations_Type;
    ALTER TABLE dbo.Violations ADD CONSTRAINT CK_Violations_Type
        CHECK (ViolationType IN ('NO_SHOW', 'LATE_CANCEL', 'ABUSE_CANCEL', 'STAFF_REPORT'));
END

IF OBJECT_ID(N'dbo.CustomerReports', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CustomerReports (
        ReportId          INT           IDENTITY(1,1) NOT NULL,
        CustomerId        INT           NOT NULL,
        BookingId         INT           NULL,
        BranchId          INT           NOT NULL,
        ReportedByUserId  INT           NOT NULL,
        ReasonCode        VARCHAR(30)   NOT NULL,
        Note              NVARCHAR(500) NOT NULL,
        Status            VARCHAR(20)   NOT NULL CONSTRAINT DF_CustomerReports_Status DEFAULT ('PENDING'),
        ReviewedByUserId  INT           NULL,
        ReviewNote        NVARCHAR(300) NULL,
        ReviewedAt        DATETIME2(0)  NULL,
        ViolationId       INT           NULL,
        CreatedAt         DATETIME2(0)  NOT NULL CONSTRAINT DF_CustomerReports_CreatedAt DEFAULT (SYSDATETIME()),
        CONSTRAINT PK_CustomerReports PRIMARY KEY CLUSTERED (ReportId),
        CONSTRAINT FK_CustomerReports_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers (CustomerId) ON DELETE NO ACTION,
        CONSTRAINT FK_CustomerReports_Bookings FOREIGN KEY (BookingId) REFERENCES dbo.Bookings (BookingId) ON DELETE NO ACTION,
        CONSTRAINT FK_CustomerReports_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
        CONSTRAINT FK_CustomerReports_Reporter FOREIGN KEY (ReportedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
        CONSTRAINT FK_CustomerReports_Reviewer FOREIGN KEY (ReviewedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
        CONSTRAINT FK_CustomerReports_Violations FOREIGN KEY (ViolationId) REFERENCES dbo.Violations (ViolationId) ON DELETE NO ACTION,
        CONSTRAINT CK_CustomerReports_Reason CHECK (ReasonCode IN ('ABUSIVE', 'FAKE_INFO', 'SPAM_BOOKING', 'OTHER')),
        CONSTRAINT CK_CustomerReports_Status CHECK (Status IN ('PENDING', 'APPROVED', 'REJECTED'))
    );
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_CustomerReports_PendingPerReporter' AND object_id = OBJECT_ID(N'dbo.CustomerReports'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_CustomerReports_PendingPerReporter
        ON dbo.CustomerReports (CustomerId, ReportedByUserId) WHERE Status = 'PENDING';

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerReports_Status_CreatedAt' AND object_id = OBJECT_ID(N'dbo.CustomerReports'))
    CREATE NONCLUSTERED INDEX IX_CustomerReports_Status_CreatedAt
        ON dbo.CustomerReports (Status, CreatedAt DESC);
PRINT N'Đã có bảng CustomerReports và loại vi phạm STAFF_REPORT.';
