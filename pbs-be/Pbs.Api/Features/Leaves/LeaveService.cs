using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Features.Leaves;

// @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-006..REQ-008
public class LeaveService(AppDbContext db, CurrentUser currentUser)
{
    // API_ID: HR-07 (my leaves — BARBER / STAFF)
    public async Task<List<LeaveRequestDto>> GetMyLeavesAsync(CancellationToken ct = default)
    {
        var rows = await db.LeaveRequests.AsNoTracking()
            .Where(l => l.UserId == currentUser.UserId)
            .OrderByDescending(l => l.CreatedAt)
            .Take(100)
            .ToListAsync(ct);
        return await MapDtosAsync(rows, ct);
    }

    // API_ID: HR-08
    public async Task<LeaveRequestDto> CreateLeaveAsync(CreateLeaveRequest req, CancellationToken ct = default)
    {
        var branchId = currentUser.BranchId ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản chưa được gán chi nhánh.", 403);
        if (req.EndDate < req.StartDate)
            throw new BusinessException("VALIDATION_ERROR", "Ngày kết thúc nghỉ phải lớn hơn hoặc bằng ngày bắt đầu.", 400);
        if (string.IsNullOrWhiteSpace(req.Reason))
            throw new BusinessException("VALIDATION_ERROR", "Bắt buộc nhập lý do xin nghỉ phép.", 400);

        var overlap = await db.LeaveRequests.AsNoTracking()
            .AnyAsync(l => l.UserId == currentUser.UserId
                           && (l.Status == "PENDING" || l.Status == "APPROVED")
                           && l.StartDate <= req.EndDate && l.EndDate >= req.StartDate, ct);
        if (overlap)
            throw new BusinessException("LEAVE_DATE_OVERLAP", "Bạn đã có đơn xin nghỉ trùng khoảng ngày này.", 409);

        var entity = new LeaveRequest
        {
            BranchId = branchId,
            UserId = currentUser.UserId,
            StartDate = req.StartDate,
            EndDate = req.EndDate,
            Reason = req.Reason.Trim(),
            Status = "PENDING",
            CreatedAt = DateTime.Now
        };
        db.LeaveRequests.Add(entity);
        await db.SaveChangesAsync(ct);

        return (await MapDtosAsync([entity], ct))[0];
    }

    // API_ID: HR-09
    public async Task<LeaveRequestDto> WithdrawLeaveAsync(int leaveId, CancellationToken ct = default)
    {
        var leave = await db.LeaveRequests.FirstOrDefaultAsync(l => l.LeaveRequestId == leaveId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy đơn xin nghỉ phép.", 404);
        if (leave.UserId != currentUser.UserId)
            throw new BusinessException("FORBIDDEN", "Bạn chỉ được rút đơn xin nghỉ của chính mình.", 403);
        if (leave.Status != "PENDING")
            throw new BusinessException("INVALID_STATUS", "Chỉ có thể rút đơn khi đang ở trạng thái PENDING.", 409);

        leave.Status = "WITHDRAWN";
        await db.SaveChangesAsync(ct);
        return (await MapDtosAsync([leave], ct))[0];
    }

    private async Task<List<LeaveRequestDto>> MapDtosAsync(List<LeaveRequest> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var branchIds = rows.Select(r => r.BranchId).Distinct().ToList();
        var userIds = rows.Select(r => r.UserId).Distinct().ToList();

        var branches = await db.Branches.AsNoTracking().Where(b => branchIds.Contains(b.BranchId)).ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);
        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => (u.FullName, u.Role), ct);

        return rows.Select(l =>
        {
            var u = users.GetValueOrDefault(l.UserId, ("", ""));
            return new LeaveRequestDto(
                l.LeaveRequestId, l.BranchId, branches.GetValueOrDefault(l.BranchId, ""),
                l.UserId, u.Item1, u.Item2, l.StartDate, l.EndDate, l.Reason,
                l.Status, l.ReviewedByUserId, l.ReviewNote, l.ReviewedAt, l.CreatedAt);
        }).ToList();
    }
}
