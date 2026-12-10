using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Data;

namespace Pbs.Api.Common;

// @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-006
public class PolicyService(AppDbContext db, IMemoryCache cache)
{
    private const string CacheKey = "pbs:policy_settings";

    public async Task<Dictionary<string, string>> GetAllMapAsync(CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey, out Dictionary<string, string>? map) && map is not null)
            return map;

        map = await db.PolicySettings.AsNoTracking()
            .ToDictionaryAsync(p => p.PolicyKey, p => p.PolicyValue, ct);
        cache.Set(CacheKey, map, TimeSpan.FromMinutes(15));
        return map;
    }

    public async Task<int> GetIntAsync(string key, int fallback, CancellationToken ct = default)
    {
        var map = await GetAllMapAsync(ct);
        return map.TryGetValue(key, out var raw) && int.TryParse(raw, out var val) ? val : fallback;
    }

    public async Task<bool> GetBoolAsync(string key, bool fallback, CancellationToken ct = default)
    {
        var map = await GetAllMapAsync(ct);
        return map.TryGetValue(key, out var raw) && bool.TryParse(raw, out var val) ? val : fallback;
    }

    public void Invalidate() => cache.Remove(CacheKey);
}
