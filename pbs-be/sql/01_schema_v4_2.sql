/*
===============================================================================
  Phantom Barber (PBS) — Database Schema V4.2 (Phase 0)
  File: pbs-be/sql/01_schema_v4_2.sql
  Traceability: @ears .sdd/features/feat-001-db-schema-seed/SPEC.md#REQ-001..REQ-024, REQ-027
  Standards:
    - Exactly 28 tables (27 business tables + 1 dynamic lookup CancelReasons)
    - 6 Core Composite Indexes + 3 Additional Filtered Indexes + 2 BranchClosures Filtered Unique Indexes
    - Money type: DECIMAL(18, 0) (VND integer)
    - Timestamps: DATETIME2(0) NOT NULL DEFAULT SYSDATETIME() (UTC+7 / SE Asia Standard Time)
    - Enum CHECK constraints: VARCHAR(30) UPPER_SNAKE_CASE
    - ON DELETE NO ACTION for transactional/historical tables
    - Fail-fast when run against an already-initialized database (REQ-027)
===============================================================================
*/

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

-- ============================================================================
-- TIER 1: Core Master & Organization Tables (Branches, Categories, CancelReasons, Shifts, Users)
-- ============================================================================

-- 1. Branches
CREATE TABLE dbo.Branches (
    BranchId   INT IDENTITY(1,1) NOT NULL,
    Code       VARCHAR(30)       NOT NULL,
    Name       NVARCHAR(150)     NOT NULL,
    Address    NVARCHAR(300)     NOT NULL,
    Phone      VARCHAR(20)       NOT NULL,
    OpenTime   TIME(0)           NOT NULL,
    CloseTime  TIME(0)           NOT NULL,
    IsActive   BIT               NOT NULL CONSTRAINT DF_Branches_IsActive DEFAULT (1),
    CreatedAt  DATETIME2(0)      NOT NULL CONSTRAINT DF_Branches_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt  DATETIME2(0)      NOT NULL CONSTRAINT DF_Branches_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Branches PRIMARY KEY CLUSTERED (BranchId),
    CONSTRAINT UQ_Branches_Code UNIQUE (Code),
    CONSTRAINT CK_Branches_OpenCloseTime CHECK (CloseTime > OpenTime)
);
GO

-- 2. Categories
CREATE TABLE dbo.Categories (
    CategoryId   INT IDENTITY(1,1) NOT NULL,
    Type         VARCHAR(30)       NOT NULL,
    Name         NVARCHAR(120)     NOT NULL,
    DisplayOrder INT               NOT NULL CONSTRAINT DF_Categories_DisplayOrder DEFAULT (0),
    IsActive     BIT               NOT NULL CONSTRAINT DF_Categories_IsActive DEFAULT (1),
    CreatedAt    DATETIME2(0)      NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt    DATETIME2(0)      NOT NULL CONSTRAINT DF_Categories_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Categories PRIMARY KEY CLUSTERED (CategoryId),
    CONSTRAINT CK_Categories_Type CHECK (Type IN ('SERVICE', 'PRODUCT'))
);
GO

-- 3. CancelReasons (only dynamic catalog table)
CREATE TABLE dbo.CancelReasons (
    CancelReasonId INT IDENTITY(1,1) NOT NULL,
    Code           VARCHAR(50)       NOT NULL,
    Label          NVARCHAR(200)     NOT NULL,
    ApplicableTo   VARCHAR(30)       NOT NULL,
    HasViolation   BIT               NOT NULL,
    IsActive       BIT               NOT NULL CONSTRAINT DF_CancelReasons_IsActive DEFAULT (1),
    CONSTRAINT PK_CancelReasons PRIMARY KEY CLUSTERED (CancelReasonId),
    CONSTRAINT UQ_CancelReasons_Code UNIQUE (Code),
    CONSTRAINT CK_CancelReasons_ApplicableTo CHECK (ApplicableTo IN ('CUSTOMER', 'SHOP', 'BOTH'))
);
GO

-- 4. Shifts
CREATE TABLE dbo.Shifts (
    ShiftId   INT IDENTITY(1,1) NOT NULL,
    Name      NVARCHAR(100)     NOT NULL,
    StartTime TIME(0)           NOT NULL,
    EndTime   TIME(0)           NOT NULL,
    IsActive  BIT               NOT NULL CONSTRAINT DF_Shifts_IsActive DEFAULT (1),
    CONSTRAINT PK_Shifts PRIMARY KEY CLUSTERED (ShiftId),
    CONSTRAINT CK_Shifts_StartEndTime CHECK (EndTime > StartTime)
);
GO

-- 5. Users
CREATE TABLE dbo.Users (
    UserId           INT IDENTITY(1,1) NOT NULL,
    Role             VARCHAR(30)       NOT NULL,
    BranchId         INT               NULL,
    FullName         NVARCHAR(150)     NOT NULL,
    MobilePhone      VARCHAR(20)       NOT NULL,
    Email            VARCHAR(150)      NULL,
    PasswordHash     VARCHAR(255)      NOT NULL,
    AvatarUrl        NVARCHAR(500)     NULL,
    FailedLoginCount INT               NOT NULL CONSTRAINT DF_Users_FailedLoginCount DEFAULT (0),
    LockoutEndAt     DATETIME2(0)      NULL,
    IsActive         BIT               NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
    CreatedAt        DATETIME2(0)      NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt        DATETIME2(0)      NOT NULL CONSTRAINT DF_Users_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Users PRIMARY KEY CLUSTERED (UserId),
    CONSTRAINT FK_Users_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT UQ_Users_MobilePhone UNIQUE (MobilePhone),
    CONSTRAINT CK_Users_Role CHECK (Role IN ('CUSTOMER', 'BARBER', 'STAFF', 'BRANCH_MANAGER', 'ADMIN')),
    CONSTRAINT CK_Users_StaffBranchRequired CHECK (Role NOT IN ('BARBER', 'STAFF', 'BRANCH_MANAGER') OR BranchId IS NOT NULL),
    CONSTRAINT CK_Users_FailedLoginCountNonNegative CHECK (FailedLoginCount >= 0)
);
GO

CREATE UNIQUE NONCLUSTERED INDEX UX_Users_Email
    ON dbo.Users (Email)
    WHERE Email IS NOT NULL;
GO

-- ============================================================================
-- TIER 2: People & Branch Closures (BranchClosures, AuthTokens, Customers, Barbers)
-- ============================================================================

-- 6. BranchClosures
CREATE TABLE dbo.BranchClosures (
    ClosureId       INT IDENTITY(1,1) NOT NULL,
    BranchId        INT               NULL,
    ClosureDate     DATE              NOT NULL,
    Reason          NVARCHAR(250)     NOT NULL,
    CreatedByUserId INT               NOT NULL,
    CreatedAt       DATETIME2(0)      NOT NULL CONSTRAINT DF_BranchClosures_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_BranchClosures PRIMARY KEY CLUSTERED (ClosureId),
    CONSTRAINT FK_BranchClosures_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_BranchClosures_Users FOREIGN KEY (CreatedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION
);
GO

-- 7. AuthTokens
CREATE TABLE dbo.AuthTokens (
    AuthTokenId INT IDENTITY(1,1) NOT NULL,
    UserId      INT               NULL,
    TokenHash   VARCHAR(255)      NOT NULL,
    TokenType   VARCHAR(30)       NOT NULL,
    TargetPhone VARCHAR(20)       NULL,
    ExpiresAt   DATETIME2(0)      NOT NULL,
    RevokedAt   DATETIME2(0)      NULL,
    CreatedAt   DATETIME2(0)      NOT NULL CONSTRAINT DF_AuthTokens_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_AuthTokens PRIMARY KEY CLUSTERED (AuthTokenId),
    CONSTRAINT FK_AuthTokens_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT UQ_AuthTokens_TokenHash UNIQUE (TokenHash),
    CONSTRAINT CK_AuthTokens_TokenType CHECK (TokenType IN ('REFRESH', 'OTP_REGISTER', 'OTP_RESET'))
);
GO

-- 8. Customers
CREATE TABLE dbo.Customers (
    CustomerId            INT IDENTITY(1,1) NOT NULL,
    UserId                INT               NULL,
    GuestFullName         NVARCHAR(150)     NULL,
    GuestMobilePhone      VARCHAR(20)       NULL,
    CompletedBookingCount INT               NOT NULL CONSTRAINT DF_Customers_CompletedBookingCount DEFAULT (0),
    BlockedUntilAt        DATETIME2(0)      NULL,
    CreatedAt             DATETIME2(0)      NOT NULL CONSTRAINT DF_Customers_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt             DATETIME2(0)      NOT NULL CONSTRAINT DF_Customers_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Customers PRIMARY KEY CLUSTERED (CustomerId),
    CONSTRAINT FK_Customers_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Customers_CompletedBookingCountNonNegative CHECK (CompletedBookingCount >= 0)
);
GO

-- 9. Barbers (1:1 subtype of Users)
CREATE TABLE dbo.Barbers (
    BarberId  INT            NOT NULL,
    TierLevel VARCHAR(30)    NOT NULL,
    Bio       NVARCHAR(500)  NULL,
    IsWorking BIT            NOT NULL CONSTRAINT DF_Barbers_IsWorking DEFAULT (1),
    CreatedAt DATETIME2(0)   NOT NULL CONSTRAINT DF_Barbers_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt DATETIME2(0)   NOT NULL CONSTRAINT DF_Barbers_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Barbers PRIMARY KEY CLUSTERED (BarberId),
    CONSTRAINT FK_Barbers_Users FOREIGN KEY (BarberId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Barbers_TierLevel CHECK (TierLevel IN ('JUNIOR', 'SENIOR', 'MASTER'))
);
GO

-- ============================================================================
-- TIER 3: Catalog & Barber Capability (Services, Products, BarberServices)
-- ============================================================================

-- 10. Services
CREATE TABLE dbo.Services (
    ServiceId       INT IDENTITY(1,1) NOT NULL,
    CategoryId      INT               NOT NULL,
    Name            NVARCHAR(150)     NOT NULL,
    Description     NVARCHAR(500)     NULL,
    ImageUrl        NVARCHAR(500)     NULL,
    DurationMinutes INT               NOT NULL,
    Price           DECIMAL(18, 0)    NOT NULL,
    IsActive        BIT               NOT NULL CONSTRAINT DF_Services_IsActive DEFAULT (1),
    CreatedAt       DATETIME2(0)      NOT NULL CONSTRAINT DF_Services_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt       DATETIME2(0)      NOT NULL CONSTRAINT DF_Services_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Services PRIMARY KEY CLUSTERED (ServiceId),
    CONSTRAINT FK_Services_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories (CategoryId) ON DELETE NO ACTION,
    CONSTRAINT CK_Services_DurationMultiple20 CHECK (DurationMinutes > 0 AND DurationMinutes % 20 = 0),
    CONSTRAINT CK_Services_PriceNonNegative CHECK (Price >= 0)
);
GO

-- 11. Products
CREATE TABLE dbo.Products (
    ProductId   INT IDENTITY(1,1) NOT NULL,
    CategoryId  INT               NOT NULL,
    Sku         VARCHAR(50)       NOT NULL,
    Name        NVARCHAR(150)     NOT NULL,
    Description NVARCHAR(500)     NULL,
    ImageUrl    NVARCHAR(500)     NULL,
    UnitPrice   DECIMAL(18, 0)    NOT NULL,
    CostPrice   DECIMAL(18, 0)    NOT NULL,
    IsActive    BIT               NOT NULL CONSTRAINT DF_Products_IsActive DEFAULT (1),
    CreatedAt   DATETIME2(0)      NOT NULL CONSTRAINT DF_Products_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt   DATETIME2(0)      NOT NULL CONSTRAINT DF_Products_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Products PRIMARY KEY CLUSTERED (ProductId),
    CONSTRAINT FK_Products_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories (CategoryId) ON DELETE NO ACTION,
    CONSTRAINT UQ_Products_Sku UNIQUE (Sku),
    CONSTRAINT CK_Products_UnitPriceNonNegative CHECK (UnitPrice >= 0),
    CONSTRAINT CK_Products_CostPriceNonNegative CHECK (CostPrice >= 0)
);
GO

-- 12. BarberServices
CREATE TABLE dbo.BarberServices (
    BarberId  INT NOT NULL,
    ServiceId INT NOT NULL,
    CONSTRAINT PK_BarberServices PRIMARY KEY CLUSTERED (BarberId, ServiceId),
    CONSTRAINT FK_BarberServices_Barbers FOREIGN KEY (BarberId) REFERENCES dbo.Barbers (BarberId) ON DELETE NO ACTION,
    CONSTRAINT FK_BarberServices_Services FOREIGN KEY (ServiceId) REFERENCES dbo.Services (ServiceId) ON DELETE NO ACTION
);
GO

-- ============================================================================
-- TIER 4: Bookings, BookingServices & Violations
-- ============================================================================

-- 13. Bookings
CREATE TABLE dbo.Bookings (
    BookingId                 INT IDENTITY(1,1) NOT NULL,
    BookingCode               VARCHAR(30)       NOT NULL,
    GroupCode                 VARCHAR(30)       NULL,
    BranchId                  INT               NOT NULL,
    CustomerId                INT               NOT NULL,
    BarberId                  INT               NULL,
    BookingSource             VARCHAR(30)       NOT NULL,
    Status                    VARCHAR(30)       NOT NULL,
    StartAt                   DATETIME2(0)      NOT NULL,
    EndAt                     DATETIME2(0)      NOT NULL,
    TotalDurationMinutes      INT               NOT NULL,
    Subtotal                  DECIMAL(18, 0)    NOT NULL CONSTRAINT DF_Bookings_Subtotal DEFAULT (0),
    DiscountAmount            DECIMAL(18, 0)    NOT NULL CONSTRAINT DF_Bookings_DiscountAmount DEFAULT (0),
    DiscountReason            NVARCHAR(300)     NULL,
    DiscountByUserId          INT               NULL,
    FinalAmount               DECIMAL(18, 0)    NOT NULL CONSTRAINT DF_Bookings_FinalAmount DEFAULT (0),
    CommissionPercentSnapshot INT               NOT NULL CONSTRAINT DF_Bookings_CommissionPercent DEFAULT (0),
    CommissionAmount          DECIMAL(18, 0)    NOT NULL CONSTRAINT DF_Bookings_CommissionAmount DEFAULT (0),
    GuestAccessToken          VARCHAR(100)      NULL,
    RescheduleCount           INT               NOT NULL CONSTRAINT DF_Bookings_RescheduleCount DEFAULT (0),
    RescheduledByUserId       INT               NULL,
    RescheduledAt             DATETIME2(0)      NULL,
    RescheduleReason          NVARCHAR(300)     NULL,
    CancelReasonId            INT               NULL,
    CustomerNote              NVARCHAR(500)     NULL,
    BarberNote                NVARCHAR(500)     NULL,
    ConfirmedAt               DATETIME2(0)      NULL,
    CheckedInAt               DATETIME2(0)      NULL,
    CompletedAt               DATETIME2(0)      NULL,
    CancelledAt               DATETIME2(0)      NULL,
    CreatedByUserId           INT               NULL,
    CreatedAt                 DATETIME2(0)      NOT NULL CONSTRAINT DF_Bookings_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt                 DATETIME2(0)      NOT NULL CONSTRAINT DF_Bookings_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Bookings PRIMARY KEY CLUSTERED (BookingId),
    CONSTRAINT UQ_Bookings_BookingCode UNIQUE (BookingCode),
    CONSTRAINT FK_Bookings_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers (CustomerId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_Barbers FOREIGN KEY (BarberId) REFERENCES dbo.Barbers (BarberId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_DiscountByUsers FOREIGN KEY (DiscountByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_RescheduledByUsers FOREIGN KEY (RescheduledByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_CancelReasons FOREIGN KEY (CancelReasonId) REFERENCES dbo.CancelReasons (CancelReasonId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_CreatedByUsers FOREIGN KEY (CreatedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Bookings_BookingSource CHECK (BookingSource IN ('ONLINE_GUEST', 'ONLINE_CUSTOMER', 'WALK_IN')),
    CONSTRAINT CK_Bookings_Status CHECK (Status IN ('PENDING_CONFIRMATION', 'CONFIRMED', 'CHECKED_IN', 'IN_PROGRESS', 'COMPLETED', 'CANCELLED', 'NO_SHOW')),
    CONSTRAINT CK_Bookings_StartEndAt CHECK (EndAt > StartAt),
    CONSTRAINT CK_Bookings_DurationMultiple20 CHECK (TotalDurationMinutes > 0 AND TotalDurationMinutes % 20 = 0),
    CONSTRAINT CK_Bookings_BarberRequiredOnActive CHECK (Status NOT IN ('IN_PROGRESS', 'COMPLETED') OR BarberId IS NOT NULL),
    CONSTRAINT CK_Bookings_SubtotalNonNegative CHECK (Subtotal >= 0),
    CONSTRAINT CK_Bookings_FinalAmountNonNegative CHECK (FinalAmount >= 0),
    CONSTRAINT CK_Bookings_DiscountValid CHECK (
        DiscountAmount >= 0
        AND DiscountAmount <= Subtotal
        AND (
            DiscountAmount = 0
            OR (DiscountReason IS NOT NULL AND LTRIM(RTRIM(DiscountReason)) <> '' AND DiscountByUserId IS NOT NULL)
        )
    ),
    CONSTRAINT CK_Bookings_RescheduleCountNonNegative CHECK (RescheduleCount >= 0),
    CONSTRAINT CK_Bookings_CommissionNonNegative CHECK (CommissionPercentSnapshot >= 0 AND CommissionAmount >= 0)
);
GO

-- 14. BookingServices
CREATE TABLE dbo.BookingServices (
    BookingServiceId        INT IDENTITY(1,1) NOT NULL,
    BookingId               INT               NOT NULL,
    ServiceId               INT               NOT NULL,
    ServiceNameSnapshot     NVARCHAR(150)     NOT NULL,
    DurationMinutesSnapshot INT               NOT NULL,
    UnitPrice               DECIMAL(18, 0)    NOT NULL,
    CONSTRAINT PK_BookingServices PRIMARY KEY CLUSTERED (BookingServiceId),
    CONSTRAINT FK_BookingServices_Bookings FOREIGN KEY (BookingId) REFERENCES dbo.Bookings (BookingId) ON DELETE NO ACTION,
    CONSTRAINT FK_BookingServices_Services FOREIGN KEY (ServiceId) REFERENCES dbo.Services (ServiceId) ON DELETE NO ACTION,
    CONSTRAINT CK_BookingServices_DurationMultiple20 CHECK (DurationMinutesSnapshot > 0 AND DurationMinutesSnapshot % 20 = 0),
    CONSTRAINT CK_BookingServices_UnitPriceNonNegative CHECK (UnitPrice >= 0)
);
GO

-- 15. Violations
CREATE TABLE dbo.Violations (
    ViolationId     INT IDENTITY(1,1) NOT NULL,
    CustomerId      INT               NOT NULL,
    BookingId       INT               NULL,
    ViolationType   VARCHAR(30)       NOT NULL,
    IsExcused       BIT               NOT NULL CONSTRAINT DF_Violations_IsExcused DEFAULT (0),
    ExcusedByUserId INT               NULL,
    ExcusedReason   NVARCHAR(300)     NULL,
    ExcusedAt       DATETIME2(0)      NULL,
    CreatedAt       DATETIME2(0)      NOT NULL CONSTRAINT DF_Violations_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Violations PRIMARY KEY CLUSTERED (ViolationId),
    CONSTRAINT FK_Violations_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers (CustomerId) ON DELETE NO ACTION,
    CONSTRAINT FK_Violations_Bookings FOREIGN KEY (BookingId) REFERENCES dbo.Bookings (BookingId) ON DELETE NO ACTION,
    CONSTRAINT FK_Violations_ExcusedByUsers FOREIGN KEY (ExcusedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Violations_Type CHECK (ViolationType IN ('NO_SHOW', 'LATE_CANCEL', 'ABUSE_CANCEL'))
);
GO

-- ============================================================================
-- TIER 5: Inventory, POS Orders & Exclusive-Arc Payments
-- ============================================================================

-- 16. BranchInventories
CREATE TABLE dbo.BranchInventories (
    BranchId      INT          NOT NULL,
    ProductId     INT          NOT NULL,
    StockQuantity INT          NOT NULL CONSTRAINT DF_BranchInventories_StockQuantity DEFAULT (0),
    UpdatedAt     DATETIME2(0) NOT NULL CONSTRAINT DF_BranchInventories_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_BranchInventories PRIMARY KEY CLUSTERED (BranchId, ProductId),
    CONSTRAINT FK_BranchInventories_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_BranchInventories_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products (ProductId) ON DELETE NO ACTION,
    CONSTRAINT CK_BranchInventories_NonNegative CHECK (StockQuantity >= 0)
);
GO

-- 17. InventoryTransactions (immutable ledger, no UnitCost per spec §6.1)
CREATE TABLE dbo.InventoryTransactions (
    TransactionId     INT IDENTITY(1,1) NOT NULL,
    BranchId          INT               NOT NULL,
    ProductId         INT               NOT NULL,
    Type              VARCHAR(30)       NOT NULL,
    QuantityDelta     INT               NOT NULL,
    ReferenceCode     VARCHAR(80)       NULL,
    Note              NVARCHAR(500)     NOT NULL,
    PerformedByUserId INT               NOT NULL,
    CreatedAt         DATETIME2(0)      NOT NULL CONSTRAINT DF_InventoryTransactions_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_InventoryTransactions PRIMARY KEY CLUSTERED (TransactionId),
    CONSTRAINT FK_InventoryTransactions_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_InventoryTransactions_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products (ProductId) ON DELETE NO ACTION,
    CONSTRAINT FK_InventoryTransactions_Users FOREIGN KEY (PerformedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_InventoryTransactions_Type CHECK (Type IN ('STOCK_IN', 'SALE', 'INTERNAL_USE', 'DAMAGED', 'ADJUSTMENT', 'TRANSFER_OUT', 'TRANSFER_IN')),
    CONSTRAINT CK_InventoryTransactions_QuantityDeltaNonZero CHECK (QuantityDelta <> 0)
);
GO

-- 18. Orders (POS retail, no refund/cancel state per spec §6)
CREATE TABLE dbo.Orders (
    OrderId          INT IDENTITY(1,1) NOT NULL,
    OrderCode        VARCHAR(30)       NOT NULL,
    BranchId         INT               NOT NULL,
    StaffUserId      INT               NOT NULL,
    CustomerId       INT               NULL,
    Subtotal         DECIMAL(18, 0)    NOT NULL,
    DiscountAmount   DECIMAL(18, 0)    NOT NULL CONSTRAINT DF_Orders_DiscountAmount DEFAULT (0),
    DiscountReason   NVARCHAR(300)     NULL,
    DiscountByUserId INT               NULL,
    FinalAmount      DECIMAL(18, 0)    NOT NULL,
    CreatedAt        DATETIME2(0)      NOT NULL CONSTRAINT DF_Orders_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Orders PRIMARY KEY CLUSTERED (OrderId),
    CONSTRAINT UQ_Orders_OrderCode UNIQUE (OrderCode),
    CONSTRAINT FK_Orders_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_Orders_StaffUsers FOREIGN KEY (StaffUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_Orders_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers (CustomerId) ON DELETE NO ACTION,
    CONSTRAINT FK_Orders_DiscountByUsers FOREIGN KEY (DiscountByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Orders_SubtotalNonNegative CHECK (Subtotal >= 0),
    CONSTRAINT CK_Orders_FinalAmountNonNegative CHECK (FinalAmount >= 0),
    CONSTRAINT CK_Orders_DiscountValid CHECK (
        DiscountAmount >= 0
        AND DiscountAmount <= Subtotal
        AND (
            DiscountAmount = 0
            OR (DiscountReason IS NOT NULL AND LTRIM(RTRIM(DiscountReason)) <> '' AND DiscountByUserId IS NOT NULL)
        )
    )
);
GO

-- 19. OrderItems
CREATE TABLE dbo.OrderItems (
    OrderItemId         INT IDENTITY(1,1) NOT NULL,
    OrderId             INT               NOT NULL,
    ProductId           INT               NOT NULL,
    ProductNameSnapshot NVARCHAR(150)     NOT NULL,
    Quantity            INT               NOT NULL,
    UnitPrice           DECIMAL(18, 0)    NOT NULL,
    UnitCost            DECIMAL(18, 0)    NOT NULL,
    CONSTRAINT PK_OrderItems PRIMARY KEY CLUSTERED (OrderItemId),
    CONSTRAINT FK_OrderItems_Orders FOREIGN KEY (OrderId) REFERENCES dbo.Orders (OrderId) ON DELETE NO ACTION,
    CONSTRAINT FK_OrderItems_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products (ProductId) ON DELETE NO ACTION,
    CONSTRAINT CK_OrderItems_QuantityPositive CHECK (Quantity > 0),
    CONSTRAINT CK_OrderItems_UnitPriceNonNegative CHECK (UnitPrice >= 0),
    CONSTRAINT CK_OrderItems_UnitCostNonNegative CHECK (UnitCost >= 0)
);
GO

-- 20. Payments (BranchId NOT NULL + Exclusive Arc BookingId XOR OrderId)
CREATE TABLE dbo.Payments (
    PaymentId       INT IDENTITY(1,1) NOT NULL,
    BranchId        INT               NOT NULL,
    BookingId       INT               NULL,
    OrderId         INT               NULL,
    Purpose         VARCHAR(30)       NOT NULL,
    Method          VARCHAR(30)       NOT NULL,
    Status          VARCHAR(30)       NOT NULL,
    Amount          DECIMAL(18, 0)    NOT NULL,
    PayosOrderCode  BIGINT            NULL,
    PaidAt          DATETIME2(0)      NULL,
    CreatedByUserId INT               NULL,
    CreatedAt       DATETIME2(0)      NOT NULL CONSTRAINT DF_Payments_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Payments PRIMARY KEY CLUSTERED (PaymentId),
    CONSTRAINT FK_Payments_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_Payments_Bookings FOREIGN KEY (BookingId) REFERENCES dbo.Bookings (BookingId) ON DELETE NO ACTION,
    CONSTRAINT FK_Payments_Orders FOREIGN KEY (OrderId) REFERENCES dbo.Orders (OrderId) ON DELETE NO ACTION,
    CONSTRAINT FK_Payments_CreatedByUsers FOREIGN KEY (CreatedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_Payments_Purpose CHECK (Purpose IN ('BOOKING', 'POS')),
    CONSTRAINT CK_Payments_Method CHECK (Method IN ('CASH', 'PAYOS')),
    CONSTRAINT CK_Payments_Status CHECK (Status IN ('PENDING', 'PAID', 'FAILED', 'EXPIRED')),
    CONSTRAINT CK_Payments_AmountPositive CHECK (Amount > 0),
    CONSTRAINT CK_Payments_ExclusiveArc CHECK (
        (BookingId IS NOT NULL AND OrderId IS NULL AND Purpose = 'BOOKING')
        OR (BookingId IS NULL AND OrderId IS NOT NULL AND Purpose = 'POS')
    )
);
GO

CREATE UNIQUE NONCLUSTERED INDEX UX_Payments_PayosOrderCode
    ON dbo.Payments (PayosOrderCode)
    WHERE PayosOrderCode IS NOT NULL;
GO

-- ============================================================================
-- TIER 6: Rosters, WorkSchedules & LeaveRequests
-- ============================================================================

-- 21. WeeklyRosters
CREATE TABLE dbo.WeeklyRosters (
    RosterId             INT IDENTITY(1,1) NOT NULL,
    BranchId             INT               NOT NULL,
    WeekStartDate        DATE              NOT NULL,
    RegistrationDeadline DATETIME2(0)      NOT NULL,
    MinShiftsPerStaff    INT               NOT NULL CONSTRAINT DF_WeeklyRosters_MinShifts DEFAULT (0),
    Status               VARCHAR(30)       NOT NULL CONSTRAINT DF_WeeklyRosters_Status DEFAULT ('OPEN'),
    PublishedByUserId    INT               NULL,
    PublishedAt          DATETIME2(0)      NULL,
    CreatedAt            DATETIME2(0)      NOT NULL CONSTRAINT DF_WeeklyRosters_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_WeeklyRosters PRIMARY KEY CLUSTERED (RosterId),
    CONSTRAINT FK_WeeklyRosters_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_WeeklyRosters_PublishedByUsers FOREIGN KEY (PublishedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT UQ_WeeklyRosters_BranchWeek UNIQUE (BranchId, WeekStartDate),
    CONSTRAINT CK_WeeklyRosters_Status CHECK (Status IN ('OPEN', 'PUBLISHED')),
    CONSTRAINT CK_WeeklyRosters_MinShiftsNonNegative CHECK (MinShiftsPerStaff >= 0)
);
GO

-- 22. RosterRequirements
CREATE TABLE dbo.RosterRequirements (
    RequirementId   INT IDENTITY(1,1) NOT NULL,
    RosterId        INT               NOT NULL,
    WorkDate        DATE              NOT NULL,
    ShiftId         INT               NOT NULL,
    RequiredBarbers INT               NOT NULL CONSTRAINT DF_RosterRequirements_Barbers DEFAULT (0),
    RequiredStaff   INT               NOT NULL CONSTRAINT DF_RosterRequirements_Staff DEFAULT (0),
    CONSTRAINT PK_RosterRequirements PRIMARY KEY CLUSTERED (RequirementId),
    CONSTRAINT FK_RosterRequirements_WeeklyRosters FOREIGN KEY (RosterId) REFERENCES dbo.WeeklyRosters (RosterId) ON DELETE NO ACTION,
    CONSTRAINT FK_RosterRequirements_Shifts FOREIGN KEY (ShiftId) REFERENCES dbo.Shifts (ShiftId) ON DELETE NO ACTION,
    CONSTRAINT UQ_RosterRequirements_RosterDateShift UNIQUE (RosterId, WorkDate, ShiftId),
    CONSTRAINT CK_RosterRequirements_NonNegative CHECK (RequiredBarbers >= 0 AND RequiredStaff >= 0)
);
GO

-- 23. ShiftRegistrations
CREATE TABLE dbo.ShiftRegistrations (
    RegistrationId INT IDENTITY(1,1) NOT NULL,
    RosterId       INT               NOT NULL,
    UserId         INT               NOT NULL,
    WorkDate       DATE              NOT NULL,
    ShiftId        INT               NOT NULL,
    CreatedAt      DATETIME2(0)      NOT NULL CONSTRAINT DF_ShiftRegistrations_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_ShiftRegistrations PRIMARY KEY CLUSTERED (RegistrationId),
    CONSTRAINT FK_ShiftRegistrations_WeeklyRosters FOREIGN KEY (RosterId) REFERENCES dbo.WeeklyRosters (RosterId) ON DELETE NO ACTION,
    CONSTRAINT FK_ShiftRegistrations_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_ShiftRegistrations_Shifts FOREIGN KEY (ShiftId) REFERENCES dbo.Shifts (ShiftId) ON DELETE NO ACTION,
    CONSTRAINT UQ_ShiftRegistrations_RosterUserDateShift UNIQUE (RosterId, UserId, WorkDate, ShiftId)
);
GO

-- 24. WorkSchedules
CREATE TABLE dbo.WorkSchedules (
    ScheduleId INT IDENTITY(1,1) NOT NULL,
    BranchId   INT               NOT NULL,
    RosterId   INT               NULL,
    UserId     INT               NOT NULL,
    WorkDate   DATE              NOT NULL,
    ShiftId    INT               NOT NULL,
    CreatedAt  DATETIME2(0)      NOT NULL CONSTRAINT DF_WorkSchedules_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_WorkSchedules PRIMARY KEY CLUSTERED (ScheduleId),
    CONSTRAINT FK_WorkSchedules_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_WorkSchedules_WeeklyRosters FOREIGN KEY (RosterId) REFERENCES dbo.WeeklyRosters (RosterId) ON DELETE NO ACTION,
    CONSTRAINT FK_WorkSchedules_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_WorkSchedules_Shifts FOREIGN KEY (ShiftId) REFERENCES dbo.Shifts (ShiftId) ON DELETE NO ACTION,
    CONSTRAINT UQ_WorkSchedules_UserDateShift UNIQUE (UserId, WorkDate, ShiftId)
);
GO

-- 25. LeaveRequests
CREATE TABLE dbo.LeaveRequests (
    LeaveRequestId   INT IDENTITY(1,1) NOT NULL,
    BranchId         INT               NOT NULL,
    UserId           INT               NOT NULL,
    StartDate        DATE              NOT NULL,
    EndDate          DATE              NOT NULL,
    Reason           NVARCHAR(300)     NOT NULL,
    Status           VARCHAR(30)       NOT NULL CONSTRAINT DF_LeaveRequests_Status DEFAULT ('PENDING'),
    ReviewedByUserId INT               NULL,
    ReviewNote       NVARCHAR(300)     NULL,
    ReviewedAt       DATETIME2(0)      NULL,
    CreatedAt        DATETIME2(0)      NOT NULL CONSTRAINT DF_LeaveRequests_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_LeaveRequests PRIMARY KEY CLUSTERED (LeaveRequestId),
    CONSTRAINT FK_LeaveRequests_Branches FOREIGN KEY (BranchId) REFERENCES dbo.Branches (BranchId) ON DELETE NO ACTION,
    CONSTRAINT FK_LeaveRequests_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_LeaveRequests_ReviewedByUsers FOREIGN KEY (ReviewedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_LeaveRequests_Status CHECK (Status IN ('PENDING', 'APPROVED', 'REJECTED', 'WITHDRAWN')),
    CONSTRAINT CK_LeaveRequests_DateRange CHECK (EndDate >= StartDate)
);
GO

-- ============================================================================
-- TIER 7: Content & PolicySettings (BlogPosts, Notifications, PolicySettings)
-- ============================================================================

-- 26. BlogPosts
CREATE TABLE dbo.BlogPosts (
    PostId           INT IDENTITY(1,1) NOT NULL,
    Slug             VARCHAR(180)      NOT NULL,
    Title            NVARCHAR(250)     NOT NULL,
    Summary          NVARCHAR(500)     NULL,
    Content          NVARCHAR(MAX)     NOT NULL,
    ThumbnailUrl     NVARCHAR(500)     NULL,
    Status           VARCHAR(30)       NOT NULL CONSTRAINT DF_BlogPosts_Status DEFAULT ('DRAFT'),
    AuthorUserId     INT               NOT NULL,
    ReviewedByUserId INT               NULL,
    RejectReason     NVARCHAR(300)     NULL,
    PublishedAt      DATETIME2(0)      NULL,
    CreatedAt        DATETIME2(0)      NOT NULL CONSTRAINT DF_BlogPosts_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt        DATETIME2(0)      NOT NULL CONSTRAINT DF_BlogPosts_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_BlogPosts PRIMARY KEY CLUSTERED (PostId),
    CONSTRAINT UQ_BlogPosts_Slug UNIQUE (Slug),
    CONSTRAINT FK_BlogPosts_AuthorUsers FOREIGN KEY (AuthorUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_BlogPosts_ReviewedByUsers FOREIGN KEY (ReviewedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION,
    CONSTRAINT CK_BlogPosts_Status CHECK (Status IN ('DRAFT', 'PENDING', 'PUBLISHED', 'REJECTED'))
);
GO

-- 27. Notifications
CREATE TABLE dbo.Notifications (
    NotificationId INT IDENTITY(1,1) NOT NULL,
    UserId         INT               NOT NULL,
    Type           VARCHAR(50)       NOT NULL,
    Title          NVARCHAR(200)     NOT NULL,
    Body           NVARCHAR(500)     NOT NULL,
    ReferenceId    INT               NULL,
    IsRead         BIT               NOT NULL CONSTRAINT DF_Notifications_IsRead DEFAULT (0),
    CreatedAt      DATETIME2(0)      NOT NULL CONSTRAINT DF_Notifications_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Notifications PRIMARY KEY CLUSTERED (NotificationId),
    CONSTRAINT FK_Notifications_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION
);
GO

-- 28. PolicySettings (24 keys)
CREATE TABLE dbo.PolicySettings (
    PolicyKey       VARCHAR(64)   NOT NULL,
    PolicyValue     NVARCHAR(100) NOT NULL,
    Description     NVARCHAR(300) NULL,
    UpdatedByUserId INT           NULL,
    UpdatedAt       DATETIME2(0)  NOT NULL CONSTRAINT DF_PolicySettings_UpdatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_PolicySettings PRIMARY KEY CLUSTERED (PolicyKey),
    CONSTRAINT FK_PolicySettings_Users FOREIGN KEY (UpdatedByUserId) REFERENCES dbo.Users (UserId) ON DELETE NO ACTION
);
GO

-- ============================================================================
-- TIER 8: 11 Mandatory Custom Indexes (6 Core Composite + 3 Filtered + 2 BranchClosures)
-- ============================================================================

-- 1. Capacity by Branch & Slot / Reception Board
CREATE NONCLUSTERED INDEX IX_Bookings_Branch_Status_Time
    ON dbo.Bookings (BranchId, Status, StartAt, EndAt)
    INCLUDE (BarberId, GroupCode);
GO

-- 2. BarberCalendar & Anti-Overlap Active Bookings
CREATE NONCLUSTERED INDEX IX_Bookings_Branch_Barber_ActiveTime
    ON dbo.Bookings (BranchId, BarberId, StartAt, EndAt)
    WHERE BarberId IS NOT NULL AND Status IN ('CONFIRMED', 'CHECKED_IN', 'IN_PROGRESS');
GO

-- 3. Customer Overlap & Recent 3-5 BarberNote History
CREATE NONCLUSTERED INDEX IX_Bookings_Customer_Status_Completed
    ON dbo.Bookings (CustomerId, Status, CompletedAt DESC)
    INCLUDE (BarberId, BarberNote);
GO

-- 4. Unexcused Violations in 90-day Window
CREATE NONCLUSTERED INDEX IX_Violations_Customer_Excused_Created
    ON dbo.Violations (CustomerId, IsExcused, CreatedAt DESC);
GO

-- 5. Revenue, Commission & Barber Leaderboard Reports
CREATE NONCLUSTERED INDEX IX_Bookings_Branch_Status_Completed_Revenue
    ON dbo.Bookings (BranchId, Status, CompletedAt)
    INCLUDE (BarberId, CommissionAmount);
GO

-- 6. Cashflow & PayOS Reconciliation (0 JOIN)
CREATE NONCLUSTERED INDEX IX_Payments_Branch_PaidAt
    ON dbo.Payments (BranchId, PaidAt)
    INCLUDE (Method, Purpose, Amount);
GO

-- 7. Filtered Unique Index on Customers(UserId)
CREATE UNIQUE NONCLUSTERED INDEX UX_Customers_UserId
    ON dbo.Customers (UserId)
    WHERE UserId IS NOT NULL;
GO

-- 8. Filtered Index on Customers(GuestMobilePhone) for Walk-in / Guest lookup & merge
CREATE NONCLUSTERED INDEX IX_Customers_GuestMobilePhone
    ON dbo.Customers (GuestMobilePhone)
    WHERE UserId IS NULL;
GO

-- 9. Filtered Index on Bookings(GuestAccessToken) for Guest Cookie lookup
CREATE NONCLUSTERED INDEX IX_Bookings_GuestAccessToken
    ON dbo.Bookings (GuestAccessToken)
    WHERE GuestAccessToken IS NOT NULL;
GO

-- 10. Filtered Unique Index on BranchClosures per Branch
CREATE UNIQUE NONCLUSTERED INDEX UX_BranchClosures_Branch_Date
    ON dbo.BranchClosures (BranchId, ClosureDate)
    WHERE BranchId IS NOT NULL;
GO

-- 11. Filtered Unique Index on BranchClosures Chain-wide
CREATE UNIQUE NONCLUSTERED INDEX UX_BranchClosures_Chain_Date
    ON dbo.BranchClosures (ClosureDate)
    WHERE BranchId IS NULL;
GO
