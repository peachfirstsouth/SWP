using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Common;
using Pbs.Api.Data;

namespace Pbs.Api.Features.PublicCatalog;

public sealed class PublicCatalogService(AppDbContext db, PolicyService policyService, IMemoryCache cache)
{
    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-001
    public async Task<PublicBootstrapDto> GetBootstrapAsync(bool includeInactiveCancelReasons, CancellationToken ct)
    {
        if (!includeInactiveCancelReasons && cache.TryGetValue(CacheKeys.PublicBootstrap, out PublicBootstrapDto? cached) && cached is not null)
            return cached;

        var policies = await policyService.GetAllAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var horizon = today.AddDays(14);

        var activeBranches = await db.Branches.AsNoTracking()
            .Where(b => b.IsActive)
            .OrderBy(b => b.BranchId)
            .ToListAsync(ct);

        var closures = await db.BranchClosures.AsNoTracking()
            .Where(c => c.ClosureDate <= horizon && c.ClosureEndDate >= today)
            .OrderBy(c => c.ClosureDate)
            .ToListAsync(ct);

        var branchDtos = activeBranches.Select(b => new PublicBranchDto(
            b.BranchId, b.Code, b.Name, b.Address, b.Phone,
            b.OpenTime.ToString("HH:mm"), b.CloseTime.ToString("HH:mm"),
            closures
                .Where(c => c.BranchId == null || c.BranchId == b.BranchId)
                .Select(c => new PublicClosureDto(c.ClosureId, c.BranchId, c.ClosureDate, c.ClosureEndDate, c.Reason))
                .ToList()
        )).ToList();

        var categories = await db.Categories.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Type).ThenBy(c => c.DisplayOrder).ThenBy(c => c.CategoryId)
            .Select(c => new PublicCategoryDto(c.CategoryId, c.Type, c.Name, c.DisplayOrder))
            .ToListAsync(ct);

        var services = await db.Services.AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.CategoryId).ThenBy(s => s.ServiceId)
            .Select(s => new PublicServiceDto(s.ServiceId, s.CategoryId, s.Name, s.Description, s.ImageUrl, s.DurationMinutes, s.Price, s.HasChemical))
            .ToListAsync(ct);

        var cancelQuery = db.CancelReasons.AsNoTracking().AsQueryable();
        if (!includeInactiveCancelReasons) cancelQuery = cancelQuery.Where(r => r.IsActive);
        var cancelReasons = await cancelQuery
            .OrderBy(r => r.CancelReasonId)
            .Select(r => new PublicCancelReasonDto(r.CancelReasonId, r.Code, r.Label, r.ApplicableTo, r.HasViolation, r.IsActive))
            .ToListAsync(ct);

        var dto = new PublicBootstrapDto(policies, branchDtos, categories, services, cancelReasons);
        if (!includeInactiveCancelReasons)
            cache.Set(CacheKeys.PublicBootstrap, dto, TimeSpan.FromMinutes(5));
        return dto;
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-002
    public async Task<List<PublicBarberDto>> GetBranchBarbersAsync(int branchId, CancellationToken ct)
    {
        var key = CacheKeys.BranchBarbers(branchId);
        if (cache.TryGetValue(key, out List<PublicBarberDto>? cached) && cached is not null)
            return cached;

        var branchExists = await db.Branches.AsNoTracking().AnyAsync(b => b.BranchId == branchId && b.IsActive, ct);
        if (!branchExists)
            throw new BusinessException("BRANCH_NOT_FOUND", "Không tìm thấy chi nhánh đang hoạt động.", 404);

        var rows = await (
            from b in db.Barbers.AsNoTracking()
            join u in db.Users.AsNoTracking() on b.BarberId equals u.UserId
            where u.BranchId == branchId && u.IsActive && b.IsWorking
            orderby b.TierLevel descending, u.FullName
            select new { b.BarberId, u.FullName, u.AvatarUrl, b.TierLevel, b.Bio }
        ).ToListAsync(ct);

        var barberIds = rows.Select(r => r.BarberId).ToList();
        var activeServices = await (
            from bs in db.BarberServices.AsNoTracking()
            join s in db.Services.AsNoTracking() on bs.ServiceId equals s.ServiceId
            where barberIds.Contains(bs.BarberId) && s.IsActive
            select new { bs.BarberId, bs.ServiceId }
        ).ToListAsync(ct);

        var svcLookup = activeServices.GroupBy(x => x.BarberId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ServiceId).ToList());

        var list = rows.Select(r => new PublicBarberDto(
            r.BarberId, r.FullName, r.AvatarUrl, r.TierLevel, r.Bio,
            svcLookup.GetValueOrDefault(r.BarberId, []))).ToList();

        cache.Set(key, list, TimeSpan.FromMinutes(5));
        return list;
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-004
    public async Task<(List<PublicProductDto> Items, int Total)> GetProductsAsync(
        int? categoryId, int? branchId, string? q, bool? preorderable, string? sort, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var activeBranches = await db.Branches.AsNoTracking()
            .Where(b => b.IsActive)
            .ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);

        var categories = await db.Categories.AsNoTracking()
            .ToDictionaryAsync(c => c.CategoryId, c => c.Name, ct);

        var prodQuery = db.Products.AsNoTracking().Where(p => p.IsActive);
        if (categoryId.HasValue) prodQuery = prodQuery.Where(p => p.CategoryId == categoryId.Value);
        if (preorderable == true) prodQuery = prodQuery.Where(p => p.IsPreorderable);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            prodQuery = prodQuery.Where(p => p.Name.Contains(term) || p.Sku.Contains(term));
        }

        var products = await prodQuery.OrderBy(p => p.ProductId).ToListAsync(ct);
        var productIds = products.Select(p => p.ProductId).ToList();

        var inventories = await db.BranchInventories.AsNoTracking()
            .Where(bi => productIds.Contains(bi.ProductId) && activeBranches.Keys.Contains(bi.BranchId))
            .ToListAsync(ct);

        var invLookup = inventories.GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.ToList());

        var soldLookup = productIds.Count == 0
            ? new Dictionary<int, int>()
            : await (
                from oi in db.OrderItems.AsNoTracking()
                join o in db.Orders.AsNoTracking() on oi.OrderId equals o.OrderId
                where productIds.Contains(oi.ProductId) && o.Status != "CANCELLED"
                group oi by oi.ProductId into g
                select new { ProductId = g.Key, Sold = g.Sum(x => x.Quantity) }
            ).ToDictionaryAsync(x => x.ProductId, x => x.Sold, ct);

        var mapped = new List<PublicProductDto>();
        foreach (var p in products)
        {
            var stocks = invLookup.GetValueOrDefault(p.ProductId, [])
                .Where(i => !branchId.HasValue || i.BranchId == branchId.Value)
                .Select(i => new BranchStockDto(i.BranchId, activeBranches.GetValueOrDefault(i.BranchId, ""), i.StockQuantity))
                .ToList();

            var totalQty = stocks.Sum(s => s.StockQuantity);
            if (preorderable == true && totalQty <= 0)
                continue;

            mapped.Add(new PublicProductDto(
                p.ProductId, p.CategoryId, categories.GetValueOrDefault(p.CategoryId, ""),
                p.Sku, p.Name, p.Description, p.ImageUrl, p.UnitPrice,
                p.RequiresAge18, p.IsPreorderable, totalQty > 0, totalQty, stocks,
                soldLookup.GetValueOrDefault(p.ProductId, 0)));
        }

        IEnumerable<PublicProductDto> ordered = (sort ?? "").Trim().ToLowerInvariant() switch
        {
            "bestseller" => mapped.OrderByDescending(x => x.SoldCount).ThenBy(x => x.ProductId),
            "price_asc" => mapped.OrderBy(x => x.UnitPrice).ThenBy(x => x.ProductId),
            "price_desc" => mapped.OrderByDescending(x => x.UnitPrice).ThenBy(x => x.ProductId),
            _ => mapped.OrderBy(x => x.ProductId),
        };

        var orderedList = ordered.ToList();
        var total = orderedList.Count;
        var pageItems = orderedList.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return (pageItems, total);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-004
    public async Task<PublicProductDto> GetProductDetailAsync(int productId, CancellationToken ct)
    {
        var p = await db.Products.AsNoTracking().FirstOrDefaultAsync(x => x.ProductId == productId && x.IsActive, ct)
            ?? throw new BusinessException("PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm.", 404);

        var catName = await db.Categories.AsNoTracking()
            .Where(c => c.CategoryId == p.CategoryId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(ct) ?? "";

        var activeBranches = await db.Branches.AsNoTracking()
            .Where(b => b.IsActive)
            .ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);

        var stocks = await db.BranchInventories.AsNoTracking()
            .Where(bi => bi.ProductId == p.ProductId && activeBranches.Keys.Contains(bi.BranchId))
            .Select(bi => new BranchStockDto(bi.BranchId, activeBranches[bi.BranchId], bi.StockQuantity))
            .ToListAsync(ct);

        var totalQty = stocks.Sum(s => s.StockQuantity);
        return new PublicProductDto(
            p.ProductId, p.CategoryId, catName, p.Sku, p.Name, p.Description, p.ImageUrl,
            p.UnitPrice, p.RequiresAge18, p.IsPreorderable, totalQty > 0, totalQty, stocks);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-006
    public async Task<(List<PublicPostSummaryDto> Items, int Total)> GetPostsAsync(int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var ver = cache.Get<int>(CacheKeys.PublicPostsVersion);
        var key = $"cat:posts:{ver}:{page}:{pageSize}";
        if (cache.TryGetValue(key, out (List<PublicPostSummaryDto>, int) cached))
            return cached;

        var query = db.BlogPosts.AsNoTracking().Where(p => p.Status == "PUBLISHED");
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.PublishedAt).ThenByDescending(p => p.PostId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new PublicPostSummaryDto(p.PostId, p.Slug, p.Title, p.Summary, p.ThumbnailUrl, p.PublishedAt))
            .ToListAsync(ct);

        var res = (items, total);
        cache.Set(key, res, TimeSpan.FromMinutes(5));
        return res;
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-006
    public async Task<PublicPostDetailDto> GetPostBySlugAsync(string slug, CancellationToken ct)
    {
        var key = CacheKeys.PublicPostSlug(slug);
        if (cache.TryGetValue(key, out PublicPostDetailDto? cached) && cached is not null)
            return cached;

        var post = await db.BlogPosts.AsNoTracking()
            .Where(p => p.Slug == slug && p.Status == "PUBLISHED")
            .Select(p => new PublicPostDetailDto(p.PostId, p.Slug, p.Title, p.Summary, p.Content, p.ThumbnailUrl, p.PublishedAt))
            .FirstOrDefaultAsync(ct)
            ?? throw new BusinessException("POST_NOT_FOUND", "Không tìm thấy bài viết.", 404);

        cache.Set(key, post, TimeSpan.FromMinutes(5));
        return post;
    }
}
