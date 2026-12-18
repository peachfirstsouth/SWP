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
using Pbs.Api.Features.Inventory;
using Pbs.Api.Features.Payments;
using Pbs.Api.Hubs;

namespace Pbs.Tests;

/// <summary>
/// Chỉ chạy khi có biến môi trường PBS_TEST_SQL (connection string tới một DB TRỐNG đã dựng bằng sql/01 + sql/02).
/// InMemory không có CHECK constraint và không có khóa dòng nên không kiểm chứng được lỗi 0₫ và tranh chấp đồng thời.
/// Ví dụ: PBS_TEST_SQL="Server=.\P1MAN;Database=PhantomBarberDb_Debug;Trusted_Connection=True;TrustServerCertificate=True"
/// CẢNH BÁO: test này xóa Payments/Orders/Bookings/... trong DB đó. KHÔNG trỏ vào DB dev có dữ liệu.
/// </summary>
public sealed class SqlFactAttribute : FactAttribute
{
    public SqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PBS_TEST_SQL")))
            Skip = "Đặt PBS_TEST_SQL để chạy integration test SQL Server.";
    }
}

public sealed class Phase5SqlConcurrencyTests
{
    private static readonly string? Conn = Environment.GetEnvironmentVariable("PBS_TEST_SQL");

    private static AppDbContext NewDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Conn).Options);

    private sealed record Seed(int BranchId, int StaffId, int BarberId, int CustomerId, int ProductId);

    private static async Task<Seed> ResetAndSeedAsync(int stock)
    {
        await using var db = NewDb();
        foreach (var t in new[] { "PayosPendingOrders", "Payments", "InventoryTransactions", "OrderItems", "Orders", "BookingServices", "Bookings", "Barbers", "BranchInventories", "Products", "Categories", "Customers", "Users", "Branches" })
        {
            try { await db.Database.ExecuteSqlRawAsync($"DELETE FROM dbo.{t}"); } catch (Microsoft.Data.SqlClient.SqlException) { /* bảng không có / FK khác: bỏ qua */ }
        }

        var branch = new Branch { Code = "PB-T", Name = "Test", Address = "T", Phone = "0900000001", OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true };
        db.Branches.Add(branch);
        await db.SaveChangesAsync();

        var staff = new User { Role = "STAFF", BranchId = branch.BranchId, FullName = "Staff", MobilePhone = "0900000003", PasswordHash = "x", IsActive = true };
        var barber = new User { Role = "BARBER", BranchId = branch.BranchId, FullName = "Barber", MobilePhone = "0900000004", PasswordHash = "x", IsActive = true };
        var cust = new Customer { GuestFullName = "Khách", GuestMobilePhone = "0912345678" };
        var cat = new Category { Type = "PRODUCT", Name = "Lounge", DisplayOrder = 1, IsActive = true };
        db.AddRange(staff, barber, cust, cat);
        await db.SaveChangesAsync();
        db.Barbers.Add(new Barber { BarberId = barber.UserId, TierLevel = "JUNIOR", IsWorking = true });
        await db.SaveChangesAsync();

        var prod = new Product { CategoryId = cat.CategoryId, Sku = "WAX-T", Name = "Matte Clay", UnitPrice = 100000, CostPrice = 50000, IsActive = true };
        db.Products.Add(prod);
        await db.SaveChangesAsync();
        db.BranchInventories.Add(new BranchInventory { BranchId = branch.BranchId, ProductId = prod.ProductId, StockQuantity = stock });
        await db.SaveChangesAsync();
        return new Seed(branch.BranchId, staff.UserId, barber.UserId, cust.CustomerId, prod.ProductId);
    }

    private static PaymentService NewService(AppDbContext db, Seed s, string role = "STAFF")
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, s.StaffId.ToString()), new(ClaimTypes.Role, role), new("branchId", s.BranchId.ToString())
        };
        var user = new CurrentUser(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) }
        });
        return new PaymentService(db, new PolicyService(db, cache), new NoHttp(),
            new ConfigurationBuilder().Build(), new DevEnv(), user, new NoNotifier());
    }

    private static async Task<int> AddInProgressBookingAsync(Seed s, string code, decimal subtotal)
    {
        await using var db = NewDb();
        var now = DateTime.Now;
        var b = new Booking
        {
            BookingCode = code, BranchId = s.BranchId, CustomerId = s.CustomerId, BarberId = s.BarberId, Status = "IN_PROGRESS",
            StartAt = now, EndAt = now.AddMinutes(40), TotalDurationMinutes = 40, Subtotal = subtotal, FinalAmount = subtotal
        };
        db.Bookings.Add(b);
        await db.SaveChangesAsync();
        return b.BookingId;
    }

    [SqlFact]
    public async Task BookingCash_ManyCashiersAtOnce_CollectsExactlyOnce()
    {
        var s = await ResetAndSeedAsync(stock: 5);
        var id = await AddInProgressBookingAsync(s, "BK-RACE", 200000);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = NewDb();
            try
            {
                await NewService(db, s).CreatePaymentAsync(new CreatePaymentRequest("BOOKING", "CASH", BookingId: id), default);
                return "OK";
            }
            catch (BusinessException ex) { return ex.Code; }
        }));

        Assert.Equal(1, results.Count(r => r == "OK"));
        Assert.All(results.Where(r => r != "OK"), r => Assert.Equal("INVALID_BOOKING_STATUS", r));
        await using var check = NewDb();
        Assert.Equal(1, await check.Payments.CountAsync());
        Assert.Equal(1, (await check.Customers.AsNoTracking().FirstAsync()).CompletedBookingCount);
    }

    [SqlFact]
    public async Task PosCash_ManyCashiersAtOnce_NeverOversellsOrLosesStockUpdate()
    {
        var s = await ResetAndSeedAsync(stock: 5);

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
        {
            await using var db = NewDb();
            try
            {
                await NewService(db, s).CreatePaymentAsync(
                    new CreatePaymentRequest("POS", "CASH", Items: [new(s.ProductId, 1)]), default);
                return "OK";
            }
            catch (BusinessException ex) { return ex.Code; }
        }));

        Assert.Equal(5, results.Count(r => r == "OK"));
        Assert.All(results.Where(r => r != "OK"), r => Assert.Equal("INSUFFICIENT_STOCK", r));
        await using var check = NewDb();
        Assert.Equal(0, (await check.BranchInventories.AsNoTracking().SingleAsync()).StockQuantity);
        Assert.Equal(5, await check.Orders.CountAsync());
        Assert.Equal(-5, await check.InventoryTransactions.SumAsync(t => t.QuantityDelta));
    }

    private static InventoryService NewInventoryService(AppDbContext db, Seed s)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, s.StaffId.ToString()), new(ClaimTypes.Role, "BRANCH_MANAGER"), new("branchId", s.BranchId.ToString())
        };
        var user = new CurrentUser(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) }
        });
        return new InventoryService(db, new PolicyService(db, new MemoryCache(new MemoryCacheOptions())), user);
    }

    [SqlFact]
    public async Task StockInAndPosSaleAtOnce_NeverLoseStockUpdate()
    {
        var s = await ResetAndSeedAsync(stock: 50);

        await Task.WhenAll(Enumerable.Range(0, 20).Select(async i =>
        {
            await using var db = NewDb();
            if (i % 2 == 0)
                await NewService(db, s).CreatePaymentAsync(
                    new CreatePaymentRequest("POS", "CASH", Items: [new(s.ProductId, 2)]), default);
            else
                await NewInventoryService(db, s).CreateTransactionsAsync(
                    new CreateInventoryTransactionRequest("STOCK_IN", ReferenceCode: $"PN-{i}", Note: "Nhập", Items: [new(s.ProductId, 3)]), default);
        }));

        await using var check = NewDb();
        Assert.Equal(60, (await check.BranchInventories.AsNoTracking().SingleAsync()).StockQuantity);
        Assert.Equal(10, await check.InventoryTransactions.SumAsync(t => t.QuantityDelta));
    }

    [SqlFact]
    public async Task SameStockInSlipAtOnce_IsRecordedOnce()
    {
        var s = await ResetAndSeedAsync(stock: 0);

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            await using var db = NewDb();
            try
            {
                await NewInventoryService(db, s).CreateTransactionsAsync(
                    new CreateInventoryTransactionRequest("STOCK_IN", ReferenceCode: "PN-X", Note: "Nhập", Items: [new(s.ProductId, 10)]), default);
                return "OK";
            }
            catch (BusinessException ex) { return ex.Code; }
        }));

        Assert.Equal(1, results.Count(r => r == "OK"));
        await using var check = NewDb();
        Assert.Equal(10, (await check.BranchInventories.AsNoTracking().SingleAsync()).StockQuantity);
    }

    private sealed class NoHttp : IHttpClientFactory { public HttpClient CreateClient(string name) => new(); }
    private sealed class DevEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Pbs.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class NoNotifier : IReceptionNotifier
    {
        public Task NotifyPendingBookingCreatedAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyBoardChangedAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyBarberAssignedAsync(int barberId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyReceptionAlertAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
    }
}
