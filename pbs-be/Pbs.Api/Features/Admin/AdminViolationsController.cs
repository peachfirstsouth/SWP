using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Admin;

[ApiController]
[Route("api/v1/admin/violations")]
[Authorize(Roles = "ADMIN")]
public sealed class AdminViolationsController(AdminViolationService service) : ControllerBase
{
    // API_ID: ADM-17
    [HttpGet]
    public async Task<ActionResult<ApiResponse<AdminViolationsResponse>>> GetAll(CancellationToken ct) =>
        Ok(ApiResponse<AdminViolationsResponse>.Ok(await service.GetAllAsync(ct)));

    // API_ID: ADM-18
    [HttpPatch]
    public async Task<ActionResult<ApiResponse<object>>> Patch([FromBody] PatchViolationRequest req, CancellationToken ct) =>
        Ok(ApiResponse<object>.Ok(await service.PatchAsync(req, ct)));

    // API_ID: ADM-19 — báo cáo vi phạm do Staff/BM gửi (REC-08)
    [HttpGet("/api/v1/admin/customer-reports")]
    public async Task<ActionResult<ApiResponse<CustomerReportsResponse>>> GetCustomerReports(
        [FromQuery] string? status,
        [FromQuery] int? branchId,
        CancellationToken ct) =>
        Ok(ApiResponse<CustomerReportsResponse>.Ok(await service.GetCustomerReportsAsync(status, branchId, ct)));

    // API_ID: ADM-20 — duyệt (ghi vi phạm STAFF_REPORT, tùy chọn khóa) hoặc từ chối
    [HttpPatch("/api/v1/admin/customer-reports/{reportId:int}")]
    public async Task<ActionResult<ApiResponse<CustomerReportDto>>> ReviewCustomerReport(
        [FromRoute] int reportId,
        [FromBody] ReviewCustomerReportRequest req,
        CancellationToken ct) =>
        Ok(ApiResponse<CustomerReportDto>.Ok(await service.ReviewCustomerReportAsync(reportId, req, ct)));
}
