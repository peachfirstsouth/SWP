namespace Pbs.Api.Features.Leaves;

// @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-006..REQ-008

public record LeaveRequestDto(
    int LeaveRequestId,
    int BranchId,
    string BranchName,
    int UserId,
    string UserName,
    string UserRole,
    DateOnly StartDate,
    DateOnly EndDate,
    string Reason,
    string Status,
    int? ReviewedByUserId,
    string? ReviewNote,
    DateTime? ReviewedAt,
    DateTime CreatedAt);

public record CreateLeaveRequest(
    DateOnly StartDate,
    DateOnly EndDate,
    string Reason);
