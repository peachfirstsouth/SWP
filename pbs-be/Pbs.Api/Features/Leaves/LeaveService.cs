using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Features.Leaves;

public sealed class LeaveService(AppDbContext db, CurrentUser currentUser)
{
    private static readonly string[] OpenBookingStatuses = ["PENDING_CONFIRMATION", "CONFIRMED", "CHECKED_IN", "IN_PROGRESS"];

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-006
    public async Task<List<LeaveRequestDto>> GetLeavesAsync(int? branchId, string? status, CancellationToken ct)
    {
        if (currentUser.Role is not ("BARBER" or "STAFF" or "BRANCH_MANAGER" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Bạn không có quyền xem đơn xin nghỉ phép.", 403);

        var query = db.LeaveRequests.AsNoTracking().AsQueryable();

        if (currentUser.Role is "BARBER" or "STAFF")
            query = query.Where(x => x.UserId == currentUser.UserId);
        else if (currentUser.Role == "BRANCH_MANAGER")
        {
            var myBranch = currentUser.BranchId
                ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản chưa gán chi nhánh.", 403);
            query = query.Where(x => x.BranchId == myBranch);
        }
        else if (branchId.HasValue)
            query = query.Where(x => x.BranchId == branchId.Value);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status.Trim().ToUpperInvariant());

        var rows = await query.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync(ct);
        if (rows.Count == 0) return [];

        var userIds = rows.Select(x => x.UserId).Distinct().ToList();
        var branchIds = rows.Select(x => x.BranchId).Distinct().ToList();

        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, ct);
        var branches = await db.Branches.AsNoTracking().Where(b => branchIds.Contains(b.BranchId)).ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);

        return rows.Select(x =>
        {
            var u = users.GetValueOrDefault(x.UserId);
            return new LeaveRequestDto(
                x.LeaveRequestId, x.BranchId, branches.GetValueOrDefault(x.BranchId, ""),
                x.UserId, u?.FullName ?? $"#{x.UserId}", u?.Role ?? "",
                x.StartDate, x.EndDate, x.Reason, x.Status,
                x.ReviewedByUserId, x.ReviewNote, x.ReviewedAt, x.CreatedAt);
        }).ToList();
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-007
    public async Task<LeaveRequestDto> CreateLeaveAsync(CreateLeaveRequest req, CancellationToken ct)
    {
        if (currentUser.Role is not ("BARBER" or "STAFF"))
            throw new BusinessException("FORBIDDEN", "Chỉ Thợ cắt hoặc Nhân viên mới được gửi đơn nghỉ phép.", 403);

        var branchId = currentUser.BranchId
            ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản chưa gán chi nhánh.", 403);

        var today = DateOnly.FromDateTime(DateTime.Now);
        if (req.StartDate < today)
            throw new BusinessException("VALIDATION_ERROR", "Không thể xin nghỉ phép cho ngày trong quá khứ.");
        if (req.StartDate > req.EndDate)
            throw new BusinessException("VALIDATION_ERROR", "Ngày bắt đầu nghỉ phải nhỏ hơn hoặc bằng ngày kết thúc.");
        if (string.IsNullOrWhiteSpace(req.Reason))
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng nhập lý do xin nghỉ phép.");

        var overlap = await db.LeaveRequests.AsNoTracking().AnyAsync(x =>
            x.UserId == currentUser.UserId &&
            (x.Status == "PENDING" || x.Status == "APPROVED") &&
            x.StartDate <= req.EndDate && x.EndDate >= req.StartDate, ct);
        if (overlap)
            throw new BusinessException("LEAVE_DATE_OVERLAP", "Khoảng ngày xin nghỉ trùng với đơn đang chờ duyệt hoặc đã duyệt.", 409);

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

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == currentUser.UserId, ct);
        var branchName = await db.Branches.AsNoTracking().Where(b => b.BranchId == branchId).Select(b => b.Name).FirstOrDefaultAsync(ct) ?? "";

        return new LeaveRequestDto(
            entity.LeaveRequestId, entity.BranchId, branchName,
            entity.UserId, user?.FullName ?? "", user?.Role ?? currentUser.Role,
            entity.StartDate, entity.EndDate, entity.Reason, entity.Status,
            entity.ReviewedByUserId, entity.ReviewNote, entity.ReviewedAt, entity.CreatedAt);
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-008
    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-009
    public async Task<object> PatchLeaveAsync(int leaveId, PatchLeaveRequest req, CancellationToken ct)
    {
        var action = (req.Action ?? "").Trim().ToUpperInvariant();
        return action switch
        {
            "WITHDRAW" => await WithdrawAsync(leaveId, ct),
            "REVIEW" => await ReviewAsync(leaveId, req.Decision, req.ReviewNote, ct),
            _ => throw new BusinessException("VALIDATION_ERROR", "Action không hợp lệ (hỗ trợ WITHDRAW hoặc REVIEW).")
        };
    }

    private async Task<object> WithdrawAsync(int leaveId, CancellationToken ct)
    {
        if (currentUser.Role is not ("BARBER" or "STAFF"))
            throw new BusinessException("FORBIDDEN", "Chỉ người gửi đơn mới được rút đơn nghỉ phép.", 403);

        var leave = await db.LeaveRequests.FirstOrDefaultAsync(x => x.LeaveRequestId == leaveId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy đơn nghỉ phép.", 404);

        if (leave.UserId != currentUser.UserId)
            throw new BusinessException("FORBIDDEN", "Bạn chỉ có thể rút đơn nghỉ phép của chính mình.", 403);
        if (leave.Status != "PENDING")
            throw new BusinessException("INVALID_STATUS", "Chỉ có thể rút đơn đang ở trạng thái Chờ duyệt (PENDING).", 409);

        leave.Status = "WITHDRAWN";
        await db.SaveChangesAsync(ct);
        return new { leave.LeaveRequestId, leave.Status };
    }

    private async Task<object> ReviewAsync(int leaveId, string? decisionRaw, string? reviewNote, CancellationToken ct)
    {
        if (currentUser.Role is not ("BRANCH_MANAGER" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Chỉ Quản lý chi nhánh hoặc Quản trị viên mới được duyệt đơn nghỉ phép.", 403);

        var decision = (decisionRaw ?? "").Trim().ToUpperInvariant();
        if (decision is not ("APPROVED" or "REJECTED"))
            throw new BusinessException("VALIDATION_ERROR", "Quyết định duyệt phải là APPROVED hoặc REJECTED.");
        if (decision == "REJECTED" && string.IsNullOrWhiteSpace(reviewNote))
            throw new BusinessException("REJECT_REASON_REQUIRED", "Vui lòng nhập lý do từ chối đơn nghỉ phép.");

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;

        var leave = await db.LeaveRequests.FirstOrDefaultAsync(x => x.LeaveRequestId == leaveId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy đơn nghỉ phép.", 404);

        currentUser.EnsureBranchAccess(leave.BranchId);
        if (leave.Status != "PENDING")
            throw new BusinessException("INVALID_STATUS", "Đơn nghỉ phép này đã được xử lý trước đó.", 409);

        var now = DateTime.Now;
        if (decision == "APPROVED")
        {
            var requester = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == leave.UserId, ct);
            if (requester?.Role == "BARBER")
                await ValidateBarberLeaveCapacityAsync(leave, ct);

            var schedulesToRemove = await db.WorkSchedules
                .Where(w => w.UserId == leave.UserId && w.WorkDate >= leave.StartDate && w.WorkDate <= leave.EndDate)
                .ToListAsync(ct);
            if (schedulesToRemove.Count > 0)
            {
                var scheduleIds = schedulesToRemove.Select(w => w.ScheduleId).ToList();
                var linkedSwaps = await db.ShiftSwapRequests
                    .Where(s =>
                        (s.FromScheduleId.HasValue && scheduleIds.Contains(s.FromScheduleId.Value)) ||
                        (s.ToScheduleId.HasValue && scheduleIds.Contains(s.ToScheduleId.Value)))
                    .ToListAsync(ct);

                if (linkedSwaps.Any(s => s.Status is "PENDING_PEER" or "PENDING_MANAGER"))
                    throw new BusinessException("LEAVE_SWAP_PENDING",
                        "Nhân sự đang có đơn đổi ca chờ xử lý trong khoảng ngày nghỉ. Vui lòng hủy hoặc từ chối đơn đổi ca trước khi duyệt nghỉ.", 409);

                if (linkedSwaps.Count > 0)
                {
                    foreach (var s in linkedSwaps)
                    {
                        if (s.FromScheduleId.HasValue && scheduleIds.Contains(s.FromScheduleId.Value))
                            s.FromScheduleId = null;
                        if (s.ToScheduleId.HasValue && scheduleIds.Contains(s.ToScheduleId.Value))
                            s.ToScheduleId = null;
                    }
                    await db.SaveChangesAsync(ct);
                }

                db.WorkSchedules.RemoveRange(schedulesToRemove);
            }

            leave.Status = "APPROVED";
            leave.ReviewedByUserId = currentUser.UserId;
            leave.ReviewedAt = now;
            leave.ReviewNote = string.IsNullOrWhiteSpace(reviewNote) ? null : reviewNote.Trim();

            db.Notifications.Add(new Notification
            {
                UserId = leave.UserId,
                Type = "LEAVE_APPROVED",
                Title = "Đơn nghỉ phép đã được duyệt",
                Body = $"Đơn nghỉ từ {leave.StartDate:dd/MM} đến {leave.EndDate:dd/MM} đã được phê duyệt.",
                ReferenceId = leave.LeaveRequestId,
                CreatedAt = now
            });
        }
        else
        {
            leave.Status = "REJECTED";
            leave.ReviewedByUserId = currentUser.UserId;
            leave.ReviewedAt = now;
            leave.ReviewNote = reviewNote!.Trim();

            db.Notifications.Add(new Notification
            {
                UserId = leave.UserId,
                Type = "LEAVE_REJECTED",
                Title = "Đơn nghỉ phép bị từ chối",
                Body = $"Đơn nghỉ từ {leave.StartDate:dd/MM} đến {leave.EndDate:dd/MM} bị từ chối: {leave.ReviewNote}",
                ReferenceId = leave.LeaveRequestId,
                CreatedAt = now
            });
        }

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        return new { leave.LeaveRequestId, leave.Status, leave.ReviewNote };
    }

    private async Task ValidateBarberLeaveCapacityAsync(LeaveRequest leave, CancellationToken ct)
    {
        var rangeStart = leave.StartDate.ToDateTime(TimeOnly.MinValue);
        var rangeEnd = leave.EndDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

        // 1. Assigned open bookings for this barber
        var hasAssigned = await db.Bookings.AsNoTracking().AnyAsync(b =>
            b.BarberId == leave.UserId &&
            OpenBookingStatuses.Contains(b.Status) &&
            b.StartAt >= rangeStart && b.StartAt < rangeEnd, ct);

        if (hasAssigned)
            throw new BusinessException("LEAVE_BARBER_HAS_ASSIGNED_BOOKINGS",
                "Không thể duyệt nghỉ vì thợ đang có lịch hẹn khách chỉ định trong khoảng ngày nghỉ. Hãy điều chuyển thợ trước.", 409);

        // 2. Branch capacity guard per day
        var branchBookings = await db.Bookings.AsNoTracking()
            .Where(b => b.BranchId == leave.BranchId && OpenBookingStatuses.Contains(b.Status) &&
                        b.StartAt >= rangeStart && b.StartAt < rangeEnd)
            .Select(b => new { b.StartAt, b.EndAt })
            .ToListAsync(ct);

        if (branchBookings.Count == 0) return;

        var activeBranchBarberIds = (await (
            from b in db.Barbers.AsNoTracking()
            join u in db.Users.AsNoTracking() on b.BarberId equals u.UserId
            where u.BranchId == leave.BranchId && u.IsActive && b.IsWorking
            select b.BarberId
        ).ToListAsync(ct)).ToHashSet();

        var shifts = await db.Shifts.AsNoTracking().ToDictionaryAsync(s => s.ShiftId, ct);
        var schedulesInRange = await db.WorkSchedules.AsNoTracking()
            .Where(w => w.BranchId == leave.BranchId && w.WorkDate >= leave.StartDate && w.WorkDate <= leave.EndDate &&
                        activeBranchBarberIds.Contains(w.UserId))
            .ToListAsync(ct);

        var approvedLeaves = await db.LeaveRequests.AsNoTracking()
            .Where(l => l.BranchId == leave.BranchId && l.Status == "APPROVED" &&
                        l.StartDate <= leave.EndDate && l.EndDate >= leave.StartDate)
            .Select(l => new { l.UserId, l.StartDate, l.EndDate })
            .ToListAsync(ct);

        for (var day = leave.StartDate; day <= leave.EndDate; day = day.AddDays(1))
        {
            var dayStart = day.ToDateTime(TimeOnly.MinValue);
            var dayEnd = day.AddDays(1).ToDateTime(TimeOnly.MinValue);
            var dayBookings = branchBookings.Where(b => b.StartAt >= dayStart && b.StartAt < dayEnd).ToList();
            if (dayBookings.Count == 0) continue;

            var daySchedules = schedulesInRange.Where(w => w.WorkDate == day).ToList();
            var hasPublishedDay = daySchedules.Count > 0;
            var onLeaveToday = approvedLeaves
                .Where(l => l.StartDate <= day && l.EndDate >= day)
                .Select(l => l.UserId)
                .ToHashSet();

            foreach (var bk in dayBookings)
            {
                var concurrent = dayBookings.Count(o => o.StartAt <= bk.StartAt && o.EndAt > bk.StartAt);
                int remainingBarbers;
                if (hasPublishedDay)
                {
                    remainingBarbers = daySchedules
                        .Where(w => w.UserId != leave.UserId && shifts.TryGetValue(w.ShiftId, out var sh) &&
                                    day.ToDateTime(sh.StartTime) <= bk.StartAt && day.ToDateTime(sh.EndTime) >= bk.EndAt)
                        .Select(w => w.UserId)
                        .Distinct()
                        .Count();
                }
                else
                {
                    remainingBarbers = activeBranchBarberIds.Count(id => id != leave.UserId && !onLeaveToday.Contains(id));
                }

                if (remainingBarbers < concurrent)
                    throw new BusinessException("LEAVE_CAPACITY_CONFLICT",
                        $"Không thể duyệt nghỉ: ngày {day:dd/MM/yyyy} lúc {bk.StartAt:HH:mm} chỉ còn {remainingBarbers} thợ cho {concurrent} lịch hẹn mở.", 409);
            }
        }
    }
}
