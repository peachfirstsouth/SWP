using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.PublicCatalog;

[ApiController]
[AllowAnonymous]
public class PublicCatalogController(PublicCatalogService service, CurrentUser currentUser) : ControllerBase
{
    // API_ID: CAT-01
    [HttpGet("api/v1/public/booking-config")]
    public async Task<ActionResult<ApiResponse<BookingConfigDto>>> GetBookingConfig(CancellationToken ct) =>
        Ok(ApiResponse<BookingConfigDto>.Ok(await service.GetBookingConfigAsync(ct)));

    // API_ID: CAT-02
    [HttpGet("api/v1/public/branches")]
    public async Task<ActionResult<ApiResponse<List<PublicBranchDto>>>> GetBranches(CancellationToken ct) =>
        Ok(ApiResponse<List<PublicBranchDto>>.Ok(await service.GetBranchesAsync(ct)));

    // API_ID: CAT-03
    [HttpGet("api/v1/public/services")]
    public async Task<ActionResult<ApiResponse<List<PublicServiceCategoryDto>>>> GetServices(CancellationToken ct) =>
        Ok(ApiResponse<List<PublicServiceCategoryDto>>.Ok(await service.GetServicesAsync(ct)));

    // API_ID: CAT-04
    [HttpGet("api/v1/public/branches/{branchId:int}/barbers")]
    public async Task<ActionResult<ApiResponse<List<PublicBarberDto>>>> GetBranchBarbers(int branchId, CancellationToken ct) =>
        Ok(ApiResponse<List<PublicBarberDto>>.Ok(await service.GetBranchBarbersAsync(branchId, ct)));

    // API_ID: CAT-05
    [HttpGet("api/v1/public/products")]
    public async Task<ActionResult<ApiResponse<List<PublicProductDto>>>> GetProducts(
        [FromQuery] int? categoryId, [FromQuery] int? branchId, [FromQuery] string? q,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var (items, meta) = await service.GetProductsAsync(categoryId, branchId, q, page, pageSize, ct);
        return Ok(ApiResponse<List<PublicProductDto>>.Ok(items, meta));
    }

    // API_ID: CAT-06
    [HttpGet("api/v1/public/products/{productId:int}")]
    public async Task<ActionResult<ApiResponse<PublicProductDto>>> GetProductDetail(int productId, CancellationToken ct) =>
        Ok(ApiResponse<PublicProductDto>.Ok(await service.GetProductDetailAsync(productId, ct)));

    // API_ID: CAT-07
    [HttpGet("api/v1/public/posts")]
    public async Task<ActionResult<ApiResponse<List<PublicBlogPostListItemDto>>>> GetPosts(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
    {
        var (items, meta) = await service.GetPostsAsync(page, pageSize, ct);
        return Ok(ApiResponse<List<PublicBlogPostListItemDto>>.Ok(items, meta));
    }

    // API_ID: CAT-08
    [HttpGet("api/v1/public/posts/{slug}")]
    public async Task<ActionResult<ApiResponse<PublicBlogPostDetailDto>>> GetPostBySlug(string slug, CancellationToken ct) =>
        Ok(ApiResponse<PublicBlogPostDetailDto>.Ok(await service.GetPostBySlugAsync(slug, ct)));

    // API_ID: CAT-09
    [HttpGet("api/v1/cancel-reasons")]
    public async Task<ActionResult<ApiResponse<List<CancelReasonDto>>>> GetCancelReasons(
        [FromQuery] string? applicableTo, [FromQuery] bool includeInactive = false, CancellationToken ct = default)
    {
        var isAdmin = currentUser.IsAuthenticated && currentUser.Role == "ADMIN";
        return Ok(ApiResponse<List<CancelReasonDto>>.Ok(
            await service.GetCancelReasonsAsync(applicableTo, includeInactive, isAdmin, ct)));
    }
}
