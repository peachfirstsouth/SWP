using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Features.Rosters;

public sealed class ShiftSwapService(AppDbContext db, CurrentUser currentUser)
{
    private static readonly TimeSpan MinLunchGap = TimeSpan.FromMinutes(60);
    private static readonly string[] OpenBookingStatuses = ["PENDING_CONFIRMATION", "CONFIRMED", "CHECKED_IN", "IN_PROGRESS"];

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-001
    public async Task<List<ShiftSwapDto>> GetSwapsAsync(int? branchId, string? status, CancellationToken ct)
    {
        if (currentUser.Role is not ("BARBER" or "STAFF" or "BRANCH_MANAGER" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Bạn không có quyền xem yêu cầu đổi ca.", 403);

        var query = db.ShiftSwapRequests.AsNoTracking().AsQueryable();

        if (currentUser.Role is "BARBER" or "STAFF")
        {
            var me = currentUser.UserId;
            query = query.Where(x => x.RequesterUserId == me || x.TargetUserId == me);
        }
        else if (currentUser.Role == "BRANCH_MANAGER")
        {
            var myBranch = currentUser.BranchId
                ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản chưa gán chi nhánh.", 403);
            query = query.Where(x => x.BranchId == myBranch);
        }
        else if (branchId.HasValue)
        {
            query = query.Where(x => x.BranchId == branchId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status.Trim().ToUpperInvariant());

        var swaps = await query.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync(ct);
        if (swaps.Count == 0) return [];

        var userIds = swaps.SelectMany(x => new[] { x.RequesterUserId, x.TargetUserId }).Distinct().ToList();
        var schedIds = swaps
            .SelectMany(x => new[] { x.FromScheduleId, x.ToScheduleId })
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var users = await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.UserId))
            .ToDictionaryAsync(u => u.UserId, ct);

        var scheds = await (
            from ws in db.WorkSchedules.AsNoTracking()
            join s in db.Shifts.AsNoTracking() on ws.ShiftId equals s.ShiftId
            where schedIds.Contains(ws.ScheduleId)
            select new { ws.ScheduleId, ws.WorkDate, ShiftName = s.Name }
        ).ToDictionaryAsync(x => x.ScheduleId, ct);

        return swaps.Select(x =>
        {
            var reqUser = users.GetValueOrDefault(x.RequesterUserId);
            var tgtUser = users.GetValueOrDefault(x.TargetUserId);
            var fromS = x.FromScheduleId.HasValue ? scheds.GetValueOrDefault(x.FromScheduleId.Value) : null;
            var toS = x.ToScheduleId.HasValue ? scheds.GetValueOrDefault(x.ToScheduleId.Value) : null;
            return new ShiftSwapDto(
                x.SwapId, x.BranchId,
                x.RequesterUserId, reqUser?.FullName ?? $"#{x.RequesterUserId}", reqUser?.Role ?? "",
                x.TargetUserId, tgtUser?.FullName ?? $"#{x.TargetUserId}",
                x.FromScheduleId ?? 0, fromS?.WorkDate ?? default, fromS?.ShiftName ?? "(Ca đã gỡ)",
                x.ToScheduleId ?? 0, toS?.WorkDate ?? default, toS?.ShiftName ?? "(Ca đã gỡ)",
                x.Status, x.Reason, x.ReviewedByUserId, x.CreatedAt);
        }).ToList();
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-015
    public async Task<ShiftSwapDto> CreateSwapAsync(CreateShiftSwapRequest req, CancellationToken ct)
    {
        if (currentUser.Role is not ("BARBER" or "STAFF"))
            throw new BusinessException("FORBIDDEN", "Chỉ Thợ cắt hoặc Nhân viên mới được gửi yêu cầu đổi ca.", 403);
        if (string.IsNullOrWhiteSpace(req.Reason))
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng nhập lý do đổi ca.");
        if (req.RequesterScheduleId == req.TargetScheduleId)
            throw new BusinessException("VALIDATION_ERROR", "Không thể đổi cùng một ca làm việc.");

        var fromSched = await db.WorkSchedules.AsNoTracking().FirstOrDefaultAsync(x => x.ScheduleId == req.RequesterScheduleId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy ca làm việc của bạn.", 404);
        var toSched = await db.WorkSchedules.AsNoTracking().FirstOrDefaultAsync(x => x.ScheduleId == req.TargetScheduleId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy ca làm việc của đồng nghiệp.", 404);

        currentUser.EnsureBranchAccess(fromSched.BranchId);
        if (fromSched.BranchId != toSched.BranchId)
            throw new BusinessException("FORBIDDEN_BRANCH", "Chỉ được đổi ca trong cùng chi nhánh.", 403);
        if (fromSched.UserId != currentUser.UserId)
            throw new BusinessException("FORBIDDEN", "Bạn chỉ có thể đổi ca làm việc của chính mình.", 403);
        if (toSched.UserId == currentUser.UserId)
            throw new BusinessException("VALIDATION_ERROR", "Không thể đổi ca với chính mình.");

        if (fromSched.AttendedAt.HasValue || toSched.AttendedAt.HasValue)
            throw new BusinessException("SHIFT_ATTENDED", "Ca đã được điểm danh nên không thể đổi.", 409);

        var today = DateOnly.FromDateTime(DateTime.Now);
        if (fromSched.WorkDate < today || toSched.WorkDate < today)
            throw new BusinessException("VALIDATION_ERROR", "Chỉ được đổi các ca từ hôm nay trở về sau.");

        var rosterIds = new[] { fromSched.RosterId, toSched.RosterId }.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        if (rosterIds.Count > 0)
        {
            var unpublished = await db.WeeklyRosters.AsNoTracking()
                .AnyAsync(r => rosterIds.Contains(r.RosterId) && r.Status != "PUBLISHED", ct);
            if (unpublished)
                throw new BusinessException("ROSTER_LOCKED", "Chỉ được đổi ca thuộc bảng phân ca đã chốt (PUBLISHED).", 409);
        }

        var users = await db.Users.AsNoTracking()
            .Where(u => u.UserId == fromSched.UserId || u.UserId == toSched.UserId)
            .ToDictionaryAsync(u => u.UserId, ct);
        var reqUser = users[fromSched.UserId];
        var tgtUser = users[toSched.UserId];

        if (!tgtUser.IsActive)
            throw new BusinessException("VALIDATION_ERROR", "Đồng nghiệp mục tiêu hiện không hoạt động.");
        if (!string.Equals(reqUser.Role, tgtUser.Role, StringComparison.Ordinal))
            throw new BusinessException("SWAP_ROLE_MISMATCH", "Chỉ được đổi ca giữa nhân sự cùng vai trò (BARBER ↔ BARBER hoặc STAFF ↔ STAFF).");

        var hasPending = await db.ShiftSwapRequests.AsNoTracking().AnyAsync(s =>
            (s.Status == "PENDING_PEER" || s.Status == "PENDING_MANAGER") &&
            (s.FromScheduleId == fromSched.ScheduleId || s.ToScheduleId == fromSched.ScheduleId ||
             s.FromScheduleId == toSched.ScheduleId || s.ToScheduleId == toSched.ScheduleId), ct);
        if (hasPending)
            throw new BusinessException("SWAP_ALREADY_PENDING", "Một trong hai ca đang có yêu cầu đổi ca chờ xử lý.", 409);

        var now = DateTime.Now;
        var swap = new ShiftSwapRequest
        {
            BranchId = fromSched.BranchId,
            RequesterUserId = fromSched.UserId,
            TargetUserId = toSched.UserId,
            FromScheduleId = fromSched.ScheduleId,
            ToScheduleId = toSched.ScheduleId,
            Status = "PENDING_PEER",
            Reason = req.Reason.Trim(),
            CreatedAt = now
        };
        db.ShiftSwapRequests.Add(swap);
        await db.SaveChangesAsync(ct);

        db.Notifications.Add(new Notification
        {
            UserId = toSched.UserId,
            Type = "SHIFT_SWAP_REQUEST",
            Title = "Yêu cầu đổi ca mới",
            Body = $"{reqUser.FullName} muốn đổi ca ngày {fromSched.WorkDate:dd/MM} lấy ca ngày {toSched.WorkDate:dd/MM} của bạn.",
            ReferenceId = swap.SwapId,
            IsRead = false,
            CreatedAt = now
        });
        await db.SaveChangesAsync(ct);

        var shiftNames = await db.Shifts.AsNoTracking()
            .Where(s => s.ShiftId == fromSched.ShiftId || s.ShiftId == toSched.ShiftId)
            .ToDictionaryAsync(s => s.ShiftId, s => s.Name, ct);

        return new ShiftSwapDto(
            swap.SwapId, swap.BranchId,
            swap.RequesterUserId, reqUser.FullName, reqUser.Role,
            swap.TargetUserId, tgtUser.FullName,
            swap.FromScheduleId ?? 0, fromSched.WorkDate, shiftNames.GetValueOrDefault(fromSched.ShiftId, ""),
            swap.ToScheduleId ?? 0, toSched.WorkDate, shiftNames.GetValueOrDefault(toSched.ShiftId, ""),
            swap.Status, swap.Reason, swap.ReviewedByUserId, swap.CreatedAt);
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-016
    public async Task<object> PatchSwapAsync(int swapId, PatchShiftSwapRequest req, CancellationToken ct)
    {
        var action = (req.Action ?? "").Trim().ToUpperInvariant();
        var swap = await db.ShiftSwapRequests.FirstOrDefaultAsync(x => x.SwapId == swapId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy yêu cầu đổi ca.", 404);

        var now = DateTime.Now;
        switch (action)
        {
            case "PEER_ACCEPT":
                if (swap.TargetUserId != currentUser.UserId)
                    throw new BusinessException("FORBIDDEN", "Chỉ đồng nghiệp được đề nghị mới có quyền đồng ý.", 403);
                if (swap.Status != "PENDING_PEER")
                    throw new BusinessException("INVALID_STATUS", "Yêu cầu đổi ca không còn ở trạng thái chờ đồng nghiệp.", 409);

                swap.Status = "PENDING_MANAGER";
                db.Notifications.Add(new Notification
                {
                    UserId = swap.RequesterUserId,
                    Type = "SHIFT_SWAP_PEER_ACCEPTED",
                    Title = "Đồng nghiệp đã đồng ý đổi ca",
                    Body = "Yêu cầu đổi ca của bạn đã chuyển lên Quản lý chi nhánh duyệt.",
                    ReferenceId = swap.SwapId,
                    CreatedAt = now
                });
                var managers = await db.Users.AsNoTracking()
                    .Where(u => u.BranchId == swap.BranchId && u.IsActive && u.Role == "BRANCH_MANAGER")
                    .Select(u => u.UserId).ToListAsync(ct);
                foreach (var bmId in managers)
                {
                    db.Notifications.Add(new Notification
                    {
                        UserId = bmId,
                        Type = "SHIFT_SWAP_PENDING_APPROVAL",
                        Title = "Yêu cầu đổi ca chờ duyệt",
                        Body = $"Có yêu cầu đổi ca #{swap.SwapId} đã được hai nhân sự đồng thuận, chờ phê duyệt.",
                        ReferenceId = swap.SwapId,
                        CreatedAt = now
                    });
                }
                await db.SaveChangesAsync(ct);
                return new { swap.SwapId, swap.Status };

            case "PEER_REJECT":
                if (swap.TargetUserId != currentUser.UserId)
                    throw new BusinessException("FORBIDDEN", "Chỉ đồng nghiệp được đề nghị mới có quyền từ chối.", 403);
                if (swap.Status != "PENDING_PEER")
                    throw new BusinessException("INVALID_STATUS", "Yêu cầu đổi ca không còn ở trạng thái chờ đồng nghiệp.", 409);

                swap.Status = "REJECTED";
                db.Notifications.Add(new Notification
                {
                    UserId = swap.RequesterUserId,
                    Type = "SHIFT_SWAP_REJECTED",
                    Title = "Yêu cầu đổi ca bị từ chối",
                    Body = string.IsNullOrWhiteSpace(req.ReviewNote)
                        ? "Đồng nghiệp đã từ chối yêu cầu đổi ca của bạn."
                        : $"Đồng nghiệp đã từ chối đổi ca: {req.ReviewNote.Trim()}",
                    ReferenceId = swap.SwapId,
                    CreatedAt = now
                });
                await db.SaveChangesAsync(ct);
                return new { swap.SwapId, swap.Status };

            case "CANCEL":
                if (swap.RequesterUserId != currentUser.UserId)
                    throw new BusinessException("FORBIDDEN", "Chỉ người tạo yêu cầu mới có quyền hủy.", 403);
                if (swap.Status is not ("PENDING_PEER" or "PENDING_MANAGER"))
                    throw new BusinessException("INVALID_STATUS", "Không thể hủy yêu cầu đổi ca ở trạng thái hiện tại.", 409);

                swap.Status = "CANCELLED";
                db.Notifications.Add(new Notification
                {
                    UserId = swap.TargetUserId,
                    Type = "SHIFT_SWAP_CANCELLED",
                    Title = "Yêu cầu đổi ca đã hủy",
                    Body = $"Yêu cầu đổi ca #{swap.SwapId} đã được người gửi hủy bỏ.",
                    ReferenceId = swap.SwapId,
                    CreatedAt = now
                });
                await db.SaveChangesAsync(ct);
                return new { swap.SwapId, swap.Status };

            case "MANAGER_REJECT":
                EnsureManagerOfBranch(swap.BranchId);
                if (swap.Status != "PENDING_MANAGER")
                    throw new BusinessException("INVALID_STATUS", "Yêu cầu đổi ca chưa ở trạng thái chờ Quản lý duyệt.", 409);
                if (string.IsNullOrWhiteSpace(req.ReviewNote))
                    throw new BusinessException("REJECT_REASON_REQUIRED", "Vui lòng nhập lý do từ chối yêu cầu đổi ca.");

                swap.Status = "REJECTED";
                swap.ReviewedByUserId = currentUser.UserId;
                foreach (var uid in new[] { swap.RequesterUserId, swap.TargetUserId })
                {
                    db.Notifications.Add(new Notification
                    {
                        UserId = uid,
                        Type = "SHIFT_SWAP_REJECTED",
                        Title = "Quản lý từ chối yêu cầu đổi ca",
                        Body = $"Yêu cầu đổi ca #{swap.SwapId} bị từ chối: {req.ReviewNote.Trim()}",
                        ReferenceId = swap.SwapId,
                        CreatedAt = now
                    });
                }
                await db.SaveChangesAsync(ct);
                return new { swap.SwapId, swap.Status };

            case "MANAGER_APPROVE":
                return await ApproveSwapAsync(swap, ct);

            default:
                throw new BusinessException("VALIDATION_ERROR", "Action đổi ca không hợp lệ.");
        }
    }

    private async Task<object> ApproveSwapAsync(ShiftSwapRequest swap, CancellationToken ct)
    {
        EnsureManagerOfBranch(swap.BranchId);
        if (swap.Status != "PENDING_MANAGER")
            throw new BusinessException("INVALID_STATUS", "Yêu cầu đổi ca chưa ở trạng thái chờ Quản lý duyệt.", 409);

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;

        if (!swap.FromScheduleId.HasValue || !swap.ToScheduleId.HasValue)
            throw new BusinessException("NOT_FOUND", "Ca đổi không còn tồn tại.", 404);
        var fromSched = await db.WorkSchedules.FirstOrDefaultAsync(x => x.ScheduleId == swap.FromScheduleId.Value, ct)
            ?? throw new BusinessException("NOT_FOUND", "Ca nguồn không còn tồn tại.", 404);
        var toSched = await db.WorkSchedules.FirstOrDefaultAsync(x => x.ScheduleId == swap.ToScheduleId.Value, ct)
            ?? throw new BusinessException("NOT_FOUND", "Ca đích không còn tồn tại.", 404);

        if (fromSched.AttendedAt.HasValue || toSched.AttendedAt.HasValue)
            throw new BusinessException("SHIFT_ATTENDED", "Ca đã được điểm danh nên không thể đổi.", 409);

        var shifts = await db.Shifts.AsNoTracking().ToDictionaryAsync(s => s.ShiftId, ct);
        var fromShift = shifts[fromSched.ShiftId];
        var toShift = shifts[toSched.ShiftId];

        // Guard 1 & 2: Shift overlap & lunch break for both users after swap
        await ValidateNoOverlapOrLunchViolationAsync(swap.RequesterUserId, fromSched.ScheduleId, toSched.WorkDate, toShift, shifts, ct);
        await ValidateNoOverlapOrLunchViolationAsync(swap.TargetUserId, toSched.ScheduleId, fromSched.WorkDate, fromShift, shifts, ct);

        // Guard 3: Assigned BarberId bookings in the shifts being given away
        var reqUserRole = await db.Users.AsNoTracking().Where(u => u.UserId == swap.RequesterUserId).Select(u => u.Role).FirstOrDefaultAsync(ct);
        if (reqUserRole == "BARBER")
        {
            await EnsureNoAssignedBookingsAsync(swap.RequesterUserId, fromSched.WorkDate, fromShift, ct);
            await EnsureNoAssignedBookingsAsync(swap.TargetUserId, toSched.WorkDate, toShift, ct);
        }

        // Atomic swap: remove old 2 rows, SaveChanges, insert 2 swapped rows to avoid UNIQUE(UserId, WorkDate, ShiftId) collision
        var fromBranch = fromSched.BranchId;
        var fromRoster = fromSched.RosterId;
        var fromDate = fromSched.WorkDate;
        var fromShiftId = fromSched.ShiftId;
        var toBranch = toSched.BranchId;
        var toRoster = toSched.RosterId;
        var toDate = toSched.WorkDate;
        var toShiftId = toSched.ShiftId;

        db.WorkSchedules.RemoveRange(fromSched, toSched);
        await db.SaveChangesAsync(ct);

        var now = DateTime.Now;
        var newForRequester = new WorkSchedule
        {
            BranchId = toBranch, RosterId = toRoster, UserId = swap.RequesterUserId,
            WorkDate = toDate, ShiftId = toShiftId, CreatedAt = now
        };
        var newForTarget = new WorkSchedule
        {
            BranchId = fromBranch, RosterId = fromRoster, UserId = swap.TargetUserId,
            WorkDate = fromDate, ShiftId = fromShiftId, CreatedAt = now
        };
        db.WorkSchedules.AddRange(newForRequester, newForTarget);

        swap.Status = "APPROVED";
        swap.ReviewedByUserId = currentUser.UserId;

        foreach (var uid in new[] { swap.RequesterUserId, swap.TargetUserId })
        {
            db.Notifications.Add(new Notification
            {
                UserId = uid,
                Type = "SHIFT_SWAP_APPROVED",
                Title = "Yêu cầu đổi ca đã được duyệt",
                Body = $"Đổi ca #{swap.SwapId} giữa ngày {fromDate:dd/MM} và {toDate:dd/MM} đã hoàn tất.",
                ReferenceId = swap.SwapId,
                CreatedAt = now
            });
        }

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        return new { swap.SwapId, swap.Status };
    }

    private async Task ValidateNoOverlapOrLunchViolationAsync(
        int userId, int excludedScheduleId, DateOnly targetDate, Shift incomingShift, Dictionary<int, Shift> shifts, CancellationToken ct)
    {
        var existingOnDay = await db.WorkSchedules.AsNoTracking()
            .Where(w => w.UserId == userId && w.WorkDate == targetDate && w.ScheduleId != excludedScheduleId)
            .ToListAsync(ct);

        var dayShifts = existingOnDay.Select(w => shifts[w.ShiftId]).Append(incomingShift).OrderBy(s => s.StartTime).ToList();
        for (var i = 1; i < dayShifts.Count; i++)
        {
            if (dayShifts[i].ShiftId == dayShifts[i - 1].ShiftId || dayShifts[i].StartTime < dayShifts[i - 1].EndTime)
                throw new BusinessException("SWAP_SHIFT_OVERLAP", "Đổi ca gây trùng hoặc chồng giờ làm việc trong cùng ngày.", 409);
            if (dayShifts[i].StartTime - dayShifts[i - 1].EndTime < MinLunchGap)
                throw new BusinessException("SWAP_LUNCH_BREAK_VIOLATION", "Đổi ca vi phạm khoảng nghỉ trưa tối thiểu 60 phút giữa 2 ca.", 409);
        }
    }

    private async Task EnsureNoAssignedBookingsAsync(int barberId, DateOnly date, Shift shift, CancellationToken ct)
    {
        var shiftStart = date.ToDateTime(shift.StartTime);
        var shiftEnd = date.ToDateTime(shift.EndTime);

        var hasAssigned = await db.Bookings.AsNoTracking().AnyAsync(b =>
            b.BarberId == barberId &&
            OpenBookingStatuses.Contains(b.Status) &&
            b.StartAt < shiftEnd && b.EndAt > shiftStart, ct);

        if (hasAssigned)
            throw new BusinessException("SWAP_BARBER_HAS_ASSIGNED_BOOKINGS",
                "Không thể duyệt đổi ca vì thợ đang có lịch hẹn khách đã chỉ định trong khung giờ ca này.", 409);
    }

    private void EnsureManagerOfBranch(int branchId)
    {
        if (currentUser.Role is not ("BRANCH_MANAGER" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Chỉ Quản lý chi nhánh hoặc Quản trị viên mới được duyệt đổi ca.", 403);
        currentUser.EnsureBranchAccess(branchId);
    }
}
