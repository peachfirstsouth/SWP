using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Admin;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "ADMIN")]
public sealed class AdminBranchesController(AdminBranchService service, CurrentUser currentUser) : ControllerBase
{
    // API_ID: ADM-01
    [HttpGet("branches")]
    public async Task<ActionResult<ApiResponse<AdminBranchesResultDto>>> GetBranches(
        [FromQuery] bool includeClosures = false, CancellationToken ct = default)
    {
        var res = await service.GetBranchesAsync(includeClosures, ct);
        return Ok(ApiResponse<AdminBranchesResultDto>.Ok(res));
    }

    // API_ID: ADM-02
    [HttpPut("branches")]
    public async Task<ActionResult<ApiResponse<AdminBranchDto>>> UpsertBranch([FromBody] UpsertBranchRequest req, CancellationToken ct)
    {
        var res = await service.UpsertBranchAsync(req, ct);
        return Ok(ApiResponse<AdminBranchDto>.Ok(res));
    }

    // API_ID: ADM-03
    [HttpPost("branch-closures")]
    public async Task<ActionResult<ApiResponse<AdminClosureDto>>> CreateClosure([FromBody] CreateClosureRequest req, CancellationToken ct)
    {
        var res = await service.CreateClosureAsync(currentUser.UserId, req, ct);
        return Ok(ApiResponse<AdminClosureDto>.Ok(res));
    }

    // API_ID: ADM-04
    [HttpDelete("branch-closures/{closureId:int}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteClosure(int closureId, CancellationToken ct)
    {
        await service.DeleteClosureAsync(closureId, ct);
        return Ok(ApiResponse<object>.Ok(new { deleted = true }));
    }
}
