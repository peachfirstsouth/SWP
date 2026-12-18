using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Notifications;

[ApiController]
public sealed class NotificationsController(NotificationsService service) : ControllerBase
{
    // API_ID: CNT-06
    [HttpGet("api/v1/notifications")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<NotificationsListResponse>>> GetNotifications(
        [FromQuery] int limit = 50, CancellationToken ct = default)
        => Ok(ApiResponse<NotificationsListResponse>.Ok(await service.GetMyNotificationsAsync(limit, ct)));

    // API_ID: CNT-07
    [HttpPatch("api/v1/notifications/read")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> MarkRead(
        [FromBody] MarkNotificationsReadRequest req, CancellationToken ct)
        => Ok(ApiResponse<object>.Ok(await service.MarkReadAsync(req, ct)));
}
