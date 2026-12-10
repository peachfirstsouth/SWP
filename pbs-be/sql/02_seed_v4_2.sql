/*
===============================================================================
  Phantom Barber (PBS) — Database Seed V4.2 (Phase 0)
  File: pbs-be/sql/02_seed_v4_2.sql
  Traceability: @ears .sdd/features/feat-001-db-schema-seed/SPEC.md#REQ-025, REQ-026, REQ-028
  Features:
    - Idempotent execution (safe to re-run without duplicate rows)
    - Wrapped in SET XACT_ABORT ON + Transaction (no partial state on error)
    - Section A: Core Production Seed (24 PolicySettings + CancelReasons)
    - Section B: LOCAL/DEV SAMPLE SEED ONLY (DO NOT RUN SECTION B IN PRODUCTION)
===============================================================================
*/

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET XACT_ABORT ON;
GO

BEGIN TRY
    BEGIN TRANSACTION;

    -- ========================================================================
    -- SECTION A: CORE PRODUCTION SEED (24 PolicySettings + CancelReasons)
    -- ========================================================================

    -- A.1. 24 PolicySettings (exact key names & default values per BUSINESS_SPEC_V4.2 §10)
    MERGE dbo.PolicySettings AS target
    USING (VALUES
        ('SLOT_BASE_UNIT_MINUTES',         N'20',     N'Đơn vị lưới khung giờ cơ sở (phút); thời lượng dịch vụ phải là bội số của giá trị này'),
        ('MIN_SLOT_GAP_MINUTES',           N'40',     N'Khoảng trống tối thiểu liền trước/sau slot để chống phân mảnh khe 20 phút chết (phút)'),
        ('MIN_BOOKING_LEAD_MINS',          N'30',     N'Đặt trước tối thiểu (phút)'),
        ('MAX_ADVANCE_BOOKING_DAYS',       N'14',     N'Đặt trước tối đa (ngày)'),
        ('MAX_GROUP_SIZE',                 N'3',      N'Số người tối đa trong 1 lượt đặt nhóm (1-3)'),
        ('GUEST_MAX_DURATION_MINUTES',     N'60',     N'Tổng thời lượng dịch vụ tối đa cho phép Guest đặt online (phút)'),
        ('GUEST_CONFIRM_EXPIRE_MINUTES',   N'30',     N'Thời gian nhắc cảnh báo đỏ Staff gọi duyệt lịch chờ xác nhận (phút)'),
        ('REQUIRE_CONFIRM_FOR_CUSTOMERS',  N'false',  N'Bắt buộc Staff gọi duyệt mọi lịch Customer (false: chỉ Guest & Customer mới chờ duyệt)'),
        ('MAX_OPEN_BOOKINGS_PER_DAY',      N'2',      N'Lịch/nhóm mở tối đa mỗi ngày (Customer)'),
        ('MAX_TOTAL_OPEN_BOOKINGS',        N'3',      N'Lịch/nhóm mở tối đa toàn chuỗi (Customer)'),
        ('NEW_CUSTOMER_MAX_OPEN',          N'1',      N'Lịch/nhóm mở tối đa cho tài khoản mới'),
        ('MAX_RESCHEDULES_PER_BOOKING',    N'2',      N'Số lần khách tự đổi lịch tối đa trên mỗi Booking'),
        ('FREE_CANCEL_MINUTES',            N'120',    N'Mốc hủy/đổi miễn phí (phút trước giờ hẹn)'),
        ('MAX_FREE_CANCELS_30D',           N'3',      N'Số lần hủy miễn phí tối đa / 30 ngày'),
        ('NOSHOW_ALERT_MINUTES',           N'10',     N'Số phút giữ ghế / trễ giờ hẹn của Guest trước khi cảnh báo Staff gọi khách'),
        ('GRACE_PERIOD_CUSTOMER_MINUTES',  N'15',     N'Số phút giữ ghế / trễ giờ hẹn linh hoạt của Customer trước khi cảnh báo Staff gọi khách'),
        ('VIOLATION_WINDOW_DAYS',          N'90',     N'Cửa sổ ngày tính cộng dồn vi phạm'),
        ('BLOCK_VIOLATION_THRESHOLD',      N'2',      N'Số vi phạm chưa miễn trong cửa sổ dẫn tới khóa đặt online'),
        ('BLOCK_DURATION_DAYS',            N'30',     N'Số ngày khóa quyền đặt lịch online khi chạm ngưỡng'),
        ('BARBER_COMMISSION_PERCENT',      N'10',     N'% hoa hồng thợ trên thực thu dịch vụ'),
        ('MAX_DISCOUNT_PERCENT',           N'30',     N'Trần % giảm giá của Staff tại quầy'),
        ('MAX_DISCOUNT_AMOUNT',            N'100000', N'Trần số tiền giảm giá của Staff tại quầy (VNĐ)'),
        ('LOW_STOCK_THRESHOLD',            N'5',      N'Ngưỡng cảnh báo sắp hết hàng toàn chuỗi'),
        ('BARBER_MONTHLY_KPI_BOOKINGS',    N'60',     N'Chỉ tiêu số lịch Completed/tháng của thợ (KPI Leaderboard)')
    ) AS src (PolicyKey, PolicyValue, Description)
    ON target.PolicyKey = src.PolicyKey
    WHEN NOT MATCHED THEN
        INSERT (PolicyKey, PolicyValue, Description)
        VALUES (src.PolicyKey, src.PolicyValue, src.Description);

    -- A.2. CancelReasons (both HasViolation = 0 and HasViolation = 1)
    MERGE dbo.CancelReasons AS target
    USING (VALUES
        ('CUST_FREE_CANCEL',       N'Khách hủy sớm đúng quy định (>= 120 phút)',            'CUSTOMER', 0),
        ('CUST_LATE_CANCEL',       N'Khách hủy muộn (< 120 phút trước giờ hẹn)',            'CUSTOMER', 1),
        ('CUST_ABUSE_CANCEL',      N'Khách vượt giới hạn hủy miễn phí trong 30 ngày',       'CUSTOMER', 1),
        ('SHOP_REJECT_SPAM',       N'Quầy từ chối lịch chờ (spam / số ảo / không nghe máy)','SHOP',     0),
        ('SHOP_BARBER_UNAVAILABLE',N'Tiệm hủy do thiếu thợ đột xuất / sự cố cơ sở',         'SHOP',     0),
        ('SHOP_FORCE_MAJEURE',     N'Hủy giữa chừng bất khả kháng tại ghế',                 'SHOP',     0),
        ('SHOP_CUSTOMER_REQUEST',  N'Khách yêu cầu hủy tại quầy trước mốc phạt',            'SHOP',     0),
        ('SHOP_CUSTOMER_LATE_CXL', N'Khách báo hủy sát giờ tại quầy (tính vi phạm)',        'SHOP',     1)
    ) AS src (Code, Label, ApplicableTo, HasViolation)
    ON target.Code = src.Code
    WHEN NOT MATCHED THEN
        INSERT (Code, Label, ApplicableTo, HasViolation)
        VALUES (src.Code, src.Label, src.ApplicableTo, src.HasViolation);

    -- ========================================================================
    -- SECTION B: LOCAL / DEV SAMPLE DATA ONLY (DO NOT USE IN PRODUCTION)
    -- Dev sample password (plaintext for local testing only): Admin@123
    -- Note: Replace or verify BCrypt hash via BCrypt.Net-Next in Phase 1 if needed.
    -- ========================================================================

    DECLARE @DevPasswordHash VARCHAR(255) = '$2a$11$pwJhJcRJLwMUuNOber9aa.UbG2CD.wvomq67F2bY6mhkGqqdP2tla';

    -- B.1. Two sample branches (Phantom Barber)
    IF NOT EXISTS (SELECT 1 FROM dbo.Branches WHERE Code = 'PB-CG')
        INSERT INTO dbo.Branches (Code, Name, Address, Phone, OpenTime, CloseTime)
        VALUES ('PB-CG', N'Phantom Barber Cầu Giấy', N'120 Xuân Thủy, Cầu Giấy, Hà Nội', '02439001001', '08:00:00', '21:00:00');

    IF NOT EXISTS (SELECT 1 FROM dbo.Branches WHERE Code = 'PB-DD')
        INSERT INTO dbo.Branches (Code, Name, Address, Phone, OpenTime, CloseTime)
        VALUES ('PB-DD', N'Phantom Barber Đống Đa', N'88 Thái Hà, Đống Đa, Hà Nội', '02439001002', '08:00:00', '21:00:00');

    DECLARE @Branch1Id INT = (SELECT BranchId FROM dbo.Branches WHERE Code = 'PB-CG');
    DECLARE @Branch2Id INT = (SELECT BranchId FROM dbo.Branches WHERE Code = 'PB-DD');

    -- B.2. Two shifts per day separated by lunch break (12:00 - 13:00)
    IF NOT EXISTS (SELECT 1 FROM dbo.Shifts WHERE Name = N'Ca Sáng')
        INSERT INTO dbo.Shifts (Name, StartTime, EndTime) VALUES (N'Ca Sáng', '08:00:00', '12:00:00');

    IF NOT EXISTS (SELECT 1 FROM dbo.Shifts WHERE Name = N'Ca Chiều - Tối')
        INSERT INTO dbo.Shifts (Name, StartTime, EndTime) VALUES (N'Ca Chiều - Tối', '13:00:00', '21:00:00');

    -- B.3. Five sample accounts (ADMIN, BRANCH_MANAGER, STAFF, BARBER, CUSTOMER — Phantom Barber)
    IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE MobilePhone = '0900000001')
        INSERT INTO dbo.Users (Role, BranchId, FullName, MobilePhone, Email, PasswordHash)
        VALUES ('ADMIN', NULL, N'Nguyễn Quản Trị (Phantom Admin)', '0900000001', 'admin@phantombarber.local', @DevPasswordHash);

    IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE MobilePhone = '0900000002')
        INSERT INTO dbo.Users (Role, BranchId, FullName, MobilePhone, Email, PasswordHash)
        VALUES ('BRANCH_MANAGER', @Branch1Id, N'Trần Quản Lý (BM Cầu Giấy)', '0900000002', 'bm.cg@phantombarber.local', @DevPasswordHash);

    IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE MobilePhone = '0900000003')
        INSERT INTO dbo.Users (Role, BranchId, FullName, MobilePhone, Email, PasswordHash)
        VALUES ('STAFF', @Branch1Id, N'Lê Lễ Tân (Staff Cầu Giấy)', '0900000003', 'staff.cg@phantombarber.local', @DevPasswordHash);

    IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE MobilePhone = '0900000004')
        INSERT INTO dbo.Users (Role, BranchId, FullName, MobilePhone, Email, PasswordHash)
        VALUES ('BARBER', @Branch1Id, N'Phạm Thợ Cắt (Senior Barber)', '0900000004', 'barber.cg@phantombarber.local', @DevPasswordHash);

    IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE MobilePhone = '0900000005')
        INSERT INTO dbo.Users (Role, BranchId, FullName, MobilePhone, Email, PasswordHash)
        VALUES ('CUSTOMER', NULL, N'Hoàng Khách Hàng (Customer)', '0900000005', 'customer@phantombarber.local', @DevPasswordHash);

    DECLARE @BarberUserId   INT = (SELECT UserId FROM dbo.Users WHERE MobilePhone = '0900000004');
    DECLARE @CustomerUserId INT = (SELECT UserId FROM dbo.Users WHERE MobilePhone = '0900000005');

    IF NOT EXISTS (SELECT 1 FROM dbo.Barbers WHERE BarberId = @BarberUserId)
        INSERT INTO dbo.Barbers (BarberId, TierLevel, Bio, IsWorking)
        VALUES (@BarberUserId, 'SENIOR', N'Chuyên Fade, Side Part và tạo kiểu hiện đại.', 1);

    IF NOT EXISTS (SELECT 1 FROM dbo.Customers WHERE UserId = @CustomerUserId)
        INSERT INTO dbo.Customers (UserId, CompletedBookingCount)
        VALUES (@CustomerUserId, 2);

    -- B.4. Categories (SERVICE & PRODUCT)
    IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Type = 'SERVICE' AND Name = N'Cắt & Tạo kiểu')
        INSERT INTO dbo.Categories (Type, Name, DisplayOrder) VALUES ('SERVICE', N'Cắt & Tạo kiểu', 1);

    IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Type = 'SERVICE' AND Name = N'Uốn & Nhuộm')
        INSERT INTO dbo.Categories (Type, Name, DisplayOrder) VALUES ('SERVICE', N'Uốn & Nhuộm', 2);

    IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Type = 'PRODUCT' AND Name = N'Sáp & Tạo kiểu')
        INSERT INTO dbo.Categories (Type, Name, DisplayOrder) VALUES ('PRODUCT', N'Sáp & Tạo kiểu', 1);

    DECLARE @SvcCatCutId  INT = (SELECT TOP 1 CategoryId FROM dbo.Categories WHERE Type = 'SERVICE' AND Name = N'Cắt & Tạo kiểu');
    DECLARE @SvcCatChemId INT = (SELECT TOP 1 CategoryId FROM dbo.Categories WHERE Type = 'SERVICE' AND Name = N'Uốn & Nhuộm');
    DECLARE @ProdCatWaxId INT = (SELECT TOP 1 CategoryId FROM dbo.Categories WHERE Type = 'PRODUCT' AND Name = N'Sáp & Tạo kiểu');

    -- B.5. Services (durations: 20, 40, 60, 80 minutes — all multiples of 20)
    IF NOT EXISTS (SELECT 1 FROM dbo.Services WHERE Name = N'Cắt tóc nhanh 20p')
        INSERT INTO dbo.Services (CategoryId, Name, Description, DurationMinutes, Price)
        VALUES (@SvcCatCutId, N'Cắt tóc nhanh 20p', N'Cắt tạo kiểu cơ bản chuẩn 20 phút', 20, 80000);

    IF NOT EXISTS (SELECT 1 FROM dbo.Services WHERE Name = N'Combo Cắt Gội Xả 40p')
        INSERT INTO dbo.Services (CategoryId, Name, Description, DurationMinutes, Price)
        VALUES (@SvcCatCutId, N'Combo Cắt Gội Xả 40p', N'Cắt thiết kế + gội massage + vuốt sáp', 40, 120000);

    IF NOT EXISTS (SELECT 1 FROM dbo.Services WHERE Name = N'Combo VIP Cắt Gội Cạo Râu 60p')
        INSERT INTO dbo.Services (CategoryId, Name, Description, DurationMinutes, Price)
        VALUES (@SvcCatCutId, N'Combo VIP Cắt Gội Cạo Râu 60p', N'Trọn gói cắt + cạo khăn nóng + gội thư giãn', 60, 180000);

    IF NOT EXISTS (SELECT 1 FROM dbo.Services WHERE Name = N'Uốn Premlock / Layer 80p')
        INSERT INTO dbo.Services (CategoryId, Name, Description, DurationMinutes, Price)
        VALUES (@SvcCatChemId, N'Uốn Premlock / Layer 80p', N'Uốn định hình nếp tóc thời trang (dành cho Customer)', 80, 350000);

    -- Assign all sample services to sample Barber
    INSERT INTO dbo.BarberServices (BarberId, ServiceId)
    SELECT @BarberUserId, s.ServiceId
    FROM dbo.Services s
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.BarberServices bs
        WHERE bs.BarberId = @BarberUserId AND bs.ServiceId = s.ServiceId
    );

    -- B.6. Sample Products & Initial BranchInventories (Phantom Barber)
    IF NOT EXISTS (SELECT 1 FROM dbo.Products WHERE Sku = 'PB-WAX-CLAY-01')
        INSERT INTO dbo.Products (CategoryId, Sku, Name, Description, UnitPrice, CostPrice)
        VALUES (@ProdCatWaxId, 'PB-WAX-CLAY-01', N'Phantom Matte Clay 100g', N'Sáp vuốt tóc giữ nếp tự nhiên, không bóng', 250000, 140000);

    IF NOT EXISTS (SELECT 1 FROM dbo.Products WHERE Sku = 'PB-SPRAY-SALT-01')
        INSERT INTO dbo.Products (CategoryId, Sku, Name, Description, UnitPrice, CostPrice)
        VALUES (@ProdCatWaxId, 'PB-SPRAY-SALT-01', N'Phantom Sea Salt Spray 150ml', N'Xịt tạo độ phồng trước khi sấy', 190000, 100000);

    DECLARE @Prod1Id INT = (SELECT ProductId FROM dbo.Products WHERE Sku = 'PB-WAX-CLAY-01');
    DECLARE @Prod2Id INT = (SELECT ProductId FROM dbo.Products WHERE Sku = 'PB-SPRAY-SALT-01');

    IF NOT EXISTS (SELECT 1 FROM dbo.BranchInventories WHERE BranchId = @Branch1Id AND ProductId = @Prod1Id)
        INSERT INTO dbo.BranchInventories (BranchId, ProductId, StockQuantity) VALUES (@Branch1Id, @Prod1Id, 20);

    IF NOT EXISTS (SELECT 1 FROM dbo.BranchInventories WHERE BranchId = @Branch1Id AND ProductId = @Prod2Id)
        INSERT INTO dbo.BranchInventories (BranchId, ProductId, StockQuantity) VALUES (@Branch1Id, @Prod2Id, 15);

    IF NOT EXISTS (SELECT 1 FROM dbo.BranchInventories WHERE BranchId = @Branch2Id AND ProductId = @Prod1Id)
        INSERT INTO dbo.BranchInventories (BranchId, ProductId, StockQuantity) VALUES (@Branch2Id, @Prod1Id, 10);

    IF NOT EXISTS (SELECT 1 FROM dbo.BranchInventories WHERE BranchId = @Branch2Id AND ProductId = @Prod2Id)
        INSERT INTO dbo.BranchInventories (BranchId, ProductId, StockQuantity) VALUES (@Branch2Id, @Prod2Id, 8);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
