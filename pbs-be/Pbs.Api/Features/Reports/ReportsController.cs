using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Reports;

[ApiController]
[Route("api/v1/reports")]
public sealed class ReportsController(ReportService service) : ControllerBase
{
    // API_ID: RPT-01
    [HttpGet("management")]
    [Authorize(Roles = "BRANCH_MANAGER,ADMIN")]
    public async Task<IActionResult> GetManagement(
        [FromQuery] string? type,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] int? branchId,
        [FromQuery] string? period,
        CancellationToken ct)
    {
        var data = await service.GetManagementReportAsync(type, from, to, branchId, period, ct);
        return Ok(ApiResponse<object>.Ok(data));
    }

    // API_ID: RPT-02
    [HttpGet("barber")]
    [Authorize(Roles = "BARBER")]
    public async Task<IActionResult> GetBarber(
        [FromQuery] string? type,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] string? period,
        CancellationToken ct)
    {
        var data = await service.GetBarberReportAsync(type, from, to, period, ct);
        return Ok(ApiResponse<object>.Ok(data));
    }
}
