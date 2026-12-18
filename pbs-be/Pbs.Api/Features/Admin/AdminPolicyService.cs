using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;

namespace Pbs.Api.Features.Admin;

public sealed class AdminPolicyService(AppDbContext db, PolicyService policyService)
{
    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-024
    public async Task<List<PolicyItemDto>> GetAllAsync(CancellationToken ct)
    {
        return await db.PolicySettings
            .AsNoTracking()
            .OrderBy(p => p.PolicyKey)
            .Select(p => new PolicyItemDto(p.PolicyKey, p.PolicyValue, p.Description, p.UpdatedAt))
            .ToListAsync(ct);
    }

    // @ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-024
    public async Task<List<PolicyItemDto>> UpdateAsync(int adminUserId, UpdatePoliciesRequest req, CancellationToken ct)
    {
        if (req.Policies is null || req.Policies.Count == 0)
            throw new BusinessException("VALIDATION_ERROR", "Danh sách chính sách cần cập nhật không được rỗng.");

        foreach (var item in req.Policies)
        {
            if (string.IsNullOrWhiteSpace(item.PolicyKey) || !PolicyService.StandardKeys.Contains(item.PolicyKey.Trim()))
                throw new BusinessException("INVALID_POLICY_KEY", $"Khóa chính sách '{item.PolicyKey}' không nằm trong 27 khóa chuẩn.");
            if (string.IsNullOrWhiteSpace(item.PolicyValue))
                throw new BusinessException("VALIDATION_ERROR", $"Giá trị của '{item.PolicyKey}' không được để trống.");
        }

        var keys = req.Policies.Select(p => p.PolicyKey.Trim()).Distinct().ToList();
        var entities = await db.PolicySettings
            .Where(p => keys.Contains(p.PolicyKey))
            .ToDictionaryAsync(p => p.PolicyKey, ct);

        var now = DateTime.Now;
        foreach (var item in req.Policies)
        {
            var key = item.PolicyKey.Trim();
            if (!entities.TryGetValue(key, out var entity))
                throw new BusinessException("INVALID_POLICY_KEY", $"Không tìm thấy khóa chính sách '{key}'.");
            entity.PolicyValue = item.PolicyValue.Trim();
            entity.UpdatedByUserId = adminUserId;
            entity.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        policyService.Evict();
        return await GetAllAsync(ct);
    }
}
