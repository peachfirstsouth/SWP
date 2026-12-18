namespace Pbs.Api.Features.Auth;

public sealed record SendOtpRequest(string MobilePhone, string Purpose, string? TurnstileToken);

public sealed record SendOtpResponse(string Message, int ExpiresInSeconds, string? DevOtp = null);

public sealed record RegisterRequest(string FullName, string MobilePhone, string Password, string OtpCode);

public sealed record TokenRequest(string GrantType, string? Identifier, string? Password, string? RefreshToken);

public sealed record RevokeTokenRequest(string RefreshToken);

public sealed record PasswordResetRequest(string MobilePhone, string OtpCode, string NewPassword);

public sealed record UpdateMeRequest(
    string? FullName,
    string? AvatarUrl,
    string? CurrentPassword,
    string? NewPassword,
    string? AllergyTags,
    string? AllergyNote);

public sealed record UserProfileDto(
    int UserId,
    string Role,
    int? BranchId,
    string FullName,
    string MobilePhone,
    string? Email,
    string? AvatarUrl,
    int? ViolationCount90d = null,
    DateTime? BlockedUntilAt = null,
    bool? IsRegularCustomer = null,
    string? AllergyTags = null,
    string? AllergyNote = null);

public sealed record AuthTokenResponse(
    string AccessToken,
    string RefreshToken,
    int ExpiresInSeconds,
    UserProfileDto User);
