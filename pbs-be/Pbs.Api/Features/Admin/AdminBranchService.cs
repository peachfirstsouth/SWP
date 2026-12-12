using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Features.Admin;

public sealed class AdminBranchService(AppDbContext db, IMemoryCache cache)
{
    private static readonly string[] OpenStatuses = ["PENDING_CONFIRMATION", "CONFIRMED", "CHECKED_IN", "IN_PROGRESS"];

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-009
    public async Task<AdminBranchesResultDto> GetBranchesAsync(bool includeClosures, CancellationToken ct)
    {
        var branches = await db.Branches.AsNoTracking()
            .OrderBy(b => b.BranchId)
            .Select(b => new AdminBranchDto(
                b.BranchId, b.Code, b.Name, b.Address, b.Phone,
                b.OpenTime.ToString("HH:mm"), b.CloseTime.ToString("HH:mm"), b.IsActive))
            .ToListAsync(ct);

        List<AdminClosureDto>? closures = null;
        if (includeClosures)
        {
            closures = await db.BranchClosures.AsNoTracking()
                .OrderByDescending(c => c.ClosureDate)
                .Select(c => new AdminClosureDto(c.ClosureId, c.BranchId, c.ClosureDate, c.ClosureEndDate, c.Reason, c.CreatedAt))
                .ToListAsync(ct);
        }

        return new AdminBranchesResultDto(branches, closures);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-010
    public async Task<AdminBranchDto> UpsertBranchAsync(UpsertBranchRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name)
            || string.IsNullOrWhiteSpace(req.Address) || string.IsNullOrWhiteSpace(req.Phone))
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng điền đầy đủ thông tin chi nhánh.");

        if (!TimeOnly.TryParse(req.OpenTime, out var openTime) || !TimeOnly.TryParse(req.CloseTime, out var closeTime)
            || closeTime <= openTime)
            throw new BusinessException("INVALID_OPERATING_HOURS", "Giờ đóng cửa phải lớn hơn giờ mở cửa.");

        var code = req.Code.Trim().ToUpperInvariant();
        var now = DateTime.Now;

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        Branch entity;
        if (req.Id is null)
        {
            if (await db.Branches.AnyAsync(b => b.Code == code, ct))
                throw new BusinessException("BRANCH_CODE_EXISTS", $"Mã chi nhánh '{code}' đã tồn tại.", 409);

            entity = new Branch
            {
                Code = code,
                Name = req.Name.Trim(),
                Address = req.Address.Trim(),
                Phone = req.Phone.Trim(),
                OpenTime = openTime,
                CloseTime = closeTime,
                IsActive = req.IsActive,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Branches.Add(entity);
            await db.SaveChangesAsync(ct);

            var productIds = await db.Products.AsNoTracking().Select(p => p.ProductId).ToListAsync(ct);
            foreach (var pid in productIds)
            {
                db.BranchInventories.Add(new BranchInventory
                {
                    BranchId = entity.BranchId,
                    ProductId = pid,
                    StockQuantity = 0,
                    UpdatedAt = now
                });
            }
            await db.SaveChangesAsync(ct);
        }
        else
        {
            entity = await db.Branches.FirstOrDefaultAsync(b => b.BranchId == req.Id.Value, ct)
                ?? throw new BusinessException("BRANCH_NOT_FOUND", "Không tìm thấy chi nhánh.", 404);

            if (await db.Branches.AnyAsync(b => b.Code == code && b.BranchId != entity.BranchId, ct))
                throw new BusinessException("BRANCH_CODE_EXISTS", $"Mã chi nhánh '{code}' đã tồn tại.", 409);

            if (entity.IsActive && !req.IsActive)
            {
                var hasOpen = await db.Bookings.AnyAsync(
                    b => b.BranchId == entity.BranchId && OpenStatuses.Contains(b.Status), ct);
                if (hasOpen)
                    throw new BusinessException("BRANCH_HAS_OPEN_BOOKINGS", "Không thể đóng chi nhánh khi vẫn còn lịch hẹn đang mở.", 409);
            }

            entity.Code = code;
            entity.Name = req.Name.Trim();
            entity.Address = req.Address.Trim();
            entity.Phone = req.Phone.Trim();
            entity.OpenTime = openTime;
            entity.CloseTime = closeTime;
            entity.IsActive = req.IsActive;
            entity.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
        }

        if (tx is not null) await tx.CommitAsync(ct);
        cache.Remove(CacheKeys.PublicBootstrap);

        return new AdminBranchDto(
            entity.BranchId, entity.Code, entity.Name, entity.Address, entity.Phone,
            entity.OpenTime.ToString("HH:mm"), entity.CloseTime.ToString("HH:mm"), entity.IsActive);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-012
    public async Task<AdminClosureDto> CreateClosureAsync(int adminUserId, CreateClosureRequest req, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var startDate = req.ClosureDate;
        var endDate = req.ClosureEndDate ?? req.ClosureDate;

        if (startDate < today)
            throw new BusinessException("INVALID_CLOSURE_DATE", "Ngày bắt đầu nghỉ không được nhỏ hơn ngày hiện tại.");
        if (endDate < startDate)
            throw new BusinessException("INVALID_CLOSURE_DATE", "Ngày kết thúc nghỉ phải lớn hơn hoặc bằng ngày bắt đầu.");
        if (endDate.DayNumber - startDate.DayNumber > 60)
            throw new BusinessException("INVALID_CLOSURE_DATE", "Khoảng ngày nghỉ tối đa 60 ngày liên tiếp.");
        if (string.IsNullOrWhiteSpace(req.Reason))
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng nhập lý do đóng cửa.");

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (req.BranchId.HasValue && !await db.Branches.AnyAsync(b => b.BranchId == req.BranchId.Value, ct))
            throw new BusinessException("BRANCH_NOT_FOUND", "Không tìm thấy chi nhánh.", 404);

        var dup = await db.BranchClosures.AnyAsync(
            c => c.BranchId == req.BranchId && c.ClosureDate <= endDate && c.ClosureEndDate >= startDate, ct);
        if (dup)
            throw new BusinessException("CLOSURE_ALREADY_EXISTS", "Lịch nghỉ trong khoảng ngày này đã tồn tại hoặc bị trùng.", 409);

        var rangeStart = startDate.ToDateTime(TimeOnly.MinValue);
        var rangeEnd = endDate.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var bookingsQuery = db.Bookings.Where(b => OpenStatuses.Contains(b.Status) && b.StartAt >= rangeStart && b.StartAt < rangeEnd);
        if (req.BranchId.HasValue) bookingsQuery = bookingsQuery.Where(b => b.BranchId == req.BranchId.Value);

        if (await bookingsQuery.AnyAsync(ct))
            throw new BusinessException("CLOSURE_HAS_OPEN_BOOKINGS", "Không thể tạo lịch nghỉ vì trong khoảng ngày này vẫn còn lịch hẹn đang mở.", 409);

        var closure = new BranchClosure
        {
            BranchId = req.BranchId,
            ClosureDate = startDate,
            ClosureEndDate = endDate,
            Reason = req.Reason.Trim(),
            CreatedByUserId = adminUserId,
            CreatedAt = DateTime.Now
        };
        db.BranchClosures.Add(closure);
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        cache.Remove(CacheKeys.PublicBootstrap);

        return new AdminClosureDto(closure.ClosureId, closure.BranchId, closure.ClosureDate, closure.ClosureEndDate, closure.Reason, closure.CreatedAt);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-012
    public async Task DeleteClosureAsync(int closureId, CancellationToken ct)
    {
        var closure = await db.BranchClosures.FirstOrDefaultAsync(c => c.ClosureId == closureId, ct)
            ?? throw new BusinessException("CLOSURE_NOT_FOUND", "Không tìm thấy ngày đóng cửa.", 404);

        var today = DateOnly.FromDateTime(DateTime.Now);
        if (closure.ClosureDate <= today)
            throw new BusinessException("CLOSURE_ALREADY_STARTED", "Không thể xóa ngày đóng cửa đã hoặc đang diễn ra.", 409);

        db.BranchClosures.Remove(closure);
        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKeys.PublicBootstrap);
    }
}
