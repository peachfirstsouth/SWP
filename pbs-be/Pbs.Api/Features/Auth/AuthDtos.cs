using System.ComponentModel.DataAnnotations;

namespace Pbs.Api.Features.Auth;

public record SendOtpRequest(
    [Required, Phone, StringLength(20, MinimumLength = 9)] string MobilePhone,
    [Required] string Purpose, // REGISTER | RESET_PASSWORD
    string? TurnstileToken = null);

public record SendOtpResponse(string Message, int CooldownSeconds, string? DevOtp = null);

public record RegisterRequest(
    [Required, StringLength(150, MinimumLength = 2)] string FullName,
    [Required, Phone, StringLength(20, MinimumLength = 9)] string MobilePhone,
    [Required, StringLength(100, MinimumLength = 6)] string Password,
    [Required, StringLength(6, MinimumLength = 6)] string OtpCode);

public record LoginRequest(
    [Required, StringLength(150)] string Identifier,
    [Required, StringLength(100)] string Password);

public record RefreshRequest([Required] string RefreshToken);
public record LogoutRequest([Required] string RefreshToken);

public record ResetPasswordRequest(
    [Required, Phone, StringLength(20, MinimumLength = 9)] string MobilePhone,
    [Required, StringLength(6, MinimumLength = 6)] string OtpCode,
    [Required, StringLength(100, MinimumLength = 6)] string NewPassword);

public record UpdateMeRequest(
    [Required, StringLength(150, MinimumLength = 2)] string FullName,
    [StringLength(500)] string? AvatarUrl = null,
    string? CurrentPassword = null,
    [StringLength(100, MinimumLength = 6)] string? NewPassword = null);

public record UserSummaryDto(
    int UserId,
    string Role,
    int? BranchId,
    string FullName,
    string MobilePhone,
    string? Email,
    string? AvatarUrl);

public record AuthResponseDto(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAt,
    UserSummaryDto User);

public record MeProfileDto(
    int UserId,
    string Role,
    int? BranchId,
    string FullName,
    string MobilePhone,
    string? Email,
    string? AvatarUrl,
    int? ViolationCount90d = null,
    DateTime? BlockedUntilAt = null,
    bool? IsRegularCustomer = null);
