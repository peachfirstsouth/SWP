namespace Pbs.Api.Features.PublicCatalog;

public sealed record PublicClosureDto(
    int ClosureId,
    int? BranchId,
    DateOnly ClosureDate,
    DateOnly ClosureEndDate,
    string Reason);

public sealed record PublicBranchDto(
    int BranchId,
    string Code,
    string Name,
    string Address,
    string Phone,
    string OpenTime,
    string CloseTime,
    List<PublicClosureDto> UpcomingClosures);

public sealed record PublicCategoryDto(int CategoryId, string Type, string Name, int DisplayOrder);

public sealed record PublicServiceDto(
    int ServiceId,
    int CategoryId,
    string Name,
    string? Description,
    string? ImageUrl,
    int DurationMinutes,
    decimal Price,
    bool HasChemical);

public sealed record PublicCancelReasonDto(
    int CancelReasonId,
    string Code,
    string Label,
    string ApplicableTo,
    bool HasViolation,
    bool IsActive);

public sealed record PublicBootstrapDto(
    Dictionary<string, string> BookingConfig,
    List<PublicBranchDto> Branches,
    List<PublicCategoryDto> Categories,
    List<PublicServiceDto> Services,
    List<PublicCancelReasonDto> CancelReasons);

public sealed record PublicBarberDto(
    int BarberId,
    string FullName,
    string? AvatarUrl,
    string TierLevel,
    string? Bio,
    List<int> ServiceIds);

public sealed record BranchStockDto(int BranchId, string BranchName, int StockQuantity);

public sealed record PublicProductDto(
    int ProductId,
    int CategoryId,
    string CategoryName,
    string Sku,
    string Name,
    string? Description,
    string? ImageUrl,
    decimal UnitPrice,
    bool RequiresAge18,
    bool IsPreorderable,
    bool InStock,
    int TotalStockQuantity,
    List<BranchStockDto> BranchStocks,
    int SoldCount = 0);

public sealed record PublicPostSummaryDto(
    int PostId,
    string Slug,
    string Title,
    string? Summary,
    string? ThumbnailUrl,
    DateTime? PublishedAt);

public sealed record PublicPostDetailDto(
    int PostId,
    string Slug,
    string Title,
    string? Summary,
    string Content,
    string? ThumbnailUrl,
    DateTime? PublishedAt);
