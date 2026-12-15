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

public sealed class AuthService(
    AppDbContext db,
    PolicyService policies,
    IMemoryCache cache,
    IHttpClientFactory httpClientFactory,
    IConfiguration config,
    IHostEnvironment env,
    ILogger<AuthService> logger)
{
    private const int AccessTokenMinutes = 30;
    private const int RefreshTokenDays = 7;
    private const int OtpMinutes = 5;

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-009
    public async Task<SendOtpResponse> SendOtpAsync(SendOtpRequest req, string clientIp, CancellationToken ct)
    {
        var phone = NormalizePhone(req.MobilePhone);
        if (string.IsNullOrWhiteSpace(phone) || phone.Length < 9 || phone.Length > 15)
            throw new BusinessException("VALIDATION_ERROR", "Số điện thoại không hợp lệ.");

        var tokenType = req.Purpose?.Trim().ToUpperInvariant() switch
        {
            "REGISTER" => "OTP_REGISTER",
            "RESET_PASSWORD" => "OTP_RESET",
            _ => throw new BusinessException("VALIDATION_ERROR", "Mục đích OTP phải là REGISTER hoặc RESET_PASSWORD.")
        };

        // Verify Turnstile OUTSIDE any DB transaction (15s hard timeout)
        await VerifyTurnstileAsync(req.TurnstileToken, clientIp, ct);

        var now = DateTime.Now;
        var lastOtp = await db.AuthTokens
            .AsNoTracking()
            .Where(t => t.TargetPhone == phone && (t.TokenType == "OTP_REGISTER" || t.TokenType == "OTP_RESET"))
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (lastOtp is not null && (now - lastOtp.CreatedAt).TotalSeconds < 60)
            throw new BusinessException("OTP_COOLDOWN", "Vui lòng đợi 60 giây trước khi gửi lại mã OTP.", 429);

        var todayStart = now.Date;
        var phoneCountToday = await db.AuthTokens
            .CountAsync(t => t.TargetPhone == phone && t.CreatedAt >= todayStart && (t.TokenType == "OTP_REGISTER" || t.TokenType == "OTP_RESET"), ct);
        if (phoneCountToday >= 5)
            throw new BusinessException("OTP_DAILY_LIMIT_EXCEEDED", "Số điện thoại đã vượt giới hạn 5 mã OTP trong ngày.", 429);

        var ipKey = $"otp:ip:{clientIp}:{todayStart:yyyyMMdd}";
        var ipCount = cache.Get<int>(ipKey);
        if (ipCount >= 5)
            throw new BusinessException("OTP_DAILY_LIMIT_EXCEEDED", "Địa chỉ IP đã vượt giới hạn 5 mã OTP trong ngày.", 429);

        var otpCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        db.AuthTokens.Add(new AuthToken
        {
            UserId = null,
            TokenHash = Sha256Hex($"{tokenType}:{phone}:{otpCode}"),
            TokenType = tokenType,
            TargetPhone = phone,
            ExpiresAt = now.AddMinutes(OtpMinutes),
            CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        cache.Set(ipKey, ipCount + 1, todayStart.AddDays(1) - now);

        if (env.IsDevelopment())
        {
            logger.LogInformation("[DEV OTP] Phone={Phone} Purpose={Purpose} Code={Code}", phone, tokenType, otpCode);
            return new SendOtpResponse("Đã gửi mã OTP (chế độ dev).", OtpMinutes * 60, otpCode);
        }

        return new SendOtpResponse("Đã gửi mã OTP xác thực.", OtpMinutes * 60);
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-011
    public async Task<AuthTokenResponse> RegisterAsync(RegisterRequest req, CancellationToken ct)
    {
        var fullName = req.FullName?.Trim() ?? "";
        var phone = NormalizePhone(req.MobilePhone);
        if (string.IsNullOrWhiteSpace(fullName))
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng nhập họ tên.");
        if (string.IsNullOrWhiteSpace(phone) || phone.Length < 9 || phone.Length > 15)
            throw new BusinessException("VALIDATION_ERROR", "Số điện thoại không hợp lệ.");
        if (string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 6)
            throw new BusinessException("VALIDATION_ERROR", "Mật khẩu phải có ít nhất 6 ký tự.");
        if (string.IsNullOrWhiteSpace(req.OtpCode))
            throw new BusinessException("INVALID_OTP", "Mã OTP không hợp lệ hoặc đã hết hạn.");

        var now = DateTime.Now;
        var otpHash = Sha256Hex($"OTP_REGISTER:{phone}:{req.OtpCode.Trim()}");

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (await db.Users.AnyAsync(u => u.MobilePhone == phone, ct))
            throw new BusinessException("PHONE_ALREADY_REGISTERED", "Số điện thoại này đã được đăng ký tài khoản.", 409);

        var otp = await db.AuthTokens.FirstOrDefaultAsync(
            t => t.TokenHash == otpHash && t.TokenType == "OTP_REGISTER" && t.TargetPhone == phone && t.RevokedAt == null && t.ExpiresAt > now,
            ct);
        if (otp is null)
            throw new BusinessException("INVALID_OTP", "Mã OTP không đúng hoặc đã hết hạn.");

        otp.RevokedAt = now;

        var user = new User
        {
            Role = "CUSTOMER",
            BranchId = null,
            FullName = fullName,
            MobilePhone = phone,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password, 11),
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        // Merge existing Guest/Walk-in Customer row by MobilePhone if present
        var existingGuest = await db.Customers
            .FirstOrDefaultAsync(c => c.UserId == null && c.GuestMobilePhone == phone, ct);
        if (existingGuest is not null)
        {
            existingGuest.UserId = user.UserId;
            existingGuest.UpdatedAt = now;
        }
        else
        {
            db.Customers.Add(new Customer
            {
                UserId = user.UserId,
                CompletedBookingCount = 0,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        var (accessToken, refreshToken) = IssueTokenPair(user, now);
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        var profile = await BuildProfileAsync(user, ct);
        return new AuthTokenResponse(accessToken, refreshToken, AccessTokenMinutes * 60, profile);
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-013
    public async Task<AuthTokenResponse> IssueTokenAsync(TokenRequest req, CancellationToken ct)
    {
        var grant = req.GrantType?.Trim().ToUpperInvariant();
        return grant switch
        {
            "PASSWORD" => await LoginWithPasswordAsync(req.Identifier, req.Password, ct),
            "REFRESH" => await RefreshTokenAsync(req.RefreshToken, ct),
            _ => throw new BusinessException("VALIDATION_ERROR", "grantType phải là PASSWORD hoặc REFRESH.")
        };
    }

    private async Task<AuthTokenResponse> LoginWithPasswordAsync(string? identifier, string? password, CancellationToken ct)
    {
        var id = identifier?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(password))
            throw new BusinessException("INVALID_CREDENTIALS", "Thông tin đăng nhập không chính xác.", 401);

        var user = await db.Users.FirstOrDefaultAsync(
            u => u.MobilePhone == id || (u.Email != null && u.Email == id), ct);
        if (user is null)
            throw new BusinessException("INVALID_CREDENTIALS", "Thông tin đăng nhập không chính xác.", 401);

        if (!user.IsActive)
            throw new BusinessException("ACCOUNT_DISABLED", "Tài khoản đã bị vô hiệu hóa.", 403);

        var now = DateTime.Now;
        if (user.LockoutEndAt.HasValue && user.LockoutEndAt.Value > now)
            throw new BusinessException("ACCOUNT_LOCKED", "Tài khoản tạm khóa 5 phút do nhập sai mật khẩu quá 5 lần.", 429);

        if (!BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
        {
            user.FailedLoginCount += 1;
            user.UpdatedAt = now;
            if (user.FailedLoginCount >= 5)
            {
                user.LockoutEndAt = now.AddMinutes(5);
                await db.SaveChangesAsync(ct);
                throw new BusinessException("ACCOUNT_LOCKED", "Tài khoản tạm khóa 5 phút do nhập sai mật khẩu 5 lần liên tiếp.", 429);
            }
            await db.SaveChangesAsync(ct);
            throw new BusinessException("INVALID_CREDENTIALS", "Thông tin đăng nhập không chính xác.", 401);
        }

        user.FailedLoginCount = 0;
        user.LockoutEndAt = null;
        user.UpdatedAt = now;

        var (accessToken, refreshToken) = IssueTokenPair(user, now);
        await db.SaveChangesAsync(ct);

        var profile = await BuildProfileAsync(user, ct);
        return new AuthTokenResponse(accessToken, refreshToken, AccessTokenMinutes * 60, profile);
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-014
    private async Task<AuthTokenResponse> RefreshTokenAsync(string? rawRefreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
            throw new BusinessException("INVALID_REFRESH_TOKEN", "Refresh token không hợp lệ.", 401);

        var now = DateTime.Now;
        var hash = Sha256Hex(rawRefreshToken.Trim());

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var existing = await db.AuthTokens.FirstOrDefaultAsync(
            t => t.TokenHash == hash && t.TokenType == "REFRESH" && t.RevokedAt == null && t.ExpiresAt > now, ct);
        if (existing is null || !existing.UserId.HasValue)
            throw new BusinessException("INVALID_REFRESH_TOKEN", "Refresh token không hợp lệ hoặc đã hết hạn.", 401);

        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == existing.UserId.Value, ct);
        if (user is null || !user.IsActive)
            throw new BusinessException("ACCOUNT_DISABLED", "Tài khoản không còn hoạt động.", 403);

        existing.RevokedAt = now;
        var (accessToken, newRefreshToken) = IssueTokenPair(user, now);
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        var profile = await BuildProfileAsync(user, ct);
        return new AuthTokenResponse(accessToken, newRefreshToken, AccessTokenMinutes * 60, profile);
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-016
    public async Task RevokeTokenAsync(int userId, RevokeTokenRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.RefreshToken)) return;
        var hash = Sha256Hex(req.RefreshToken.Trim());
        var token = await db.AuthTokens.FirstOrDefaultAsync(
            t => t.UserId == userId && t.TokenHash == hash && t.TokenType == "REFRESH" && t.RevokedAt == null, ct);
        if (token is not null)
        {
            token.RevokedAt = DateTime.Now;
            await db.SaveChangesAsync(ct);
        }
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-018
    public async Task ResetPasswordAsync(PasswordResetRequest req, CancellationToken ct)
    {
        var phone = NormalizePhone(req.MobilePhone);
        if (string.IsNullOrWhiteSpace(req.NewPassword) || req.NewPassword.Length < 6)
            throw new BusinessException("VALIDATION_ERROR", "Mật khẩu mới phải có ít nhất 6 ký tự.");
        if (string.IsNullOrWhiteSpace(req.OtpCode))
            throw new BusinessException("INVALID_OTP", "Mã OTP không hợp lệ.");

        var now = DateTime.Now;
        var otpHash = Sha256Hex($"OTP_RESET:{phone}:{req.OtpCode.Trim()}");

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var user = await db.Users.FirstOrDefaultAsync(u => u.MobilePhone == phone, ct)
            ?? throw new BusinessException("USER_NOT_FOUND", "Không tìm thấy tài khoản với số điện thoại này.", 404);

        var otp = await db.AuthTokens.FirstOrDefaultAsync(
            t => t.TokenHash == otpHash && t.TokenType == "OTP_RESET" && t.TargetPhone == phone && t.RevokedAt == null && t.ExpiresAt > now,
            ct)
            ?? throw new BusinessException("INVALID_OTP", "Mã OTP không đúng hoặc đã hết hạn.");

        otp.RevokedAt = now;
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword, 11);
        user.FailedLoginCount = 0;
        user.LockoutEndAt = null;
        user.UpdatedAt = now;

        var activeRefreshes = await db.AuthTokens
            .Where(t => t.UserId == user.UserId && t.TokenType == "REFRESH" && t.RevokedAt == null)
            .ToListAsync(ct);
        foreach (var rt in activeRefreshes) rt.RevokedAt = now;

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-020
    public async Task<UserProfileDto> GetMeAsync(int userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId, ct)
            ?? throw new BusinessException("UNAUTHORIZED", "Tài khoản không tồn tại.", 401);
        return await BuildProfileAsync(user, ct);
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-022
    public async Task<UserProfileDto> UpdateMeAsync(int userId, UpdateMeRequest req, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct)
            ?? throw new BusinessException("UNAUTHORIZED", "Tài khoản không tồn tại.", 401);

        if (req.AllergyTags is not null && req.AllergyTags.Length > 200)
            throw new BusinessException("VALIDATION_ERROR", "Thẻ dị ứng không được vượt quá 200 ký tự.");
        if (req.AllergyNote is not null && req.AllergyNote.Length > 300)
            throw new BusinessException("VALIDATION_ERROR", "Ghi chú dị ứng không được vượt quá 300 ký tự.");

        if (!string.IsNullOrWhiteSpace(req.FullName))
            user.FullName = req.FullName.Trim();
        if (req.AvatarUrl is not null)
            user.AvatarUrl = string.IsNullOrWhiteSpace(req.AvatarUrl) ? null : req.AvatarUrl.Trim();

        if (!string.IsNullOrWhiteSpace(req.NewPassword))
        {
            if (string.IsNullOrWhiteSpace(req.CurrentPassword) || !BCrypt.Net.BCrypt.Verify(req.CurrentPassword, user.PasswordHash))
                throw new BusinessException("INVALID_CURRENT_PASSWORD", "Mật khẩu hiện tại không chính xác.");
            if (req.NewPassword.Length < 6)
                throw new BusinessException("VALIDATION_ERROR", "Mật khẩu mới phải có ít nhất 6 ký tự.");
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword, 11);
        }

        var now = DateTime.Now;
        user.UpdatedAt = now;

        if (user.Role == "CUSTOMER" && (req.AllergyTags is not null || req.AllergyNote is not null))
        {
            var customer = await db.Customers.FirstOrDefaultAsync(c => c.UserId == user.UserId, ct);
            if (customer is null)
            {
                customer = new Customer { UserId = user.UserId, CreatedAt = now, UpdatedAt = now };
                db.Customers.Add(customer);
            }
            if (req.AllergyTags is not null)
                customer.AllergyTags = string.IsNullOrWhiteSpace(req.AllergyTags) ? null : req.AllergyTags.Trim();
            if (req.AllergyNote is not null)
                customer.AllergyNote = string.IsNullOrWhiteSpace(req.AllergyNote) ? null : req.AllergyNote.Trim();
            customer.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        return await BuildProfileAsync(user, ct);
    }

    private async Task<UserProfileDto> BuildProfileAsync(User user, CancellationToken ct)
    {
        if (user.Role != "CUSTOMER")
        {
            return new UserProfileDto(user.UserId, user.Role, user.BranchId, user.FullName, user.MobilePhone, user.Email, user.AvatarUrl);
        }

        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == user.UserId, ct);
        var windowDays = await policies.GetIntAsync("VIOLATION_WINDOW_DAYS", 90, ct);
        var since = DateTime.Now.AddDays(-windowDays);
        var violations = customer is null
            ? 0
            : await db.Violations.CountAsync(v => v.CustomerId == customer.CustomerId && !v.IsExcused && v.CreatedAt >= since, ct);

        return new UserProfileDto(
            user.UserId, user.Role, user.BranchId, user.FullName, user.MobilePhone, user.Email, user.AvatarUrl,
            ViolationCount90d: violations,
            BlockedUntilAt: customer?.BlockedUntilAt,
            IsRegularCustomer: (customer?.CompletedBookingCount ?? 0) >= 1,
            AllergyTags: customer?.AllergyTags,
            AllergyNote: customer?.AllergyNote);
    }

    private (string AccessToken, string RefreshToken) IssueTokenPair(User user, DateTime now)
    {
        var secret = config["Jwt:SecretKey"] ?? throw new InvalidOperationException("Jwt:SecretKey missing.");
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(JwtRegisteredClaimNames.Sub, user.UserId.ToString()),
            new(ClaimTypes.Role, user.Role),
            new(ClaimTypes.Name, user.FullName)
        };
        if (user.BranchId.HasValue)
            claims.Add(new Claim("branchId", user.BranchId.Value.ToString()));

        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(AccessTokenMinutes),
            signingCredentials: creds);
        var accessToken = new JwtSecurityTokenHandler().WriteToken(jwt);

        var rawRefresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        db.AuthTokens.Add(new AuthToken
        {
            UserId = user.UserId,
            TokenHash = Sha256Hex(rawRefresh),
            TokenType = "REFRESH",
            ExpiresAt = now.AddDays(RefreshTokenDays),
            CreatedAt = now
        });

        return (accessToken, rawRefresh);
    }

    private async Task VerifyTurnstileAsync(string? token, string clientIp, CancellationToken ct)
    {
        var secret = config["Turnstile:SecretKey"];
        if (string.IsNullOrWhiteSpace(secret) && env.IsDevelopment())
            return;

        if (string.IsNullOrWhiteSpace(token))
            throw new BusinessException("CAPTCHA_INVALID", "Vui lòng xác thực CAPTCHA.");

        try
        {
            var client = httpClientFactory.CreateClient("Turnstile");
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["secret"] = secret ?? "",
                ["response"] = token,
                ["remoteip"] = clientIp
            });
            using var resp = await client.PostAsync("turnstile/v0/siteverify", form, ct);
            if (!resp.IsSuccessStatusCode)
                throw new BusinessException("CAPTCHA_INVALID", "Không thể xác thực CAPTCHA.");
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if (!doc.RootElement.TryGetProperty("success", out var ok) || !ok.GetBoolean())
                throw new BusinessException("CAPTCHA_INVALID", "Xác thực CAPTCHA thất bại.");
        }
        catch (TaskCanceledException)
        {
            throw new BusinessException("EXTERNAL_SERVICE_TIMEOUT", "Hệ thống xác thực CAPTCHA phản hồi quá chậm, vui lòng thử lại.", 504);
        }
        catch (HttpRequestException)
        {
            throw new BusinessException("EXTERNAL_SERVICE_TIMEOUT", "Không thể kết nối dịch vụ xác thực CAPTCHA.", 502);
        }
    }

    private static string NormalizePhone(string? raw) => (raw ?? "").Trim().Replace(" ", "").Replace("-", "");

    private static string Sha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes);
    }
}
