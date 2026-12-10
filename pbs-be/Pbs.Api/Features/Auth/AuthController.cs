using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Auth;

[ApiController]
[Route("api/v1/auth")]
public class AuthController(AuthService authService, CurrentUser currentUser) : ControllerBase
{
    // API_ID: AUTH-01
    [HttpPost("otp/send")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<SendOtpResponse>>> SendOtp([FromBody] SendOtpRequest req, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return Ok(ApiResponse<SendOtpResponse>.Ok(await authService.SendOtpAsync(req, ip, ct)));
    }

    // API_ID: AUTH-02
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthResponseDto>>> Register([FromBody] RegisterRequest req, CancellationToken ct) =>
        Ok(ApiResponse<AuthResponseDto>.Ok(await authService.RegisterAsync(req, ct)));

    // API_ID: AUTH-03
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthResponseDto>>> Login([FromBody] LoginRequest req, CancellationToken ct) =>
        Ok(ApiResponse<AuthResponseDto>.Ok(await authService.LoginAsync(req, ct)));

    // API_ID: AUTH-04
    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthResponseDto>>> Refresh([FromBody] RefreshRequest req, CancellationToken ct) =>
        Ok(ApiResponse<AuthResponseDto>.Ok(await authService.RefreshAsync(req, ct)));

    // API_ID: AUTH-05
    [HttpPost("logout")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> Logout([FromBody] LogoutRequest req, CancellationToken ct)
    {
        await authService.LogoutAsync(currentUser.UserId, req, ct);
        return Ok(ApiResponse<object>.Ok(new { loggedOut = true }));
    }

    // API_ID: AUTH-06
    [HttpPost("password/reset")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<object>>> ResetPassword([FromBody] ResetPasswordRequest req, CancellationToken ct)
    {
        await authService.ResetPasswordAsync(req, ct);
        return Ok(ApiResponse<object>.Ok(new { reset = true }));
    }

    // API_ID: AUTH-07
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<MeProfileDto>>> GetMe(CancellationToken ct) =>
        Ok(ApiResponse<MeProfileDto>.Ok(await authService.GetMeAsync(currentUser.UserId, ct)));

    // API_ID: AUTH-08
    [HttpPut("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<MeProfileDto>>> UpdateMe([FromBody] UpdateMeRequest req, CancellationToken ct) =>
        Ok(ApiResponse<MeProfileDto>.Ok(await authService.UpdateMeAsync(currentUser.UserId, req, ct)));
}
