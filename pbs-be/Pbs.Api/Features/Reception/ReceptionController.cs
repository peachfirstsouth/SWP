using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Reception;

[ApiController]
[Route("api/v1/console")]
public sealed class ReceptionController(ReceptionQueryService query, ReceptionService commands) : ControllerBase
{
    // API_ID: REC-01
    [HttpGet("board")]
    [Authorize(Roles = "BARBER,STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<ConsoleBoardResponse>>> GetBoard(
        [FromQuery] DateOnly? date,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int? branchId,
        CancellationToken ct) =>
        Ok(ApiResponse<ConsoleBoardResponse>.Ok(await query.GetBoardAsync(date, fromDate, toDate, branchId, ct)));

    // API_ID: REC-02
    [HttpGet("bookings")]
    [Authorize(Roles = "STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<List<ConsoleBookingCardDto>>>> SearchBookings(
        [FromQuery] int? branchId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] string? status,
        [FromQuery] string? source,
        [FromQuery] string? phone,
        [FromQuery] int? barberId,
        [FromQuery] bool hangingOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var (items, total) = await query.SearchBookingsAsync(branchId, fromDate, toDate, status, phone, barberId, hangingOnly, page, pageSize, ct, source);
        return Ok(ApiResponse<List<ConsoleBookingCardDto>>.Ok(items, new ApiMeta(Math.Max(1, page), Math.Clamp(pageSize, 1, 50), total)));
    }

    // API_ID: REC-03
    [HttpGet("bookings/{bookingId:int}")]
    [Authorize(Roles = "BARBER,STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<ConsoleBookingDetailDto>>> GetDetail([FromRoute] int bookingId, CancellationToken ct) =>
        Ok(ApiResponse<ConsoleBookingDetailDto>.Ok(await query.GetBookingDetailAsync(bookingId, ct)));

    // API_ID: REC-04
    [HttpPost("bookings")]
    [Authorize(Roles = "STAFF")]
    public async Task<ActionResult<ApiResponse<ConsoleBookingCardDto>>> CreateWalkIn([FromBody] WalkInBookingRequest req, CancellationToken ct) =>
        Ok(ApiResponse<ConsoleBookingCardDto>.Ok(await commands.CreateWalkInAsync(req, ct)));

    // API_ID: REC-05
    [HttpPatch("bookings/{bookingId:int}")]
    [Authorize(Roles = "BARBER,STAFF,ADMIN")]
    public async Task<ActionResult<ApiResponse<PatchConsoleBookingResponse>>> PatchBooking(
        [FromRoute] int bookingId,
        [FromBody] PatchConsoleBookingRequest req,
        CancellationToken ct) =>
        Ok(ApiResponse<PatchConsoleBookingResponse>.Ok(await commands.PatchBookingAsync(bookingId, req, ct)));

    // API_ID: REC-06
    [HttpGet("customers")]
    [Authorize(Roles = "STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<List<ConsoleCustomerItemDto>>>> SearchCustomers([FromQuery] string? q, CancellationToken ct) =>
        Ok(ApiResponse<List<ConsoleCustomerItemDto>>.Ok(await query.SearchCustomersAsync(q, ct)));

    // API_ID: REC-07
    [HttpPatch("branch-ops")]
    [Authorize(Roles = "STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<BranchOpsResponse>>> PatchBranchOps([FromBody] BranchOpsRequest req, CancellationToken ct) =>
        Ok(ApiResponse<BranchOpsResponse>.Ok(await commands.PatchBranchOpsAsync(req, ct)));

    // API_ID: REC-08
    [HttpPost("customer-reports")]
    [Authorize(Roles = "STAFF,BRANCH_MANAGER")]
    public async Task<ActionResult<ApiResponse<CreateCustomerReportResponse>>> CreateCustomerReport(
        [FromBody] CreateCustomerReportRequest req,
        CancellationToken ct) =>
        Ok(ApiResponse<CreateCustomerReportResponse>.Ok(await commands.CreateCustomerReportAsync(req, ct)));
}
