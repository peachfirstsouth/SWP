using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Admin;

[ApiController]
[Route("api/v1/admin/policies")]
[Authorize(Roles = "ADMIN")]
public sealed class AdminPoliciesController(AdminPolicyService service, CurrentUser currentUser) : ControllerBase
{
    // API_ID: ADM-15
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<PolicyItemDto>>>> GetAll(CancellationToken ct)
    {
        var items = await service.GetAllAsync(ct);
        return Ok(ApiResponse<List<PolicyItemDto>>.Ok(items));
    }

    // API_ID: ADM-16
    [HttpPut]
    public async Task<ActionResult<ApiResponse<List<PolicyItemDto>>>> Update([FromBody] UpdatePoliciesRequest req, CancellationToken ct)
    {
        var items = await service.UpdateAsync(currentUser.UserId, req, ct);
        return Ok(ApiResponse<List<PolicyItemDto>>.Ok(items));
    }
}
