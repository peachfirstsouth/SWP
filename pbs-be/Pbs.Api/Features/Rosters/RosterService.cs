using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Features.Rosters;

public sealed class RosterService(AppDbContext db, CurrentUser currentUser)
{
    private static readonly TimeSpan MinLunchGap = TimeSpan.FromMinutes(60);

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-001
    public async Task<List<RosterShiftDto>> GetShiftsAsync(CancellationToken ct)
    {
        var query = db.Shifts.AsNoTracking().AsQueryable();
        if (currentUser.Role != "ADMIN")
            query = query.Where(s => s.IsActive);

        return await query
            .OrderBy(s => s.StartTime).ThenBy(s => s.ShiftId)
            .Select(s => new RosterShiftDto(
                s.ShiftId, s.Name, s.StartTime.ToString("HH:mm"), s.EndTime.ToString("HH:mm"), s.IsActive))
            .ToListAsync(ct);
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-001
    public async Task<List<WeeklyRosterDto>> GetWeeklyRostersAsync(int? branchId, DateOnly? weekStart, CancellationToken ct)
    {
        EnsureStaffOrAbove();
        var effectiveBranchId = ResolveReadBranch(branchId);

        var query = db.WeeklyRosters.AsNoTracking().AsQueryable();
        if (effectiveBranchId.HasValue) query = query.Where(r => r.BranchId == effectiveBranchId.Value);
        if (weekStart.HasValue) query = query.Where(r => r.WeekStartDate == weekStart.Value);

        var rosters = await query
            .OrderByDescending(r => r.WeekStartDate).ThenByDescending(r => r.RosterId)
            .Take(20)
            .ToListAsync(ct);

        if (rosters.Count == 0) return [];

        var rosterIds = rosters.Select(r => r.RosterId).ToList();
        var branchIds = rosters.Select(r => r.BranchId).Distinct().ToList();

        var branches = await db.Branches.AsNoTracking()
            .Where(b => branchIds.Contains(b.BranchId))
            .ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);

        var reqs = await db.RosterRequirements.AsNoTracking()
            .Where(x => rosterIds.Contains(x.RosterId))
            .OrderBy(x => x.WorkDate).ThenBy(x => x.ShiftId)
            .ToListAsync(ct);

        var regs = await (
            from reg in db.ShiftRegistrations.AsNoTracking()
            join u in db.Users.AsNoTracking() on reg.UserId equals u.UserId
            where rosterIds.Contains(reg.RosterId)
            orderby reg.WorkDate, reg.ShiftId, u.FullName
            select new { reg.RosterId, Dto = new ShiftRegistrationDto(reg.RegistrationId, reg.UserId, u.FullName, u.Role, reg.WorkDate, reg.ShiftId) }
        ).ToListAsync(ct);

        var reqLookup = reqs.GroupBy(x => x.RosterId).ToDictionary(
            g => g.Key,
            g => g.Select(x => new RosterRequirementDto(x.RequirementId, x.WorkDate, x.ShiftId, x.RequiredBarbers, x.RequiredStaff)).ToList());
        var regLookup = regs.GroupBy(x => x.RosterId).ToDictionary(g => g.Key, g => g.Select(x => x.Dto).ToList());

        return rosters.Select(r => new WeeklyRosterDto(
            r.RosterId, r.BranchId, branches.GetValueOrDefault(r.BranchId, ""),
            r.WeekStartDate, r.RegistrationDeadline, r.MinShiftsPerStaff, r.Status,
            r.PublishedByUserId, r.PublishedAt,
            reqLookup.GetValueOrDefault(r.RosterId, []),
            regLookup.GetValueOrDefault(r.RosterId, [])
        )).ToList();
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-001
    public async Task<List<WorkScheduleDto>> GetSchedulesAsync(
        int? branchId, int? userId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        EnsureStaffOrAbove();
        var effectiveBranchId = ResolveReadBranch(branchId);

        var query = from ws in db.WorkSchedules.AsNoTracking()
                    join u in db.Users.AsNoTracking() on ws.UserId equals u.UserId
                    join s in db.Shifts.AsNoTracking() on ws.ShiftId equals s.ShiftId
                    select new { ws, u.FullName, u.Role, ShiftName = s.Name, s.StartTime, s.EndTime };

        if (effectiveBranchId.HasValue) query = query.Where(x => x.ws.BranchId == effectiveBranchId.Value);
        if (userId.HasValue) query = query.Where(x => x.ws.UserId == userId.Value);
        if (from.HasValue) query = query.Where(x => x.ws.WorkDate >= from.Value);
        if (to.HasValue) query = query.Where(x => x.ws.WorkDate <= to.Value);

        var rows = await query
            .OrderBy(x => x.ws.WorkDate).ThenBy(x => x.StartTime).ThenBy(x => x.FullName)
            .ToListAsync(ct);

        var markerIds = rows.Where(x => x.ws.AttendedByUserId.HasValue)
            .Select(x => x.ws.AttendedByUserId!.Value).Distinct().ToList();
        var markerNames = markerIds.Count == 0
            ? new Dictionary<int, string>()
            : await db.Users.AsNoTracking()
                .Where(u => markerIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        return rows.Select(x => new WorkScheduleDto(
            x.ws.ScheduleId, x.ws.BranchId, x.ws.RosterId, x.ws.UserId,
            x.FullName, x.Role, x.ws.WorkDate, x.ws.ShiftId, x.ShiftName,
            x.StartTime.ToString("HH:mm"), x.EndTime.ToString("HH:mm"),
            x.ws.AttendedAt,
            x.ws.AttendedByUserId.HasValue ? markerNames.GetValueOrDefault(x.ws.AttendedByUserId.Value) : null)).ToList();
    }

    // Chấm công BM theo ngày: BM tự bấm cho mình; Admin xem toàn chuỗi và bấm hộ/gỡ.
    public async Task<List<ManagerAttendanceDto>> GetManagerAttendanceAsync(int? branchId, DateOnly? date, CancellationToken ct)
    {
        if (currentUser.Role is not ("BRANCH_MANAGER" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Bạn không có quyền xem chấm công Quản lý.", 403);

        var effectiveBranchId = ResolveReadBranch(branchId);
        var today = date ?? DateOnly.FromDateTime(DateTime.Now);

        var managers = db.Users.AsNoTracking().Where(u => u.Role == "BRANCH_MANAGER" && u.IsActive && u.BranchId != null);
        if (effectiveBranchId.HasValue) managers = managers.Where(u => u.BranchId == effectiveBranchId.Value);

        var rows = await (from u in managers
                          join b in db.Branches.AsNoTracking() on u.BranchId equals b.BranchId
                          join a in db.ManagerAttendances.AsNoTracking().Where(x => x.WorkDate == today)
                              on u.UserId equals a.UserId into ag
                          from a in ag.DefaultIfEmpty()
                          orderby b.Name, u.FullName
                          select new { u.UserId, u.FullName, BranchId = b.BranchId, BranchName = b.Name, a })
            .ToListAsync(ct);

        var markerIds = rows.Where(x => x.a != null).Select(x => x.a!.AttendedByUserId).Distinct().ToList();
        var markerNames = markerIds.Count == 0
            ? new Dictionary<int, string>()
            : await db.Users.AsNoTracking().Where(u => markerIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        return rows.Select(x => new ManagerAttendanceDto(
            x.UserId, x.FullName, x.BranchId, x.BranchName, today,
            x.a?.AttendedAt,
            x.a is null ? null : markerNames.GetValueOrDefault(x.a.AttendedByUserId))).ToList();
    }

    public async Task<object> SetManagerAttendanceAsync(bool present, CancellationToken ct)
    {
        if (currentUser.Role != "BRANCH_MANAGER")
            throw new BusinessException("FORBIDDEN", "Chỉ Quản lý chi nhánh mới tự chấm công.", 403);

        var targetId = currentUser.UserId;

        var target = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == targetId && u.Role == "BRANCH_MANAGER" && u.IsActive, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy Quản lý chi nhánh.", 404);
        var branchId = target.BranchId
            ?? throw new BusinessException("VALIDATION_ERROR", "Quản lý chưa được gán chi nhánh.");

        var today = DateOnly.FromDateTime(DateTime.Now);
        var row = await db.ManagerAttendances.FirstOrDefaultAsync(x => x.UserId == targetId && x.WorkDate == today, ct);

        if (present)
        {
            if (row is null)
            {
                db.ManagerAttendances.Add(new ManagerAttendance
                {
                    UserId = targetId,
                    BranchId = branchId,
                    WorkDate = today,
                    AttendedAt = DateTime.Now,
                    AttendedByUserId = currentUser.UserId,
                });
            }
        }
        else if (row is not null)
        {
            db.ManagerAttendances.Remove(row);
        }

        await db.SaveChangesAsync(ct);
        return new { userId = targetId, present };
    }

    // Điểm danh đơn giản: BM/Admin đánh dấu "Đã có mặt" cho ca của hôm nay.
    public async Task<object> SetAttendanceAsync(int scheduleId, bool present, CancellationToken ct)
    {
        if (currentUser.Role != "BRANCH_MANAGER")
            throw new BusinessException("FORBIDDEN", "Chỉ Quản lý chi nhánh mới được điểm danh nhân sự.", 403);

        var ws = await db.WorkSchedules.FirstOrDefaultAsync(x => x.ScheduleId == scheduleId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy ca làm việc.", 404);
        currentUser.EnsureBranchAccess(ws.BranchId);

        var today = DateOnly.FromDateTime(DateTime.Now);
        if (ws.WorkDate != today)
            throw new BusinessException("VALIDATION_ERROR", "Chỉ được điểm danh cho ca của hôm nay.", 409);

        if (present)
        {
            if (ws.AttendedAt is null)
            {
                ws.AttendedAt = DateTime.Now;
                ws.AttendedByUserId = currentUser.UserId;
            }
        }
        else
        {
            ws.AttendedAt = null;
            ws.AttendedByUserId = null;
        }

        await db.SaveChangesAsync(ct);
        return new { scheduleId = ws.ScheduleId, present = ws.AttendedAt.HasValue, attendedAt = ws.AttendedAt };
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-002
    public async Task<WeeklyRosterDto> CreateRosterAsync(CreateWeeklyRosterRequest req, CancellationToken ct)
    {
        if (currentUser.Role is not ("BRANCH_MANAGER" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Chỉ Quản lý chi nhánh hoặc Quản trị viên mới được mở đợt đăng ký ca.", 403);

        var branchId = currentUser.Role == "BRANCH_MANAGER"
            ? currentUser.BranchId ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản chưa gán chi nhánh.", 403)
            : req.BranchId ?? throw new BusinessException("VALIDATION_ERROR", "Vui lòng chọn chi nhánh.");

        if (req.WeekStartDate.DayOfWeek != DayOfWeek.Monday)
            throw new BusinessException("VALIDATION_ERROR", "Ngày bắt đầu tuần (weekStartDate) phải là Thứ Hai.");
        if (req.RegistrationDeadline >= req.WeekStartDate.ToDateTime(TimeOnly.MinValue))
            throw new BusinessException("VALIDATION_ERROR", "Hạn đăng ký phải trước ngày Thứ Hai đầu tuần.");
        if (req.MinShiftsPerStaff < 0)
            throw new BusinessException("VALIDATION_ERROR", "Số ca tối thiểu mỗi nhân sự không được âm.");

        var branch = await db.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.BranchId == branchId && b.IsActive, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy chi nhánh đang hoạt động.", 404);

        var exists = await db.WeeklyRosters.AsNoTracking()
            .AnyAsync(r => r.BranchId == branchId && r.WeekStartDate == req.WeekStartDate, ct);
        if (exists)
            throw new BusinessException("ROSTER_EXISTS", "Tuần này đã có bảng phân ca cho chi nhánh.", 409);

        var weekEnd = req.WeekStartDate.AddDays(6);
        var activeShiftIds = (await db.Shifts.AsNoTracking().Where(s => s.IsActive).Select(s => s.ShiftId).ToListAsync(ct)).ToHashSet();

        var reqItems = req.Requirements ?? [];
        foreach (var item in reqItems)
        {
            if (item.WorkDate < req.WeekStartDate || item.WorkDate > weekEnd)
                throw new BusinessException("VALIDATION_ERROR", "Ngày định biên phải nằm trong tuần của bảng ca.");
            if (!activeShiftIds.Contains(item.ShiftId))
                throw new BusinessException("VALIDATION_ERROR", $"Ca làm việc #{item.ShiftId} không hoạt động.");
            if (item.RequiredBarbers < 0 || item.RequiredStaff < 0)
                throw new BusinessException("VALIDATION_ERROR", "Định biên nhân sự không được âm.");
        }

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;

        var roster = new WeeklyRoster
        {
            BranchId = branchId,
            WeekStartDate = req.WeekStartDate,
            RegistrationDeadline = req.RegistrationDeadline,
            MinShiftsPerStaff = req.MinShiftsPerStaff,
            Status = "OPEN",
            CreatedAt = DateTime.Now
        };
        db.WeeklyRosters.Add(roster);
        await db.SaveChangesAsync(ct);

        var savedReqs = new List<RosterRequirement>();
        foreach (var item in reqItems.DistinctBy(x => (x.WorkDate, x.ShiftId)))
        {
            var rItem = new RosterRequirement
            {
                RosterId = roster.RosterId,
                WorkDate = item.WorkDate,
                ShiftId = item.ShiftId,
                RequiredBarbers = item.RequiredBarbers,
                RequiredStaff = item.RequiredStaff
            };
            db.RosterRequirements.Add(rItem);
            savedReqs.Add(rItem);
        }
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        return new WeeklyRosterDto(
            roster.RosterId, roster.BranchId, branch.Name, roster.WeekStartDate,
            roster.RegistrationDeadline, roster.MinShiftsPerStaff, roster.Status,
            roster.PublishedByUserId, roster.PublishedAt,
            savedReqs.Select(x => new RosterRequirementDto(x.RequirementId, x.WorkDate, x.ShiftId, x.RequiredBarbers, x.RequiredStaff)).ToList(),
            []);
    }

    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-003
    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-004
    // @ears .sdd/features/feat-007-rosters-leaves-blog/SPEC.md#REQ-005
    public async Task<object> PatchRosterAsync(int rosterId, PatchRosterRequest req, CancellationToken ct)
    {
        var action = (req.Action ?? "").Trim().ToUpperInvariant();
        return action switch
        {
            "REGISTER" => await RegisterShiftsAsync(rosterId, req.Items ?? [], ct),
            "PUBLISH" => await PublishRosterAsync(rosterId, req.Assignments ?? [], req.ConfirmUnderMin, ct),
            _ => throw new BusinessException("VALIDATION_ERROR", "Action không hợp lệ (hỗ trợ REGISTER hoặc PUBLISH).")
        };
    }

    private async Task<object> RegisterShiftsAsync(int rosterId, List<RosterShiftItemInput> items, CancellationToken ct)
    {
        if (currentUser.Role is not ("BARBER" or "STAFF"))
            throw new BusinessException("FORBIDDEN", "Chỉ Thợ cắt hoặc Nhân viên mới được đăng ký ca.", 403);

        var roster = await db.WeeklyRosters.FirstOrDefaultAsync(r => r.RosterId == rosterId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy bảng phân ca.", 404);

        currentUser.EnsureBranchAccess(roster.BranchId);
        if (roster.Status != "OPEN")
            throw new BusinessException("ROSTER_LOCKED", "Bảng phân ca đã chốt, không thể đăng ký thêm.", 409);
        if (DateTime.Now > roster.RegistrationDeadline)
            throw new BusinessException("REGISTRATION_DEADLINE_PASSED", "Đã quá hạn đăng ký ca cho tuần này.", 409);

        var weekEnd = roster.WeekStartDate.AddDays(6);
        var closedDates = await GetClosedDatesAsync(roster.BranchId, roster.WeekStartDate, weekEnd, ct);
        var shifts = await db.Shifts.AsNoTracking().Where(s => s.IsActive).ToDictionaryAsync(s => s.ShiftId, ct);

        var dedup = items.DistinctBy(x => (x.WorkDate, x.ShiftId)).ToList();
        foreach (var item in dedup)
        {
            if (item.WorkDate < roster.WeekStartDate || item.WorkDate > weekEnd)
                throw new BusinessException("VALIDATION_ERROR", "Ngày đăng ký phải nằm trong tuần của bảng ca.");
            if (closedDates.Contains(item.WorkDate))
                throw new BusinessException("BRANCH_CLOSED", $"Ngày {item.WorkDate:dd/MM/yyyy} chi nhánh nghỉ lễ.");
            if (!shifts.ContainsKey(item.ShiftId))
                throw new BusinessException("VALIDATION_ERROR", $"Ca làm việc #{item.ShiftId} không hợp lệ.");
        }

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;

        var existing = await db.ShiftRegistrations
            .Where(x => x.RosterId == rosterId && x.UserId == currentUser.UserId)
            .ToListAsync(ct);
        db.ShiftRegistrations.RemoveRange(existing);

        foreach (var item in dedup)
        {
            db.ShiftRegistrations.Add(new ShiftRegistration
            {
                RosterId = rosterId,
                UserId = currentUser.UserId,
                WorkDate = item.WorkDate,
                ShiftId = item.ShiftId,
                CreatedAt = DateTime.Now
            });
        }
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        return new { rosterId, registeredCount = dedup.Count };
    }

    private async Task<object> PublishRosterAsync(
        int rosterId, List<RosterAssignmentInput> assignments, bool confirmUnderMin, CancellationToken ct)
    {
        if (currentUser.Role is not ("BRANCH_MANAGER" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Chỉ Quản lý chi nhánh hoặc Quản trị viên mới được chốt bảng ca.", 403);

        var roster = await db.WeeklyRosters.FirstOrDefaultAsync(r => r.RosterId == rosterId, ct)
            ?? throw new BusinessException("NOT_FOUND", "Không tìm thấy bảng phân ca.", 404);

        currentUser.EnsureBranchAccess(roster.BranchId);
        if (roster.Status != "OPEN")
            throw new BusinessException("ROSTER_LOCKED", "Bảng phân ca này đã được chốt trước đó.", 409);

        var weekEnd = roster.WeekStartDate.AddDays(6);
        var closedDates = await GetClosedDatesAsync(roster.BranchId, roster.WeekStartDate, weekEnd, ct);
        var shifts = await db.Shifts.AsNoTracking().Where(s => s.IsActive).ToDictionaryAsync(s => s.ShiftId, ct);

        var branchStaff = await db.Users.AsNoTracking()
            .Where(u => u.BranchId == roster.BranchId && u.IsActive && (u.Role == "BARBER" || u.Role == "STAFF"))
            .ToDictionaryAsync(u => u.UserId, ct);

        var seenKeys = new HashSet<(int UserId, DateOnly WorkDate, int ShiftId)>();
        foreach (var a in assignments)
        {
            if (!branchStaff.ContainsKey(a.UserId))
                throw new BusinessException("VALIDATION_ERROR", $"Nhân sự #{a.UserId} không thuộc chi nhánh hoặc đã ngưng hoạt động.");
            if (a.WorkDate < roster.WeekStartDate || a.WorkDate > weekEnd)
                throw new BusinessException("VALIDATION_ERROR", "Ngày phân ca phải nằm trong tuần của bảng ca.");
            if (closedDates.Contains(a.WorkDate))
                throw new BusinessException("BRANCH_CLOSED", $"Ngày {a.WorkDate:dd/MM/yyyy} chi nhánh nghỉ lễ.");
            if (!shifts.ContainsKey(a.ShiftId))
                throw new BusinessException("VALIDATION_ERROR", $"Ca làm việc #{a.ShiftId} không hợp lệ.");
            if (!seenKeys.Add((a.UserId, a.WorkDate, a.ShiftId)))
                throw new BusinessException("VALIDATION_ERROR", "Phát hiện trùng ca cho cùng nhân sự trong cùng ngày.");
        }

        // Validate shift overlap & lunch break per user per day
        foreach (var group in assignments.GroupBy(a => (a.UserId, a.WorkDate)))
        {
            var dayShifts = group.Select(a => shifts[a.ShiftId]).OrderBy(s => s.StartTime).ToList();
            for (var i = 1; i < dayShifts.Count; i++)
            {
                if (dayShifts[i].StartTime < dayShifts[i - 1].EndTime)
                    throw new BusinessException("VALIDATION_ERROR", "Phát hiện hai ca làm việc chồng giờ trong cùng ngày.");
                if (dayShifts[i].StartTime - dayShifts[i - 1].EndTime < MinLunchGap)
                    throw new BusinessException("VALIDATION_ERROR", "Khoảng nghỉ giữa hai ca trong ngày phải tối thiểu 60 phút.");
            }
        }

        // Check MinShiftsPerStaff
        if (roster.MinShiftsPerStaff > 0 && !confirmUnderMin)
        {
            var countByUser = assignments.GroupBy(a => a.UserId).ToDictionary(g => g.Key, g => g.Count());
            var underMin = branchStaff.Values
                .Where(u => countByUser.GetValueOrDefault(u.UserId, 0) < roster.MinShiftsPerStaff)
                .Select(u => $"{u.FullName} ({countByUser.GetValueOrDefault(u.UserId, 0)}/{roster.MinShiftsPerStaff})")
                .ToList();
            if (underMin.Count > 0)
                throw new BusinessException("ROSTER_UNDER_MIN_SHIFTS",
                    $"Có nhân sự chưa đạt số ca tối thiểu: {string.Join(", ", underMin)}. Xác nhận confirmUnderMin để tiếp tục chốt.", 409);
        }

        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;

        var now = DateTime.Now;
        foreach (var a in assignments)
        {
            db.WorkSchedules.Add(new WorkSchedule
            {
                BranchId = roster.BranchId,
                RosterId = roster.RosterId,
                UserId = a.UserId,
                WorkDate = a.WorkDate,
                ShiftId = a.ShiftId,
                CreatedAt = now
            });
        }

        roster.Status = "PUBLISHED";
        roster.PublishedByUserId = currentUser.UserId;
        roster.PublishedAt = now;

        foreach (var uid in assignments.Select(a => a.UserId).Distinct())
        {
            var cnt = assignments.Count(a => a.UserId == uid);
            db.Notifications.Add(new Notification
            {
                UserId = uid,
                Type = "ROSTER_PUBLISHED",
                Title = "Lịch làm việc tuần mới đã chốt",
                Body = $"Tuần từ {roster.WeekStartDate:dd/MM/yyyy} đã được chốt với {cnt} ca làm việc.",
                ReferenceId = roster.RosterId,
                IsRead = false,
                CreatedAt = now
            });
        }

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        return new { rosterId = roster.RosterId, status = roster.Status, scheduleCount = assignments.Count };
    }

    private void EnsureStaffOrAbove()
    {
        if (currentUser.Role is not ("BARBER" or "STAFF" or "BRANCH_MANAGER" or "ADMIN"))
            throw new BusinessException("FORBIDDEN", "Bạn không có quyền truy cập lịch phân ca.", 403);
    }

    private int? ResolveReadBranch(int? requestedBranchId)
    {
        if (currentUser.Role == "ADMIN") return requestedBranchId;
        var myBranch = currentUser.BranchId
            ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản chưa gán chi nhánh.", 403);
        if (requestedBranchId.HasValue && requestedBranchId.Value != myBranch)
            throw new BusinessException("FORBIDDEN_BRANCH", "Bạn không có quyền xem dữ liệu chi nhánh khác.", 403);
        return myBranch;
    }

    private async Task<HashSet<DateOnly>> GetClosedDatesAsync(int branchId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var ranges = await db.BranchClosures.AsNoTracking()
            .Where(c => (c.BranchId == null || c.BranchId == branchId) && c.ClosureDate <= to && c.ClosureEndDate >= from)
            .Select(c => new { c.ClosureDate, c.ClosureEndDate })
            .ToListAsync(ct);

        var set = new HashSet<DateOnly>();
        foreach (var r in ranges)
        {
            var cur = r.ClosureDate < from ? from : r.ClosureDate;
            var end = r.ClosureEndDate > to ? to : r.ClosureEndDate;
            for (; cur <= end; cur = cur.AddDays(1))
                set.Add(cur);
        }
        return set;
    }
}
