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
using Pbs.Api.Features.Auth;

namespace Pbs.Tests;

public class Phase1Tests
{
    private sealed class FakeEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Pbs.Tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class DummyHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private static (AppDbContext db, AuthService auth, PolicyService policy) CreateSut()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(opts);
        var cache = new MemoryCache(new MemoryCacheOptions());
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SecretKey"] = "TEST_ONLY_SECRET_KEY_AT_LEAST_32_CHARACTERS_LONG!",
            ["Jwt:Issuer"] = "TestIssuer",
            ["Jwt:Audience"] = "TestAudience",
            ["Jwt:AccessTokenMinutes"] = "30",
            ["Jwt:RefreshTokenDays"] = "7"
        }).Build();
        var policy = new PolicyService(db, cache);
        var auth = new AuthService(db, config, cache, policy, new DummyHttpClientFactory(), new FakeEnv(), NullLogger<AuthService>.Instance);
        return (db, auth, policy);
    }

    [Fact]
    public async Task Register_MergesExistingGuestCustomerByPhone()
    {
        var (db, auth, _) = CreateSut();
        db.Customers.Add(new Customer { UserId = null, GuestFullName = "Guest Old", GuestMobilePhone = "0912345678", CompletedBookingCount = 2 });
        await db.SaveChangesAsync();

        var otpResp = await auth.SendOtpAsync(new SendOtpRequest("0912345678", "REGISTER"), "127.0.0.1", default);
        var reg = await auth.RegisterAsync(new RegisterRequest("Nguyen Moi", "0912345678", "Pass1234", otpResp.DevOtp!), default);

        Assert.Equal(1, await db.Customers.CountAsync());
        var me = await auth.GetMeAsync(reg.User.UserId, default);
        Assert.True(me.IsRegularCustomer);
    }

    [Fact]
    public async Task Login_LocksAccountAfterFiveFailures_AndRefreshRotatesAndRevokes()
    {
        var (db, auth, _) = CreateSut();
        db.Users.Add(new User
        {
            Role = "CUSTOMER",
            FullName = "Test User",
            MobilePhone = "0900000099",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123", 11),
            IsActive = true
        });
        await db.SaveChangesAsync();

        for (int i = 0; i < 4; i++)
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() => auth.LoginAsync(new LoginRequest("0900000099", "wrong"), default));
            Assert.Equal("INVALID_CREDENTIALS", ex.Code);
        }

        var locked = await Assert.ThrowsAsync<BusinessException>(() => auth.LoginAsync(new LoginRequest("0900000099", "wrong"), default));
        Assert.Equal("ACCOUNT_LOCKED", locked.Code);
        Assert.Equal(429, locked.StatusCode);

        // Unlock and verify login -> refresh rotation -> logout revoke
        var u = await db.Users.FirstAsync();
        u.LockoutEndAt = null;
        u.FailedLoginCount = 0;
        await db.SaveChangesAsync();

        var login = await auth.LoginAsync(new LoginRequest("0900000099", "Admin@123"), default);
        var refreshed = await auth.RefreshAsync(new RefreshRequest(login.RefreshToken), default);
        Assert.NotEqual(login.RefreshToken, refreshed.RefreshToken);
        await Assert.ThrowsAsync<BusinessException>(() => auth.RefreshAsync(new RefreshRequest(login.RefreshToken), default));

        await auth.LogoutAsync(login.User.UserId, new LogoutRequest(refreshed.RefreshToken), default);
        await Assert.ThrowsAsync<BusinessException>(() => auth.RefreshAsync(new RefreshRequest(refreshed.RefreshToken), default));
    }

    [Fact]
    public async Task PolicyService_CachesAndReloadsAfterInvalidate()
    {
        var (db, _, policy) = CreateSut();
        db.PolicySettings.Add(new PolicySetting { PolicyKey = "LOW_STOCK_THRESHOLD", PolicyValue = "5" });
        await db.SaveChangesAsync();

        Assert.Equal(5, await policy.GetIntAsync("LOW_STOCK_THRESHOLD", 0));

        var row = await db.PolicySettings.FirstAsync(x => x.PolicyKey == "LOW_STOCK_THRESHOLD");
        row.PolicyValue = "8";
        await db.SaveChangesAsync();
        policy.Invalidate();

        Assert.Equal(8, await policy.GetIntAsync("LOW_STOCK_THRESHOLD", 0));
    }

    [Fact]
    public void CurrentUser_EnsureBranchAccess_EnforcesBranchForStaffAndAllowsAdmin()
    {
        static CurrentUser MakeUser(string role, int? branchId)
        {
            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "1"), new(ClaimTypes.Role, role) };
            if (branchId.HasValue) claims.Add(new Claim("branchId", branchId.Value.ToString()));
            var ctx = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "jwt")) };
            return new CurrentUser(new HttpContextAccessor { HttpContext = ctx });
        }

        MakeUser("ADMIN", null).EnsureBranchAccess(2);
        MakeUser("STAFF", 1).EnsureBranchAccess(1);
        var ex = Assert.Throws<BusinessException>(() => MakeUser("STAFF", 1).EnsureBranchAccess(2));
        Assert.Equal("FORBIDDEN_BRANCH", ex.Code);
        Assert.Equal(403, ex.StatusCode);
    }
}
