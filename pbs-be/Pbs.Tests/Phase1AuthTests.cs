using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Features.Admin;
using Pbs.Api.Features.Auth;

namespace Pbs.Tests;

public sealed class Phase1AuthTests
{
    private static AppDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(opts);
        foreach (var key in PolicyService.StandardKeys)
        {
            db.PolicySettings.Add(new PolicySetting { PolicyKey = key, PolicyValue = key == "FREE_CANCEL_MINUTES" ? "5" : "10" });
        }
        db.SaveChanges();
        return db;
    }

    private static AuthService CreateAuth(AppDbContext db, IMemoryCache cache)
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "PhantomBarber.Api",
            ["Jwt:Audience"] = "PhantomBarber.Client",
            ["Jwt:SecretKey"] = "TEST_ONLY_SECRET_KEY_AT_LEAST_32_CHARACTERS_LONG!"
        }).Build();
        return new AuthService(
            db,
            new PolicyService(db, cache),
            cache,
            new StubHttpClientFactory(),
            cfg,
            new StubEnv(),
            NullLogger<AuthService>.Instance);
    }

    [Fact]
    public async Task Register_MergesExistingGuestCustomer_AndAllergyProfilePersists()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        db.Customers.Add(new Customer { GuestFullName = "Old Guest", GuestMobilePhone = "0912345678", CompletedBookingCount = 2 });
        await db.SaveChangesAsync();

        var auth = CreateAuth(db, cache);
        var otp = await auth.SendOtpAsync(new SendOtpRequest("0912345678", "REGISTER", null), "127.0.0.1", default);
        var reg = await auth.RegisterAsync(new RegisterRequest("Nguyen Khach", "0912345678", "Secret@123", otp.DevOtp!), default);

        Assert.True(reg.User.IsRegularCustomer);
        Assert.Equal(1, await db.Customers.CountAsync());

        var updated = await auth.UpdateMeAsync(reg.User.UserId, new UpdateMeRequest(null, null, null, null, "Thuốc tẩy, Amoniac", "Da đầu nhạy cảm"), default);
        Assert.Equal("Thuốc tẩy, Amoniac", updated.AllergyTags);
        Assert.Equal("Da đầu nhạy cảm", updated.AllergyNote);
    }

    [Fact]
    public async Task Login_FiveWrongPasswords_LocksAccount_AndRefreshRotationRevokesOld()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        db.Users.Add(new User
        {
            Role = "CUSTOMER",
            FullName = "Test User",
            MobilePhone = "0900000099",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123", 11)
        });
        await db.SaveChangesAsync();

        var auth = CreateAuth(db, cache);
        for (var i = 0; i < 4; i++)
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                auth.IssueTokenAsync(new TokenRequest("PASSWORD", "0900000099", "WrongPass", null), default));
            Assert.Equal(401, ex.StatusCode);
        }

        var lockedEx = await Assert.ThrowsAsync<BusinessException>(() =>
            auth.IssueTokenAsync(new TokenRequest("PASSWORD", "0900000099", "WrongPass", null), default));
        Assert.Equal(429, lockedEx.StatusCode);
        Assert.Equal("ACCOUNT_LOCKED", lockedEx.Code);

        // Unlock & test refresh rotation + revoke
        var u = await db.Users.FirstAsync();
        u.LockoutEndAt = null;
        u.FailedLoginCount = 0;
        await db.SaveChangesAsync();

        var pair1 = await auth.IssueTokenAsync(new TokenRequest("PASSWORD", "0900000099", "Admin@123", null), default);
        var pair2 = await auth.IssueTokenAsync(new TokenRequest("REFRESH", null, null, pair1.RefreshToken), default);
        Assert.NotEqual(pair1.RefreshToken, pair2.RefreshToken);

        await Assert.ThrowsAsync<BusinessException>(() =>
            auth.IssueTokenAsync(new TokenRequest("REFRESH", null, null, pair1.RefreshToken), default));

        await auth.RevokeTokenAsync(u.UserId, new RevokeTokenRequest(pair2.RefreshToken), default);
        await Assert.ThrowsAsync<BusinessException>(() =>
            auth.IssueTokenAsync(new TokenRequest("REFRESH", null, null, pair2.RefreshToken), default));
    }

    [Fact]
    public async Task AdminPolicies_Supports21Keys_AndEvictsPolicyAndBootstrapCache()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var policySvc = new PolicyService(db, cache);
        var adminSvc = new AdminPolicyService(db, policySvc);

        var all = await adminSvc.GetAllAsync(default);
        Assert.Equal(21, all.Count);

        cache.Set(CacheKeys.PublicBootstrap, "cached");
        Assert.Equal(5, await policySvc.GetIntAsync("FREE_CANCEL_MINUTES", 0));

        await adminSvc.UpdateAsync(1, new UpdatePoliciesRequest([new UpdatePolicyItem("FREE_CANCEL_MINUTES", "7")]), default);
        Assert.False(cache.TryGetValue(CacheKeys.PublicBootstrap, out _));
        Assert.Equal(7, await policySvc.GetIntAsync("FREE_CANCEL_MINUTES", 0));

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            adminSvc.UpdateAsync(1, new UpdatePoliciesRequest([new UpdatePolicyItem("UNKNOWN_KEY", "1")]), default));
        Assert.Equal("INVALID_POLICY_KEY", ex.Code);
    }

    [Fact]
    public void CurrentUser_EnsureBranchAccess_BlocksOtherBranchForStaff_AllowsAdmin()
    {
        var staffCtx = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, "3"),
                new Claim(ClaimTypes.Role, "STAFF"),
                new Claim("branchId", "1")
            ], "jwt"))
        };
        var staff = new CurrentUser(new HttpContextAccessor { HttpContext = staffCtx });
        staff.EnsureBranchAccess(1);
        var ex = Assert.Throws<BusinessException>(() => staff.EnsureBranchAccess(2));
        Assert.Equal(403, ex.StatusCode);

        var adminCtx = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, "1"),
                new Claim(ClaimTypes.Role, "ADMIN")
            ], "jwt"))
        };
        var admin = new CurrentUser(new HttpContextAccessor { HttpContext = adminCtx });
        admin.EnsureBranchAccess(2);
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private sealed class StubEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Pbs.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
