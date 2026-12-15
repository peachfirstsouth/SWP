using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Bookings;

[ApiController]
[Route("api/v1/bookings")]
public sealed class BookingsController(BookingService service, GuestCookieHelper guestCookie) : ControllerBase
{
    // API_ID: BOOK-01
    [HttpPost("slots")]
    [AllowAnonymous]
    [EnableRateLimiting("booking-strict")]
    public async Task<ActionResult<ApiResponse<SlotQueryResponse>>> GetSlots([FromBody] SlotQueryRequest req, CancellationToken ct) =>
        Ok(ApiResponse<SlotQueryResponse>.Ok(await service.GetSlotsAsync(req, ct)));

    // API_ID: BOOK-02
    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting("booking-strict")]
    public async Task<ActionResult<ApiResponse<CreateBookingResponse>>> CreateBooking([FromBody] CreateBookingRequest req, CancellationToken ct)
    {
        var cookieToken = guestCookie.ReadCookie(Request);
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var fingerprint = Request.Headers["X-Device-Fingerprint"].FirstOrDefault();

        var (res, newGuestToken) = await service.CreateBookingAsync(req, cookieToken, clientIp, fingerprint, ct);
        if (!string.IsNullOrWhiteSpace(newGuestToken))
            guestCookie.SetCookie(Response, newGuestToken);

        return Ok(ApiResponse<CreateBookingResponse>.Ok(res));
    }

    // API_ID: BOOK-03
    [HttpGet("me")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<CustomerBookingDto>>>> GetMyBookings(
        [FromQuery] int? bookingId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var cookieToken = guestCookie.ReadCookie(Request);
        var (items, total) = await service.GetMyBookingsAsync(cookieToken, bookingId, page, pageSize, ct);
        return Ok(ApiResponse<List<CustomerBookingDto>>.Ok(items, new ApiMeta(Math.Max(1, page), Math.Clamp(pageSize, 1, 50), total)));
    }

    // API_ID: BOOK-04
    [HttpPost("lookup")]
    [AllowAnonymous]
    [EnableRateLimiting("booking-strict")]
    public async Task<ActionResult<ApiResponse<List<CustomerBookingDto>>>> LookupGuestBooking(
        [FromBody] GuestLookupRequest req,
        CancellationToken ct)
    {
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var (bookings, token) = await service.LookupGuestBookingAsync(req, clientIp, ct);
        guestCookie.SetCookie(Response, token);
        return Ok(ApiResponse<List<CustomerBookingDto>>.Ok(bookings));
    }

    // API_ID: BOOK-05
    [HttpPatch("me/{bookingId:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<CustomerBookingDto>>> PatchMyBooking(
        [FromRoute] int bookingId,
        [FromBody] PatchMyBookingRequest req,
        CancellationToken ct)
    {
        var cookieToken = guestCookie.ReadCookie(Request);
        var updated = await service.PatchMyBookingAsync(bookingId, req, cookieToken, ct);
        return Ok(ApiResponse<CustomerBookingDto>.Ok(updated));
    }
}
