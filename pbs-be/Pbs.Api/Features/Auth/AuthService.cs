using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Features.Auth;

public class AuthService(
    AppDbContext db,
    IConfiguration config,
    IMemoryCache cache,
    PolicyService policyService,
    IHttpClientFactory httpClientFactory,
    IHostEnvironment env,
    ILogger<AuthService> logger)
{
    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-007, REQ-008
    public async Task<SendOtpResponse> SendOtpAsync(SendOtpRequest req, string clientIp, CancellationToken ct)
    {
        var phone = req.MobilePhone.Trim();
        var tokenType = req.Purpose.ToUpperInvariant() switch
        {
            "REGISTER" => "OTP_REGISTER",
            "RESET_PASSWORD" => "OTP_RESET",
            _ => throw new BusinessException("VALIDATION_ERROR", "Mục đích OTP phải là REGISTER hoặc RESET_PASSWORD.", 400)
        };

        await VerifyTurnstileAsync(req.TurnstileToken, clientIp, ct);

        var now = DateTime.Now;
        var cooldownCut = now.AddSeconds(-60);
        if (await db.AuthTokens.AnyAsync(t => t.TargetPhone == phone && t.TokenType == tokenType && t.CreatedAt >= cooldownCut, ct))
            throw new BusinessException("OTP_COOLDOWN", "Vui lòng đợi 60 giây trước khi gửi lại mã OTP.", 429);

        var todayStart = now.Date;
        var phoneCountToday = await db.AuthTokens.CountAsync(
            t => t.TargetPhone == phone && (t.TokenType == "OTP_REGISTER" || t.TokenType == "OTP_RESET") && t.CreatedAt >= todayStart, ct);
        if (phoneCountToday >= 5)
            throw new BusinessException("OTP_DAILY_LIMIT_EXCEEDED", "Số điện thoại đã vượt giới hạn 5 mã OTP mỗi ngày.", 429);

        // shortcut: per-IP daily OTP limit kept in IMemoryCache (single EC2 process); move to Redis if scaled out
        var ipKey = $"otp:ip:{clientIp}:{todayStart:yyyyMMdd}";
        var ipCount = cache.GetOrCreate(ipKey, e => { e.AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1); return 0; });
        if (ipCount >= 5)
            throw new BusinessException("OTP_DAILY_LIMIT_EXCEEDED", "Địa chỉ IP đã vượt giới hạn 5 mã OTP mỗi ngày.", 429);

        var otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        db.AuthTokens.Add(new AuthToken
        {
            TokenHash = Sha256($"{tokenType}:{phone}:{otp}"),
            TokenType = tokenType,
            TargetPhone = phone,
            ExpiresAt = now.AddMinutes(5),
            CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        cache.Set(ipKey, ipCount + 1, TimeSpan.FromDays(1));

        // shortcut: dev-only OTP logging; replace with SMS provider in Production
        if (env.IsDevelopment())
        {
            logger.LogInformation("[DEV OTP] Phone={Phone} Purpose={Purpose} Code={Otp}", phone, tokenType, otp);
            return new SendOtpResponse("Đã gửi mã OTP (chế độ Development).", 60, otp);
        }
        return new SendOtpResponse("Đã gửi mã OTP về số điện thoại của bạn.", 60);
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-009, REQ-010
    public async Task<AuthResponseDto> RegisterAsync(RegisterRequest req, CancellationToken ct)
    {
        var phone = req.MobilePhone.Trim();
        if (await db.Users.AnyAsync(u => u.MobilePhone == phone, ct))
            throw new BusinessException("PHONE_ALREADY_REGISTERED", "Số điện thoại này đã được đăng ký tài khoản.", 409);

        var otpRow = await FindValidOtpAsync("OTP_REGISTER", phone, req.OtpCode.Trim(), ct);
        var now = DateTime.Now;
        var useTx = db.Database.IsRelational();
        await using var tx = useTx ? await db.Database.BeginTransactionAsync(ct) : null;

        otpRow.RevokedAt = now;
        var user = new User
        {
            Role = "CUSTOMER",
            BranchId = null,
            FullName = req.FullName.Trim(),
            MobilePhone = phone,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password, 11),
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        // Merge existing Guest/Walk-in Customer record by phone so history & violations are preserved
        var guestCustomer = await db.Customers
            .FirstOrDefaultAsync(c => c.UserId == null && c.GuestMobilePhone == phone, ct);
        if (guestCustomer is not null)
        {
            guestCustomer.UserId = user.UserId;
            guestCustomer.UpdatedAt = now;
        }
        else
        {
            db.Customers.Add(new Customer { UserId = user.UserId, CreatedAt = now, UpdatedAt = now });
        }

        var auth = await IssueTokensAsync(user, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return auth;
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-011, REQ-012
    public async Task<AuthResponseDto> LoginAsync(LoginRequest req, CancellationToken ct)
    {
        var id = req.Identifier.Trim();
        var user = await db.Users.FirstOrDefaultAsync(u => u.MobilePhone == id || (u.Email != null && u.Email == id), ct)
            ?? throw new BusinessException("INVALID_CREDENTIALS", "Sai số điện thoại/email hoặc mật khẩu.", 401);

        if (!user.IsActive)
            throw new BusinessException("ACCOUNT_DISABLED", "Tài khoản này đã bị vô hiệu hóa.", 403);

        var now = DateTime.Now;
        if (user.LockoutEndAt.HasValue && user.LockoutEndAt > now)
            throw new BusinessException("ACCOUNT_LOCKED", "Tài khoản tạm khóa 5 phút do nhập sai mật khẩu quá 5 lần.", 429);

        if (!BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
        {
            user.FailedLoginCount += 1;
            if (user.FailedLoginCount >= 5)
            {
                user.LockoutEndAt = now.AddMinutes(5);
                user.UpdatedAt = now;
                await db.SaveChangesAsync(ct);
                throw new BusinessException("ACCOUNT_LOCKED", "Tài khoản tạm khóa 5 phút do nhập sai mật khẩu quá 5 lần.", 429);
            }
            user.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            throw new BusinessException("INVALID_CREDENTIALS", "Sai số điện thoại/email hoặc mật khẩu.", 401);
        }

        user.FailedLoginCount = 0;
        user.LockoutEndAt = null;
        user.UpdatedAt = now;
        return await IssueTokensAsync(user, ct);
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-013, REQ-014
    public async Task<AuthResponseDto> RefreshAsync(RefreshRequest req, CancellationToken ct)
    {
        var hash = Sha256(req.RefreshToken.Trim());
        var now = DateTime.Now;
        var tokenRow = await db.AuthTokens.FirstOrDefaultAsync(t => t.TokenHash == hash && t.TokenType == "REFRESH", ct);
        if (tokenRow is null || tokenRow.RevokedAt is not null || tokenRow.ExpiresAt <= now || tokenRow.UserId is null)
            throw new BusinessException("INVALID_REFRESH_TOKEN", "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.", 401);

        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == tokenRow.UserId && u.IsActive, ct)
            ?? throw new BusinessException("ACCOUNT_DISABLED", "Tài khoản không còn hoạt động.", 403);

        var useTx = db.Database.IsRelational();
        await using var tx = useTx ? await db.Database.BeginTransactionAsync(ct) : null;
        tokenRow.RevokedAt = now;
        var auth = await IssueTokensAsync(user, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return auth;
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-015, REQ-016
    public async Task LogoutAsync(int userId, LogoutRequest req, CancellationToken ct)
    {
        var hash = Sha256(req.RefreshToken.Trim());
        var tokenRow = await db.AuthTokens.FirstOrDefaultAsync(
            t => t.TokenHash == hash && t.TokenType == "REFRESH" && t.UserId == userId && t.RevokedAt == null, ct);
        if (tokenRow is not null)
        {
            tokenRow.RevokedAt = DateTime.Now;
            await db.SaveChangesAsync(ct);
        }
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-017, REQ-018
    public async Task ResetPasswordAsync(ResetPasswordRequest req, CancellationToken ct)
    {
        var phone = req.MobilePhone.Trim();
        var user = await db.Users.FirstOrDefaultAsync(u => u.MobilePhone == phone, ct)
            ?? throw new BusinessException("USER_NOT_FOUND", "Không tìm thấy tài khoản với số điện thoại này.", 404);

        var otpRow = await FindValidOtpAsync("OTP_RESET", phone, req.OtpCode.Trim(), ct);
        var now = DateTime.Now;
        var useTx = db.Database.IsRelational();
        await using var tx = useTx ? await db.Database.BeginTransactionAsync(ct) : null;

        otpRow.RevokedAt = now;
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword, 11);
        user.FailedLoginCount = 0;
        user.LockoutEndAt = null;
        user.UpdatedAt = now;

        var activeRefresh = await db.AuthTokens
            .Where(t => t.UserId == user.UserId && t.TokenType == "REFRESH" && t.RevokedAt == null)
            .ToListAsync(ct);
        foreach (var t in activeRefresh) t.RevokedAt = now;

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-019
    public async Task<MeProfileDto> GetMeAsync(int userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId, ct)
            ?? throw new BusinessException("USER_NOT_FOUND", "Không tìm thấy tài khoản.", 404);

        if (user.Role != "CUSTOMER")
            return new MeProfileDto(user.UserId, user.Role, user.BranchId, user.FullName, user.MobilePhone, user.Email, user.AvatarUrl);

        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == userId, ct);
        int violations90d = 0;
        if (customer is not null)
        {
            var windowDays = await policyService.GetIntAsync("VIOLATION_WINDOW_DAYS", 90, ct);
            var since = DateTime.Now.AddDays(-windowDays);
            violations90d = await db.Violations.CountAsync(
                v => v.CustomerId == customer.CustomerId && !v.IsExcused && v.CreatedAt >= since, ct);
        }

        return new MeProfileDto(
            user.UserId, user.Role, user.BranchId, user.FullName, user.MobilePhone, user.Email, user.AvatarUrl,
            violations90d, customer?.BlockedUntilAt, (customer?.CompletedBookingCount ?? 0) >= 1);
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-021, REQ-022
    public async Task<MeProfileDto> UpdateMeAsync(int userId, UpdateMeRequest req, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct)
            ?? throw new BusinessException("USER_NOT_FOUND", "Không tìm thấy tài khoản.", 404);

        user.FullName = req.FullName.Trim();
        if (req.AvatarUrl is not null) user.AvatarUrl = string.IsNullOrWhiteSpace(req.AvatarUrl) ? null : req.AvatarUrl.Trim();

        if (!string.IsNullOrEmpty(req.NewPassword))
        {
            if (string.IsNullOrEmpty(req.CurrentPassword) || !BCrypt.Net.BCrypt.Verify(req.CurrentPassword, user.PasswordHash))
                throw new BusinessException("INVALID_CURRENT_PASSWORD", "Mật khẩu hiện tại không chính xác.", 400);
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword, 11);
        }

        user.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync(ct);
        return await GetMeAsync(userId, ct);
    }

    private async Task<AuthToken> FindValidOtpAsync(string tokenType, string phone, string otpCode, CancellationToken ct)
    {
        var hash = Sha256($"{tokenType}:{phone}:{otpCode}");
        var now = DateTime.Now;
        var row = await db.AuthTokens.FirstOrDefaultAsync(
            t => t.TokenHash == hash && t.TokenType == tokenType && t.TargetPhone == phone, ct);
        if (row is null || row.RevokedAt is not null || row.ExpiresAt <= now)
            throw new BusinessException("INVALID_OTP", "Mã OTP không hợp lệ hoặc đã hết hạn.", 400);
        return row;
    }

    private async Task<AuthResponseDto> IssueTokensAsync(User user, CancellationToken ct)
    {
        var now = DateTime.Now;
        var accessMinutes = config.GetValue("Jwt:AccessTokenMinutes", 30);
        var refreshDays = config.GetValue("Jwt:RefreshTokenDays", 7);
        var secret = config["Jwt:SecretKey"] ?? throw new InvalidOperationException("Missing Jwt:SecretKey");

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Role, user.Role),
            new(ClaimTypes.Name, user.FullName)
        };
        if (user.BranchId.HasValue) claims.Add(new Claim("branchId", user.BranchId.Value.ToString()));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var expiresAt = now.AddMinutes(accessMinutes);
        var jwt = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(accessMinutes),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        var accessToken = new JwtSecurityTokenHandler().WriteToken(jwt);

        var rawRefresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        db.AuthTokens.Add(new AuthToken
        {
            UserId = user.UserId,
            TokenHash = Sha256(rawRefresh),
            TokenType = "REFRESH",
            ExpiresAt = now.AddDays(refreshDays),
            CreatedAt = now
        });
        await db.SaveChangesAsync(ct);

        var summary = new UserSummaryDto(user.UserId, user.Role, user.BranchId, user.FullName, user.MobilePhone, user.Email, user.AvatarUrl);
        return new AuthResponseDto(accessToken, rawRefresh, expiresAt, summary);
    }

    private async Task VerifyTurnstileAsync(string? token, string clientIp, CancellationToken ct)
    {
        var secret = config["Turnstile:SecretKey"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            if (env.IsDevelopment()) return;
            throw new BusinessException("CAPTCHA_INVALID", "Thiếu cấu hình xác thực CAPTCHA.", 400);
        }
        if (string.IsNullOrWhiteSpace(token))
            throw new BusinessException("CAPTCHA_INVALID", "Vui lòng hoàn thành xác thực chống bot.", 400);

        var client = httpClientFactory.CreateClient();
        using var resp = await client.PostAsync("https://challenges.cloudflare.com/turnstile/v0/siteverify",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["secret"] = secret, ["response"] = token, ["remoteip"] = clientIp }), ct);
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        if (!doc.RootElement.TryGetProperty("success", out var ok) || !ok.GetBoolean())
            throw new BusinessException("CAPTCHA_INVALID", "Xác thực chống bot không hợp lệ.", 400);
    }

    private static string Sha256(string input) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)));
}
