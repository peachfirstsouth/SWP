using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Leaves;

[ApiController]
public sealed class LeavesController(LeaveService service) : ControllerBase
{
    // API_ID: HR-04
    [HttpGet("api/v1/hr/leaves")]
    [Authorize(Roles = "BARBER,STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<List<LeaveRequestDto>>>> GetLeaves(
        [FromQuery] int? branchId, [FromQuery] string? status, CancellationToken ct)
        => Ok(ApiResponse<List<LeaveRequestDto>>.Ok(await service.GetLeavesAsync(branchId, status, ct)));

    // API_ID: HR-05
    [HttpPost("api/v1/hr/leaves")]
    [Authorize(Roles = "BARBER,STAFF")]
    public async Task<ActionResult<ApiResponse<LeaveRequestDto>>> CreateLeave(
        [FromBody] CreateLeaveRequest req, CancellationToken ct)
        => Ok(ApiResponse<LeaveRequestDto>.Ok(await service.CreateLeaveAsync(req, ct)));

    // API_ID: HR-06
    [HttpPatch("api/v1/hr/leaves/{leaveId:int}")]
    [Authorize(Roles = "BARBER,STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<object>>> PatchLeave(
        int leaveId, [FromBody] PatchLeaveRequest req, CancellationToken ct)
        => Ok(ApiResponse<object>.Ok(await service.PatchLeaveAsync(leaveId, req, ct)));
}
