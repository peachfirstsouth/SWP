-- Migration: lưu đơn PayOS chờ vào DB (trước đây chỉ nằm trong IMemoryCache -> mất khi API restart / mã hết hạn).
-- Idempotent: chạy lại nhiều lần an toàn.
SET NOCOUNT ON;
IF OBJECT_ID(N'dbo.PayosPendingOrders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PayosPendingOrders (
        OrderCode    BIGINT        NOT NULL,
        Purpose      VARCHAR(30)   NOT NULL,
        BranchId     INT           NOT NULL,
        PayloadJson  NVARCHAR(MAX) NOT NULL,
        ExpiresAt    DATETIME2(0)  NOT NULL,
        CreatedAt    DATETIME2(0)  NOT NULL CONSTRAINT DF_PayosPendingOrders_CreatedAt DEFAULT (SYSDATETIME()),
        CONSTRAINT PK_PayosPendingOrders PRIMARY KEY CLUSTERED (OrderCode),
        CONSTRAINT FK_PayosPendingOrders_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
        CONSTRAINT CK_PayosPendingOrders_Purpose CHECK (Purpose IN ('BOOKING', 'POS'))
    );
END
PRINT N'Đã có bảng PayosPendingOrders.';
