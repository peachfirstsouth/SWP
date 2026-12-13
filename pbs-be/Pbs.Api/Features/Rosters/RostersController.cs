using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Rosters;

[ApiController]
public sealed class RostersController(RosterService rosterService, ShiftSwapService swapService) : ControllerBase
{
    // API_ID: HR-01
    [HttpGet("api/v1/hr/rosters")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> GetRosters(
        [FromQuery] string? view,
        [FromQuery] int? branchId,
        [FromQuery] int? userId,
        [FromQuery] DateOnly? weekStart,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] string? status,
        CancellationToken ct)
    {
        var v = (view ?? "weekly").Trim().ToLowerInvariant();
        object data = v switch
        {
            "shifts" => await rosterService.GetShiftsAsync(ct),
            "weekly" => await rosterService.GetWeeklyRostersAsync(branchId, weekStart, ct),
            "schedules" => await rosterService.GetSchedulesAsync(branchId, userId, from, to, ct),
            "swaps" => await swapService.GetSwapsAsync(branchId, status, ct),
            _ => throw new BusinessException("VALIDATION_ERROR", "Tham số view không hợp lệ (hỗ trợ shifts|weekly|schedules|swaps).")
        };
        return Ok(ApiResponse<object>.Ok(data));
    }

    // API_ID: HR-02
    [HttpPost("api/v1/hr/rosters")]
    [Authorize(Roles = "BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<WeeklyRosterDto>>> CreateRoster(
        [FromBody] CreateWeeklyRosterRequest req, CancellationToken ct)
        => Ok(ApiResponse<WeeklyRosterDto>.Ok(await rosterService.CreateRosterAsync(req, ct)));

    // API_ID: HR-03
    [HttpPatch("api/v1/hr/rosters/{rosterId:int}")]
    [Authorize(Roles = "BARBER,STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<object>>> PatchRoster(
        int rosterId, [FromBody] PatchRosterRequest req, CancellationToken ct)
        => Ok(ApiResponse<object>.Ok(await rosterService.PatchRosterAsync(rosterId, req, ct)));

    // API_ID: HR-09
    [HttpPatch("api/v1/hr/attendance/{scheduleId:int}")]
    [Authorize(Roles = "BRANCH_MANAGER")]
    public async Task<ActionResult<ApiResponse<object>>> SetAttendance(
        int scheduleId, [FromBody] AttendanceRequest req, CancellationToken ct)
        => Ok(ApiResponse<object>.Ok(await rosterService.SetAttendanceAsync(scheduleId, req.Present, ct)));

    // API_ID: HR-10
    [HttpGet("api/v1/hr/attendance/managers")]
    [Authorize(Roles = "BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<List<ManagerAttendanceDto>>>> GetManagerAttendance(
        [FromQuery] int? branchId, [FromQuery] DateOnly? date, CancellationToken ct)
        => Ok(ApiResponse<List<ManagerAttendanceDto>>.Ok(await rosterService.GetManagerAttendanceAsync(branchId, date, ct)));

    // API_ID: HR-11
    [HttpPatch("api/v1/hr/attendance/managers")]
    [Authorize(Roles = "BRANCH_MANAGER")]
    public async Task<ActionResult<ApiResponse<object>>> SetManagerAttendance(
        [FromBody] ManagerAttendanceRequest req, CancellationToken ct)
        => Ok(ApiResponse<object>.Ok(await rosterService.SetManagerAttendanceAsync(req.Present, ct)));

    // API_ID: HR-07
    [HttpPost("api/v1/hr/shift-swaps")]
    [Authorize(Roles = "BARBER,STAFF")]
    public async Task<ActionResult<ApiResponse<ShiftSwapDto>>> CreateSwap(
        [FromBody] CreateShiftSwapRequest req, CancellationToken ct)
        => Ok(ApiResponse<ShiftSwapDto>.Ok(await swapService.CreateSwapAsync(req, ct)));

    // API_ID: HR-08
    [HttpPatch("api/v1/hr/shift-swaps/{swapId:int}")]
    [Authorize(Roles = "BARBER,STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<object>>> PatchSwap(
        int swapId, [FromBody] PatchShiftSwapRequest req, CancellationToken ct)
        => Ok(ApiResponse<object>.Ok(await swapService.PatchSwapAsync(swapId, req, ct)));
}
