using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Features.Bookings;

namespace Pbs.Tests;

public sealed class Phase3BookingTests
{
    private static AppDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(opts);

        var defaults = new Dictionary<string, string>
        {
            ["SLOT_BASE_UNIT_MINUTES"] = "20",
            ["MIN_SLOT_GAP_MINUTES"] = "40",
            ["MIN_BOOKING_LEAD_MINS"] = "30",
            ["MAX_ADVANCE_BOOKING_DAYS"] = "14",
            ["MAX_GROUP_SIZE"] = "3",
            ["REQUIRE_CONFIRM_FOR_CUSTOMERS"] = "false",
            ["MAX_RESCHEDULES_PER_BOOKING"] = "2",
            ["FREE_CANCEL_MINUTES"] = "120",
            ["VIOLATION_WINDOW_DAYS"] = "90",
            ["BLOCK_VIOLATION_THRESHOLD"] = "2",
            ["BLOCK_DURATION_DAYS"] = "30",
            ["BARBER_COMMISSION_PERCENT"] = "10",
            ["MAX_COCKTAILS_PER_GUEST"] = "2",
            ["MAX_LOUNGE_ITEMS_PER_BOOKING"] = "5",
        };
        foreach (var (k, v) in defaults)
            db.PolicySettings.Add(new PolicySetting { PolicyKey = k, PolicyValue = v });

        db.Branches.Add(new Branch
        {
            BranchId = 1, Code = "PB-Q1", Name = "Phantom Q1", Address = "Q1", Phone = "0900000001",
            OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true
        });
        db.Shifts.AddRange(
            new Shift { ShiftId = 1, Name = "Morning", StartTime = new(9, 0), EndTime = new(13, 0), IsActive = true },
            new Shift { ShiftId = 2, Name = "Afternoon", StartTime = new(14, 0), EndTime = new(21, 0), IsActive = true }
        );
        db.Users.AddRange(
            new User { UserId = 10, Role = "BARBER", BranchId = 1, FullName = "Barber Junior", MobilePhone = "0901111111", PasswordHash = "x", IsActive = true },
            new User { UserId = 11, Role = "BARBER", BranchId = 1, FullName = "Barber Master", MobilePhone = "0902222222", PasswordHash = "x", IsActive = true },
            new User { UserId = 20, Role = "CUSTOMER", FullName = "Regular Customer", MobilePhone = "0909999999", PasswordHash = "x", IsActive = true }
        );
        db.Barbers.AddRange(
            new Barber { BarberId = 10, TierLevel = "JUNIOR", IsWorking = true },
            new Barber { BarberId = 11, TierLevel = "MASTER", IsWorking = true }
        );
        db.Customers.Add(new Customer { CustomerId = 200, UserId = 20, CompletedBookingCount = 3 });

        db.Categories.AddRange(
            new Category { CategoryId = 1, Type = "SERVICE", Name = "Haircut", DisplayOrder = 1, IsActive = true },
            new Category { CategoryId = 2, Type = "PRODUCT", Name = "Cocktail 18+", DisplayOrder = 1, IsActive = true }
        );
        db.Services.AddRange(
            new Service { ServiceId = 1, CategoryId = 1, Name = "Quick Trim 20", DurationMinutes = 20, Price = 100000, HasChemical = false, IsActive = true },
            new Service { ServiceId = 2, CategoryId = 1, Name = "Classic Cut 40", DurationMinutes = 40, Price = 200000, HasChemical = false, IsActive = true },
            new Service { ServiceId = 3, CategoryId = 1, Name = "Color Perm 80", DurationMinutes = 80, Price = 500000, HasChemical = true, IsActive = true }
        );
        db.BarberServices.AddRange(
            new BarberService { BarberId = 10, ServiceId = 1 },
            new BarberService { BarberId = 10, ServiceId = 2 },
            new BarberService { BarberId = 10, ServiceId = 3 },
            new BarberService { BarberId = 11, ServiceId = 1 },
            new BarberService { BarberId = 11, ServiceId = 2 },
            new BarberService { BarberId = 11, ServiceId = 3 }
        );
        db.Products.AddRange(
            new Product { ProductId = 1, CategoryId = 2, Sku = "CKT-01", Name = "Old Fashioned", UnitPrice = 180000, CostPrice = 60000, RequiresAge18 = true, IsPreorderable = true, IsActive = true },
            new Product { ProductId = 2, CategoryId = 2, Sku = "CF-01", Name = "Cold Brew", UnitPrice = 70000, CostPrice = 20000, RequiresAge18 = false, IsPreorderable = true, IsActive = true }
        );
        db.BranchInventories.AddRange(
            new BranchInventory { BranchId = 1, ProductId = 1, StockQuantity = 10 },
            new BranchInventory { BranchId = 1, ProductId = 2, StockQuantity = 10 }
        );

        db.SaveChanges();
        return db;
    }

    private static BookingService CreateService(AppDbContext db, IMemoryCache cache, int? customerUserId = null, string role = "CUSTOMER", int? branchId = null)
    {
        var httpCtx = new DefaultHttpContext();
        if (customerUserId.HasValue)
        {
            List<Claim> claims = [new Claim(ClaimTypes.NameIdentifier, customerUserId.Value.ToString()), new Claim(ClaimTypes.Role, role)];
            if (branchId.HasValue) claims.Add(new Claim("branchId", branchId.Value.ToString()));
            httpCtx.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
        }
        var accessor = new HttpContextAccessor { HttpContext = httpCtx };
        var cfg = new ConfigurationBuilder().Build();
        return new BookingService(
            db,
            new PolicyService(db, cache),
            cache,
            new DummyHttpClientFactory(),
            cfg,
            new FakeDevEnv(),
            new CurrentUser(accessor));
    }

    [Fact]
    public void SlotCalculator_Enforces40mJump_60mUnlock_20mGapException_And2SeatGroup()
    {
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        var now = date.AddDays(-1).ToDateTime(new TimeOnly(10, 0));
        var seg = new TimeWindow(date.ToDateTime(new(9, 0)), date.ToDateTime(new(13, 0)));

        var barber1 = new BarberAvailabilityInput(
            10, "JUNIOR", [1, 2], [seg],
            [new TimeWindow(date.ToDateTime(new(9, 0)), date.ToDateTime(new(9, 20))),
             new TimeWindow(date.ToDateTime(new(9, 40)), date.ToDateTime(new(10, 20)))]);
        var barber2 = new BarberAvailabilityInput(11, "MASTER", [1, 2], [seg], []);

        var ctx = new SlotDayContext(date, new(9, 0), new(21, 0), 20, 40, 30, now, [barber1, barber2], []);

        // 40m checkerboard stride on barber2: 09:00 (0), 09:40 (40), 10:20 (80) available; 09:20 (20), 10:00 (60) disabled
        var slots40 = SlotCalculator.ComputeSlots(ctx, [new SeatCalcInput(40, [2], 11)]);
        Assert.True(slots40.First(s => s.Time == "09:00").Available);
        Assert.False(slots40.First(s => s.Time == "09:20").Available);
        Assert.True(slots40.First(s => s.Time == "09:40").Available);
        Assert.False(slots40.First(s => s.Time == "10:00").Available);
        Assert.True(slots40.First(s => s.Time == "10:20").Available);

        // 20m gap exception on barber1: exact 20m gap [09:20, 09:40) filled by 20m service
        var slots20 = SlotCalculator.ComputeSlots(ctx, [new SeatCalcInput(20, [1], 10)]);
        Assert.True(slots20.First(s => s.Time == "09:20").Available);

        // 2-seat group at 10:20 (both barbers free, leadingGap=0 for barber1, leadingGap=80 for barber2)
        var slotsGroup = SlotCalculator.ComputeSlots(ctx, [new SeatCalcInput(40, [2], null), new SeatCalcInput(40, [2], null)]);
        Assert.True(slotsGroup.First(s => s.Time == "10:20").Available);
        Assert.False(slotsGroup.First(s => s.Time == "09:00").Available); // barber1 busy at 09:00
    }

    [Fact]
    public void SlotCalculator_UnassignedSeat_OpensEverySlotThatCanBeCut_WithoutPreSlottingStride()
    {
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        var now = date.AddDays(-1).ToDateTime(new TimeOnly(10, 0));
        var seg = new TimeWindow(date.ToDateTime(new(9, 0)), date.ToDateTime(new(13, 0)));
        var barber = new BarberAvailabilityInput(11, "MASTER", [2], [seg], []);
        var ctx = new SlotDayContext(date, new(9, 0), new(21, 0), 20, 40, 30, now, [barber], []);

        // Chọn đích danh thợ: vẫn theo bước nhảy 40p (09:20 bị khóa)
        var named = SlotCalculator.ComputeSlots(ctx, [new SeatCalcInput(40, [2], 11)]);
        Assert.False(named.First(s => s.Time == "09:20").Available);

        // "Để tiệm sắp xếp": mở mọi khung giờ trong ca, không giới hạn tổng thời lượng dịch vụ
        var open = SlotCalculator.ComputeSlots(ctx, [new SeatCalcInput(40, [2], null)]);
        Assert.True(open.First(s => s.Time == "09:20").Available);
        Assert.True(open.First(s => s.Time == "10:00").Available);
        // Mốc 12:40 nằm trong ca 09:00-13:00 nên vẫn mở dù dịch vụ 40p vượt 13:00; 13:00 ngoài ca thì đóng
        Assert.True(open.First(s => s.Time == "12:40").Available);
        Assert.False(open.First(s => s.Time == "13:00").Available);
    }

    [Fact]
    public void SlotCalculator_AllowsUnlimitedServiceDurationPerSlot_PastShiftCloseAndNextBooking()
    {
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        var now = date.AddDays(-1).ToDateTime(new TimeOnly(10, 0));
        var morning = new TimeWindow(date.ToDateTime(new(9, 0)), date.ToDateTime(new(13, 0)));
        var afternoon = new TimeWindow(date.ToDateTime(new(14, 0)), date.ToDateTime(new(21, 0)));
        var occupied = new List<TimeWindow>
        {
            new(date.ToDateTime(new(9, 40)), date.ToDateTime(new(10, 20)))
        };
        var barber = new BarberAvailabilityInput(11, "MASTER", [1, 2, 3], [morning, afternoon], occupied);
        var ctx = new SlotDayContext(date, new(9, 0), new(21, 0), 20, 40, 30, now, [barber], []);

        // Dịch vụ 240p đặt ở 09:00 (vượt lịch 09:40), 12:20 (vượt ca sáng 13:00), 20:40 (vượt giờ đóng cửa 21:00) đều hợp lệ
        var namedLong = SlotCalculator.ComputeSlots(ctx, [new SeatCalcInput(240, [3], 11)]);
        Assert.True(namedLong.First(s => s.Time == "09:00").Available);
        Assert.False(namedLong.First(s => s.Time == "09:40").Available); // mốc 09:40 đang bị chiếm
        Assert.True(namedLong.First(s => s.Time == "12:20").Available);
        Assert.True(namedLong.First(s => s.Time == "20:40").Available);

        var openLong = SlotCalculator.ComputeSlots(ctx, [new SeatCalcInput(300, [3], null)]);
        Assert.True(openLong.First(s => s.Time == "09:00").Available);
        Assert.True(openLong.First(s => s.Time == "12:40").Available);
        Assert.True(openLong.First(s => s.Time == "20:40").Available);
        Assert.False(openLong.First(s => s.Time == "13:00").Available);
    }

    [Fact]
    public async Task LongDyeBooking_LocksOnlyOneSlot_AllowsNextCustomerDuringWaitTime()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var custSvc = CreateService(db, cache, customerUserId: 20);
        var tomorrow = DateOnly.FromDateTime(DateTime.Today.AddDays(1));

        // Khách 1 đặt nhuộm 120p (Service 2: 40p + Service 3: 80p) lúc 09:00 với thợ 11 -> vào thẳng CONFIRMED
        var (first, _) = await custSvc.CreateBookingAsync(
            new CreateBookingRequest(1, tomorrow.ToDateTime(new(9, 0)), [new([2, 3], 11)]),
            null, "127.0.0.1", null, default);
        Assert.Equal("CONFIRMED", first.Bookings[0].Status);
        Assert.Equal(120, first.Bookings[0].TotalDurationMinutes);

        // Kiểm tra slot của chính thợ 11: chỉ khóa 09:00, còn 09:40 và 10:20 vẫn mở (không khóa nguyên cục 120p)
        var slotsNamed = await custSvc.GetSlotsAsync(new SlotQueryRequest(1, tomorrow, [new([2], 11)]), default);
        Assert.False(slotsNamed.Slots.First(s => s.Time == "09:00").Available);
        Assert.True(slotsNamed.Slots.First(s => s.Time == "09:40").Available);
        Assert.True(slotsNamed.Slots.First(s => s.Time == "10:20").Available);

        // Khách 2 đặt thợ 11 lúc 09:40 thành công trong lúc khách 1 đang chờ thuốc nhuộm
        var guestSvc = CreateService(db, cache, customerUserId: null);
        var (second, _) = await guestSvc.CreateBookingAsync(
            new CreateBookingRequest(1, tomorrow.ToDateTime(new(9, 40)), [new([2], 11)], FullName: "Khach 2", MobilePhone: "0912345678"),
            null, "127.0.0.1", null, default);
        Assert.Equal("PENDING_CONFIRMATION", second.Bookings[0].Status);
    }

    [Fact]
    public async Task CreateBooking_LoungePreOrder_Enforces18PlusAndCaps_WithoutDeductingStock()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = CreateService(db, cache, customerUserId: 20);
        var startAt = DateOnly.FromDateTime(DateTime.Today.AddDays(1)).ToDateTime(new TimeOnly(9, 0));

        // 1. Missing 18+ confirmation -> 400 AGE_18_CONFIRMATION_REQUIRED
        var ageErr = await Assert.ThrowsAsync<BusinessException>(() => svc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt, [new([2], 10)],
                Refreshments: [new(1, 1, "Ít đá")], ConfirmAge18: false),
            null, "127.0.0.1", null, default));
        Assert.Equal("AGE_18_CONFIRMATION_REQUIRED", ageErr.Code);

        // 2. Exceeds 2 cocktails/guest -> 400 LOUNGE_LIMIT_EXCEEDED
        var capErr = await Assert.ThrowsAsync<BusinessException>(() => svc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt, [new([2], 10)],
                Refreshments: [new(1, 3)], ConfirmAge18: true),
            null, "127.0.0.1", null, default));
        Assert.Equal("LOUNGE_LIMIT_EXCEEDED", capErr.Code);

        // 3. Exceeds 5 total items -> 400 LOUNGE_LIMIT_EXCEEDED
        var totalErr = await Assert.ThrowsAsync<BusinessException>(() => svc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt, [new([2], 10)],
                Refreshments: [new(1, 2), new(2, 4)], ConfirmAge18: true),
            null, "127.0.0.1", null, default));
        Assert.Equal("LOUNGE_LIMIT_EXCEEDED", totalErr.Code);

        // 4. Valid pre-order creates Orders(PREORDER_PENDING) with ZERO stock deduction
        var (res, _) = await svc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt, [new([2], 10)],
                Refreshments: [new(1, 2, "Ít đá"), new(2, 1)], ConfirmAge18: true),
            null, "127.0.0.1", null, default);

        Assert.NotNull(res.PreOrder);
        Assert.Equal("PREORDER_PENDING", res.PreOrder!.Status);
        Assert.True(res.PreOrder.Age18Confirmed);
        Assert.Equal(430000, res.PreOrder.FinalAmount);
        Assert.Equal(10, (await db.BranchInventories.FirstAsync(bi => bi.BranchId == 1 && bi.ProductId == 1)).StockQuantity);
    }

    [Fact]
    public async Task CreateBooking_ChemicalSafety_RequiresAckAndPersistsAllergyProfile()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = CreateService(db, cache, customerUserId: 20);
        var startAt = DateOnly.FromDateTime(DateTime.Today.AddDays(1)).ToDateTime(new TimeOnly(9, 0));

        var ackErr = await Assert.ThrowsAsync<BusinessException>(() => svc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt, [new([3], 10)],
                AllergyTags: "PPD,Ammonia", AllergyNote: "Da đầu nhạy cảm", ChemicalAlertAck: false),
            null, "127.0.0.1", null, default));
        Assert.Equal("CHEMICAL_ALERT_ACK_REQUIRED", ackErr.Code);

        var (res, _) = await svc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt, [new([3], 10)],
                AllergyTags: "PPD,Ammonia", AllergyNote: "Da đầu nhạy cảm", ChemicalAlertAck: true),
            null, "127.0.0.1", null, default);

        Assert.True(res.Bookings[0].ChemicalAlertAck);
        var cust = await db.Customers.FirstAsync(c => c.UserId == 20);
        Assert.Equal("PPD,Ammonia", cust.AllergyTags);
        Assert.Equal("Da đầu nhạy cảm", cust.AllergyNote);
    }

    [Fact]
    public async Task AdminBlock_StopsCustomerAndSamePhoneGuest_ButStaffPhoneBookingStillWorks()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var startAt = DateOnly.FromDateTime(DateTime.Today.AddDays(1)).ToDateTime(new TimeOnly(9, 0));

        // Admin đã bấm Khóa (SET_BLOCK) cho khách 0909999999
        var cust = await db.Customers.FirstAsync(c => c.CustomerId == 200);
        cust.BlockedUntilAt = DateTime.Now.AddDays(30);
        await db.SaveChangesAsync();

        // 1. Khách đăng nhập tự đặt -> bị chặn
        var custSvc = CreateService(db, cache, customerUserId: 20);
        var custErr = await Assert.ThrowsAsync<BusinessException>(() => custSvc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt, [new([1], 10)]), null, "127.0.0.1", null, default));
        Assert.Equal("CUSTOMER_BLOCKED", custErr.Code);

        // 2. Đăng xuất, đặt kiểu Guest bằng cùng SĐT -> gắn vào cùng hồ sơ -> vẫn bị chặn
        var guestSvc = CreateService(db, cache, customerUserId: null);
        var guestErr = await Assert.ThrowsAsync<BusinessException>(() => guestSvc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt, [new([1], 10)], FullName: "Regular Customer", MobilePhone: "0909999999"),
            null, "127.0.0.1", null, default));
        Assert.Equal("CUSTOMER_BLOCKED", guestErr.Code);
        Assert.Equal(0, await db.Bookings.CountAsync());

        // 3. Staff đặt hộ qua tổng đài vẫn được (khóa chỉ áp dụng đặt online)
        var staffSvc = CreateService(db, cache, customerUserId: 30, role: "STAFF", branchId: 1);
        var (staffRes, _) = await staffSvc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt, [new([1], 10)], FullName: "Regular Customer", MobilePhone: "0909999999"),
            null, "127.0.0.1", null, default);
        Assert.Equal("CONFIRMED", staffRes.Bookings[0].Status);

        // 4. Hết hạn khóa -> tự đặt lại được
        cust.BlockedUntilAt = DateTime.Now.AddMinutes(-1);
        await db.SaveChangesAsync();
        custSvc = CreateService(db, cache, customerUserId: 20); // HttpContextAccessor dùng chung -> tạo lại sau khi dùng Staff
        var (againRes, _) = await custSvc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt.AddMinutes(40), [new([1], 10)]), null, "127.0.0.1", null, default);
        Assert.NotEmpty(againRes.Bookings);
    }

    [Fact]
    public async Task GuestRestrictions_CustomerHardLock_AndZeroBarberNoteExposure()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var guestSvc = CreateService(db, cache, customerUserId: null);
        var startAt = DateOnly.FromDateTime(DateTime.Today.AddDays(1)).ToDateTime(new TimeOnly(9, 0));

        // Guest can book > 60m and MASTER barber (all Guest seat limits removed; enters PENDING_CONFIRMATION)
        var (guestLongRes, _) = await guestSvc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt, [new([3], 10)], FullName: "Guest A", MobilePhone: "0911111111"),
            null, "127.0.0.1", null, default);
        Assert.Equal("PENDING_CONFIRMATION", guestLongRes.Bookings[0].Status);

        var (guestMasterRes, _) = await guestSvc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt.AddHours(2), [new([2], 11)], FullName: "Guest A", MobilePhone: "0911111111"),
            null, "127.0.0.1", null, default);
        Assert.Equal("PENDING_CONFIRMATION", guestMasterRes.Bookings[0].Status);

        // Regular Customer gets Hard Lock CONFIRMED + MASTER allowed
        var custSvc = CreateService(db, cache, customerUserId: 20);
        var (custRes, _) = await custSvc.CreateBookingAsync(
            new CreateBookingRequest(1, startAt, [new([3], 11)]),
            null, "127.0.0.1", null, default);
        Assert.Equal("CONFIRMED", custRes.Bookings[0].Status);

        // Strict absence of BarberNote property on CustomerBookingDto
        Assert.Null(typeof(CustomerBookingDto).GetProperty("BarberNote"));
    }

    [Fact]
    public async Task PatchMyBooking_ReschedulePreservesPreOrder_AndCancelSyncsPreOrderWithViolationLockout()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = CreateService(db, cache, customerUserId: 20);

        var tomorrow = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        var (created, _) = await svc.CreateBookingAsync(
            new CreateBookingRequest(1, tomorrow.ToDateTime(new(9, 0)), [new([2], 10)],
                Refreshments: [new(2, 1)]),
            null, "127.0.0.1", null, default);
        var bookingId = created.Bookings[0].BookingId;

        // Reschedule #1 & #2 preserve PreOrder (40m stride from 09:00 -> 09:40, 10:20, 11:00)
        var r1 = await svc.PatchMyBookingAsync(bookingId, new PatchMyBookingRequest("RESCHEDULE", StartAt: tomorrow.ToDateTime(new(9, 40)), BarberId: 10), null, default);
        Assert.Equal(1, r1.RescheduleCount);
        Assert.Equal("PREORDER_PENDING", r1.PreOrder!.Status);

        var r2 = await svc.PatchMyBookingAsync(bookingId, new PatchMyBookingRequest("RESCHEDULE", StartAt: tomorrow.ToDateTime(new(10, 20)), BarberId: 10), null, default);
        Assert.Equal(2, r2.RescheduleCount);

        // Reschedule #3 blocked -> 409 RESCHEDULE_LIMIT_EXCEEDED
        var r3Err = await Assert.ThrowsAsync<BusinessException>(() => svc.PatchMyBookingAsync(
            bookingId, new PatchMyBookingRequest("RESCHEDULE", StartAt: tomorrow.ToDateTime(new(14, 0)), BarberId: 10), null, default));
        Assert.Equal("RESCHEDULE_LIMIT_EXCEEDED", r3Err.Code);

        // Simulate 1 existing unexcused violation + move booking within < 120m to trigger LateCancel -> records 2nd violation, NO auto-block
        db.Violations.Add(new Violation { CustomerId = 200, ViolationType = "NO_SHOW", IsExcused = false, CreatedAt = DateTime.Now.AddDays(-5) });
        var bkEntity = await db.Bookings.FirstAsync(b => b.BookingId == bookingId);
        bkEntity.StartAt = DateTime.Now.AddMinutes(60);
        bkEntity.EndAt = bkEntity.StartAt.AddMinutes(40);
        await db.SaveChangesAsync();

        // Customer may only use CUSTOMER/BOTH reasons; the reason never waives the time-based LateCancel violation
        db.CancelReasons.AddRange(
            new CancelReason { CancelReasonId = 1, Code = "SHOP_ONLY", Label = "Sự cố tiệm", ApplicableTo = "SHOP", HasViolation = false, IsActive = true },
            new CancelReason { CancelReasonId = 2, Code = "CUSTOMER_PLAN", Label = "Khách đổi kế hoạch", ApplicableTo = "CUSTOMER", HasViolation = false, IsActive = true });
        await db.SaveChangesAsync();
        var shopReasonErr = await Assert.ThrowsAsync<BusinessException>(() =>
            svc.PatchMyBookingAsync(bookingId, new PatchMyBookingRequest("CANCEL", CancelReasonId: 1), null, default));
        Assert.Equal("VALIDATION_ERROR", shopReasonErr.Code);

        var cancelled = await svc.PatchMyBookingAsync(bookingId, new PatchMyBookingRequest("CANCEL", CancelReasonId: 2), null, default);
        Assert.Equal("CANCELLED", cancelled.Status);
        Assert.Equal(2, (await db.Bookings.AsNoTracking().FirstAsync(b => b.BookingId == bookingId)).CancelReasonId);
        Assert.Equal("CANCELLED", cancelled.PreOrder!.Status);
        Assert.Equal(10, (await db.BranchInventories.FirstAsync(bi => bi.BranchId == 1 && bi.ProductId == 2)).StockQuantity);

        var cust = await db.Customers.FirstAsync(c => c.CustomerId == 200);
        Assert.Null(cust.BlockedUntilAt);
        var activeViolCount = await db.Violations.CountAsync(v => v.CustomerId == 200 && !v.IsExcused);
        Assert.Equal(2, activeViolCount);

        // Customer with 2 violations can still book, routed to PENDING_CONFIRMATION for staff review
        var (flaggedRes, _) = await svc.CreateBookingAsync(
            new CreateBookingRequest(1, tomorrow.ToDateTime(new(14, 40)), [new([2], 10)]),
            null, "127.0.0.1", null, default);
        Assert.Equal("PENDING_CONFIRMATION", flaggedRes.Bookings[0].Status);
    }

    private sealed class DummyHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private sealed class FakeDevEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Pbs.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
