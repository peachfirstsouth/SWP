namespace Pbs.Api.Features.Leaves;

public sealed record LeaveRequestDto(
    int LeaveRequestId,
    int BranchId,
    string BranchName,
    int UserId,
    string FullName,
    string Role,
    DateOnly StartDate,
    DateOnly EndDate,
    string Reason,
    string Status,
    int? ReviewedByUserId,
    string? ReviewNote,
    DateTime? ReviewedAt,
    DateTime CreatedAt);

public sealed record CreateLeaveRequest(DateOnly StartDate, DateOnly EndDate, string Reason);

public sealed record PatchLeaveRequest(string Action, string? Decision = null, string? ReviewNote = null);
