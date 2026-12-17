using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Features.Inventory;
using Pbs.Api.Features.Payments;
using Pbs.Api.Hubs;

namespace Pbs.Tests;

public sealed class Phase5PaymentTests
{
    private static AppDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(opts);

        var defaults = new Dictionary<string, string>
        {
            ["BARBER_COMMISSION_PERCENT"] = "10",
            ["MAX_DISCOUNT_PERCENT"] = "30",
            ["MAX_DISCOUNT_AMOUNT"] = "100000",
            ["LOW_STOCK_THRESHOLD"] = "5",
        };
        foreach (var (k, v) in defaults)
            db.PolicySettings.Add(new PolicySetting { PolicyKey = k, PolicyValue = v });

        db.Branches.Add(new Branch
        {
            BranchId = 1, Code = "PB-Q1", Name = "Phantom Q1", Address = "Q1", Phone = "0900000001",
            OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true
        });
        db.Users.AddRange(
            new User { UserId = 2, Role = "BRANCH_MANAGER", BranchId = 1, FullName = "BM Q1", MobilePhone = "0900000002", PasswordHash = "x", IsActive = true },
            new User { UserId = 3, Role = "STAFF", BranchId = 1, FullName = "Staff Q1", MobilePhone = "0900000003", PasswordHash = "x", IsActive = true },
            new User { UserId = 4, Role = "BARBER", BranchId = 1, FullName = "Barber 1", MobilePhone = "0900000004", PasswordHash = "x", IsActive = true }
        );
        db.Customers.Add(new Customer { CustomerId = 100, GuestFullName = "Khách A", GuestMobilePhone = "0912345678", CompletedBookingCount = 0 });
        db.Categories.Add(new Category { CategoryId = 1, Type = "PRODUCT", Name = "Lounge", DisplayOrder = 1, IsActive = true });
        db.Products.AddRange(
            new Product { ProductId = 1, CategoryId = 1, Sku = "CKT-1", Name = "Old Fashioned", UnitPrice = 120000, CostPrice = 40000, RequiresAge18 = true, IsPreorderable = true, IsActive = true },
            new Product { ProductId = 2, CategoryId = 1, Sku = "WAX-1", Name = "Matte Clay", UnitPrice = 300000, CostPrice = 150000, RequiresAge18 = false, IsPreorderable = false, IsActive = true }
        );
        db.BranchInventories.AddRange(
            new BranchInventory { BranchId = 1, ProductId = 1, StockQuantity = 5 },
            new BranchInventory { BranchId = 1, ProductId = 2, StockQuantity = 10 }
        );
        db.SaveChanges();
        return db;
    }

    private static CurrentUser AsRole(int userId, string role, int? branchId = 1)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId.ToString()), new(ClaimTypes.Role, role) };
        if (branchId.HasValue) claims.Add(new Claim("branchId", branchId.Value.ToString()));
        return new CurrentUser(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) }
        });
    }

    private static PaymentService CreatePayService(AppDbContext db, IMemoryCache cache, CurrentUser user) =>
        new(db, new PolicyService(db, cache), new DummyHttpClientFactory(),
            new ConfigurationBuilder().Build(), new FakeDevEnv(), user, new FakeNotifier());

    [Fact]
    public async Task BookingCash_WithLoungePreOrder_RejectsDiscount_ServiceOnlyCommission_And2ExclusiveArcPayments()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var now = DateTime.Now;

        db.Bookings.Add(new Booking { BookingId = 1, BookingCode = "BK-1", BranchId = 1, CustomerId = 100, BarberId = 4, Status = "IN_PROGRESS", StartAt = now, EndAt = now.AddMinutes(40), TotalDurationMinutes = 40, Subtotal = 500000, FinalAmount = 500000 });
        db.Orders.Add(new Order { OrderId = 10, OrderCode = "ORD-10", BranchId = 1, BookingId = 1, CustomerId = 100, Status = "LOUNGE_SERVED", Age18Confirmed = true, Subtotal = 240000, FinalAmount = 240000 });
        db.OrderItems.Add(new OrderItem { OrderId = 10, ProductId = 1, ProductNameSnapshot = "Old Fashioned", Quantity = 2, UnitPrice = 120000, UnitCost = 40000 });
        await db.SaveChangesAsync();

        // Không còn giảm giá: mọi vai trò đều bị từ chối
        var bmSvc = CreatePayService(db, cache, AsRole(2, "BRANCH_MANAGER", 1));
        var discErr = await Assert.ThrowsAsync<BusinessException>(() => bmSvc.CreatePaymentAsync(
            new CreatePaymentRequest("BOOKING", "CASH", BookingId: 1, DiscountAmount: 1000, DiscountReason: "Voucher"), default));
        Assert.Equal("DISCOUNT_DISABLED", discErr.Code);

        // 1 DB Tx completes Booking + Order, deducts stock, inserts 2 Exclusive Arc Payments
        var res = await bmSvc.CreatePaymentAsync(new CreatePaymentRequest("BOOKING", "CASH", BookingId: 1), default);

        Assert.Equal(740000, res.Amount);
        Assert.Equal(500000, res.ServiceAmount);
        Assert.Equal(240000, res.PreOrderAmount);
        Assert.Equal(50000, res.CommissionAmount); // 10% of 500,000 service ONLY

        var bk = await db.Bookings.FirstAsync(b => b.BookingId == 1);
        Assert.Equal("COMPLETED", bk.Status);
        var ord = await db.Orders.FirstAsync(o => o.OrderId == 10);
        Assert.Equal("COMPLETED", ord.Status);
        Assert.Equal(3, (await db.BranchInventories.FirstAsync(bi => bi.ProductId == 1)).StockQuantity);

        var payments = await db.Payments.ToListAsync();
        Assert.Equal(2, payments.Count);
        Assert.Contains(payments, p => p.Purpose == "BOOKING" && p.BookingId == 1 && p.OrderId == null && p.Amount == 500000);
        Assert.Contains(payments, p => p.Purpose == "POS" && p.BookingId == null && p.OrderId == 10 && p.Amount == 240000);
    }

    [Fact]
    public async Task BookingPayos_WithPreOrder_WebhookHmacAndIdempotency()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var now = DateTime.Now;

        db.Bookings.Add(new Booking { BookingId = 2, BookingCode = "BK-2", BranchId = 1, CustomerId = 100, BarberId = 4, Status = "IN_PROGRESS", StartAt = now, EndAt = now.AddMinutes(40), TotalDurationMinutes = 40, Subtotal = 300000, FinalAmount = 300000 });
        db.Orders.Add(new Order { OrderId = 20, OrderCode = "ORD-20", BranchId = 1, BookingId = 2, CustomerId = 100, Status = "PREORDER_PENDING", Subtotal = 120000, FinalAmount = 120000 });
        db.OrderItems.Add(new OrderItem { OrderId = 20, ProductId = 1, ProductNameSnapshot = "Old Fashioned", Quantity = 1, UnitPrice = 120000, UnitCost = 40000 });
        await db.SaveChangesAsync();

        var svc = CreatePayService(db, cache, AsRole(3, "STAFF", 1));
        var link = await svc.CreatePaymentAsync(new CreatePaymentRequest("BOOKING", "PAYOS", BookingId: 2), default);
        Assert.Equal(420000, link.Amount);
        Assert.NotNull(link.PayosOrderCode);

        var dataJson = JsonDocument.Parse($$"""{"orderCode":{{link.PayosOrderCode}},"amount":420000}""").RootElement;

        // Invalid signature -> 401
        var sigErr = await Assert.ThrowsAsync<BusinessException>(() => svc.HandlePayosWebhookAsync(
            new PayosWebhookRequest("00", "ok", true, dataJson, "bad-sig"), default));
        Assert.Equal(401, sigErr.StatusCode);

        // Valid signature 1st call -> completes both Booking & Order + 2 Payments rows
        var validSig = PayosHelper.ComputeDataSignature(dataJson, "dev-checksum-key");
        var w1 = await svc.HandlePayosWebhookAsync(new PayosWebhookRequest("00", "ok", true, dataJson, validSig), default);
        Assert.True(w1.Processed);
        Assert.False(w1.Duplicate);
        Assert.Equal(2, await db.Payments.CountAsync());
        Assert.Equal(4, (await db.BranchInventories.FirstAsync(bi => bi.ProductId == 1)).StockQuantity);

        // Duplicate 2nd call -> idempotent no-op
        var w2 = await svc.HandlePayosWebhookAsync(new PayosWebhookRequest("00", "ok", true, dataJson, validSig), default);
        Assert.False(w2.Processed);
        Assert.True(w2.Duplicate);
        Assert.Equal(2, await db.Payments.CountAsync());
    }

    [Fact]
    public async Task PosPayos_WritesZeroDbRowsUntilWebhookFires()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = CreatePayService(db, cache, AsRole(3, "STAFF", 1));

        var link = await svc.CreatePaymentAsync(
            new CreatePaymentRequest("POS", "PAYOS", Items: [new(2, 2)]), default);

        // 0 DB Orders & 0 stock deduction before webhook
        Assert.Equal(0, await db.Orders.CountAsync());
        Assert.Equal(10, (await db.BranchInventories.FirstAsync(bi => bi.ProductId == 2)).StockQuantity);

        var dataJson = JsonDocument.Parse($$"""{"orderCode":{{link.PayosOrderCode}},"amount":600000}""").RootElement;
        var validSig = PayosHelper.ComputeDataSignature(dataJson, "dev-checksum-key");
        var w = await svc.HandlePayosWebhookAsync(new PayosWebhookRequest("00", "ok", true, dataJson, validSig), default);
        Assert.True(w.Processed);
        Assert.Equal(1, await db.Orders.CountAsync());
        Assert.Equal(8, (await db.BranchInventories.FirstAsync(bi => bi.ProductId == 2)).StockQuantity);
    }

    [Fact]
    public async Task InventoryTransactions_EnforcesNonNegativeStock_AndTransferFormat()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        db.Branches.Add(new Branch { BranchId = 2, Code = "PB-2", Name = "CN 2", Address = "x", Phone = "0900000002", OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true });
        await db.SaveChangesAsync();
        var invSvc = new InventoryService(db, new PolicyService(db, cache), AsRole(2, "BRANCH_MANAGER", 1));

        // STOCK_IN +10 -> 10 + 10 = 20
        await invSvc.CreateTransactionsAsync(new CreateInventoryTransactionRequest("STOCK_IN", Note: "Nhập lô 1", Items: [new(2, 10)]), default);
        Assert.Equal(20, (await db.BranchInventories.FirstAsync(bi => bi.ProductId == 2)).StockQuantity);

        // DAMAGED -25 -> 409 INSUFFICIENT_STOCK
        var oos = await Assert.ThrowsAsync<BusinessException>(() => invSvc.CreateTransactionsAsync(
            new CreateInventoryTransactionRequest("DAMAGED", Note: "Hỏng", Items: [new(2, 25)]), default));
        Assert.Equal("INSUFFICIENT_STOCK", oos.Code);

        // TRANSFER_OUT valid ref
        await invSvc.CreateTransactionsAsync(new CreateInventoryTransactionRequest(
            "TRANSFER_OUT", ReferenceCode: "TRANSFER-CN1-CN2-20261213", Note: "Chuyển kho Q1 sang TD", Items: [new(2, 4)]), default);
        Assert.Equal(16, (await db.BranchInventories.FirstAsync(bi => bi.ProductId == 2)).StockQuantity);
    }

    [Fact]
    public async Task StockIn_SameReferenceTwice_IsRejected_AndStockAddedOnce()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var invSvc = new InventoryService(db, new PolicyService(db, cache), AsRole(2, "BRANCH_MANAGER", 1));
        var req = new CreateInventoryTransactionRequest("STOCK_IN", ReferenceCode: "PN-001", Note: "Nhập Excel", Items: [new(2, 10)]);

        await invSvc.CreateTransactionsAsync(req, default);
        var dup = await Assert.ThrowsAsync<BusinessException>(() => invSvc.CreateTransactionsAsync(req, default));

        Assert.Equal("DUPLICATE_REFERENCE", dup.Code);
        Assert.Equal(20, (await db.BranchInventories.FirstAsync(bi => bi.ProductId == 2)).StockQuantity);
    }

    [Fact]
    public async Task Transfer_IsPendingUntilReceivedOnce_WithExactQuantity()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        if (!await db.Branches.AnyAsync(b => b.BranchId == 2))
        {
            db.Branches.Add(new Branch { BranchId = 2, Code = "PB-2", Name = "CN 2", Address = "x", Phone = "0900000002", OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true });
            await db.SaveChangesAsync();
        }
        var policies = new PolicyService(db, cache);
        InventoryService Sender() => new(db, policies, AsRole(2, "BRANCH_MANAGER", 1));
        InventoryService Receiver() => new(db, policies, AsRole(9, "BRANCH_MANAGER", 2));
        const string code = "TRANSFER-CN1-CN2-20261216-AB12";
        CreateInventoryTransactionRequest Receive(int qty) => new("TRANSFER_IN", ReferenceCode: code, Note: "Nhận", Items: [new(2, qty)]);

        var early = await Assert.ThrowsAsync<BusinessException>(() => Receiver().CreateTransactionsAsync(Receive(4), default));
        Assert.Equal("TRANSFER_NOT_FOUND", early.Code);

        await Sender().CreateTransactionsAsync(new CreateInventoryTransactionRequest("TRANSFER_OUT", ReferenceCode: code, Note: "Gửi", Items: [new(2, 4)]), default);
        var (inbox, _) = await Receiver().GetTransactionsAsync(null, null, null, null, null, null, 1, 20, default);
        Assert.Equal(4, Assert.Single(Assert.Single(inbox.PendingTransfers).Items).Quantity);

        var wrong = await Assert.ThrowsAsync<BusinessException>(() => Receiver().CreateTransactionsAsync(Receive(3), default));
        Assert.Equal("TRANSFER_MISMATCH", wrong.Code);

        await Receiver().CreateTransactionsAsync(Receive(4), default);
        var again = await Assert.ThrowsAsync<BusinessException>(() => Receiver().CreateTransactionsAsync(Receive(4), default));
        Assert.Equal("DUPLICATE_REFERENCE", again.Code);

        var (after, _) = await Receiver().GetTransactionsAsync(null, null, null, null, null, null, 1, 20, default);
        Assert.Empty(after.PendingTransfers);
        Assert.Equal(4, (await db.BranchInventories.FirstAsync(bi => bi.BranchId == 2 && bi.ProductId == 2)).StockQuantity);
    }

    [Fact]
    public async Task LossSummary_CountsOnlyDecreases_AndIsAdminOnly()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var policies = new PolicyService(db, cache);
        InventoryService As(int userId, string role) => new(db, policies, AsRole(userId, role, 1));
        CreateInventoryTransactionRequest Tx(string type, int qty) => new(type, Note: "x", Items: [new(2, qty)]);

        await As(2, "BRANCH_MANAGER").CreateTransactionsAsync(Tx("ADJUSTMENT", -2), default);
        await As(2, "BRANCH_MANAGER").CreateTransactionsAsync(Tx("ADJUSTMENT", 1), default);
        await As(2, "BRANCH_MANAGER").CreateTransactionsAsync(Tx("DAMAGED", 3), default);

        var (bm, _) = await As(2, "BRANCH_MANAGER").GetTransactionsAsync(null, null, null, null, null, null, 1, 20, default);
        Assert.Empty(bm.LossSummary);

        var (admin, _) = await As(1, "ADMIN").GetTransactionsAsync(null, null, "STOCK_IN", null, null, null, 1, 20, default);
        var row = Assert.Single(admin.LossSummary);
        var cost = (await db.Products.FirstAsync(p => p.ProductId == 2)).CostPrice;
        Assert.Equal((3, 2, 1, 5 * cost), (row.DamagedQty, row.AdjustDownQty, row.AdjustUpQty, row.LossValue));
    }

    private static PayosWebhookRequest PaidWebhook(long orderCode, decimal amount)
    {
        var data = JsonDocument.Parse($$"""{"orderCode":{{orderCode}},"amount":{{amount}}}""").RootElement;
        return new PayosWebhookRequest("00", "ok", true, data, PayosHelper.ComputeDataSignature(data, "dev-checksum-key"));
    }

    private static async Task<AppDbContext> DbWithInProgressBookingAsync(int bookingId, decimal subtotal)
    {
        var db = CreateDb();
        var now = DateTime.Now;
        db.Bookings.Add(new Booking { BookingId = bookingId, BookingCode = $"BK-{bookingId}", BranchId = 1, CustomerId = 100, BarberId = 4, Status = "IN_PROGRESS", StartAt = now, EndAt = now.AddMinutes(40), TotalDurationMinutes = 40, Subtotal = subtotal, FinalAmount = subtotal });
        await db.SaveChangesAsync();
        return db;
    }

    [Fact]
    public async Task PayosWebhook_AmountDifferentFromPendingOrder_IsRejected_AndNothingRecorded()
    {
        using var db = await DbWithInProgressBookingAsync(6, 300000);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = CreatePayService(db, cache, AsRole(3, "STAFF", 1));
        var qr = await svc.CreatePaymentAsync(new CreatePaymentRequest("BOOKING", "PAYOS", BookingId: 6), default);

        var err = await Assert.ThrowsAsync<BusinessException>(() =>
            svc.HandlePayosWebhookAsync(PaidWebhook(qr.PayosOrderCode!.Value, 100000), default));
        Assert.Equal("PAYOS_AMOUNT_MISMATCH", err.Code);
        Assert.Equal(0, await db.Payments.CountAsync());
        Assert.Equal("IN_PROGRESS", (await db.Bookings.FirstAsync(b => b.BookingId == 6)).Status);
    }

    [Fact]
    public async Task PayosWebhook_StillRecordsPayment_AfterApiRestartAndQrExpiry()
    {
        using var db = await DbWithInProgressBookingAsync(7, 300000);
        using var cache1 = new MemoryCache(new MemoryCacheOptions());
        var qr = await CreatePayService(db, cache1, AsRole(3, "STAFF", 1))
            .CreatePaymentAsync(new CreatePaymentRequest("BOOKING", "PAYOS", BookingId: 7), default);

        // "Khởi động lại API": service + cache mới. Mã QR đã hết hạn nhưng tiền đã vào tài khoản.
        var row = await db.PayosPendingOrders.SingleAsync();
        row.ExpiresAt = DateTime.Now.AddMinutes(-10);
        await db.SaveChangesAsync();

        using var cache2 = new MemoryCache(new MemoryCacheOptions());
        var w = await CreatePayService(db, cache2, AsRole(3, "STAFF", 1))
            .HandlePayosWebhookAsync(PaidWebhook(qr.PayosOrderCode!.Value, 300000), default);

        Assert.True(w.Processed);
        Assert.Equal(300000, (await db.Payments.SingleAsync()).Amount);
        Assert.Equal(0, await db.PayosPendingOrders.CountAsync());
    }

    [Fact]
    public async Task BookingPayos_CreatingQr_DoesNotChangeBookingUntilPaid()
    {
        using var db = await DbWithInProgressBookingAsync(8, 220000);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = CreatePayService(db, cache, AsRole(3, "STAFF", 1));

        var qr = await svc.CreatePaymentAsync(new CreatePaymentRequest("BOOKING", "PAYOS", BookingId: 8), default);
        Assert.Equal(220000, qr.Amount);

        // Tạo QR chưa làm đổi lịch; chỉ webhook mới chốt.
        var bk = await db.Bookings.AsNoTracking().FirstAsync(b => b.BookingId == 8);
        Assert.Equal("IN_PROGRESS", bk.Status);

        await svc.HandlePayosWebhookAsync(PaidWebhook(qr.PayosOrderCode!.Value, 220000), default);
        bk = await db.Bookings.AsNoTracking().FirstAsync(b => b.BookingId == 8);
        Assert.Equal("COMPLETED", bk.Status);
        Assert.Equal(220000, bk.FinalAmount);
    }

    private sealed class DummyHttpClientFactory : IHttpClientFactory { public HttpClient CreateClient(string name) => new(); }
    private sealed class FakeDevEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Pbs.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class FakeNotifier : IReceptionNotifier
    {
        public Task NotifyPendingBookingCreatedAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyBoardChangedAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyBarberAssignedAsync(int barberId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyReceptionAlertAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
    }
}
