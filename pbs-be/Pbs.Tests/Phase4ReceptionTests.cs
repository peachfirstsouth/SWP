using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Features.Admin;
using Pbs.Api.Features.Reception;
using Pbs.Api.Hubs;
using Pbs.Api.Jobs;

namespace Pbs.Tests;

public sealed class Phase4ReceptionTests
{
    private static AppDbContext CreateDb(string? dbName = null)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(opts);

        var defaults = new Dictionary<string, string>
        {
            ["GUEST_CONFIRM_EXPIRE_MINUTES"] = "30",
            ["NOSHOW_ALERT_MINUTES"] = "10",
            ["GRACE_PERIOD_CUSTOMER_MINUTES"] = "15",
            ["VIOLATION_WINDOW_DAYS"] = "90",
            ["BLOCK_VIOLATION_THRESHOLD"] = "2",
            ["BLOCK_DURATION_DAYS"] = "30",
            ["BARBER_COMMISSION_PERCENT"] = "10",
        };
        foreach (var (k, v) in defaults)
            db.PolicySettings.Add(new PolicySetting { PolicyKey = k, PolicyValue = v });

        db.Branches.Add(new Branch
        {
            BranchId = 1, Code = "PB-Q1", Name = "Phantom Q1", Address = "Q1", Phone = "0900000001",
            OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true
        });
        db.Users.AddRange(
            new User { UserId = 1, Role = "ADMIN", BranchId = null, FullName = "Admin", MobilePhone = "0900000001", PasswordHash = "x", IsActive = true },
            new User { UserId = 2, Role = "BRANCH_MANAGER", BranchId = 1, FullName = "BM Q1", MobilePhone = "0900000002", PasswordHash = "x", IsActive = true },
            new User { UserId = 3, Role = "STAFF", BranchId = 1, FullName = "Staff Q1", MobilePhone = "0900000003", PasswordHash = "x", IsActive = true },
            new User { UserId = 4, Role = "BARBER", BranchId = 1, FullName = "Barber 1", MobilePhone = "0900000004", PasswordHash = "x", IsActive = true },
            new User { UserId = 5, Role = "BARBER", BranchId = 1, FullName = "Barber 2", MobilePhone = "0900000005", PasswordHash = "x", IsActive = true }
        );
        db.Barbers.AddRange(
            new Barber { BarberId = 4, TierLevel = "MASTER", IsWorking = true },
            new Barber { BarberId = 5, TierLevel = "SENIOR", IsWorking = true }
        );
        db.Categories.Add(new Category { CategoryId = 1, Type = "SERVICE", Name = "Cut", DisplayOrder = 1, IsActive = true });
        db.Services.AddRange(
            new Service { ServiceId = 1, CategoryId = 1, Name = "Cut 40", DurationMinutes = 40, Price = 200000, HasChemical = false, IsActive = true },
            new Service { ServiceId = 2, CategoryId = 1, Name = "Perm 80", DurationMinutes = 80, Price = 500000, HasChemical = true, IsActive = true }
        );
        db.BarberServices.AddRange(
            new BarberService { BarberId = 4, ServiceId = 1 },
            new BarberService { BarberId = 4, ServiceId = 2 },
            new BarberService { BarberId = 5, ServiceId = 1 }
        );
        db.Products.AddRange(
            new Product { ProductId = 1, CategoryId = 1, Sku = "CKT-1", Name = "Old Fashioned", UnitPrice = 180000, CostPrice = 60000, RequiresAge18 = true, IsPreorderable = true, IsActive = true },
            new Product { ProductId = 2, CategoryId = 1, Sku = "CF-1", Name = "Cold Brew", UnitPrice = 70000, CostPrice = 20000, RequiresAge18 = false, IsPreorderable = true, IsActive = true }
        );
        db.BranchInventories.AddRange(
            new BranchInventory { BranchId = 1, ProductId = 1, StockQuantity = 10 },
            new BranchInventory { BranchId = 1, ProductId = 2, StockQuantity = 10 }
        );
        db.CancelReasons.Add(new CancelReason { CancelReasonId = 1, Code = "SHOP_FORCE", Label = "Sự cố tiệm", ApplicableTo = "SHOP", HasViolation = false, IsActive = true });
        db.Customers.Add(new Customer { CustomerId = 100, GuestFullName = "Khách A", GuestMobilePhone = "0912345678", AllergyTags = "Thuốc uốn", AllergyNote = "Da đầu nhạy cảm" });
        db.SaveChanges();
        return db;
    }

    private static CurrentUser AsRole(int userId, string role, int? branchId = 1)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Role, role)
        };
        if (branchId.HasValue) claims.Add(new Claim("branchId", branchId.Value.ToString()));
        var ctx = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) };
        return new CurrentUser(new HttpContextAccessor { HttpContext = ctx });
    }

    [Fact]
    public async Task LoungeQueue_MarkServed_UpdatePreOrder_AndAutoCancelOnShopCancel()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var notifier = new FakeNotifier();
        var user = AsRole(3, "STAFF", 1);
        var qSvc = new ReceptionQueryService(db, new PolicyService(db, cache), user);
        var cmd = new ReceptionService(db, new PolicyService(db, cache), user, qSvc, notifier);

        var now = DateTime.Now;
        var bk = new Booking { BookingId = 1, BookingCode = "BK-1", BranchId = 1, CustomerId = 100, BarberId = 4, Status = "CHECKED_IN", StartAt = now, EndAt = now.AddMinutes(40), TotalDurationMinutes = 40, Subtotal = 200000, FinalAmount = 200000, CheckedInAt = now };
        var ord = new Order { OrderId = 10, OrderCode = "ORD-1", BranchId = 1, BookingId = 1, CustomerId = 100, Status = "PREORDER_PENDING", Age18Confirmed = true, Subtotal = 250000, FinalAmount = 250000 };
        db.Bookings.Add(bk);
        db.BookingServices.Add(new BookingServiceItem { BookingId = 1, ServiceId = 1, ServiceNameSnapshot = "Cut 40", DurationMinutesSnapshot = 40, UnitPrice = 200000 });
        db.Orders.Add(ord);
        db.OrderItems.AddRange(
            new OrderItem { OrderId = 10, ProductId = 1, ProductNameSnapshot = "Old Fashioned", Quantity = 1, UnitPrice = 180000, UnitCost = 60000 },
            new OrderItem { OrderId = 10, ProductId = 2, ProductNameSnapshot = "Cold Brew", Quantity = 1, UnitPrice = 70000, UnitCost = 20000 }
        );
        await db.SaveChangesAsync();

        // 1. MARK_LOUNGE_SERVED
        var served = await cmd.PatchBookingAsync(1, new PatchConsoleBookingRequest("MARK_LOUNGE_SERVED"), default);
        Assert.Equal("LOUNGE_SERVED", served.Booking.PreOrder!.Status);

        // 2. UPDATE_PREORDER removes item 1 (0 stock deduction)
        var updated = await cmd.PatchBookingAsync(1, new PatchConsoleBookingRequest("UPDATE_PREORDER", Items: [new(2, 1)]), default);
        Assert.Equal(70000, updated.Booking.PreOrder!.FinalAmount);
        Assert.Equal(10, (await db.BranchInventories.FirstAsync(bi => bi.ProductId == 1)).StockQuantity);

        // 3a. CANCEL_BY_SHOP rejects a customer-only cancel reason
        db.CancelReasons.Add(new CancelReason { CancelReasonId = 2, Code = "CUSTOMER_ONLY", Label = "Khách đổi ý", ApplicableTo = "CUSTOMER", HasViolation = false, IsActive = true });
        await db.SaveChangesAsync();
        var wrongReason = await Assert.ThrowsAsync<BusinessException>(() =>
            cmd.PatchBookingAsync(1, new PatchConsoleBookingRequest("CANCEL_BY_SHOP", CancelReasonId: 2), default));
        Assert.Equal("VALIDATION_ERROR", wrongReason.Code);

        // 3. CANCEL_BY_SHOP auto-cancels preOrder
        var cancelled = await cmd.PatchBookingAsync(1, new PatchConsoleBookingRequest("CANCEL_BY_SHOP", CancelReasonId: 1), default);
        Assert.Equal("CANCELLED", cancelled.Booking.Status);
        Assert.Equal("CANCELLED", cancelled.Booking.PreOrder!.Status);
    }

    [Fact]
    public async Task Board_PendingConflicts_FlagsLockedOverlap_PendingOverlap_AndFreeBarbers()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var user = AsRole(3, "STAFF", 1);
        var qSvc = new ReceptionQueryService(db, new PolicyService(db, cache), user);

        var day = DateTime.Today;
        Booking Mk(int id, string status, int? barberId, int fromMin, int mins) => new()
        {
            BookingId = id, BookingCode = $"BK-C{id}", BranchId = 1, CustomerId = 100, BarberId = barberId, Status = status,
            StartAt = day.AddHours(10).AddMinutes(fromMin), EndAt = day.AddHours(10).AddMinutes(fromMin + mins),
            TotalDurationMinutes = mins, Subtotal = 100000, FinalAmount = 100000, CreatedAt = day.AddHours(8),
        };
        db.Bookings.AddRange(
            Mk(1, "CONFIRMED", 4, 0, 40),             // đã khóa: thợ 4, 10:00-10:40
            Mk(2, "PENDING_CONFIRMATION", 4, 20, 30), // chờ duyệt: trùng thợ 4, 10:20-10:50
            Mk(3, "PENDING_CONFIRMATION", null, 20, 30), // chờ duyệt, chưa gán thợ
            Mk(4, "PENDING_CONFIRMATION", 5, 0, 30)); // chờ duyệt: thợ 5 rảnh, không trùng
        db.BookingServices.AddRange(
            new BookingServiceItem { BookingId = 1, ServiceId = 1, ServiceNameSnapshot = "Cut 40", DurationMinutesSnapshot = 40, UnitPrice = 100000 },
            new BookingServiceItem { BookingId = 2, ServiceId = 1, ServiceNameSnapshot = "Cut 40", DurationMinutesSnapshot = 30, UnitPrice = 100000 },
            new BookingServiceItem { BookingId = 3, ServiceId = 1, ServiceNameSnapshot = "Cut 40", DurationMinutesSnapshot = 30, UnitPrice = 100000 },
            new BookingServiceItem { BookingId = 4, ServiceId = 1, ServiceNameSnapshot = "Cut 40", DurationMinutesSnapshot = 30, UnitPrice = 100000 });
        await db.SaveChangesAsync();

        var board = (await qSvc.GetBoardAsync(DateOnly.FromDateTime(day), null, null, null, default)).Reception!;
        var byId = board.PendingConflicts.ToDictionary(c => c.BookingId);

        // Lịch 2: trùng lịch đã khóa của thợ 4; gợi ý đổi sang thợ 5 (đủ kỹ năng dịch vụ 1, đang rảnh)
        Assert.Equal(new[] { 1 }, byId[2].Locked.Select(l => l.BookingId));
        Assert.Contains(byId[2].FreeBarbers, b => b.BarberId == 5);
        Assert.DoesNotContain(byId[2].FreeBarbers, b => b.BarberId == 4);

        // Lịch chưa gán thợ: không có xung đột đích danh, nhưng liệt kê thợ rảnh giờ đó (chỉ thợ 5; thợ 4 đang bị lịch 1 chiếm)
        Assert.Empty(byId[3].Locked);
        Assert.Equal(new[] { 5 }, byId[3].FreeBarbers.Select(b => b.BarberId));

        // Lịch 4: thợ 5 rảnh, không trùng gì => không báo gì
        Assert.Empty(byId[4].Locked);
        Assert.Empty(byId[4].PendingOthers);
        Assert.Empty(byId[4].FreeBarbers);

        // Lịch chờ 2 và 3 không cùng thợ => không tính là "chờ khác trùng"
        Assert.Empty(byId[2].PendingOthers);
    }

    [Fact]
    public async Task BranchOps_PauseWalkInBlocksStaff_AndHandoverSaveAck()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var notifier = new FakeNotifier();

        // STAFF cannot PAUSE_WALKIN -> 403
        var staffUser = AsRole(3, "STAFF", 1);
        var staffCmd = new ReceptionService(db, new PolicyService(db, cache), staffUser, new ReceptionQueryService(db, new PolicyService(db, cache), staffUser), notifier);
        var forb = await Assert.ThrowsAsync<BusinessException>(() => staffCmd.PatchBranchOpsAsync(new BranchOpsRequest("PAUSE_WALKIN", Paused: true), default));
        Assert.Equal(403, forb.StatusCode);

        // BM pauses Walk-in
        var bmUser = AsRole(2, "BRANCH_MANAGER", 1);
        var bmCmd = new ReceptionService(db, new PolicyService(db, cache), bmUser, new ReceptionQueryService(db, new PolicyService(db, cache), bmUser), notifier);
        var pausedRes = await bmCmd.PatchBranchOpsAsync(new BranchOpsRequest("PAUSE_WALKIN", Paused: true), default);
        Assert.True(pausedRes.WalkInPaused);

        // STAFF Walk-in blocked with 409 WALKIN_PAUSED
        var staffUser2 = AsRole(3, "STAFF", 1);
        var staffCmd2 = new ReceptionService(db, new PolicyService(db, cache), staffUser2, new ReceptionQueryService(db, new PolicyService(db, cache), staffUser2), notifier);
        var walkInErr = await Assert.ThrowsAsync<BusinessException>(() => staffCmd2.CreateWalkInAsync(new WalkInBookingRequest("Khách B", "0988888888", [1]), default));
        Assert.Equal("WALKIN_PAUSED", walkInErr.Code);

        // SAVE_HANDOVER + self-ACK blocked + ca sau (BM) ACK_HANDOVER
        var saved = await staffCmd2.PatchBranchOpsAsync(new BranchOpsRequest("SAVE_HANDOVER", HandoverNote: "Còn 2 khách chờ ca chiều"), default);
        Assert.False(saved.HandoverNote!.IsAcknowledged);
        var selfAckErr = await Assert.ThrowsAsync<BusinessException>(() => staffCmd2.PatchBranchOpsAsync(new BranchOpsRequest("ACK_HANDOVER"), default));
        Assert.Equal("HANDOVER_SELF_ACK_FORBIDDEN", selfAckErr.Code);
        var bmAckUser = AsRole(2, "BRANCH_MANAGER", 1);
        var bmAckCmd = new ReceptionService(db, new PolicyService(db, cache), bmAckUser, new ReceptionQueryService(db, new PolicyService(db, cache), bmAckUser), notifier);
        var acked = await bmAckCmd.PatchBranchOpsAsync(new BranchOpsRequest("ACK_HANDOVER"), default);
        Assert.True(acked.HandoverNote!.IsAcknowledged);
    }

    [Fact]
    public async Task Board_ChemicalSafetyAlert_AndReadOnlyEarlyPullUpSuggestions()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var user = AsRole(3, "STAFF", 1);
        var qSvc = new ReceptionQueryService(db, new PolicyService(db, cache), user);

        var now = DateTime.Now;
        db.Bookings.Add(new Booking { BookingId = 2, BookingCode = "BK-2", BranchId = 1, CustomerId = 100, BarberId = 4, Status = "CHECKED_IN", StartAt = now.AddMinutes(20), EndAt = now.AddMinutes(100), TotalDurationMinutes = 80, Subtotal = 500000, FinalAmount = 500000, CheckedInAt = now.AddMinutes(-5) });
        db.BookingServices.Add(new BookingServiceItem { BookingId = 2, ServiceId = 2, ServiceNameSnapshot = "Perm 80", DurationMinutesSnapshot = 80, UnitPrice = 500000 });
        await db.SaveChangesAsync();

        var board = (await qSvc.GetBoardAsync(DateOnly.FromDateTime(now), null, null, null, default)).Reception!;
        Assert.Single(board.CheckedIn);
        Assert.True(board.CheckedIn[0].ChemicalSafetyAlert);
        Assert.Equal("Thuốc uốn", board.CheckedIn[0].AllergyTags);

        // Barber 4 is free and has skill ServiceId=2 -> Early Pull-Up suggested without mutating status
        Assert.Contains(board.EarlyPullUpSuggestions, s => s.BarberId == 4 && s.BookingId == 2);
        Assert.Equal("CHECKED_IN", (await db.Bookings.FirstAsync(b => b.BookingId == 2)).Status);
    }

    [Fact]
    public async Task BarberNote_Enforces24hLock_AndRoleIsolation()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var notifier = new FakeNotifier();
        var now = DateTime.Now;

        db.Bookings.Add(new Booking { BookingId = 3, BookingCode = "BK-3", BranchId = 1, CustomerId = 100, BarberId = 4, Status = "COMPLETED", StartAt = now.AddHours(-30), EndAt = now.AddHours(-29), CompletedAt = now.AddHours(-26), TotalDurationMinutes = 40 });
        await db.SaveChangesAsync();

        // STAFF cannot call UPDATE_NOTE -> 403
        var staffUser = AsRole(3, "STAFF", 1);
        var staffCmd = new ReceptionService(db, new PolicyService(db, cache), staffUser, new ReceptionQueryService(db, new PolicyService(db, cache), staffUser), notifier);
        var forb = await Assert.ThrowsAsync<BusinessException>(() => staffCmd.PatchBookingAsync(3, new PatchConsoleBookingRequest("UPDATE_NOTE", BarberNote: "Test"), default));
        Assert.Equal(403, forb.StatusCode);

        // Assigned BARBER after 24h -> 409 BARBER_NOTE_LOCKED
        var barberUser = AsRole(4, "BARBER", 1);
        var barberCmd = new ReceptionService(db, new PolicyService(db, cache), barberUser, new ReceptionQueryService(db, new PolicyService(db, cache), barberUser), notifier);
        var locked = await Assert.ThrowsAsync<BusinessException>(() => barberCmd.PatchBookingAsync(3, new PatchConsoleBookingRequest("UPDATE_NOTE", BarberNote: "Late note"), default));
        Assert.Equal("BARBER_NOTE_LOCKED", locked.Code);
    }

    [Fact]
    public async Task AdminViolationExcuse_AutoUnblocks_AndMinuteCronWorkerAlertsWithoutAutoCancel()
    {
        var dbName = Guid.NewGuid().ToString();
        using var db = CreateDb(dbName);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var now = DateTime.Now;

        var cust = await db.Customers.FirstAsync(c => c.CustomerId == 100);
        cust.BlockedUntilAt = now.AddDays(20);
        db.Violations.AddRange(
            new Violation { ViolationId = 1, CustomerId = 100, ViolationType = "NO_SHOW", IsExcused = false, CreatedAt = now.AddDays(-2) },
            new Violation { ViolationId = 2, CustomerId = 100, ViolationType = "LATE_CANCEL", IsExcused = false, CreatedAt = now.AddDays(-1) }
        );
        // Add an expired-block customer + an overdue CONFIRMED booking
        db.Customers.Add(new Customer { CustomerId = 101, GuestFullName = "Expired", GuestMobilePhone = "0911111111", BlockedUntilAt = now.AddMinutes(-5) });
        db.Bookings.Add(new Booking { BookingId = 4, BookingCode = "BK-4", BranchId = 1, CustomerId = 101, Status = "CONFIRMED", BookingSource = "ONLINE_GUEST", StartAt = now.AddMinutes(-20), EndAt = now.AddMinutes(20), TotalDurationMinutes = 40 });
        await db.SaveChangesAsync();

        // ADM-18 EXCUSE -> drops active violations to 1 (< 2) -> auto-unblocks Customer 100
        var adminUser = AsRole(1, "ADMIN", null);
        var vSvc = new AdminViolationService(db, new PolicyService(db, cache), adminUser);
        await vSvc.PatchAsync(new PatchViolationRequest("EXCUSE", ViolationId: 1, Reason: "Khách báo trước qua hotline"), default);
        Assert.Null((await db.Customers.FirstAsync(c => c.CustomerId == 100)).BlockedUntilAt);

        // MinuteCronWorker: auto-unblocks Customer 101, sends 1 alert for BK-4, NEVER auto-cancels BK-4
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
        services.AddMemoryCache();
        services.AddScoped<PolicyService>();
        using var sp = services.BuildServiceProvider();
        var notifier = new FakeNotifier();
        var worker = new MinuteCronWorker(sp.GetRequiredService<IServiceScopeFactory>(), cache, notifier, NullLogger<MinuteCronWorker>.Instance);

        var (unblocked, alerts) = await worker.RunCycleAsync(now, default);
        Assert.Equal(1, unblocked);
        Assert.Equal(1, alerts);
        Assert.Equal("CONFIRMED", (await db.Bookings.AsNoTracking().FirstAsync(b => b.BookingId == 4)).Status);
    }

    private sealed class FakeNotifier : IReceptionNotifier
    {
        public Task NotifyPendingBookingCreatedAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyBoardChangedAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyBarberAssignedAsync(int barberId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyReceptionAlertAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
    }
}
