namespace Pbs.Api.Features.Admin;

public sealed record AdminBranchDto(
    int BranchId,
    string Code,
    string Name,
    string Address,
    string Phone,
    string OpenTime,
    string CloseTime,
    bool IsActive);

public sealed record AdminClosureDto(
    int ClosureId,
    int? BranchId,
    DateOnly ClosureDate,
    DateOnly ClosureEndDate,
    string Reason,
    DateTime CreatedAt);

public sealed record AdminBranchesResultDto(
    List<AdminBranchDto> Branches,
    List<AdminClosureDto>? Closures = null);

public sealed record UpsertBranchRequest(
    int? Id,
    string Code,
    string Name,
    string Address,
    string Phone,
    string OpenTime,
    string CloseTime,
    bool IsActive);

public sealed record CreateClosureRequest(
    int? BranchId,
    DateOnly ClosureDate,
    string Reason,
    DateOnly? ClosureEndDate = null);
