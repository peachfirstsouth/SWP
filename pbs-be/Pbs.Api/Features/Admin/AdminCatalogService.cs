using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Features.Admin;

public sealed class AdminCatalogService(AppDbContext db, IMemoryCache cache)
{
    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-014
    public async Task<List<AdminCategoryDto>> GetCategoriesAsync(CancellationToken ct)
    {
        return await db.Categories.AsNoTracking()
            .OrderBy(c => c.Type).ThenBy(c => c.DisplayOrder).ThenBy(c => c.CategoryId)
            .Select(c => new AdminCategoryDto(c.CategoryId, c.Type, c.Name, c.DisplayOrder, c.IsActive))
            .ToListAsync(ct);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-014
    public async Task<AdminCategoryDto> UpsertCategoryAsync(UpsertCategoryRequest req, CancellationToken ct)
    {
        var type = req.Type?.Trim().ToUpperInvariant();
        if (type is not ("SERVICE" or "PRODUCT"))
            throw new BusinessException("VALIDATION_ERROR", "Loại danh mục phải là SERVICE hoặc PRODUCT.");
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new BusinessException("VALIDATION_ERROR", "Tên danh mục không được để trống.");

        var now = DateTime.Now;
        Category entity;
        if (req.Id is null)
        {
            entity = new Category
            {
                Type = type,
                Name = req.Name.Trim(),
                DisplayOrder = req.DisplayOrder,
                IsActive = req.IsActive,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Categories.Add(entity);
        }
        else
        {
            entity = await db.Categories.FirstOrDefaultAsync(c => c.CategoryId == req.Id.Value, ct)
                ?? throw new BusinessException("CATEGORY_NOT_FOUND", "Không tìm thấy danh mục.", 404);
            entity.Type = type;
            entity.Name = req.Name.Trim();
            entity.DisplayOrder = req.DisplayOrder;
            entity.IsActive = req.IsActive;
            entity.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKeys.PublicBootstrap);
        return new AdminCategoryDto(entity.CategoryId, entity.Type, entity.Name, entity.DisplayOrder, entity.IsActive);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-016
    public async Task<List<AdminServiceDto>> GetServicesAsync(CancellationToken ct)
    {
        return await db.Services.AsNoTracking()
            .OrderBy(s => s.CategoryId).ThenBy(s => s.ServiceId)
            .Select(s => new AdminServiceDto(
                s.ServiceId, s.CategoryId, s.Name, s.Description, s.ImageUrl,
                s.DurationMinutes, s.Price, s.HasChemical, s.IsActive))
            .ToListAsync(ct);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-016
    public async Task<AdminServiceDto> UpsertServiceAsync(UpsertServiceRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new BusinessException("VALIDATION_ERROR", "Tên dịch vụ không được để trống.");
        if (req.DurationMinutes <= 0 || req.DurationMinutes % 20 != 0)
            throw new BusinessException("INVALID_SERVICE_DURATION", "Thời lượng dịch vụ phải lớn hơn 0 và là bội số của 20 phút.");
        if (req.Price < 0)
            throw new BusinessException("VALIDATION_ERROR", "Giá dịch vụ không được âm.");

        var cat = await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.CategoryId == req.CategoryId, ct);
        if (cat is null || cat.Type != "SERVICE")
            throw new BusinessException("INVALID_CATEGORY_TYPE", "Danh mục dịch vụ không hợp lệ.");

        var now = DateTime.Now;
        Service entity;
        if (req.Id is null)
        {
            entity = new Service
            {
                CategoryId = req.CategoryId,
                Name = req.Name.Trim(),
                Description = req.Description?.Trim(),
                ImageUrl = req.ImageUrl?.Trim(),
                DurationMinutes = req.DurationMinutes,
                Price = req.Price,
                HasChemical = req.HasChemical,
                IsActive = req.IsActive,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Services.Add(entity);
        }
        else
        {
            entity = await db.Services.FirstOrDefaultAsync(s => s.ServiceId == req.Id.Value, ct)
                ?? throw new BusinessException("SERVICE_NOT_FOUND", "Không tìm thấy dịch vụ.", 404);
            entity.CategoryId = req.CategoryId;
            entity.Name = req.Name.Trim();
            entity.Description = req.Description?.Trim();
            entity.ImageUrl = req.ImageUrl?.Trim();
            entity.DurationMinutes = req.DurationMinutes;
            entity.Price = req.Price;
            entity.HasChemical = req.HasChemical;
            entity.IsActive = req.IsActive;
            entity.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKeys.PublicBootstrap);
        return new AdminServiceDto(
            entity.ServiceId, entity.CategoryId, entity.Name, entity.Description, entity.ImageUrl,
            entity.DurationMinutes, entity.Price, entity.HasChemical, entity.IsActive);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-018
    public async Task<List<AdminProductDto>> GetProductsAsync(CancellationToken ct)
    {
        return await db.Products.AsNoTracking()
            .OrderBy(p => p.ProductId)
            .Select(p => new AdminProductDto(
                p.ProductId, p.CategoryId, p.Sku, p.Name, p.Description, p.ImageUrl,
                p.UnitPrice, p.CostPrice, p.RequiresAge18, p.IsPreorderable, p.IsActive))
            .ToListAsync(ct);
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-018
    public async Task<AdminProductDto> UpsertProductAsync(UpsertProductRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new BusinessException("VALIDATION_ERROR", "Tên sản phẩm không được để trống.");
        if (req.UnitPrice < 0 || req.CostPrice < 0)
            throw new BusinessException("VALIDATION_ERROR", "Giá bán và giá vốn không được âm.");

        var cat = await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.CategoryId == req.CategoryId, ct);
        if (cat is null || cat.Type != "PRODUCT")
            throw new BusinessException("INVALID_CATEGORY_TYPE", "Danh mục sản phẩm không hợp lệ.");

        var now = DateTime.Now;

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        Product entity;
        if (req.Id is null)
        {
            var sku = string.IsNullOrWhiteSpace(req.Sku)
                ? await GenerateUniqueProductSkuAsync(now, ct)
                : req.Sku.Trim().ToUpperInvariant();

            if (await db.Products.AnyAsync(p => p.Sku == sku, ct))
                sku = await GenerateUniqueProductSkuAsync(now, ct);

            entity = new Product
            {
                CategoryId = req.CategoryId,
                Sku = sku,
                Name = req.Name.Trim(),
                Description = req.Description?.Trim(),
                ImageUrl = req.ImageUrl?.Trim(),
                UnitPrice = req.UnitPrice,
                CostPrice = req.CostPrice,
                RequiresAge18 = req.RequiresAge18,
                IsPreorderable = req.IsPreorderable,
                IsActive = req.IsActive,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Products.Add(entity);
            await db.SaveChangesAsync(ct);

            var branchIds = await db.Branches.AsNoTracking().Select(b => b.BranchId).ToListAsync(ct);
            foreach (var bid in branchIds)
            {
                db.BranchInventories.Add(new BranchInventory
                {
                    BranchId = bid,
                    ProductId = entity.ProductId,
                    StockQuantity = 0,
                    UpdatedAt = now
                });
            }
            await db.SaveChangesAsync(ct);
        }
        else
        {
            entity = await db.Products.FirstOrDefaultAsync(p => p.ProductId == req.Id.Value, ct)
                ?? throw new BusinessException("PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm.", 404);

            // SKU is auto-generated and immutable after creation
            entity.CategoryId = req.CategoryId;
            entity.Name = req.Name.Trim();
            entity.Description = req.Description?.Trim();
            entity.ImageUrl = req.ImageUrl?.Trim();
            entity.UnitPrice = req.UnitPrice;
            entity.CostPrice = req.CostPrice;
            entity.RequiresAge18 = req.RequiresAge18;
            entity.IsPreorderable = req.IsPreorderable;
            entity.IsActive = req.IsActive;
            entity.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
        }

        if (tx is not null) await tx.CommitAsync(ct);
        return new AdminProductDto(
            entity.ProductId, entity.CategoryId, entity.Sku, entity.Name, entity.Description, entity.ImageUrl,
            entity.UnitPrice, entity.CostPrice, entity.RequiresAge18, entity.IsPreorderable, entity.IsActive);
    }

    private async Task<string> GenerateUniqueProductSkuAsync(DateTime now, CancellationToken ct)
    {
        for (var i = 0; i < 10; i++)
        {
            var suffix = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            var candidate = $"PRD-{now:yyyyMMdd}-{suffix}";
            if (!await db.Products.AnyAsync(p => p.Sku == candidate, ct))
                return candidate;
        }
        return $"PRD-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
    }

    // @ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-022
    public async Task<AdminCancelReasonDto> UpsertCancelReasonAsync(UpsertCancelReasonRequest req, CancellationToken ct)
    {
        var applicable = req.ApplicableTo?.Trim().ToUpperInvariant();
        if (applicable is not ("CUSTOMER" or "SHOP" or "BOTH"))
            throw new BusinessException("VALIDATION_ERROR", "ApplicableTo phải là CUSTOMER, SHOP hoặc BOTH.");
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Label))
            throw new BusinessException("VALIDATION_ERROR", "Mã và nhãn lý do hủy không được để trống.");

        var code = req.Code.Trim().ToUpperInvariant();
        CancelReason entity;
        if (req.Id is null)
        {
            if (await db.CancelReasons.AnyAsync(r => r.Code == code, ct))
                throw new BusinessException("CANCEL_REASON_CODE_EXISTS", $"Mã lý do hủy '{code}' đã tồn tại.", 409);

            entity = new CancelReason
            {
                Code = code,
                Label = req.Label.Trim(),
                ApplicableTo = applicable,
                HasViolation = req.HasViolation,
                IsActive = req.IsActive
            };
            db.CancelReasons.Add(entity);
        }
        else
        {
            entity = await db.CancelReasons.FirstOrDefaultAsync(r => r.CancelReasonId == req.Id.Value, ct)
                ?? throw new BusinessException("CANCEL_REASON_NOT_FOUND", "Không tìm thấy lý do hủy.", 404);
            if (await db.CancelReasons.AnyAsync(r => r.Code == code && r.CancelReasonId != entity.CancelReasonId, ct))
                throw new BusinessException("CANCEL_REASON_CODE_EXISTS", $"Mã lý do hủy '{code}' đã tồn tại.", 409);

            entity.Code = code;
            entity.Label = req.Label.Trim();
            entity.ApplicableTo = applicable;
            entity.HasViolation = req.HasViolation;
            entity.IsActive = req.IsActive;
        }

        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKeys.PublicBootstrap);
        return new AdminCancelReasonDto(entity.CancelReasonId, entity.Code, entity.Label, entity.ApplicableTo, entity.HasViolation, entity.IsActive);
    }
}
