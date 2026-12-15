using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;

namespace Pbs.Api.Features.Notifications;

public sealed record NotificationDto(
    int NotificationId,
    string Type,
    string Title,
    string Body,
    int? ReferenceId,
    bool IsRead,
    DateTime CreatedAt);

public sealed record NotificationsListResponse(List<NotificationDto> Items, int UnreadCount);

public sealed record MarkNotificationsReadRequest(int? NotificationId = null, bool All = false);

public sealed class NotificationsService(AppDbContext db, CurrentUser currentUser)
{
    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-013
    public async Task<NotificationsListResponse> GetMyNotificationsAsync(int limit, CancellationToken ct)
    {
        var take = Math.Clamp(limit <= 0 ? 50 : limit, 1, 100);
        var uid = currentUser.UserId;

        var unreadCount = await db.Notifications.AsNoTracking()
            .CountAsync(n => n.UserId == uid && !n.IsRead, ct);

        var items = await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == uid)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.NotificationId)
            .Take(take)
            .Select(n => new NotificationDto(n.NotificationId, n.Type, n.Title, n.Body, n.ReferenceId, n.IsRead, n.CreatedAt))
            .ToListAsync(ct);

        return new NotificationsListResponse(items, unreadCount);
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-013
    public async Task<object> MarkReadAsync(MarkNotificationsReadRequest req, CancellationToken ct)
    {
        var uid = currentUser.UserId;
        if (req.All)
        {
            var unread = await db.Notifications.Where(n => n.UserId == uid && !n.IsRead).ToListAsync(ct);
            foreach (var n in unread) n.IsRead = true;
            await db.SaveChangesAsync(ct);
            return new { updatedCount = unread.Count };
        }

        if (!req.NotificationId.HasValue)
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng truyền notificationId hoặc all = true.");

        var item = await db.Notifications.FirstOrDefaultAsync(n => n.NotificationId == req.NotificationId.Value && n.UserId == uid, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy thông báo.", 404);

        if (!item.IsRead)
        {
            item.IsRead = true;
            await db.SaveChangesAsync(ct);
        }
        return new { updatedCount = 1 };
    }
}
