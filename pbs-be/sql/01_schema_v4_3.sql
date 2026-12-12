SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- ============================================================================
-- Phantom Barber (PBS) — Database Schema V4.3
-- Target: Microsoft SQL Server 2019+/2022+ / AWS RDS (SE Asia Standard Time, UTC+7)
-- Policy: 32 tables (đã gộp migration 06-12, 14), 0 static enum lookup tables, ON DELETE NO ACTION on tx tables,
--         DECIMAL(18,0) VND currency, DATETIME2(0) DEFAULT SYSDATETIME(), fail-fast.
-- ============================================================================

-- ============================================================================
-- TIER 1: Root Master & Configuration Tables (5 tables)
-- ============================================================================

CREATE TABLE dbo.Branches (
    BranchId             INT            IDENTITY(1,1) NOT NULL,
    Code                 VARCHAR(30)    NOT NULL,
    Name                 NVARCHAR(150)  NOT NULL,
    Address              NVARCHAR(300)  NOT NULL,
    Phone                VARCHAR(20)    NOT NULL,
    OpenTime             TIME(0)        NOT NULL,
    CloseTime            TIME(0)        NOT NULL,
    WalkInPausedDate     DATE           NULL,
    HandoverNote         NVARCHAR(500)  NULL,
    HandoverDate         DATE           NULL,
    HandoverByUserId     INT            NULL,
    HandoverAckByUserId  INT            NULL,
    IsActive             BIT            NOT NULL CONSTRAINT DF_Branches_IsActive DEFAULT (1),
    CreatedAt            DATETIME2(0)   NOT NULL CONSTRAINT DF_Branches_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt            DATETIME2(0)   NOT NULL CONSTRAINT DF_Branches_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Branches PRIMARY KEY CLUSTERED (BranchId),
    CONSTRAINT UQ_Branches_Code UNIQUE (Code),
    CONSTRAINT CK_Branches_OpenCloseTime CHECK (CloseTime > OpenTime)
);

CREATE TABLE dbo.Categories (
    CategoryId    INT           IDENTITY(1,1) NOT NULL,
    Type          VARCHAR(30)   NOT NULL,
    Name          NVARCHAR(120) NOT NULL,
    DisplayOrder  INT           NOT NULL CONSTRAINT DF_Categories_DisplayOrder DEFAULT (0),
    IsActive      BIT           NOT NULL CONSTRAINT DF_Categories_IsActive DEFAULT (1),
    CreatedAt     DATETIME2(0)  NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt     DATETIME2(0)  NOT NULL CONSTRAINT DF_Categories_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Categories PRIMARY KEY CLUSTERED (CategoryId),
    CONSTRAINT CK_Categories_Type CHECK (Type IN ('SERVICE', 'PRODUCT'))
);

CREATE TABLE dbo.CancelReasons (
    CancelReasonId  INT           IDENTITY(1,1) NOT NULL,
    Code            VARCHAR(50)   NOT NULL,
    Label           NVARCHAR(200) NOT NULL,
    ApplicableTo    VARCHAR(30)   NOT NULL,
    HasViolation    BIT           NOT NULL,
    IsActive        BIT           NOT NULL CONSTRAINT DF_CancelReasons_IsActive DEFAULT (1),
    CONSTRAINT PK_CancelReasons PRIMARY KEY CLUSTERED (CancelReasonId),
    CONSTRAINT UQ_CancelReasons_Code UNIQUE (Code),
    CONSTRAINT CK_CancelReasons_ApplicableTo CHECK (ApplicableTo IN ('CUSTOMER', 'SHOP', 'BOTH'))
);

CREATE TABLE dbo.Shifts (
    ShiftId    INT           IDENTITY(1,1) NOT NULL,
    Name       NVARCHAR(100) NOT NULL,
    StartTime  TIME(0)       NOT NULL,
    EndTime    TIME(0)       NOT NULL,
    IsActive   BIT           NOT NULL CONSTRAINT DF_Shifts_IsActive DEFAULT (1),
    CONSTRAINT PK_Shifts PRIMARY KEY CLUSTERED (ShiftId),
    CONSTRAINT CK_Shifts_EndAfterStart CHECK (EndTime > StartTime)
);

CREATE TABLE dbo.PolicySettings (
    PolicyKey        VARCHAR(64)    NOT NULL,
    PolicyValue      NVARCHAR(100)  NOT NULL,
    Description      NVARCHAR(300)  NULL,
    UpdatedByUserId  INT            NULL,
    UpdatedAt        DATETIME2(0)   NOT NULL CONSTRAINT DF_PolicySettings_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_PolicySettings PRIMARY KEY CLUSTERED (PolicyKey)
);

-- ============================================================================
-- TIER 2: Organization & People Tables (5 tables)
-- ============================================================================

CREATE TABLE dbo.Users (
    UserId            INT           IDENTITY(1,1) NOT NULL,
    Role              VARCHAR(30)   NOT NULL,
    BranchId          INT           NULL,
    FullName          NVARCHAR(150) NOT NULL,
    MobilePhone       VARCHAR(20)   NOT NULL,
    Email             NVARCHAR(255) NULL,
    PasswordHash      NVARCHAR(255) NOT NULL,
    AvatarUrl         NVARCHAR(500) NULL,
    FailedLoginCount  INT           NOT NULL CONSTRAINT DF_Users_FailedLoginCount DEFAULT (0),
    LockoutEndAt      DATETIME2(0)  NULL,
    IsActive          BIT           NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
    CreatedAt         DATETIME2(0)  NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt         DATETIME2(0)  NOT NULL CONSTRAINT DF_Users_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Users PRIMARY KEY CLUSTERED (UserId),
    CONSTRAINT UQ_Users_MobilePhone UNIQUE (MobilePhone),
    CONSTRAINT FK_Users_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT CK_Users_Role CHECK (Role IN ('CUSTOMER', 'BARBER', 'STAFF', 'BRANCH_MANAGER', 'ADMIN')),
    CONSTRAINT CK_Users_StaffBranchRequired CHECK (Role NOT IN ('BARBER', 'STAFF', 'BRANCH_MANAGER') OR BranchId IS NOT NULL),
    CONSTRAINT CK_Users_FailedLoginCount CHECK (FailedLoginCount >= 0)
);

CREATE UNIQUE NONCLUSTERED INDEX UX_Users_Email
    ON dbo.Users (Email)
    WHERE Email IS NOT NULL;

ALTER TABLE dbo.Branches
    ADD CONSTRAINT FK_Branches_HandoverByUser
        FOREIGN KEY (HandoverByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
        CONSTRAINT FK_Branches_HandoverAckByUser
        FOREIGN KEY (HandoverAckByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION;

ALTER TABLE dbo.PolicySettings
    ADD CONSTRAINT FK_PolicySettings_UpdatedByUser
        FOREIGN KEY (UpdatedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION;

CREATE TABLE dbo.BranchClosures (
    ClosureId        INT           IDENTITY(1,1) NOT NULL,
    BranchId         INT           NULL,
    ClosureDate      DATE          NOT NULL,
    ClosureEndDate   DATE          NOT NULL,
    Reason           NVARCHAR(300) NOT NULL,
    CreatedByUserId  INT           NOT NULL,
    CreatedAt        DATETIME2(0)  NOT NULL CONSTRAINT DF_BranchClosures_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_BranchClosures PRIMARY KEY CLUSTERED (ClosureId),
    CONSTRAINT CK_BranchClosures_DateRange CHECK (ClosureEndDate >= ClosureDate),
    CONSTRAINT FK_BranchClosures_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_BranchClosures_CreatedByUser FOREIGN KEY (CreatedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION
);

CREATE TABLE dbo.AuthTokens (
    AuthTokenId  INT           IDENTITY(1,1) NOT NULL,
    UserId       INT           NULL,
    TokenHash    VARCHAR(255)  NOT NULL,
    TokenType    VARCHAR(30)   NOT NULL,
    TargetPhone  VARCHAR(20)   NULL,
    ExpiresAt    DATETIME2(0)  NOT NULL,
    RevokedAt    DATETIME2(0)  NULL,
    CreatedAt    DATETIME2(0)  NOT NULL CONSTRAINT DF_AuthTokens_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_AuthTokens PRIMARY KEY CLUSTERED (AuthTokenId),
    CONSTRAINT UQ_AuthTokens_TokenHash UNIQUE (TokenHash),
    CONSTRAINT FK_AuthTokens_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_AuthTokens_TokenType CHECK (TokenType IN ('REFRESH', 'OTP_REGISTER', 'OTP_RESET'))
);

CREATE TABLE dbo.Customers (
    CustomerId             INT           IDENTITY(1,1) NOT NULL,
    UserId                 INT           NULL,
    GuestFullName          NVARCHAR(150) NULL,
    GuestMobilePhone       VARCHAR(20)   NULL,
    AllergyTags            NVARCHAR(200) NULL,
    AllergyNote            NVARCHAR(300) NULL,
    CompletedBookingCount  INT           NOT NULL CONSTRAINT DF_Customers_CompletedBookingCount DEFAULT (0),
    BlockedUntilAt         DATETIME2(0)  NULL,
    CreatedAt              DATETIME2(0)  NOT NULL CONSTRAINT DF_Customers_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt              DATETIME2(0)  NOT NULL CONSTRAINT DF_Customers_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Customers PRIMARY KEY CLUSTERED (CustomerId),
    CONSTRAINT FK_Customers_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Customers_CompletedCount CHECK (CompletedBookingCount >= 0)
);

CREATE TABLE dbo.Barbers (
    BarberId   INT           NOT NULL,
    TierLevel  VARCHAR(30)   NOT NULL,
    Bio        NVARCHAR(500) NULL,
    IsWorking  BIT           NOT NULL CONSTRAINT DF_Barbers_IsWorking DEFAULT (1),
    CreatedAt  DATETIME2(0)  NOT NULL CONSTRAINT DF_Barbers_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt  DATETIME2(0)  NOT NULL CONSTRAINT DF_Barbers_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Barbers PRIMARY KEY CLUSTERED (BarberId),
    CONSTRAINT FK_Barbers_Users FOREIGN KEY (BarberId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Barbers_TierLevel CHECK (TierLevel IN ('JUNIOR', 'SENIOR', 'MASTER'))
);

-- ============================================================================
-- TIER 3: Catalog & Capability Tables (3 tables)
-- ============================================================================

CREATE TABLE dbo.Services (
    ServiceId        INT            IDENTITY(1,1) NOT NULL,
    CategoryId       INT            NOT NULL,
    Name             NVARCHAR(150)  NOT NULL,
    Description      NVARCHAR(500)  NULL,
    ImageUrl         NVARCHAR(500)  NULL,
    DurationMinutes  INT            NOT NULL,
    Price            DECIMAL(18,0)  NOT NULL,
    HasChemical      BIT            NOT NULL CONSTRAINT DF_Services_HasChemical DEFAULT (0),
    IsActive         BIT            NOT NULL CONSTRAINT DF_Services_IsActive DEFAULT (1),
    CreatedAt        DATETIME2(0)   NOT NULL CONSTRAINT DF_Services_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt        DATETIME2(0)   NOT NULL CONSTRAINT DF_Services_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Services PRIMARY KEY CLUSTERED (ServiceId),
    CONSTRAINT FK_Services_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories (CategoryId) ON DELETE NO ACTION,
    CONSTRAINT CK_Services_DurationMultiple20 CHECK (DurationMinutes > 0 AND DurationMinutes % 20 = 0),
    CONSTRAINT CK_Services_PriceNonNegative CHECK (Price >= 0)
);

CREATE TABLE dbo.Products (
    ProductId       INT            IDENTITY(1,1) NOT NULL,
    CategoryId      INT            NOT NULL,
    Sku             VARCHAR(50)    NOT NULL,
    Name            NVARCHAR(150)  NOT NULL,
    Description     NVARCHAR(500)  NULL,
    ImageUrl        NVARCHAR(500)  NULL,
    UnitPrice       DECIMAL(18,0)  NOT NULL,
    CostPrice       DECIMAL(18,0)  NOT NULL,
    RequiresAge18   BIT            NOT NULL CONSTRAINT DF_Products_RequiresAge18 DEFAULT (0),
    IsPreorderable  BIT            NOT NULL CONSTRAINT DF_Products_IsPreorderable DEFAULT (0),
    IsActive        BIT            NOT NULL CONSTRAINT DF_Products_IsActive DEFAULT (1),
    CreatedAt       DATETIME2(0)   NOT NULL CONSTRAINT DF_Products_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt       DATETIME2(0)   NOT NULL CONSTRAINT DF_Products_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Products PRIMARY KEY CLUSTERED (ProductId),
    CONSTRAINT UQ_Products_Sku UNIQUE (Sku),
    CONSTRAINT FK_Products_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories (CategoryId) ON DELETE NO ACTION,
    CONSTRAINT CK_Products_UnitPriceNonNegative CHECK (UnitPrice >= 0),
    CONSTRAINT CK_Products_CostPriceNonNegative CHECK (CostPrice >= 0)
);

CREATE TABLE dbo.BarberServices (
    BarberId   INT NOT NULL,
    ServiceId  INT NOT NULL,
    CONSTRAINT PK_BarberServices PRIMARY KEY CLUSTERED (BarberId, ServiceId),
    CONSTRAINT FK_BarberServices_Barbers FOREIGN KEY (BarberId) REFERENCES dbo.Barbers (BarberId) ON DELETE NO ACTION,
    CONSTRAINT FK_BarberServices_Services FOREIGN KEY (ServiceId) REFERENCES dbo.Services (ServiceId) ON DELETE NO ACTION
);

-- ============================================================================
-- TIER 4: Bookings, BookingServices, Violations & CustomerReports (4 tables)
-- ============================================================================

CREATE TABLE dbo.Bookings (
    BookingId                  INT            IDENTITY(1,1) NOT NULL,
    BookingCode                VARCHAR(30)    NOT NULL,
    GroupCode                  VARCHAR(30)    NULL,
    BranchId                   INT            NOT NULL,
    CustomerId                 INT            NOT NULL,
    BarberId                   INT            NULL,
    BookingSource              VARCHAR(30)    NOT NULL,
    Status                     VARCHAR(30)    NOT NULL,
    StartAt                    DATETIME2(0)   NOT NULL,
    EndAt                      DATETIME2(0)   NOT NULL,
    TotalDurationMinutes       INT            NOT NULL,
    Subtotal                   DECIMAL(18,0)  NOT NULL,
    DiscountAmount             DECIMAL(18,0)  NOT NULL CONSTRAINT DF_Bookings_DiscountAmount DEFAULT (0),
    DiscountReason             NVARCHAR(300)  NULL,
    DiscountByUserId           INT            NULL,
    FinalAmount                DECIMAL(18,0)  NOT NULL,
    CommissionPercentSnapshot  INT            NOT NULL CONSTRAINT DF_Bookings_CommissionPercent DEFAULT (0),
    CommissionAmount           DECIMAL(18,0)  NOT NULL CONSTRAINT DF_Bookings_CommissionAmount DEFAULT (0),
    GuestAccessToken           VARCHAR(128)   NULL,
    RescheduleCount            INT            NOT NULL CONSTRAINT DF_Bookings_RescheduleCount DEFAULT (0),
    RescheduledByUserId        INT            NULL,
    RescheduledAt              DATETIME2(0)   NULL,
    RescheduleReason           NVARCHAR(300)  NULL,
    CancelReasonId             INT            NULL,
    CustomerNote               NVARCHAR(500)  NULL,
    BarberNote                 NVARCHAR(500)  NULL,
    ChemicalAlertAck           BIT            NOT NULL CONSTRAINT DF_Bookings_ChemicalAlertAck DEFAULT (0),
    ConfirmedAt                DATETIME2(0)   NULL,
    CheckedInAt                DATETIME2(0)   NULL,
    CompletedAt                DATETIME2(0)   NULL,
    CancelledAt                DATETIME2(0)   NULL,
    CreatedByUserId            INT            NULL,
    CreatedAt                  DATETIME2(0)   NOT NULL CONSTRAINT DF_Bookings_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt                  DATETIME2(0)   NOT NULL CONSTRAINT DF_Bookings_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Bookings PRIMARY KEY CLUSTERED (BookingId),
    CONSTRAINT UQ_Bookings_BookingCode UNIQUE (BookingCode),
    CONSTRAINT FK_Bookings_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers (CustomerId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_Barbers FOREIGN KEY (BarberId) REFERENCES dbo.Barbers (BarberId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_DiscountByUser FOREIGN KEY (DiscountByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_RescheduledByUser FOREIGN KEY (RescheduledByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_CancelReasons FOREIGN KEY (CancelReasonId) REFERENCES dbo.CancelReasons (CancelReasonId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_CreatedByUser FOREIGN KEY (CreatedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Bookings_BookingSource CHECK (BookingSource IN ('ONLINE_GUEST', 'ONLINE_CUSTOMER', 'WALK_IN', 'PHONE')),
    CONSTRAINT CK_Bookings_Status CHECK (Status IN ('PENDING_CONFIRMATION', 'CONFIRMED', 'CHECKED_IN', 'IN_PROGRESS', 'COMPLETED', 'CANCELLED', 'NO_SHOW')),
    CONSTRAINT CK_Bookings_EndAfterStart CHECK (EndAt > StartAt),
    CONSTRAINT CK_Bookings_DurationMultiple20 CHECK (TotalDurationMinutes > 0 AND TotalDurationMinutes % 20 = 0),
    CONSTRAINT CK_Bookings_AmountsNonNegative CHECK (Subtotal >= 0 AND FinalAmount >= 0 AND CommissionAmount >= 0 AND CommissionPercentSnapshot >= 0),
    CONSTRAINT CK_Bookings_RescheduleCount CHECK (RescheduleCount >= 0),
    CONSTRAINT CK_Bookings_BarberRequiredOnActive CHECK (Status NOT IN ('IN_PROGRESS', 'COMPLETED') OR BarberId IS NOT NULL),
    CONSTRAINT CK_Bookings_DiscountValid CHECK (
        DiscountAmount >= 0
        AND DiscountAmount <= Subtotal
        AND (
            DiscountAmount = 0
            OR (DiscountReason IS NOT NULL AND LTRIM(RTRIM(DiscountReason)) <> '' AND DiscountByUserId IS NOT NULL)
        )
    )
);

CREATE TABLE dbo.BookingServices (
    BookingServiceId         INT            IDENTITY(1,1) NOT NULL,
    BookingId                INT            NOT NULL,
    ServiceId                INT            NOT NULL,
    ServiceNameSnapshot      NVARCHAR(150)  NOT NULL,
    DurationMinutesSnapshot  INT            NOT NULL,
    UnitPrice                DECIMAL(18,0)  NOT NULL,
    CONSTRAINT PK_BookingServices PRIMARY KEY CLUSTERED (BookingServiceId),
    CONSTRAINT FK_BookingServices_Bookings FOREIGN KEY (BookingId) REFERENCES dbo.Bookings (BookingId) ON DELETE NO ACTION,
    CONSTRAINT FK_BookingServices_Services FOREIGN KEY (ServiceId) REFERENCES dbo.Services (ServiceId) ON DELETE NO ACTION,
    CONSTRAINT CK_BookingServices_DurationMultiple20 CHECK (DurationMinutesSnapshot > 0 AND DurationMinutesSnapshot % 20 = 0),
    CONSTRAINT CK_BookingServices_UnitPriceNonNegative CHECK (UnitPrice >= 0)
);

CREATE TABLE dbo.Violations (
    ViolationId      INT           IDENTITY(1,1) NOT NULL,
    CustomerId       INT           NOT NULL,
    BookingId        INT           NULL,
    ViolationType    VARCHAR(30)   NOT NULL,
    IsExcused        BIT           NOT NULL CONSTRAINT DF_Violations_IsExcused DEFAULT (0),
    ExcusedByUserId  INT           NULL,
    ExcusedReason    NVARCHAR(300) NULL,
    ExcusedAt        DATETIME2(0)  NULL,
    CreatedAt        DATETIME2(0)  NOT NULL CONSTRAINT DF_Violations_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Violations PRIMARY KEY CLUSTERED (ViolationId),
    CONSTRAINT FK_Violations_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers (CustomerId) ON DELETE NO ACTION,
    CONSTRAINT FK_Violations_Bookings FOREIGN KEY (BookingId) REFERENCES dbo.Bookings (BookingId) ON DELETE NO ACTION,
    CONSTRAINT FK_Violations_ExcusedByUser FOREIGN KEY (ExcusedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Violations_Type CHECK (ViolationType IN ('NO_SHOW', 'LATE_CANCEL', 'ABUSE_CANCEL', 'STAFF_REPORT'))
);

-- Staff/BM báo cáo khách vi phạm; Admin duyệt (APPROVED -> sinh 1 Violations STAFF_REPORT) hoặc từ chối.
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
CREATE UNIQUE NONCLUSTERED INDEX UX_CustomerReports_PendingPerReporter
    ON dbo.CustomerReports (CustomerId, ReportedByUserId) WHERE Status = 'PENDING';
CREATE NONCLUSTERED INDEX IX_CustomerReports_Status_CreatedAt
    ON dbo.CustomerReports (Status, CreatedAt DESC);

-- ============================================================================
-- TIER 5: POS, Inventory & Payments (6 tables)
-- ============================================================================

CREATE TABLE dbo.BranchInventories (
    BranchId       INT          NOT NULL,
    ProductId      INT          NOT NULL,
    StockQuantity  INT          NOT NULL CONSTRAINT DF_BranchInventories_StockQuantity DEFAULT (0),
    UpdatedAt      DATETIME2(0) NOT NULL CONSTRAINT DF_BranchInventories_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_BranchInventories PRIMARY KEY CLUSTERED (BranchId, ProductId),
    CONSTRAINT FK_BranchInventories_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_BranchInventories_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products (ProductId) ON DELETE NO ACTION,
    CONSTRAINT CK_BranchInventories_NonNegative CHECK (StockQuantity >= 0)
);

CREATE TABLE dbo.InventoryTransactions (
    TransactionId      INT           IDENTITY(1,1) NOT NULL,
    BranchId           INT           NOT NULL,
    ProductId          INT           NOT NULL,
    Type               VARCHAR(30)   NOT NULL,
    QuantityDelta      INT           NOT NULL,
    ReferenceCode      VARCHAR(60)   NULL,
    Note               NVARCHAR(500) NOT NULL,
    PerformedByUserId  INT           NOT NULL,
    CreatedAt          DATETIME2(0)  NOT NULL CONSTRAINT DF_InventoryTransactions_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_InventoryTransactions PRIMARY KEY CLUSTERED (TransactionId),
    CONSTRAINT FK_InventoryTransactions_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_InventoryTransactions_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products (ProductId) ON DELETE NO ACTION,
    CONSTRAINT FK_InventoryTransactions_PerformedByUser FOREIGN KEY (PerformedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_InventoryTransactions_Type CHECK (Type IN ('STOCK_IN', 'SALE', 'INTERNAL_USE', 'DAMAGED', 'ADJUSTMENT', 'TRANSFER_OUT', 'TRANSFER_IN')),
    CONSTRAINT CK_InventoryTransactions_NonZeroDelta CHECK (QuantityDelta <> 0)
);

CREATE TABLE dbo.Orders (
    OrderId           INT            IDENTITY(1,1) NOT NULL,
    OrderCode         VARCHAR(30)    NOT NULL,
    BranchId          INT            NOT NULL,
    BookingId         INT            NULL,
    StaffUserId       INT            NULL,
    CustomerId        INT            NULL,
    Status            VARCHAR(20)    NOT NULL CONSTRAINT DF_Orders_Status DEFAULT ('COMPLETED'),
    Age18Confirmed    BIT            NOT NULL CONSTRAINT DF_Orders_Age18Confirmed DEFAULT (0),
    Subtotal          DECIMAL(18,0)  NOT NULL,
    DiscountAmount    DECIMAL(18,0)  NOT NULL CONSTRAINT DF_Orders_DiscountAmount DEFAULT (0),
    DiscountReason    NVARCHAR(300)  NULL,
    DiscountByUserId  INT            NULL,
    FinalAmount       DECIMAL(18,0)  NOT NULL,
    CreatedAt         DATETIME2(0)   NOT NULL CONSTRAINT DF_Orders_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Orders PRIMARY KEY CLUSTERED (OrderId),
    CONSTRAINT UQ_Orders_OrderCode UNIQUE (OrderCode),
    CONSTRAINT FK_Orders_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_Orders_Bookings FOREIGN KEY (BookingId) REFERENCES dbo.Bookings (BookingId) ON DELETE NO ACTION,
    CONSTRAINT FK_Orders_StaffUser FOREIGN KEY (StaffUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_Orders_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers (CustomerId) ON DELETE NO ACTION,
    CONSTRAINT FK_Orders_DiscountByUser FOREIGN KEY (DiscountByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Orders_Status CHECK (Status IN ('PREORDER_PENDING', 'LOUNGE_SERVED', 'COMPLETED', 'CANCELLED')),
    CONSTRAINT CK_Orders_StaffRequiredOnCompleted CHECK (Status <> 'COMPLETED' OR StaffUserId IS NOT NULL),
    CONSTRAINT CK_Orders_AmountsNonNegative CHECK (Subtotal >= 0 AND FinalAmount >= 0),
    CONSTRAINT CK_Orders_DiscountValid CHECK (
        DiscountAmount >= 0
        AND DiscountAmount <= Subtotal
        AND (
            DiscountAmount = 0
            OR (DiscountReason IS NOT NULL AND LTRIM(RTRIM(DiscountReason)) <> '' AND DiscountByUserId IS NOT NULL)
        )
    )
);

CREATE TABLE dbo.OrderItems (
    OrderItemId          INT            IDENTITY(1,1) NOT NULL,
    OrderId              INT            NOT NULL,
    ProductId            INT            NOT NULL,
    ProductNameSnapshot  NVARCHAR(150)  NOT NULL,
    Quantity             INT            NOT NULL,
    UnitPrice            DECIMAL(18,0)  NOT NULL,
    UnitCost             DECIMAL(18,0)  NOT NULL,
    PrepNote             NVARCHAR(200)  NULL,
    CONSTRAINT PK_OrderItems PRIMARY KEY CLUSTERED (OrderItemId),
    CONSTRAINT FK_OrderItems_Orders FOREIGN KEY (OrderId) REFERENCES dbo.Orders (OrderId) ON DELETE NO ACTION,
    CONSTRAINT FK_OrderItems_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products (ProductId) ON DELETE NO ACTION,
    CONSTRAINT CK_OrderItems_QuantityPositive CHECK (Quantity > 0),
    CONSTRAINT CK_OrderItems_PricesNonNegative CHECK (UnitPrice >= 0 AND UnitCost >= 0)
);

CREATE TABLE dbo.Payments (
    PaymentId        INT            IDENTITY(1,1) NOT NULL,
    BranchId         INT            NOT NULL,
    BookingId        INT            NULL,
    OrderId          INT            NULL,
    Purpose          VARCHAR(30)    NOT NULL,
    Method           VARCHAR(30)    NOT NULL,
    Status           VARCHAR(30)    NOT NULL,
    Amount           DECIMAL(18,0)  NOT NULL,
    PayosOrderCode   BIGINT         NULL,
    PaidAt           DATETIME2(0)   NULL,
    CreatedByUserId  INT            NULL,
    CreatedAt        DATETIME2(0)   NOT NULL CONSTRAINT DF_Payments_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Payments PRIMARY KEY CLUSTERED (PaymentId),
    CONSTRAINT FK_Payments_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_Payments_Bookings FOREIGN KEY (BookingId) REFERENCES dbo.Bookings (BookingId) ON DELETE NO ACTION,
    CONSTRAINT FK_Payments_Orders FOREIGN KEY (OrderId) REFERENCES dbo.Orders (OrderId) ON DELETE NO ACTION,
    CONSTRAINT FK_Payments_CreatedByUser FOREIGN KEY (CreatedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Payments_Purpose CHECK (Purpose IN ('BOOKING', 'POS')),
    CONSTRAINT CK_Payments_Method CHECK (Method IN ('CASH', 'PAYOS')),
    CONSTRAINT CK_Payments_Status CHECK (Status IN ('PENDING', 'PAID', 'FAILED', 'EXPIRED')),
    CONSTRAINT CK_Payments_AmountNonNegative CHECK (Amount >= 0),
    CONSTRAINT CK_Payments_ExclusiveArc CHECK (
        (BookingId IS NOT NULL AND OrderId IS NULL AND Purpose = 'BOOKING')
        OR (BookingId IS NULL AND OrderId IS NOT NULL AND Purpose = 'POS')
    )
);

CREATE UNIQUE NONCLUSTERED INDEX UX_Payments_PayosOrderCode
    ON dbo.Payments (PayosOrderCode)
    WHERE PayosOrderCode IS NOT NULL;

-- Đơn PayOS đang chờ khách quét QR (thay cho IMemoryCache để không mất khi API khởi động lại / mã hết hạn).
-- PayloadJson: ảnh chụp PayosPendingEntry (số tiền, giảm giá, giỏ hàng POS...). Xóa khi webhook xử lý xong.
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

-- ============================================================================
-- TIER 6: Rosters, WorkSchedules, ManagerAttendances, ShiftSwapRequests & LeaveRequests (7 tables)
-- ============================================================================

CREATE TABLE dbo.WeeklyRosters (
    RosterId              INT          IDENTITY(1,1) NOT NULL,
    BranchId              INT          NOT NULL,
    WeekStartDate         DATE         NOT NULL,
    RegistrationDeadline  DATETIME2(0) NOT NULL,
    MinShiftsPerStaff     INT          NOT NULL,
    Status                VARCHAR(30)  NOT NULL,
    PublishedByUserId     INT          NULL,
    PublishedAt           DATETIME2(0) NULL,
    CreatedAt             DATETIME2(0) NOT NULL CONSTRAINT DF_WeeklyRosters_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_WeeklyRosters PRIMARY KEY CLUSTERED (RosterId),
    CONSTRAINT UQ_WeeklyRosters_BranchWeek UNIQUE (BranchId, WeekStartDate),
    CONSTRAINT FK_WeeklyRosters_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_WeeklyRosters_PublishedByUser FOREIGN KEY (PublishedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_WeeklyRosters_Status CHECK (Status IN ('OPEN', 'PUBLISHED')),
    CONSTRAINT CK_WeeklyRosters_MinShifts CHECK (MinShiftsPerStaff >= 0)
);

CREATE TABLE dbo.RosterRequirements (
    RequirementId    INT  IDENTITY(1,1) NOT NULL,
    RosterId         INT  NOT NULL,
    WorkDate         DATE NOT NULL,
    ShiftId          INT  NOT NULL,
    RequiredBarbers  INT  NOT NULL,
    RequiredStaff    INT  NOT NULL,
    CONSTRAINT PK_RosterRequirements PRIMARY KEY CLUSTERED (RequirementId),
    CONSTRAINT UQ_RosterRequirements_RosterDateShift UNIQUE (RosterId, WorkDate, ShiftId),
    CONSTRAINT FK_RosterRequirements_WeeklyRosters FOREIGN KEY (RosterId) REFERENCES dbo.WeeklyRosters (RosterId) ON DELETE NO ACTION,
    CONSTRAINT FK_RosterRequirements_Shifts FOREIGN KEY (ShiftId) REFERENCES dbo.Shifts (ShiftId) ON DELETE NO ACTION,
    CONSTRAINT CK_RosterRequirements_NonNegative CHECK (RequiredBarbers >= 0 AND RequiredStaff >= 0)
);

CREATE TABLE dbo.ShiftRegistrations (
    RegistrationId  INT          IDENTITY(1,1) NOT NULL,
    RosterId        INT          NOT NULL,
    UserId          INT          NOT NULL,
    WorkDate        DATE         NOT NULL,
    ShiftId         INT          NOT NULL,
    CreatedAt       DATETIME2(0) NOT NULL CONSTRAINT DF_ShiftRegistrations_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_ShiftRegistrations PRIMARY KEY CLUSTERED (RegistrationId),
    CONSTRAINT UQ_ShiftRegistrations_RosterUserDateShift UNIQUE (RosterId, UserId, WorkDate, ShiftId),
    CONSTRAINT FK_ShiftRegistrations_WeeklyRosters FOREIGN KEY (RosterId) REFERENCES dbo.WeeklyRosters (RosterId) ON DELETE NO ACTION,
    CONSTRAINT FK_ShiftRegistrations_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_ShiftRegistrations_Shifts FOREIGN KEY (ShiftId) REFERENCES dbo.Shifts (ShiftId) ON DELETE NO ACTION
);

CREATE TABLE dbo.WorkSchedules (
    ScheduleId  INT          IDENTITY(1,1) NOT NULL,
    BranchId    INT          NOT NULL,
    RosterId    INT          NULL,
    UserId      INT          NOT NULL,
    WorkDate    DATE         NOT NULL,
    ShiftId     INT          NOT NULL,
    CreatedAt   DATETIME2(0) NOT NULL CONSTRAINT DF_WorkSchedules_CreatedAt DEFAULT (SYSDATETIME()),
    AttendedAt        DATETIME2(0) NULL,
    AttendedByUserId  INT          NULL,
    CONSTRAINT PK_WorkSchedules PRIMARY KEY CLUSTERED (ScheduleId),
    CONSTRAINT UQ_WorkSchedules_UserDateShift UNIQUE (UserId, WorkDate, ShiftId),
    CONSTRAINT FK_WorkSchedules_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_WorkSchedules_WeeklyRosters FOREIGN KEY (RosterId) REFERENCES dbo.WeeklyRosters (RosterId) ON DELETE NO ACTION,
    CONSTRAINT FK_WorkSchedules_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_WorkSchedules_Shifts FOREIGN KEY (ShiftId) REFERENCES dbo.Shifts (ShiftId) ON DELETE NO ACTION,
    CONSTRAINT FK_WorkSchedules_AttendedByUser FOREIGN KEY (AttendedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION
);

-- Chấm công theo ngày cho BRANCH_MANAGER (BM không có ca trong WorkSchedules)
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

CREATE TABLE dbo.ShiftSwapRequests (
    SwapId            INT           IDENTITY(1,1) NOT NULL,
    BranchId          INT           NOT NULL,
    RequesterUserId   INT           NOT NULL,
    TargetUserId      INT           NOT NULL,
    FromScheduleId    INT           NULL,
    ToScheduleId      INT           NULL,
    Status            VARCHAR(30)   NOT NULL CONSTRAINT DF_ShiftSwapRequests_Status DEFAULT ('PENDING_PEER'),
    Reason            NVARCHAR(300) NULL,
    ReviewedByUserId  INT           NULL,
    CreatedAt         DATETIME2(0)  NOT NULL CONSTRAINT DF_ShiftSwapRequests_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_ShiftSwapRequests PRIMARY KEY CLUSTERED (SwapId),
    CONSTRAINT FK_ShiftSwapRequests_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_ShiftSwapRequests_RequesterUser FOREIGN KEY (RequesterUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_ShiftSwapRequests_TargetUser FOREIGN KEY (TargetUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_ShiftSwapRequests_FromSchedule FOREIGN KEY (FromScheduleId) REFERENCES dbo.WorkSchedules (ScheduleId) ON DELETE NO ACTION,
    CONSTRAINT FK_ShiftSwapRequests_ToSchedule FOREIGN KEY (ToScheduleId) REFERENCES dbo.WorkSchedules (ScheduleId) ON DELETE NO ACTION,
    CONSTRAINT FK_ShiftSwapRequests_ReviewedByUser FOREIGN KEY (ReviewedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_ShiftSwapRequests_Status CHECK (Status IN ('PENDING_PEER', 'PENDING_MANAGER', 'APPROVED', 'REJECTED', 'CANCELLED')),
    CONSTRAINT CK_ShiftSwapRequests_DiffUsers CHECK (RequesterUserId <> TargetUserId),
    CONSTRAINT CK_ShiftSwapRequests_DiffSchedules CHECK (FromScheduleId IS NULL OR ToScheduleId IS NULL OR FromScheduleId <> ToScheduleId)
);

CREATE TABLE dbo.LeaveRequests (
    LeaveRequestId    INT           IDENTITY(1,1) NOT NULL,
    BranchId          INT           NOT NULL,
    UserId            INT           NOT NULL,
    StartDate         DATE          NOT NULL,
    EndDate           DATE          NOT NULL,
    Reason            NVARCHAR(500) NOT NULL,
    Status            VARCHAR(30)   NOT NULL,
    ReviewedByUserId  INT           NULL,
    ReviewNote        NVARCHAR(500) NULL,
    ReviewedAt        DATETIME2(0)  NULL,
    CreatedAt         DATETIME2(0)  NOT NULL CONSTRAINT DF_LeaveRequests_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_LeaveRequests PRIMARY KEY CLUSTERED (LeaveRequestId),
    CONSTRAINT FK_LeaveRequests_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_LeaveRequests_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_LeaveRequests_ReviewedByUser FOREIGN KEY (ReviewedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_LeaveRequests_Status CHECK (Status IN ('PENDING', 'APPROVED', 'REJECTED', 'WITHDRAWN')),
    CONSTRAINT CK_LeaveRequests_DateRange CHECK (EndDate >= StartDate)
);

-- ============================================================================
-- TIER 7: Content & Notifications (2 tables)
-- ============================================================================

CREATE TABLE dbo.BlogPosts (
    PostId            INT            IDENTITY(1,1) NOT NULL,
    Slug              VARCHAR(180)   NOT NULL,
    Title             NVARCHAR(200)  NOT NULL,
    Summary           NVARCHAR(500)  NULL,
    Content           NVARCHAR(MAX)  NOT NULL,
    ThumbnailUrl      NVARCHAR(500)  NULL,
    Status            VARCHAR(30)    NOT NULL,
    AuthorUserId      INT            NOT NULL,
    ReviewedByUserId  INT            NULL,
    RejectReason      NVARCHAR(500)  NULL,
    PublishedAt       DATETIME2(0)   NULL,
    CreatedAt         DATETIME2(0)   NOT NULL CONSTRAINT DF_BlogPosts_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt         DATETIME2(0)   NOT NULL CONSTRAINT DF_BlogPosts_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_BlogPosts PRIMARY KEY CLUSTERED (PostId),
    CONSTRAINT UQ_BlogPosts_Slug UNIQUE (Slug),
    CONSTRAINT FK_BlogPosts_AuthorUser FOREIGN KEY (AuthorUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_BlogPosts_ReviewedByUser FOREIGN KEY (ReviewedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_BlogPosts_Status CHECK (Status IN ('DRAFT', 'PENDING', 'PUBLISHED', 'REJECTED'))
);

CREATE TABLE dbo.Notifications (
    NotificationId  INT           IDENTITY(1,1) NOT NULL,
    UserId          INT           NOT NULL,
    Type            VARCHAR(50)   NOT NULL,
    Title           NVARCHAR(200) NOT NULL,
    Body            NVARCHAR(500) NOT NULL,
    ReferenceId     INT           NULL,
    IsRead          BIT           NOT NULL CONSTRAINT DF_Notifications_IsRead DEFAULT (0),
    CreatedAt       DATETIME2(0)  NOT NULL CONSTRAINT DF_Notifications_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Notifications PRIMARY KEY CLUSTERED (NotificationId),
    CONSTRAINT FK_Notifications_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION
);

-- ============================================================================
-- TIER 8: 11 Mandatory Custom Indexes (6 Composite + 3 Filtered + 2 BranchClosures)
-- ============================================================================

-- 1. Bookings by Branch, Status, Time
CREATE NONCLUSTERED INDEX IX_Bookings_Branch_Status_Time
    ON dbo.Bookings (BranchId, Status, StartAt, EndAt)
    INCLUDE (BarberId, GroupCode);

-- 2. Bookings active by Branch & Barber
CREATE NONCLUSTERED INDEX IX_Bookings_Branch_Barber_ActiveTime
    ON dbo.Bookings (BranchId, BarberId, StartAt, EndAt)
    WHERE BarberId IS NOT NULL AND Status IN ('CONFIRMED', 'CHECKED_IN', 'IN_PROGRESS');

-- 3. Bookings completed by Customer (BarberNote lookup)
CREATE NONCLUSTERED INDEX IX_Bookings_Customer_Status_Completed
    ON dbo.Bookings (CustomerId, Status, CompletedAt DESC)
    INCLUDE (BarberId, BarberNote);

-- 4. Violations by Customer
CREATE NONCLUSTERED INDEX IX_Violations_Customer_Excused_Created
    ON dbo.Violations (CustomerId, IsExcused, CreatedAt DESC);

-- 5. Revenue & Commission by Branch + CompletedAt
CREATE NONCLUSTERED INDEX IX_Bookings_Branch_Status_Completed_Revenue
    ON dbo.Bookings (BranchId, Status, CompletedAt)
    INCLUDE (BarberId, CommissionAmount);

-- 6. Cashflow by Branch + PaidAt
CREATE NONCLUSTERED INDEX IX_Payments_Branch_PaidAt
    ON dbo.Payments (BranchId, PaidAt)
    INCLUDE (Method, Purpose, Amount);

-- 7. Unique Customer UserId when registered
CREATE UNIQUE NONCLUSTERED INDEX UX_Customers_UserId
    ON dbo.Customers (UserId)
    WHERE UserId IS NOT NULL;

-- 8. Guest lookup by GuestMobilePhone
CREATE NONCLUSTERED INDEX IX_Customers_GuestMobilePhone
    ON dbo.Customers (GuestMobilePhone)
    WHERE UserId IS NULL;

-- 9. Guest lookup by GuestAccessToken
CREATE NONCLUSTERED INDEX IX_Bookings_GuestAccessToken
    ON dbo.Bookings (GuestAccessToken)
    WHERE GuestAccessToken IS NOT NULL;

-- 10. Unique BranchClosure per Branch + Date
CREATE UNIQUE NONCLUSTERED INDEX UX_BranchClosures_Branch_Date
    ON dbo.BranchClosures (BranchId, ClosureDate)
    WHERE BranchId IS NOT NULL;

-- 11. Unique Chain-wide BranchClosure per Date
CREATE UNIQUE NONCLUSTERED INDEX UX_BranchClosures_Chain_Date
    ON dbo.BranchClosures (ClosureDate)
    WHERE BranchId IS NULL;
GO
