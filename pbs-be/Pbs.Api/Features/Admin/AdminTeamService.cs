using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Features.Admin;

public sealed class AdminTeamService(AppDbContext db, IMemoryCache cache)
{
    private static readonly string[] StaffRoles = ["STAFF", "BARBER", "BRANCH_MANAGER", "ADMIN"];
    private static readonly string[] OpenStatuses = ["PENDING_CONFIRMATION", "CONFIRMED", "CHECKED_IN", "IN_PROGRESS"];

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-020
    public async Task<List<ShiftDto>> GetShiftsAsync(CancellationToken ct)
    {
        return await db.Shifts.AsNoTracking()
            .OrderBy(s => s.StartTime).ThenBy(s => s.ShiftId)
            .Select(s => new ShiftDto(s.ShiftId, s.Name, s.StartTime.ToString("HH:mm"), s.EndTime.ToString("HH:mm"), s.IsActive))
            .ToListAsync(ct);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-020
    public async Task<ShiftDto> UpsertShiftAsync(UpsertShiftRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new BusinessException("VALIDATION_ERROR", "Tên ca làm việc không được để trống.");
        if (!TimeOnly.TryParse(req.StartTime, out var start) || !TimeOnly.TryParse(req.EndTime, out var end) || end <= start)
            throw new BusinessException("INVALID_SHIFT_TIME", "Giờ kết thúc ca phải lớn hơn giờ bắt đầu.");

        Shift entity;
        if (req.Id is null)
        {
            entity = new Shift { Name = req.Name.Trim(), StartTime = start, EndTime = end, IsActive = req.IsActive };
            db.Shifts.Add(entity);
        }
        else
        {
            entity = await db.Shifts.FirstOrDefaultAsync(s => s.ShiftId == req.Id.Value, ct)
                ?? throw new BusinessException("SHIFT_NOT_FOUND", "Không tìm thấy ca làm việc.", 404);
            entity.Name = req.Name.Trim();
            entity.StartTime = start;
            entity.EndTime = end;
            entity.IsActive = req.IsActive;
        }

        await db.SaveChangesAsync(ct);
        return new ShiftDto(entity.ShiftId, entity.Name, entity.StartTime.ToString("HH:mm"), entity.EndTime.ToString("HH:mm"), entity.IsActive);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-024
    public async Task<List<AdminUserDto>> GetUsersAsync(int? branchId, string? role, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking().Where(u => StaffRoles.Contains(u.Role));
        if (branchId.HasValue) query = query.Where(u => u.BranchId == branchId.Value);
        if (!string.IsNullOrWhiteSpace(role)) query = query.Where(u => u.Role == role.Trim().ToUpperInvariant());

        var users = await query.OrderBy(u => u.Role).ThenBy(u => u.FullName).ToListAsync(ct);
        var barberIds = users.Where(u => u.Role == "BARBER").Select(u => u.UserId).ToList();

        var barbers = await db.Barbers.AsNoTracking()
            .Where(b => barberIds.Contains(b.BarberId))
            .ToDictionaryAsync(b => b.BarberId, ct);

        var barberServices = await db.BarberServices.AsNoTracking()
            .Where(bs => barberIds.Contains(bs.BarberId))
            .ToListAsync(ct);
        var svcLookup = barberServices.GroupBy(x => x.BarberId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ServiceId).ToList());

        return users.Select(u =>
        {
            barbers.TryGetValue(u.UserId, out var b);
            return new AdminUserDto(
                u.UserId, u.Role, u.BranchId, u.FullName, u.MobilePhone, u.Email, u.AvatarUrl, u.IsActive,
                b?.TierLevel, b?.Bio, b?.IsWorking,
                u.Role == "BARBER" ? svcLookup.GetValueOrDefault(u.UserId, []) : null);
        }).ToList();
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-025
    public async Task<AdminUserDto> UpsertUserAsync(int adminUserId, UpsertUserRequest req, CancellationToken ct)
    {
        var role = req.Role?.Trim().ToUpperInvariant() ?? "";
        if (!StaffRoles.Contains(role))
            throw new BusinessException("VALIDATION_ERROR", "Vai trò nhân sự phải là STAFF, BARBER, BRANCH_MANAGER hoặc ADMIN.");
        if (string.IsNullOrWhiteSpace(req.FullName) || string.IsNullOrWhiteSpace(req.MobilePhone))
            throw new BusinessException("VALIDATION_ERROR", "Họ tên và số điện thoại không được để trống.");

        var branchId = role == "ADMIN" ? null : req.BranchId;
        if (role != "ADMIN" && !branchId.HasValue)
            throw new BusinessException("VALIDATION_ERROR", "Nhân sự chi nhánh bắt buộc phải gắn BranchId.");

        var phone = req.MobilePhone.Trim().Replace(" ", "").Replace("-", "");
        if (!Regex.IsMatch(phone, @"^(0|\+?84)[35789]\d{8}$"))
            throw new BusinessException("VALIDATION_ERROR", "Số điện thoại không hợp lệ (VD: 0901234567 hoặc +84901234567).");
        var email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim();
        var now = DateTime.Now;
        var affectedBranches = new HashSet<int>();

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        User user;
        if (req.Id is null)
        {
            if (role == "ADMIN")
                throw new BusinessException("ADMIN_CREATION_FORBIDDEN", "Hệ thống chỉ dùng 1 tài khoản Admin tổng, không thể tạo thêm Admin.", 403);
            if (string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 6)
                throw new BusinessException("VALIDATION_ERROR", "Mật khẩu khởi tạo phải có ít nhất 6 ký tự.");
            if (await db.Users.AnyAsync(u => u.MobilePhone == phone, ct))
                throw new BusinessException("PHONE_ALREADY_REGISTERED", "Số điện thoại đã tồn tại.", 409);
            if (email is not null && await db.Users.AnyAsync(u => u.Email == email, ct))
                throw new BusinessException("EMAIL_ALREADY_REGISTERED", "Email đã tồn tại.", 409);

            user = new User
            {
                Role = role,
                BranchId = branchId,
                FullName = req.FullName.Trim(),
                MobilePhone = phone,
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password, 11),
                AvatarUrl = req.AvatarUrl?.Trim(),
                IsActive = req.IsActive,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(ct);
            if (branchId.HasValue) affectedBranches.Add(branchId.Value);
        }
        else
        {
            user = await db.Users.FirstOrDefaultAsync(u => u.UserId == req.Id.Value, ct)
                ?? throw new BusinessException("USER_NOT_FOUND", "Không tìm thấy nhân sự.", 404);

            if (user.UserId == adminUserId && (user.Role != role || user.BranchId != branchId || !req.IsActive))
                throw new BusinessException("ADMIN_SELF_MODIFICATION_FORBIDDEN", "Admin không thể tự đổi vai trò, chi nhánh hoặc tự khóa tài khoản của chính mình.", 403);
            if (user.Role == "ADMIN" && (role != "ADMIN" || !req.IsActive))
                throw new BusinessException("ADMIN_MODIFICATION_FORBIDDEN", "Không thể khóa hoặc hạ quyền tài khoản Admin.", 403);
            if (user.Role != "ADMIN" && role == "ADMIN")
                throw new BusinessException("ADMIN_PROMOTION_FORBIDDEN", "Không thể nâng vai trò nhân sự lên Admin.", 403);

            if (await db.Users.AnyAsync(u => u.MobilePhone == phone && u.UserId != user.UserId, ct))
                throw new BusinessException("PHONE_ALREADY_REGISTERED", "Số điện thoại đã tồn tại.", 409);
            if (email is not null && await db.Users.AnyAsync(u => u.Email == email && u.UserId != user.UserId, ct))
                throw new BusinessException("EMAIL_ALREADY_REGISTERED", "Email đã tồn tại.", 409);

            var oldBranch = user.BranchId;
            if (oldBranch.HasValue) affectedBranches.Add(oldBranch.Value);
            if (branchId.HasValue) affectedBranches.Add(branchId.Value);

            var isBarberLeavingBranchOrStopping = user.Role == "BARBER" && (
                !req.IsActive
                || req.IsWorking == false
                || role != "BARBER"
                || user.BranchId != branchId);

            if (isBarberLeavingBranchOrStopping)
                await EnsureBarberCanStopOrMoveAsync(user.UserId, user.BranchId, ct);

            user.Role = role;
            user.BranchId = branchId;
            user.FullName = req.FullName.Trim();
            user.MobilePhone = phone;
            user.Email = email;
            user.AvatarUrl = req.AvatarUrl?.Trim();
            user.IsActive = req.IsActive;
            if (!string.IsNullOrWhiteSpace(req.Password))
            {
                if (req.Password.Length < 6)
                    throw new BusinessException("VALIDATION_ERROR", "Mật khẩu mới phải có ít nhất 6 ký tự.");
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password, 11);
            }
            user.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
        }

        Barber? barber = null;
        List<int>? serviceIds = null;
        if (role == "BARBER")
        {
            var tier = (req.TierLevel ?? "JUNIOR").Trim().ToUpperInvariant();
            if (tier is not ("JUNIOR" or "SENIOR" or "MASTER"))
                throw new BusinessException("VALIDATION_ERROR", "Bậc thợ phải là JUNIOR, SENIOR hoặc MASTER.");

            barber = await db.Barbers.FirstOrDefaultAsync(b => b.BarberId == user.UserId, ct);
            if (barber is null)
            {
                barber = new Barber
                {
                    BarberId = user.UserId,
                    TierLevel = tier,
                    Bio = req.Bio?.Trim(),
                    IsWorking = req.IsWorking ?? true,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                db.Barbers.Add(barber);
                await db.SaveChangesAsync(ct); // Lưu Barbers trước khi thêm BarberServices (tránh lỗi FK_BarberServices_Barbers)
            }
            else
            {
                barber.TierLevel = tier;
                barber.Bio = req.Bio?.Trim();
                barber.IsWorking = req.IsWorking ?? barber.IsWorking;
                barber.UpdatedAt = now;
            }

            if (req.ServiceIds is not null)
            {
                var existingLinks = await db.BarberServices.Where(bs => bs.BarberId == user.UserId).ToListAsync(ct);
                db.BarberServices.RemoveRange(existingLinks);
                serviceIds = req.ServiceIds.Distinct().ToList();
                foreach (var sid in serviceIds)
                    db.BarberServices.Add(new BarberService { BarberId = user.UserId, ServiceId = sid });
            }
            else
            {
                serviceIds = await db.BarberServices.AsNoTracking()
                    .Where(bs => bs.BarberId == user.UserId)
                    .Select(bs => bs.ServiceId)
                    .ToListAsync(ct);
            }

            await db.SaveChangesAsync(ct);
        }

        if (tx is not null) await tx.CommitAsync(ct);
        foreach (var bid in affectedBranches)
            cache.Remove(CacheKeys.BranchBarbers(bid));

        return new AdminUserDto(
            user.UserId, user.Role, user.BranchId, user.FullName, user.MobilePhone, user.Email, user.AvatarUrl, user.IsActive,
            barber?.TierLevel, barber?.Bio, barber?.IsWorking, serviceIds);
    }

    private async Task EnsureBarberCanStopOrMoveAsync(int barberUserId, int? currentBranchId, CancellationToken ct)
    {
        var hasAssignedOpen = await db.Bookings.AnyAsync(
            b => b.BarberId == barberUserId && OpenStatuses.Contains(b.Status), ct);
        if (hasAssignedOpen)
            throw new BusinessException("BARBER_HAS_OPEN_BOOKINGS", "Thợ vẫn còn lịch hẹn đích danh đang mở, vui lòng bàn giao trước.", 409);

        if (!currentBranchId.HasValue) return;
        var today = DateOnly.FromDateTime(DateTime.Now);
        var upcomingSchedules = await (
            from ws in db.WorkSchedules.AsNoTracking()
            join sh in db.Shifts.AsNoTracking() on ws.ShiftId equals sh.ShiftId
            where ws.UserId == barberUserId && ws.BranchId == currentBranchId.Value && ws.WorkDate >= today
            select new { ws.WorkDate, ws.ShiftId, sh.StartTime, sh.EndTime }
        ).ToListAsync(ct);

        foreach (var sch in upcomingSchedules)
        {
            var otherBarbersInShift = await (
                from ws in db.WorkSchedules.AsNoTracking()
                join b in db.Barbers.AsNoTracking() on ws.UserId equals b.BarberId
                join u in db.Users.AsNoTracking() on b.BarberId equals u.UserId
                where ws.BranchId == currentBranchId.Value
                      && ws.WorkDate == sch.WorkDate
                      && ws.ShiftId == sch.ShiftId
                      && ws.UserId != barberUserId
                      && b.IsWorking && u.IsActive
                select ws.UserId
            ).Distinct().CountAsync(ct);

            var shiftStart = sch.WorkDate.ToDateTime(sch.StartTime);
            var shiftEnd = sch.WorkDate.ToDateTime(sch.EndTime);
            var shiftBookings = await db.Bookings.AsNoTracking()
                .Where(bk => bk.BranchId == currentBranchId.Value
                             && OpenStatuses.Contains(bk.Status)
                             && bk.StartAt < shiftEnd && bk.EndAt > shiftStart)
                .Select(bk => new { bk.StartAt, bk.EndAt })
                .ToListAsync(ct);

            var maxConcurrent = 0;
            for (var cursor = shiftStart; cursor < shiftEnd; cursor = cursor.AddMinutes(20))
            {
                var next = cursor.AddMinutes(20);
                var count = shiftBookings.Count(bk => bk.StartAt < next && bk.EndAt > cursor);
                if (count > maxConcurrent) maxConcurrent = count;
            }

            if (otherBarbersInShift < maxConcurrent)
                throw new BusinessException("BARBER_REMOVAL_EXCEEDS_CAPACITY",
                    $"Không thể ngừng phân công thợ vì ngày {sch.WorkDate:yyyy-MM-dd} sẽ thiếu sức chứa so với lịch đã nhận.", 409);
        }
    }
}
