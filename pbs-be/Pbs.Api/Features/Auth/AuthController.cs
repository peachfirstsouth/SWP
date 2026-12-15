using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Auth;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(AuthService auth, CurrentUser currentUser) : ControllerBase
{
    // API_ID: AUTH-01
    [HttpPost("otp")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<SendOtpResponse>>> SendOtp([FromBody] SendOtpRequest req, CancellationToken ct)
    {
        var ip = HttpContext.Request.Headers["CF-Connecting-IP"].FirstOrDefault()
                 ?? HttpContext.Connection.RemoteIpAddress?.ToString()
                 ?? "unknown";
        var res = await auth.SendOtpAsync(req, ip, ct);
        return Ok(ApiResponse<SendOtpResponse>.Ok(res));
    }

    // API_ID: AUTH-02
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthTokenResponse>>> Register([FromBody] RegisterRequest req, CancellationToken ct)
    {
        var res = await auth.RegisterAsync(req, ct);
        return Ok(ApiResponse<AuthTokenResponse>.Ok(res));
    }

    // API_ID: AUTH-03
    [HttpPost("token")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<AuthTokenResponse>>> IssueToken([FromBody] TokenRequest req, CancellationToken ct)
    {
        var res = await auth.IssueTokenAsync(req, ct);
        return Ok(ApiResponse<AuthTokenResponse>.Ok(res));
    }

    // API_ID: AUTH-04
    [HttpDelete("token")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> RevokeToken([FromBody] RevokeTokenRequest req, CancellationToken ct)
    {
        await auth.RevokeTokenAsync(currentUser.UserId, req, ct);
        return Ok(ApiResponse<object>.Ok(new { revoked = true }));
    }

    // API_ID: AUTH-05
    [HttpPost("password-reset")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<object>>> ResetPassword([FromBody] PasswordResetRequest req, CancellationToken ct)
    {
        await auth.ResetPasswordAsync(req, ct);
        return Ok(ApiResponse<object>.Ok(new { reset = true }));
    }

    // API_ID: AUTH-06
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserProfileDto>>> GetMe(CancellationToken ct)
    {
        var res = await auth.GetMeAsync(currentUser.UserId, ct);
        return Ok(ApiResponse<UserProfileDto>.Ok(res));
    }

    // API_ID: AUTH-07
    [HttpPatch("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserProfileDto>>> UpdateMe([FromBody] UpdateMeRequest req, CancellationToken ct)
    {
        var res = await auth.UpdateMeAsync(currentUser.UserId, req, ct);
        return Ok(ApiResponse<UserProfileDto>.Ok(res));
    }
}
