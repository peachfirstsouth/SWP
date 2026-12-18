using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Hubs;

namespace Pbs.Api.Jobs;

public sealed class MinuteCronWorker(
    IServiceScopeFactory scopeFactory,
    IMemoryCache cache,
    IReceptionNotifier notifier,
    ILogger<MinuteCronWorker> logger) : BackgroundService
{
    // @ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-012
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(60));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunCycleAsync(DateTime.Now, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "MinuteCronWorker cycle failed.");
            }

            if (!await timer.WaitForNextTickAsync(stoppingToken))
                break;
        }
    }

    public async Task<(int UnblockedCount, int AlertsSent)> RunCycleAsync(DateTime now, CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var policies = scope.ServiceProvider.GetRequiredService<PolicyService>();

        // 1. Auto-unblock expired customer lockouts (BlockedUntilAt <= now)
        var expiredCustomers = await db.Customers
            .Where(c => c.BlockedUntilAt != null && c.BlockedUntilAt <= now)
            .ToListAsync(ct);

        foreach (var c in expiredCustomers)
        {
            c.BlockedUntilAt = null;
            c.UpdatedAt = now;
        }
        if (expiredCustomers.Count > 0)
            await db.SaveChangesAsync(ct);

        var confirmExpireMins = await policies.GetIntAsync("GUEST_CONFIRM_EXPIRE_MINUTES", 30, ct);
        var guestGraceMins = await policies.GetIntAsync("NOSHOW_ALERT_MINUTES", 10, ct);
        var customerGraceMins = await policies.GetIntAsync("GRACE_PERIOD_CUSTOMER_MINUTES", 15, ct);

        var alertsSent = 0;

        // 2. Overdue PENDING_CONFIRMATION alerts (> 30m) — NEVER auto-cancel
        var pendingCutoff = now.AddMinutes(-confirmExpireMins);
        var overduePending = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == "PENDING_CONFIRMATION" && b.CreatedAt <= pendingCutoff)
            .Select(b => new { b.BookingId, b.BookingCode, b.BranchId, b.CreatedAt })
            .ToListAsync(ct);

        foreach (var b in overduePending)
        {
            var key = $"cron:alert:PENDING_CONFIRM_OVERDUE:{b.BookingId}";
            if (cache.TryGetValue(key, out _)) continue;
            cache.Set(key, true, TimeSpan.FromMinutes(30));
            await notifier.NotifyReceptionAlertAsync(b.BranchId, new
            {
                alertType = "PENDING_CONFIRM_OVERDUE",
                bookingId = b.BookingId,
                bookingCode = b.BookingCode,
                branchId = b.BranchId,
                message = $"Lịch {b.BookingCode} chờ xác nhận quá {confirmExpireMins} phút."
            }, ct);
            alertsSent++;
        }

        // 3. Overdue Grace Period alerts on CONFIRMED bookings — NEVER auto-cancel or auto-insert violation
        var minGraceCutoff = now.AddMinutes(-Math.Min(guestGraceMins, customerGraceMins));
        var overdueConfirmed = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == "CONFIRMED" && b.StartAt <= minGraceCutoff && b.StartAt >= now.Date)
            .Select(b => new { b.BookingId, b.BookingCode, b.BranchId, b.BookingSource, b.StartAt })
            .ToListAsync(ct);

        foreach (var b in overdueConfirmed)
        {
            var grace = b.BookingSource == "ONLINE_CUSTOMER" ? customerGraceMins : guestGraceMins;
            if (b.StartAt > now.AddMinutes(-grace)) continue;

            var key = $"cron:alert:GRACE_PERIOD_EXCEEDED:{b.BookingId}";
            if (cache.TryGetValue(key, out _)) continue;
            cache.Set(key, true, TimeSpan.FromMinutes(30));
            await notifier.NotifyReceptionAlertAsync(b.BranchId, new
            {
                alertType = "GRACE_PERIOD_EXCEEDED",
                bookingId = b.BookingId,
                bookingCode = b.BookingCode,
                branchId = b.BranchId,
                message = $"Khách lịch {b.BookingCode} trễ quá {grace} phút."
            }, ct);
            alertsSent++;
        }

        return (expiredCustomers.Count, alertsSent);
    }
}
