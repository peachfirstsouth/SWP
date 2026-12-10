using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Leaves;

[ApiController]
public class LeavesController(LeaveService service) : ControllerBase
{
    // API_ID: HR-07 (my leaves — BARBER / STAFF)
    [HttpGet("/api/v1/leaves")]
    [Authorize(Roles = "BARBER,STAFF")]
    public async Task<ActionResult<ApiResponse<List<LeaveRequestDto>>>> GetMyLeaves(CancellationToken ct) =>
        Ok(ApiResponse<List<LeaveRequestDto>>.Ok(await service.GetMyLeavesAsync(ct)));

    // API_ID: HR-08
    [HttpPost("/api/v1/leaves")]
    [Authorize(Roles = "BARBER,STAFF")]
    public async Task<ActionResult<ApiResponse<LeaveRequestDto>>> CreateLeave(
        [FromBody] CreateLeaveRequest req, CancellationToken ct) =>
        Ok(ApiResponse<LeaveRequestDto>.Ok(await service.CreateLeaveAsync(req, ct)));

    // API_ID: HR-09
    [HttpPost("/api/v1/leaves/{leaveId:int}/withdraw")]
    [Authorize(Roles = "BARBER,STAFF")]
    public async Task<ActionResult<ApiResponse<LeaveRequestDto>>> WithdrawLeave(int leaveId, CancellationToken ct) =>
        Ok(ApiResponse<LeaveRequestDto>.Ok(await service.WithdrawLeaveAsync(leaveId, ct)));
}
