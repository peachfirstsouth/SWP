namespace Pbs.Api.Features.Rosters;

public sealed record RosterShiftDto(int ShiftId, string Name, string StartTime, string EndTime, bool IsActive);

public sealed record RosterRequirementDto(
    int RequirementId,
    DateOnly WorkDate,
    int ShiftId,
    int RequiredBarbers,
    int RequiredStaff);

public sealed record ShiftRegistrationDto(
    int RegistrationId,
    int UserId,
    string FullName,
    string Role,
    DateOnly WorkDate,
    int ShiftId);

public sealed record WeeklyRosterDto(
    int RosterId,
    int BranchId,
    string BranchName,
    DateOnly WeekStartDate,
    DateTime RegistrationDeadline,
    int MinShiftsPerStaff,
    string Status,
    int? PublishedByUserId,
    DateTime? PublishedAt,
    List<RosterRequirementDto> Requirements,
    List<ShiftRegistrationDto> Registrations);

public sealed record WorkScheduleDto(
    int ScheduleId,
    int BranchId,
    int? RosterId,
    int UserId,
    string FullName,
    string Role,
    DateOnly WorkDate,
    int ShiftId,
    string ShiftName,
    string StartTime,
    string EndTime,
    DateTime? AttendedAt,
    string? AttendedByName);

public sealed record AttendanceRequest(bool Present);

public sealed record ManagerAttendanceRequest(bool Present);

public sealed record ManagerAttendanceDto(
    int UserId,
    string FullName,
    int BranchId,
    string BranchName,
    DateOnly WorkDate,
    DateTime? AttendedAt,
    string? AttendedByName);

public sealed record ShiftSwapDto(
    int SwapId,
    int BranchId,
    int RequesterUserId,
    string RequesterName,
    string RequesterRole,
    int TargetUserId,
    string TargetName,
    int FromScheduleId,
    DateOnly FromDate,
    string FromShiftName,
    int ToScheduleId,
    DateOnly ToDate,
    string ToShiftName,
    string Status,
    string? Reason,
    int? ReviewedByUserId,
    DateTime CreatedAt);

public sealed record RosterRequirementInput(DateOnly WorkDate, int ShiftId, int RequiredBarbers, int RequiredStaff);

public sealed record CreateWeeklyRosterRequest(
    int? BranchId,
    DateOnly WeekStartDate,
    DateTime RegistrationDeadline,
    int MinShiftsPerStaff,
    List<RosterRequirementInput>? Requirements);

public sealed record RosterShiftItemInput(DateOnly WorkDate, int ShiftId);

public sealed record RosterAssignmentInput(int UserId, DateOnly WorkDate, int ShiftId);

public sealed record PatchRosterRequest(
    string Action,
    List<RosterShiftItemInput>? Items = null,
    List<RosterAssignmentInput>? Assignments = null,
    bool ConfirmUnderMin = false);

public sealed record CreateShiftSwapRequest(int RequesterScheduleId, int TargetScheduleId, string Reason);

public sealed record PatchShiftSwapRequest(string Action, string? ReviewNote = null);
