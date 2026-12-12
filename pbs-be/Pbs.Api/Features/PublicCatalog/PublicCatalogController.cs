using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pbs.Api.Common;

namespace Pbs.Api.Features.PublicCatalog;

[ApiController]
[Route("api/v1/public")]
[AllowAnonymous]
[EnableRateLimiting("public")]
public sealed class PublicCatalogController(PublicCatalogService service, CurrentUser currentUser) : ControllerBase
{
    // API_ID: CAT-01
    [HttpGet("bootstrap")]
    public async Task<ActionResult<ApiResponse<PublicBootstrapDto>>> GetBootstrap(
        [FromQuery] bool includeInactiveCancelReasons = false, CancellationToken ct = default)
    {
        var allowInactive = includeInactiveCancelReasons && currentUser.IsAuthenticated && currentUser.Role == "ADMIN";
        var dto = await service.GetBootstrapAsync(allowInactive, ct);
        if (!allowInactive) Response.Headers.CacheControl = "public, max-age=60";
        return Ok(ApiResponse<PublicBootstrapDto>.Ok(dto));
    }

    // API_ID: CAT-02
    [HttpGet("branches/{branchId:int}/barbers")]
    public async Task<ActionResult<ApiResponse<List<PublicBarberDto>>>> GetBranchBarbers(int branchId, CancellationToken ct)
    {
        var items = await service.GetBranchBarbersAsync(branchId, ct);
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(ApiResponse<List<PublicBarberDto>>.Ok(items));
    }

    // API_ID: CAT-03
    [HttpGet("products")]
    public async Task<ActionResult<ApiResponse<List<PublicProductDto>>>> GetProducts(
        [FromQuery] int? categoryId,
        [FromQuery] int? branchId,
        [FromQuery] string? q,
        [FromQuery] bool? preorderable,
        [FromQuery] string? sort = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 8,
        CancellationToken ct = default)
    {
        var (items, total) = await service.GetProductsAsync(categoryId, branchId, q, preorderable, sort, page, pageSize, ct);
        return Ok(ApiResponse<List<PublicProductDto>>.Ok(items, new ApiMeta(page, pageSize, total)));
    }

    // API_ID: CAT-04
    [HttpGet("products/{productId:int}")]
    public async Task<ActionResult<ApiResponse<PublicProductDto>>> GetProductDetail(int productId, CancellationToken ct)
    {
        var item = await service.GetProductDetailAsync(productId, ct);
        return Ok(ApiResponse<PublicProductDto>.Ok(item));
    }

    // API_ID: CAT-05
    [HttpGet("posts")]
    public async Task<ActionResult<ApiResponse<List<PublicPostSummaryDto>>>> GetPosts(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
    {
        var (items, total) = await service.GetPostsAsync(page, pageSize, ct);
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(ApiResponse<List<PublicPostSummaryDto>>.Ok(items, new ApiMeta(page, pageSize, total)));
    }

    // API_ID: CAT-06
    [HttpGet("posts/{slug}")]
    public async Task<ActionResult<ApiResponse<PublicPostDetailDto>>> GetPostBySlug(string slug, CancellationToken ct)
    {
        var item = await service.GetPostBySlugAsync(slug, ct);
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(ApiResponse<PublicPostDetailDto>.Ok(item));
    }
}
