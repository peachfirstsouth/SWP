SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

-- ============================================================================
-- Phase 0 Automated Verification Script — PhantomBarberDb (V4.3)
-- Asserts: 29 tables, 11 mandatory custom indexes, 27 PolicySettings,
--          V4.3 columns + ShiftSwapRequests, 5 roles, and 7 negative CHECK tests.
-- ============================================================================

DECLARE @TableCount INT = (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0);
IF @TableCount <> 29
    THROW 50001, 'FAIL: Expected exactly 29 user tables.', 1;

-- Verify 11 mandatory custom indexes
DECLARE @IndexCount INT = (
    SELECT COUNT(*)
    FROM sys.indexes
    WHERE name IN (
        'IX_Bookings_Branch_Status_Time',
        'IX_Bookings_Branch_Barber_ActiveTime',
        'IX_Bookings_Customer_Status_Completed',
        'IX_Violations_Customer_Excused_Created',
        'IX_Bookings_Branch_Status_Completed_Revenue',
        'IX_Payments_Branch_PaidAt',
        'UX_Customers_UserId',
        'IX_Customers_GuestMobilePhone',
        'IX_Bookings_GuestAccessToken',
        'UX_BranchClosures_Branch_Date',
        'UX_BranchClosures_Chain_Date'
    )
);
IF @IndexCount <> 11
    THROW 50002, 'FAIL: Missing one or more of the 11 mandatory custom indexes.', 1;

-- Verify 27 PolicySettings
DECLARE @PolicyCount INT = (SELECT COUNT(*) FROM dbo.PolicySettings);
IF @PolicyCount <> 27
    THROW 50003, 'FAIL: Expected exactly 27 PolicySettings rows.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.PolicySettings WHERE PolicyKey = 'MAX_COCKTAILS_PER_GUEST' AND PolicyValue = '2')
   OR NOT EXISTS (SELECT 1 FROM dbo.PolicySettings WHERE PolicyKey = 'MAX_LOUNGE_ITEMS_PER_BOOKING' AND PolicyValue = '5')
   OR NOT EXISTS (SELECT 1 FROM dbo.PolicySettings WHERE PolicyKey = 'SLOT_HOLD_MINUTES' AND PolicyValue = '5')
    THROW 50004, 'FAIL: Missing V4.3 PolicySettings keys or values.', 1;

-- Verify V4.3 columns & ShiftSwapRequests table
IF COL_LENGTH('dbo.Branches', 'WalkInPausedDate') IS NULL
   OR COL_LENGTH('dbo.Branches', 'HandoverNote') IS NULL
   OR COL_LENGTH('dbo.Customers', 'AllergyTags') IS NULL
   OR COL_LENGTH('dbo.Services', 'HasChemical') IS NULL
   OR COL_LENGTH('dbo.Products', 'RequiresAge18') IS NULL
   OR COL_LENGTH('dbo.Products', 'IsPreorderable') IS NULL
   OR COL_LENGTH('dbo.Bookings', 'ChemicalAlertAck') IS NULL
   OR COL_LENGTH('dbo.Orders', 'BookingId') IS NULL
   OR COL_LENGTH('dbo.Orders', 'Status') IS NULL
   OR COL_LENGTH('dbo.Orders', 'Age18Confirmed') IS NULL
   OR COL_LENGTH('dbo.OrderItems', 'PrepNote') IS NULL
   OR OBJECT_ID('dbo.ShiftSwapRequests', 'U') IS NULL
    THROW 50005, 'FAIL: Missing V4.3 columns or ShiftSwapRequests table.', 1;

-- Verify 5 sample roles + CancelReasons both HasViolation groups
IF (SELECT COUNT(DISTINCT Role) FROM dbo.Users) < 5
    THROW 50006, 'FAIL: Expected 5 distinct seeded user roles.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.CancelReasons WHERE HasViolation = 0)
   OR NOT EXISTS (SELECT 1 FROM dbo.CancelReasons WHERE HasViolation = 1)
    THROW 50007, 'FAIL: CancelReasons must cover both HasViolation = 0 and 1.', 1;

-- ============================================================================
-- 7 Negative CHECK Constraint Tests (each rolled back)
-- ============================================================================
DECLARE @NegPassed INT = 0;
DECLARE @BranchId INT = (SELECT TOP 1 BranchId FROM dbo.Branches);
DECLARE @CatSvc INT = (SELECT TOP 1 CategoryId FROM dbo.Categories WHERE Type = 'SERVICE');
DECLARE @CustId INT = (SELECT TOP 1 CustomerId FROM dbo.Customers);
DECLARE @ProdId INT = (SELECT TOP 1 ProductId FROM dbo.Products);
DECLARE @UserId INT = (SELECT TOP 1 UserId FROM dbo.Users WHERE Role = 'BARBER');
DECLARE @ShiftId INT = (SELECT TOP 1 ShiftId FROM dbo.Shifts);

-- (1) Services.DurationMinutes = 45
BEGIN TRY
    BEGIN TRAN;
    INSERT INTO dbo.Services (CategoryId, Name, DurationMinutes, Price) VALUES (@CatSvc, N'Bad45', 45, 100000);
    ROLLBACK TRAN;
    THROW 50101, 'FAIL: Services DurationMinutes=45 was not rejected.', 1;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    IF ERROR_NUMBER() <> 547 THROW;
    SET @NegPassed += 1;
END CATCH;

-- (2) Bookings IN_PROGRESS with BarberId NULL
BEGIN TRY
    BEGIN TRAN;
    INSERT INTO dbo.Bookings (BookingCode, BranchId, CustomerId, BarberId, BookingSource, Status, StartAt, EndAt, TotalDurationMinutes, Subtotal, FinalAmount)
    VALUES ('TEST-NEG-2', @BranchId, @CustId, NULL, 'WALK_IN', 'IN_PROGRESS', SYSDATETIME(), DATEADD(MINUTE, 40, SYSDATETIME()), 40, 200000, 200000);
    ROLLBACK TRAN;
    THROW 50102, 'FAIL: Booking IN_PROGRESS without BarberId was not rejected.', 1;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    IF ERROR_NUMBER() <> 547 THROW;
    SET @NegPassed += 1;
END CATCH;

-- (3) BranchInventories StockQuantity = -1
BEGIN TRY
    BEGIN TRAN;
    UPDATE dbo.BranchInventories SET StockQuantity = -1 WHERE BranchId = @BranchId AND ProductId = @ProdId;
    ROLLBACK TRAN;
    THROW 50103, 'FAIL: Negative StockQuantity was not rejected.', 1;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    IF ERROR_NUMBER() <> 547 THROW;
    SET @NegPassed += 1;
END CATCH;

-- (4) Payments Exclusive Arc violation (both NULL)
BEGIN TRY
    BEGIN TRAN;
    INSERT INTO dbo.Payments (BranchId, BookingId, OrderId, Purpose, Method, Status, Amount)
    VALUES (@BranchId, NULL, NULL, 'BOOKING', 'CASH', 'PAID', 100000);
    ROLLBACK TRAN;
    THROW 50104, 'FAIL: Payments Exclusive Arc violation was not rejected.', 1;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    IF ERROR_NUMBER() <> 547 THROW;
    SET @NegPassed += 1;
END CATCH;

-- (5) Users STAFF with BranchId NULL
BEGIN TRY
    BEGIN TRAN;
    INSERT INTO dbo.Users (Role, BranchId, FullName, MobilePhone, PasswordHash)
    VALUES ('STAFF', NULL, N'No Branch Staff', '0999999999', N'$2a$11$test');
    ROLLBACK TRAN;
    THROW 50105, 'FAIL: STAFF without BranchId was not rejected.', 1;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    IF ERROR_NUMBER() <> 547 THROW;
    SET @NegPassed += 1;
END CATCH;

-- (6) Orders COMPLETED with StaffUserId NULL
BEGIN TRY
    BEGIN TRAN;
    INSERT INTO dbo.Orders (OrderCode, BranchId, StaffUserId, Status, Subtotal, FinalAmount)
    VALUES ('ORD-NEG-6', @BranchId, NULL, 'COMPLETED', 100000, 100000);
    ROLLBACK TRAN;
    THROW 50106, 'FAIL: Orders COMPLETED without StaffUserId was not rejected.', 1;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    IF ERROR_NUMBER() <> 547 THROW;
    SET @NegPassed += 1;
END CATCH;

-- (7) ShiftSwapRequests self-swap (RequesterUserId = TargetUserId)
BEGIN TRY
    BEGIN TRAN;
    INSERT INTO dbo.WorkSchedules (BranchId, UserId, WorkDate, ShiftId) VALUES (@BranchId, @UserId, '2026-12-20', @ShiftId);
    DECLARE @S1 INT = SCOPE_IDENTITY();
    INSERT INTO dbo.WorkSchedules (BranchId, UserId, WorkDate, ShiftId) VALUES (@BranchId, @UserId, '2026-12-21', @ShiftId);
    DECLARE @S2 INT = SCOPE_IDENTITY();
    INSERT INTO dbo.ShiftSwapRequests (BranchId, RequesterUserId, TargetUserId, FromScheduleId, ToScheduleId, Status)
    VALUES (@BranchId, @UserId, @UserId, @S1, @S2, 'PENDING_PEER');
    ROLLBACK TRAN;
    THROW 50107, 'FAIL: ShiftSwapRequests self-swap was not rejected.', 1;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    IF ERROR_NUMBER() <> 547 THROW;
    SET @NegPassed += 1;
END CATCH;

IF @NegPassed <> 7
    THROW 50199, 'FAIL: Not all 7 negative CHECK tests passed.', 1;

PRINT 'PHASE 0 DB VERIFICATION: PASS (29 tables, 11 indexes, 27 policy keys, 7/7 negative CHECK tests rejected)';
GO
