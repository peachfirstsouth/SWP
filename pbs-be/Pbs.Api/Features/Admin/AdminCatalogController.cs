using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Admin;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "ADMIN")]
public sealed class AdminCatalogController(AdminCatalogService service) : ControllerBase
{
    // API_ID: ADM-05
    [HttpGet("categories")]
    public async Task<ActionResult<ApiResponse<List<AdminCategoryDto>>>> GetCategories(CancellationToken ct)
        => Ok(ApiResponse<List<AdminCategoryDto>>.Ok(await service.GetCategoriesAsync(ct)));

    // API_ID: ADM-06
    [HttpPut("categories")]
    public async Task<ActionResult<ApiResponse<AdminCategoryDto>>> UpsertCategory([FromBody] UpsertCategoryRequest req, CancellationToken ct)
        => Ok(ApiResponse<AdminCategoryDto>.Ok(await service.UpsertCategoryAsync(req, ct)));

    // API_ID: ADM-07
    [HttpGet("services")]
    public async Task<ActionResult<ApiResponse<List<AdminServiceDto>>>> GetServices(CancellationToken ct)
        => Ok(ApiResponse<List<AdminServiceDto>>.Ok(await service.GetServicesAsync(ct)));

    // API_ID: ADM-08
    [HttpPut("services")]
    public async Task<ActionResult<ApiResponse<AdminServiceDto>>> UpsertService([FromBody] UpsertServiceRequest req, CancellationToken ct)
        => Ok(ApiResponse<AdminServiceDto>.Ok(await service.UpsertServiceAsync(req, ct)));

    // API_ID: ADM-09
    [HttpGet("products")]
    public async Task<ActionResult<ApiResponse<List<AdminProductDto>>>> GetProducts(CancellationToken ct)
        => Ok(ApiResponse<List<AdminProductDto>>.Ok(await service.GetProductsAsync(ct)));

    // API_ID: ADM-10
    [HttpPut("products")]
    public async Task<ActionResult<ApiResponse<AdminProductDto>>> UpsertProduct([FromBody] UpsertProductRequest req, CancellationToken ct)
        => Ok(ApiResponse<AdminProductDto>.Ok(await service.UpsertProductAsync(req, ct)));

    // API_ID: ADM-14
    [HttpPut("cancel-reasons")]
    public async Task<ActionResult<ApiResponse<AdminCancelReasonDto>>> UpsertCancelReason([FromBody] UpsertCancelReasonRequest req, CancellationToken ct)
        => Ok(ApiResponse<AdminCancelReasonDto>.Ok(await service.UpsertCancelReasonAsync(req, ct)));
}
