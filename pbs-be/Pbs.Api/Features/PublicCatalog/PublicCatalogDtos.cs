namespace Pbs.Api.Features.PublicCatalog;

public record BookingConfigDto(
    int SlotBaseUnitMinutes,
    int MinBookingLeadMins,
    int MaxAdvanceBookingDays,
    int MaxGroupSize,
    int GuestMaxDurationMinutes,
    int FreeCancelMinutes);

public record PublicBranchClosureDto(int ClosureId, int? BranchId, DateOnly ClosureDate, string Reason);

public record PublicBranchDto(
    int BranchId,
    string Code,
    string Name,
    string Address,
    string Phone,
    string OpenTime,
    string CloseTime,
    List<PublicBranchClosureDto> UpcomingClosures);

public record PublicServiceItemDto(
    int ServiceId,
    int CategoryId,
    string Name,
    string? Description,
    string? ImageUrl,
    int DurationMinutes,
    decimal Price);

public record PublicServiceCategoryDto(
    int CategoryId,
    string Name,
    int DisplayOrder,
    List<PublicServiceItemDto> Services);

public record PublicBarberDto(
    int BarberId,
    string FullName,
    string? AvatarUrl,
    string TierLevel,
    string? Bio,
    List<int> ServiceIds);

public record PublicBranchStockDto(int BranchId, string BranchName, int StockQuantity, bool InStock);

// Intentionally omits CostPrice per SPEC REQ-009..REQ-011
public record PublicProductDto(
    int ProductId,
    int CategoryId,
    string CategoryName,
    string Sku,
    string Name,
    string? Description,
    string? ImageUrl,
    decimal UnitPrice,
    bool InStock,
    int TotalStock,
    List<PublicBranchStockDto> BranchStocks);

public record PublicBlogPostListItemDto(
    int PostId,
    string Slug,
    string Title,
    string? Summary,
    string? ThumbnailUrl,
    string AuthorName,
    DateTime? PublishedAt);

public record PublicBlogPostDetailDto(
    int PostId,
    string Slug,
    string Title,
    string? Summary,
    string Content,
    string? ThumbnailUrl,
    string AuthorName,
    DateTime? PublishedAt);

public record CancelReasonDto(
    int CancelReasonId,
    string Code,
    string Label,
    string ApplicableTo,
    bool HasViolation,
    bool IsActive);
