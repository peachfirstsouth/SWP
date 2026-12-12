namespace Pbs.Api.Features.Admin;

public sealed record AdminCategoryDto(int CategoryId, string Type, string Name, int DisplayOrder, bool IsActive);

public sealed record UpsertCategoryRequest(int? Id, string Type, string Name, int DisplayOrder, bool IsActive);

public sealed record AdminServiceDto(
    int ServiceId,
    int CategoryId,
    string Name,
    string? Description,
    string? ImageUrl,
    int DurationMinutes,
    decimal Price,
    bool HasChemical,
    bool IsActive);

public sealed record UpsertServiceRequest(
    int? Id,
    int CategoryId,
    string Name,
    string? Description,
    string? ImageUrl,
    int DurationMinutes,
    decimal Price,
    bool HasChemical,
    bool IsActive);

public sealed record AdminProductDto(
    int ProductId,
    int CategoryId,
    string Sku,
    string Name,
    string? Description,
    string? ImageUrl,
    decimal UnitPrice,
    decimal CostPrice,
    bool RequiresAge18,
    bool IsPreorderable,
    bool IsActive);

public sealed record UpsertProductRequest(
    int? Id,
    int CategoryId,
    string Sku,
    string Name,
    string? Description,
    string? ImageUrl,
    decimal UnitPrice,
    decimal CostPrice,
    bool RequiresAge18,
    bool IsPreorderable,
    bool IsActive);

public sealed record AdminCancelReasonDto(
    int CancelReasonId,
    string Code,
    string Label,
    string ApplicableTo,
    bool HasViolation,
    bool IsActive);

public sealed record UpsertCancelReasonRequest(
    int? Id,
    string Code,
    string Label,
    string ApplicableTo,
    bool HasViolation,
    bool IsActive);
