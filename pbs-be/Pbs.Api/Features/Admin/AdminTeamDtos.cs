namespace Pbs.Api.Features.Admin;

public sealed record ShiftDto(int ShiftId, string Name, string StartTime, string EndTime, bool IsActive);

public sealed record UpsertShiftRequest(int? Id, string Name, string StartTime, string EndTime, bool IsActive);

public sealed record AdminUserDto(
    int UserId,
    string Role,
    int? BranchId,
    string FullName,
    string MobilePhone,
    string? Email,
    string? AvatarUrl,
    bool IsActive,
    string? TierLevel = null,
    string? Bio = null,
    bool? IsWorking = null,
    List<int>? ServiceIds = null);

public sealed record UpsertUserRequest(
    int? Id,
    string Role,
    int? BranchId,
    string FullName,
    string MobilePhone,
    string? Email,
    string? Password,
    string? AvatarUrl,
    bool IsActive,
    string? TierLevel = null,
    string? Bio = null,
    bool? IsWorking = null,
    List<int>? ServiceIds = null);
