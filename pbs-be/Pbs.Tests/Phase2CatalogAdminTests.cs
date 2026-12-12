using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Features.Admin;
using Pbs.Api.Features.PublicCatalog;
using Pbs.Api.Features.Uploads;

namespace Pbs.Tests;

public sealed class Phase2CatalogAdminTests
{
    private static AppDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(opts);
        foreach (var key in PolicyService.StandardKeys)
            db.PolicySettings.Add(new PolicySetting { PolicyKey = key, PolicyValue = "10" });

        db.Branches.AddRange(
            new Branch { BranchId = 1, Code = "PB-Q1", Name = "Q1", Address = "A", Phone = "01", OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true },
            new Branch { BranchId = 2, Code = "PB-TD", Name = "TD", Address = "B", Phone = "02", OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true }
        );
        db.Categories.AddRange(
            new Category { CategoryId = 1, Type = "SERVICE", Name = "Cut", DisplayOrder = 1, IsActive = true },
            new Category { CategoryId = 2, Type = "PRODUCT", Name = "Lounge", DisplayOrder = 1, IsActive = true }
        );
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task BootstrapCache_ReturnsHasChemical_EvictsOnUpsert_AndRejects45MinService()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var pub = new PublicCatalogService(db, new PolicyService(db, cache), cache);
        var adm = new AdminCatalogService(db, cache);

        var b1 = await pub.GetBootstrapAsync(false, default);
        Assert.Empty(b1.Services);

        var bad = await Assert.ThrowsAsync<BusinessException>(() =>
            adm.UpsertServiceAsync(new UpsertServiceRequest(null, 1, "Bad45", null, null, 45, 100000, false, true), default));
        Assert.Equal("INVALID_SERVICE_DURATION", bad.Code);

        await adm.UpsertServiceAsync(new UpsertServiceRequest(null, 1, "Bleach 40", null, null, 40, 300000, true, true), default);
        var b2 = await pub.GetBootstrapAsync(false, default);
        Assert.Single(b2.Services);
        Assert.True(b2.Services[0].HasChemical);
    }

    [Fact]
    public async Task PublicProducts_PreorderableFilter_OnlyInStock_AndOmitsCostPrice()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var adm = new AdminCatalogService(db, cache);
        var pub = new PublicCatalogService(db, new PolicyService(db, cache), cache);

        var ckt = await adm.UpsertProductAsync(new UpsertProductRequest(null, 2, "CKT-1", "Old Fashioned", null, null, 180000, 60000, true, true, true), default);
        var oos = await adm.UpsertProductAsync(new UpsertProductRequest(null, 2, "CKT-2", "Zero Stock", null, null, 150000, 50000, false, true, true), default);
        await adm.UpsertProductAsync(new UpsertProductRequest(null, 2, "WAX-1", "Clay", null, null, 300000, 140000, false, false, true), default);

        // Verify BranchInventories auto-initialized to 0 for both branches
        Assert.Equal(2, await db.BranchInventories.CountAsync(bi => bi.ProductId == ckt.ProductId && bi.StockQuantity == 0));

        // Add stock only to CKT-1
        var inv = await db.BranchInventories.FirstAsync(bi => bi.ProductId == ckt.ProductId && bi.BranchId == 1);
        inv.StockQuantity = 5;
        await db.SaveChangesAsync();

        var (items, total) = await pub.GetProductsAsync(null, null, null, true, null, 1, 20, default);
        Assert.Equal(1, total);
        Assert.Equal(ckt.ProductId, items[0].ProductId);
        Assert.True(items[0].RequiresAge18);
        Assert.True(items[0].IsPreorderable);
        Assert.Null(typeof(PublicProductDto).GetProperty("CostPrice"));
        Assert.NotEqual(oos.ProductId, items[0].ProductId);
    }

    [Fact]
    public async Task AdminGuards_BlockBranchClose_ClosureWithOpenBooking_BarberStop_AndAdminSelfMod()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var branchSvc = new AdminBranchService(db, cache);
        var teamSvc = new AdminTeamService(db, cache);

        var admin = new User { UserId = 1, Role = "ADMIN", FullName = "Admin", MobilePhone = "0901000001", PasswordHash = "x", IsActive = true };
        var barberUser = new User { UserId = 2, Role = "BARBER", BranchId = 1, FullName = "Barber", MobilePhone = "0902000002", PasswordHash = "x", IsActive = true };
        db.Users.AddRange(admin, barberUser);
        db.Barbers.Add(new Barber { BarberId = 2, TierLevel = "MASTER", IsWorking = true });
        var tomorrow = DateOnly.FromDateTime(DateTime.Now.AddDays(1));
        db.Bookings.Add(new Booking
        {
            BookingCode = "BK-1",
            BranchId = 1,
            CustomerId = 1,
            BarberId = 2,
            BookingSource = "ONLINE_CUSTOMER",
            Status = "CONFIRMED",
            StartAt = tomorrow.ToDateTime(new(10, 0)),
            EndAt = tomorrow.ToDateTime(new(10, 40)),
            TotalDurationMinutes = 40,
            Subtotal = 200000,
            FinalAmount = 200000
        });
        await db.SaveChangesAsync();

        var exBranch = await Assert.ThrowsAsync<BusinessException>(() =>
            branchSvc.UpsertBranchAsync(new UpsertBranchRequest(1, "PB-Q1", "Q1", "A", "01", "09:00", "21:00", false), default));
        Assert.Equal("BRANCH_HAS_OPEN_BOOKINGS", exBranch.Code);

        var exClosure = await Assert.ThrowsAsync<BusinessException>(() =>
            branchSvc.CreateClosureAsync(1, new CreateClosureRequest(1, tomorrow, "Holiday"), default));
        Assert.Equal("CLOSURE_HAS_OPEN_BOOKINGS", exClosure.Code);

        var exBarber = await Assert.ThrowsAsync<BusinessException>(() =>
            teamSvc.UpsertUserAsync(1, new UpsertUserRequest(2, "BARBER", 1, "Barber", "0902000002", null, null, null, true, "MASTER", null, false, null), default));
        Assert.Equal("BARBER_HAS_OPEN_BOOKINGS", exBarber.Code);

        var exSelf = await Assert.ThrowsAsync<BusinessException>(() =>
            teamSvc.UpsertUserAsync(1, new UpsertUserRequest(1, "ADMIN", null, "Admin", "0901000001", null, null, null, false), default));
        Assert.Equal(403, exSelf.StatusCode);
        Assert.Equal("ADMIN_SELF_MODIFICATION_FORBIDDEN", exSelf.Code);

        var exPhone = await Assert.ThrowsAsync<BusinessException>(() =>
            teamSvc.UpsertUserAsync(1, new UpsertUserRequest(null, "STAFF", 1, "Bad Phone", "01234", null, "secret123", null, true), default));
        Assert.Equal("VALIDATION_ERROR", exPhone.Code);
    }

    [Fact]
    public async Task UploadService_ValidatesMagicBytesAndSize()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "pbs-upload-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Uploads:RootPath"] = tempDir
            }).Build();
            var svc = new UploadService(cfg, new StubEnv());

            // Spoofed EXE renamed .png
            var badFile = new FormFile(new MemoryStream("MZ_NOT_PNG_BYTES"u8.ToArray()), 0, 16, "file", "evil.png");
            var badEx = await Assert.ThrowsAsync<BusinessException>(() => svc.SaveImageAsync(badFile, default));
            Assert.Equal("INVALID_IMAGE_FORMAT", badEx.Code);

            // Valid PNG header
            var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00 };
            var okFile = new FormFile(new MemoryStream(pngBytes), 0, pngBytes.Length, "file", "avatar.png");
            var url = await svc.SaveImageAsync(okFile, default);
            Assert.StartsWith("/uploads/", url);
            Assert.EndsWith(".png", url);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    private sealed class StubEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Pbs.Tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
