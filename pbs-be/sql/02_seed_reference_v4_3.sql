SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

-- ============================================================================
-- Phantom Barber (PBS) - Dữ liệu THAM CHIẾU V4.3 (an toàn cho cả Production, chạy lại nhiều lần được)
-- Gồm: 21 PolicySettings, 8 CancelReasons, 2 Shifts, 6 Categories.
-- Dữ liệu mẫu (tài khoản, lịch hẹn, hóa đơn...) nằm ở 03_seed_sample_data.sql (chỉ dùng LOCAL/DEV).
-- Thứ tự Id Categories/Shifts/CancelReasons được 03_seed_sample_data.sql dựa vào - đừng đổi thứ tự.
-- ============================================================================

BEGIN TRY
    BEGIN TRANSACTION;

    MERGE dbo.PolicySettings AS tgt
    USING (VALUES
        ('SLOT_BASE_UNIT_MINUTES',       N'20',    N'Đơn vị lưới đặt lịch cơ sở (phút)'),
        ('MIN_SLOT_GAP_MINUTES',         N'40',    N'Khoảng trống tối thiểu chống phân mảnh lịch (phút)'),
        ('MIN_BOOKING_LEAD_MINS',        N'30',    N'Thời gian tối thiểu đặt lịch trước giờ cắt (phút)'),
        ('MAX_ADVANCE_BOOKING_DAYS',     N'14',    N'Số ngày tối đa được đặt lịch trước'),
        ('MAX_GROUP_SIZE',               N'3',     N'Số ghế tối đa cho một lần đặt nhóm'),
        ('GUEST_CONFIRM_EXPIRE_MINUTES', N'30',    N'Thời gian cảnh báo lịch chờ duyệt quá hạn (phút)'),
        ('REQUIRE_CONFIRM_FOR_CUSTOMERS',N'false', N'Bắt buộc duyệt lịch đối với khách quen đã đăng ký'),
        ('MAX_RESCHEDULES_PER_BOOKING',  N'2',     N'Số lần tự đổi giờ tối đa trên mỗi lịch hẹn'),
        ('FREE_CANCEL_MINUTES',          N'120',   N'Hạn hủy/đổi miễn phạt trước giờ hẹn (phút)'),
        ('NOSHOW_ALERT_MINUTES',         N'10',    N'Thời gian cảnh báo trễ giờ cho Guest (phút)'),
        ('GRACE_PERIOD_CUSTOMER_MINUTES',N'15',    N'Thời gian chờ giữ ghế cho Customer (phút)'),
        ('VIOLATION_WINDOW_DAYS',        N'90',    N'Cửa sổ thời gian tính lũy kế vi phạm (ngày)'),
        ('BLOCK_VIOLATION_THRESHOLD',    N'2',     N'Số vi phạm kích hoạt khóa đặt lịch online'),
        ('BLOCK_DURATION_DAYS',          N'30',    N'Số ngày khóa đặt lịch online khi chạm ngưỡng'),
        ('BARBER_COMMISSION_PERCENT',    N'10',    N'Tỷ lệ hoa hồng mặc định của thợ (%)'),
        ('MAX_DISCOUNT_PERCENT',         N'30',    N'Trần giảm giá voucher cho Staff (%)'),
        ('MAX_DISCOUNT_AMOUNT',          N'100000',N'Trần giảm giá voucher tuyệt đối cho Staff (VNĐ)'),
        ('LOW_STOCK_THRESHOLD',          N'5',     N'Ngưỡng cảnh báo tồn kho thấp tại chi nhánh'),
        ('BARBER_MONTHLY_KPI_BOOKINGS',  N'60',    N'Mục tiêu KPI số lượt hoàn tất mỗi tháng của thợ'),
        ('MAX_COCKTAILS_PER_GUEST',      N'2',     N'Giới hạn tối đa số ly cocktail 18+ cho mỗi khách/lượt'),
        ('MAX_LOUNGE_ITEMS_PER_BOOKING', N'5',     N'Giới hạn tối đa số món đồ uống đặt trước mỗi lịch hẹn')
    ) AS src (PolicyKey, PolicyValue, Description)
    ON tgt.PolicyKey = src.PolicyKey
    WHEN NOT MATCHED THEN
        INSERT (PolicyKey, PolicyValue, Description)
        VALUES (src.PolicyKey, src.PolicyValue, src.Description);

    MERGE dbo.CancelReasons AS tgt
    USING (VALUES
        ('CUSTOMER_CHANGE_PLAN',    N'Khách thay đổi kế hoạch cá nhân',              'CUSTOMER', 0),
        ('CUSTOMER_RESCHEDULE_NEW', N'Khách muốn đặt lại khung giờ khác',            'CUSTOMER', 0),
        ('CUSTOMER_LATE_CANCEL',    N'Khách hủy sát giờ (< 120 phút)',               'CUSTOMER', 1),
        ('CUSTOMER_ABUSE_CANCEL',   N'Khách hủy nhiều lần vượt ngưỡng 30 ngày',      'CUSTOMER', 1),
        ('SHOP_SPAM_BOOKING',       N'Lịch đặt nghi spam / không liên lạc được',     'SHOP',     0),
        ('SHOP_EMERGENCY',          N'Sự cố đột xuất tại chi nhánh',                 'SHOP',     0),
        ('SHOP_NO_SHOW',            N'Khách không đến sau thời gian chờ',            'SHOP',     1),
        ('BOTH_HEALTH_EMERGENCY',   N'Lý do sức khỏe / bất khả kháng',               'BOTH',     0)
    ) AS src (Code, Label, ApplicableTo, HasViolation)
    ON tgt.Code = src.Code
    WHEN NOT MATCHED THEN
        INSERT (Code, Label, ApplicableTo, HasViolation, IsActive)
        VALUES (src.Code, src.Label, src.ApplicableTo, src.HasViolation, 1);

    -- Ca làm việc (nghỉ trưa 13:00-14:00)
    IF NOT EXISTS (SELECT 1 FROM dbo.Shifts WHERE Name = N'Ca Sáng')
        INSERT INTO dbo.Shifts (Name, StartTime, EndTime, IsActive) VALUES (N'Ca Sáng', '09:00:00', '13:00:00', 1);
    IF NOT EXISTS (SELECT 1 FROM dbo.Shifts WHERE Name = N'Ca Chiều - Tối')
        INSERT INTO dbo.Shifts (Name, StartTime, EndTime, IsActive) VALUES (N'Ca Chiều - Tối', '14:00:00', '21:00:00', 1);

    -- Danh mục: 1-3 = SERVICE, 4-6 = PRODUCT
    IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Type = 'SERVICE' AND Name = N'Cắt & Tạo kiểu')
        INSERT INTO dbo.Categories (Type, Name, DisplayOrder, IsActive) VALUES ('SERVICE', N'Cắt & Tạo kiểu', 1, 1);
    IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Type = 'SERVICE' AND Name = N'Hóa chất & Nhuộm')
        INSERT INTO dbo.Categories (Type, Name, DisplayOrder, IsActive) VALUES ('SERVICE', N'Hóa chất & Nhuộm', 2, 1);
    IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Type = 'SERVICE' AND Name = N'Chăm sóc da & Gội')
        INSERT INTO dbo.Categories (Type, Name, DisplayOrder, IsActive) VALUES ('SERVICE', N'Chăm sóc da & Gội', 3, 1);
    IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Type = 'PRODUCT' AND Name = N'Grooming & Sáp vuốt')
        INSERT INTO dbo.Categories (Type, Name, DisplayOrder, IsActive) VALUES ('PRODUCT', N'Grooming & Sáp vuốt', 1, 1);
    IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Type = 'PRODUCT' AND Name = N'Chăm sóc cá nhân')
        INSERT INTO dbo.Categories (Type, Name, DisplayOrder, IsActive) VALUES ('PRODUCT', N'Chăm sóc cá nhân', 2, 1);
    IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Type = 'PRODUCT' AND Name = N'Phantom Lounge')
        INSERT INTO dbo.Categories (Type, Name, DisplayOrder, IsActive) VALUES ('PRODUCT', N'Phantom Lounge', 3, 1);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
