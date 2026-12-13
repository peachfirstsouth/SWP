using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Admin;

[ApiController]
public sealed class AdminTeamController(AdminTeamService service, CurrentUser currentUser) : ControllerBase
{
    // API_ID: ADM-11
    [HttpPut("api/v1/admin/shifts")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ApiResponse<ShiftDto>>> UpsertShift([FromBody] UpsertShiftRequest req, CancellationToken ct)
        => Ok(ApiResponse<ShiftDto>.Ok(await service.UpsertShiftAsync(req, ct)));

    // API_ID: ADM-12
    [HttpGet("api/v1/admin/users")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ApiResponse<List<AdminUserDto>>>> GetUsers(
        [FromQuery] int? branchId, [FromQuery] string? role, CancellationToken ct)
        => Ok(ApiResponse<List<AdminUserDto>>.Ok(await service.GetUsersAsync(branchId, role, ct)));

    // API_ID: ADM-13
    [HttpPut("api/v1/admin/users")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ApiResponse<AdminUserDto>>> UpsertUser([FromBody] UpsertUserRequest req, CancellationToken ct)
        => Ok(ApiResponse<AdminUserDto>.Ok(await service.UpsertUserAsync(currentUser.UserId, req, ct)));
}
