using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;

namespace Pbs.Api.Features.PublicCatalog;

// @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-001..REQ-015
public class PublicCatalogService(AppDbContext db, PolicyService policies)
{
    public async Task<BookingConfigDto> GetBookingConfigAsync(CancellationToken ct = default) =>
        new(
            await policies.GetIntAsync("SLOT_BASE_UNIT_MINUTES", 20, ct),
            await policies.GetIntAsync("MIN_BOOKING_LEAD_MINS", 30, ct),
            await policies.GetIntAsync("MAX_ADVANCE_BOOKING_DAYS", 14, ct),
            await policies.GetIntAsync("MAX_GROUP_SIZE", 3, ct),
            await policies.GetIntAsync("GUEST_MAX_DURATION_MINUTES", 60, ct),
            await policies.GetIntAsync("FREE_CANCEL_MINUTES", 120, ct));

    public async Task<List<PublicBranchDto>> GetBranchesAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var endDate = today.AddDays(14);

        var branches = await db.Branches.AsNoTracking()
            .Where(b => b.IsActive)
            .OrderBy(b => b.BranchId)
            .ToListAsync(ct);

        var closures = await db.BranchClosures.AsNoTracking()
            .Where(c => c.ClosureDate >= today && c.ClosureDate <= endDate)
            .OrderBy(c => c.ClosureDate)
            .ToListAsync(ct);

        return branches.Select(b => new PublicBranchDto(
            b.BranchId,
            b.Code,
            b.Name,
            b.Address,
            b.Phone,
            b.OpenTime.ToString(@"hh\:mm"),
            b.CloseTime.ToString(@"hh\:mm"),
            closures
                .Where(c => c.BranchId == null || c.BranchId == b.BranchId)
                .Select(c => new PublicBranchClosureDto(c.ClosureId, c.BranchId, c.ClosureDate, c.Reason))
                .ToList()
        )).ToList();
    }

    public async Task<List<PublicServiceCategoryDto>> GetServicesAsync(CancellationToken ct = default)
    {
        var categories = await db.Categories.AsNoTracking()
            .Where(c => c.Type == "SERVICE" && c.IsActive)
            .OrderBy(c => c.DisplayOrder).ThenBy(c => c.CategoryId)
            .ToListAsync(ct);

        var services = await db.Services.AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.ServiceId)
            .ToListAsync(ct);

        return categories.Select(c => new PublicServiceCategoryDto(
            c.CategoryId,
            c.Name,
            c.DisplayOrder,
            services
                .Where(s => s.CategoryId == c.CategoryId)
                .Select(s => new PublicServiceItemDto(
                    s.ServiceId, s.CategoryId, s.Name, s.Description, s.ImageUrl, s.DurationMinutes, s.Price))
                .ToList()
        )).ToList();
    }

    public async Task<List<PublicBarberDto>> GetBranchBarbersAsync(int branchId, CancellationToken ct = default)
    {
        var branchExists = await db.Branches.AsNoTracking()
            .AnyAsync(b => b.BranchId == branchId && b.IsActive, ct);
        if (!branchExists)
            throw new BusinessException("BRANCH_NOT_FOUND", "Không tìm thấy chi nhánh đang hoạt động.", 404);

        var barbers = await (
            from b in db.Barbers.AsNoTracking()
            join u in db.Users.AsNoTracking() on b.BarberId equals u.UserId
            where u.BranchId == branchId && u.Role == "BARBER" && u.IsActive && b.IsWorking
            orderby u.FullName
            select new { b.BarberId, u.FullName, u.AvatarUrl, b.TierLevel, b.Bio }
        ).ToListAsync(ct);

        var barberIds = barbers.Select(x => x.BarberId).ToList();
        var skills = await (
            from bs in db.BarberServices.AsNoTracking()
            join s in db.Services.AsNoTracking() on bs.ServiceId equals s.ServiceId
            where barberIds.Contains(bs.BarberId) && s.IsActive
            select new { bs.BarberId, bs.ServiceId }
        ).ToListAsync(ct);

        var skillMap = skills.GroupBy(x => x.BarberId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ServiceId).ToList());

        return barbers.Select(b => new PublicBarberDto(
            b.BarberId,
            b.FullName,
            b.AvatarUrl,
            b.TierLevel,
            b.Bio,
            skillMap.GetValueOrDefault(b.BarberId, [])
        )).ToList();
    }

    public async Task<(List<PublicProductDto> Items, ApiMeta Meta)> GetProductsAsync(
        int? categoryId, int? branchId, string? q, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = from p in db.Products.AsNoTracking()
                    join c in db.Categories.AsNoTracking() on p.CategoryId equals c.CategoryId
                    where p.IsActive && c.IsActive
                    select new { p, CategoryName = c.Name };

        if (categoryId.HasValue)
            query = query.Where(x => x.p.CategoryId == categoryId.Value);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x => x.p.Name.Contains(term) || x.p.Sku.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(x => x.p.ProductId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var productIds = rows.Select(x => x.p.ProductId).ToList();
        var activeBranches = await db.Branches.AsNoTracking()
            .Where(b => b.IsActive && (!branchId.HasValue || b.BranchId == branchId.Value))
            .OrderBy(b => b.BranchId)
            .ToListAsync(ct);

        var activeBranchIds = activeBranches.Select(b => b.BranchId).ToList();
        var invRows = await db.BranchInventories.AsNoTracking()
            .Where(i => productIds.Contains(i.ProductId) && activeBranchIds.Contains(i.BranchId))
            .ToListAsync(ct);

        var invLookup = invRows.ToDictionary(i => (i.BranchId, i.ProductId), i => i.StockQuantity);

        var items = rows.Select(x =>
        {
            var branchStocks = activeBranches.Select(b =>
            {
                var qty = invLookup.GetValueOrDefault((b.BranchId, x.p.ProductId), 0);
                return new PublicBranchStockDto(b.BranchId, b.Name, qty, qty > 0);
            }).ToList();
            var totalStock = branchStocks.Sum(s => s.StockQuantity);
            return new PublicProductDto(
                x.p.ProductId, x.p.CategoryId, x.CategoryName, x.p.Sku, x.p.Name,
                x.p.Description, x.p.ImageUrl, x.p.UnitPrice, totalStock > 0, totalStock, branchStocks);
        }).ToList();

        return (items, new ApiMeta(page, pageSize, total));
    }

    public async Task<PublicProductDto> GetProductDetailAsync(int productId, CancellationToken ct = default)
    {
        var row = await (
            from p in db.Products.AsNoTracking()
            join c in db.Categories.AsNoTracking() on p.CategoryId equals c.CategoryId
            where p.ProductId == productId && p.IsActive && c.IsActive
            select new { p, CategoryName = c.Name }
        ).FirstOrDefaultAsync(ct);

        if (row is null)
            throw new BusinessException("PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm.", 404);

        var activeBranches = await db.Branches.AsNoTracking()
            .Where(b => b.IsActive).OrderBy(b => b.BranchId).ToListAsync(ct);
        var invRows = await db.BranchInventories.AsNoTracking()
            .Where(i => i.ProductId == productId).ToListAsync(ct);
        var invMap = invRows.ToDictionary(i => i.BranchId, i => i.StockQuantity);

        var branchStocks = activeBranches.Select(b =>
        {
            var qty = invMap.GetValueOrDefault(b.BranchId, 0);
            return new PublicBranchStockDto(b.BranchId, b.Name, qty, qty > 0);
        }).ToList();

        var totalStock = branchStocks.Sum(s => s.StockQuantity);
        return new PublicProductDto(
            row.p.ProductId, row.p.CategoryId, row.CategoryName, row.p.Sku, row.p.Name,
            row.p.Description, row.p.ImageUrl, row.p.UnitPrice, totalStock > 0, totalStock, branchStocks);
    }

    public async Task<(List<PublicBlogPostListItemDto> Items, ApiMeta Meta)> GetPostsAsync(
        int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = from p in db.BlogPosts.AsNoTracking()
                    join u in db.Users.AsNoTracking() on p.AuthorUserId equals u.UserId
                    where p.Status == "PUBLISHED"
                    select new { p, AuthorName = u.FullName };

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(x => x.p.PublishedAt ?? x.p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new PublicBlogPostListItemDto(
                x.p.PostId, x.p.Slug, x.p.Title, x.p.Summary, x.p.ThumbnailUrl, x.AuthorName, x.p.PublishedAt))
            .ToListAsync(ct);

        return (items, new ApiMeta(page, pageSize, total));
    }

    public async Task<PublicBlogPostDetailDto> GetPostBySlugAsync(string slug, CancellationToken ct = default)
    {
        var post = await (
            from p in db.BlogPosts.AsNoTracking()
            join u in db.Users.AsNoTracking() on p.AuthorUserId equals u.UserId
            where p.Slug == slug && p.Status == "PUBLISHED"
            select new PublicBlogPostDetailDto(
                p.PostId, p.Slug, p.Title, p.Summary, p.Content, p.ThumbnailUrl, u.FullName, p.PublishedAt)
        ).FirstOrDefaultAsync(ct);

        return post ?? throw new BusinessException("POST_NOT_FOUND", "Không tìm thấy bài viết.", 404);
    }

    public async Task<List<CancelReasonDto>> GetCancelReasonsAsync(
        string? applicableTo, bool includeInactive, bool isAdmin, CancellationToken ct = default)
    {
        var query = db.CancelReasons.AsNoTracking().AsQueryable();

        if (!includeInactive || !isAdmin)
            query = query.Where(r => r.IsActive);

        if (!string.IsNullOrWhiteSpace(applicableTo))
        {
            var norm = applicableTo.Trim().ToUpperInvariant();
            if (norm is not ("CUSTOMER" or "SHOP" or "BOTH"))
                throw new BusinessException("VALIDATION_ERROR", "Giá trị applicableTo phải là CUSTOMER, SHOP hoặc BOTH.", 400);
            query = norm == "BOTH"
                ? query.Where(r => r.ApplicableTo == "BOTH")
                : query.Where(r => r.ApplicableTo == norm || r.ApplicableTo == "BOTH");
        }

        return await query
            .OrderBy(r => r.CancelReasonId)
            .Select(r => new CancelReasonDto(r.CancelReasonId, r.Code, r.Label, r.ApplicableTo, r.HasViolation, r.IsActive))
            .ToListAsync(ct);
    }
}
