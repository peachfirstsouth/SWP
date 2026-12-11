using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Data;

namespace Pbs.Api.Common;

public sealed class PolicyService(AppDbContext db, IMemoryCache cache)
{
    public static readonly IReadOnlySet<string> StandardKeys = new HashSet<string>(StringComparer.Ordinal)
    {
        "SLOT_BASE_UNIT_MINUTES", "MIN_SLOT_GAP_MINUTES", "MIN_BOOKING_LEAD_MINS",
        "MAX_ADVANCE_BOOKING_DAYS", "MAX_GROUP_SIZE",
        "GUEST_CONFIRM_EXPIRE_MINUTES", "REQUIRE_CONFIRM_FOR_CUSTOMERS",
        "MAX_RESCHEDULES_PER_BOOKING", "FREE_CANCEL_MINUTES",
        "NOSHOW_ALERT_MINUTES", "GRACE_PERIOD_CUSTOMER_MINUTES", "VIOLATION_WINDOW_DAYS",
        "BLOCK_VIOLATION_THRESHOLD", "BLOCK_DURATION_DAYS", "BARBER_COMMISSION_PERCENT",
        "MAX_DISCOUNT_PERCENT", "MAX_DISCOUNT_AMOUNT", "LOW_STOCK_THRESHOLD",
        "BARBER_MONTHLY_KPI_BOOKINGS", "MAX_COCKTAILS_PER_GUEST",
        "MAX_LOUNGE_ITEMS_PER_BOOKING"
    };

    public async Task<Dictionary<string, string>> GetAllAsync(CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKeys.Policies, out Dictionary<string, string>? cached) && cached is not null)
            return cached;

        var map = await db.PolicySettings
            .AsNoTracking()
            .ToDictionaryAsync(p => p.PolicyKey, p => p.PolicyValue, StringComparer.Ordinal, ct);

        cache.Set(CacheKeys.Policies, map, TimeSpan.FromMinutes(10));
        return map;
    }

    public async Task<int> GetIntAsync(string key, int fallback, CancellationToken ct = default)
    {
        var map = await GetAllAsync(ct);
        return map.TryGetValue(key, out var val) && int.TryParse(val, out var parsed) ? parsed : fallback;
    }

    public async Task<decimal> GetDecimalAsync(string key, decimal fallback, CancellationToken ct = default)
    {
        var map = await GetAllAsync(ct);
        return map.TryGetValue(key, out var val) && decimal.TryParse(val, out var parsed) ? parsed : fallback;
    }

    public async Task<bool> GetBoolAsync(string key, bool fallback, CancellationToken ct = default)
    {
        var map = await GetAllAsync(ct);
        return map.TryGetValue(key, out var val) && bool.TryParse(val, out var parsed) ? parsed : fallback;
    }

    public void Evict()
    {
        cache.Remove(CacheKeys.Policies);
        cache.Remove(CacheKeys.PublicBootstrap);
    }
}
