using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Features.Inventory;

public sealed partial class InventoryService(
    AppDbContext db,
    PolicyService policies,
    CurrentUser currentUser)
{
    // TRANSFER-CN<mã chi nhánh gửi>-CN<mã chi nhánh nhận>-<YYYYMMDD>[-<hậu tố>]
    [GeneratedRegex(@"^TRANSFER-CN(\d{1,9})-CN(\d{1,9})-\d{8}(-[A-Z0-9]{1,6})?$")]
    private static partial Regex TransferRefRegex();

    // @ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-010
    public async Task<List<InventoryStockItemDto>> GetStocksAsync(int? branchId, CancellationToken ct)
    {
        var showCost = currentUser.Role == "ADMIN";
        var lowThreshold = await policies.GetIntAsync("LOW_STOCK_THRESHOLD", 5, ct);

        var q = db.BranchInventories.AsNoTracking().AsQueryable();
        if (currentUser.Role != "ADMIN")
        {
            var myBranch = currentUser.BranchId
                ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản chưa gắn chi nhánh.", 403);
            if (branchId.HasValue && branchId.Value != myBranch)
                throw new BusinessException("FORBIDDEN_BRANCH", "Không có quyền xem tồn kho chi nhánh khác.", 403);
            q = q.Where(bi => bi.BranchId == myBranch);
        }
        else if (branchId.HasValue)
        {
            q = q.Where(bi => bi.BranchId == branchId.Value);
        }

        var list = await (
            from bi in q
            join b in db.Branches.AsNoTracking() on bi.BranchId equals b.BranchId
            join p in db.Products.AsNoTracking() on bi.ProductId equals p.ProductId
            where p.IsActive
            orderby b.Name, p.Name
            select new InventoryStockItemDto(
                bi.BranchId,
                b.Name,
                p.ProductId,
                p.Sku,
                p.Name,
                p.UnitPrice,
                showCost ? p.CostPrice : null,
                p.IsPreorderable,
                p.RequiresAge18,
                bi.StockQuantity,
                bi.StockQuantity <= lowThreshold,
                bi.UpdatedAt)
        ).ToListAsync(ct);

        return list;
    }

    // @ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-010
    public async Task<(InventoryTransactionsResponse Data, int Total)> GetTransactionsAsync(
        int? branchId,
        int? productId,
        string? type,
        string? referenceCode,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var q = db.InventoryTransactions.AsNoTracking().AsQueryable();
        if (currentUser.Role != "ADMIN")
        {
            var myBranch = currentUser.BranchId
                ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản chưa gắn chi nhánh.", 403);
            if (branchId.HasValue && branchId.Value != myBranch)
                throw new BusinessException("FORBIDDEN_BRANCH", "Không có quyền xem sổ cái chi nhánh khác.", 403);
            q = q.Where(t => t.BranchId == myBranch);
        }
        else if (branchId.HasValue)
        {
            q = q.Where(t => t.BranchId == branchId.Value);
        }

        if (productId.HasValue) q = q.Where(t => t.ProductId == productId.Value);
        if (!string.IsNullOrWhiteSpace(type)) q = q.Where(t => t.Type == type.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(referenceCode)) q = q.Where(t => t.ReferenceCode != null && t.ReferenceCode.Contains(referenceCode.Trim()));
        if (fromDate.HasValue) q = q.Where(t => t.CreatedAt >= fromDate.Value.ToDateTime(TimeOnly.MinValue));
        if (toDate.HasValue) q = q.Where(t => t.CreatedAt < toDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));

        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.TransactionId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var brIds = rows.Select(r => r.BranchId).Distinct().ToList();
        var pIds = rows.Select(r => r.ProductId).Distinct().ToList();
        var uIds = rows.Select(r => r.PerformedByUserId).Distinct().ToList();

        var brMap = brIds.Count == 0 ? [] : await db.Branches.AsNoTracking().Where(b => brIds.Contains(b.BranchId)).ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);
        var pMap = pIds.Count == 0 ? [] : await db.Products.AsNoTracking().Where(p => pIds.Contains(p.ProductId)).ToDictionaryAsync(p => p.ProductId, ct);
        var uMap = uIds.Count == 0 ? [] : await db.Users.AsNoTracking().Where(u => uIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        var txs = rows.Select(t =>
        {
            pMap.TryGetValue(t.ProductId, out var prod);
            return new InventoryTransactionDto(
                t.TransactionId,
                t.BranchId,
                brMap.GetValueOrDefault(t.BranchId, ""),
                t.ProductId,
                prod?.Sku ?? "",
                prod?.Name ?? "",
                t.Type,
                t.QuantityDelta,
                t.ReferenceCode,
                t.Note,
                t.PerformedByUserId,
                uMap.GetValueOrDefault(t.PerformedByUserId, ""),
                t.CreatedAt);
        }).ToList();

        var pending = await GetPendingTransfersAsync(ct);

        // Imbalanced TRANSFER_OUT/TRANSFER_IN pairs across chain (ADMIN oversight)
        var imbalanced = new List<ImbalancedTransferDto>();
        if (currentUser.Role == "ADMIN")
        {
            var transferRows = await db.InventoryTransactions.AsNoTracking()
                .Where(t => (t.Type == "TRANSFER_OUT" || t.Type == "TRANSFER_IN") && t.ReferenceCode != null)
                .Select(t => new { t.ReferenceCode, t.ProductId, t.QuantityDelta })
                .ToListAsync(ct);

            // Hàng đang đi đường (chưa nhận) không phải là lệch.
            var inTransit = pending.Select(p => p.ReferenceCode).ToHashSet();
            var grouped = transferRows
                .Where(t => !inTransit.Contains(t.ReferenceCode!))
                .GroupBy(t => (t.ReferenceCode!, t.ProductId))
                .Select(g => new { g.Key.Item1, g.Key.ProductId, Net = g.Sum(x => x.QuantityDelta) })
                .Where(x => x.Net != 0)
                .ToList();

            if (grouped.Count > 0)
            {
                var gpIds = grouped.Select(g => g.ProductId).Distinct().ToList();
                var gpMap = await db.Products.AsNoTracking().Where(p => gpIds.Contains(p.ProductId)).ToDictionaryAsync(p => p.ProductId, p => p.Name, ct);
                imbalanced = grouped.Select(g => new ImbalancedTransferDto(g.Item1, g.ProductId, gpMap.GetValueOrDefault(g.ProductId, ""), g.Net)).ToList();
            }
        }

        return (new InventoryTransactionsResponse(txs, imbalanced, pending, await GetLossSummaryAsync(branchId, fromDate, toDate, ct)), total);
    }

    // Không phụ thuộc bộ lọc loại/sản phẩm của sổ cái. Giá trị tính theo giá vốn HIỆN TẠI.
    private async Task<List<LossSummaryDto>> GetLossSummaryAsync(int? branchId, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct)
    {
        if (currentUser.Role != "ADMIN") return [];

        var q = db.InventoryTransactions.AsNoTracking()
            .Where(t => t.Type == "INTERNAL_USE" || t.Type == "DAMAGED" || t.Type == "ADJUSTMENT");
        if (branchId.HasValue) q = q.Where(t => t.BranchId == branchId.Value);
        if (fromDate.HasValue) q = q.Where(t => t.CreatedAt >= fromDate.Value.ToDateTime(TimeOnly.MinValue));
        if (toDate.HasValue) q = q.Where(t => t.CreatedAt < toDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));

        var rows = await (
            from t in q
            join p in db.Products.AsNoTracking() on t.ProductId equals p.ProductId
            select new { t.BranchId, t.PerformedByUserId, t.Type, t.QuantityDelta, p.CostPrice }
        ).ToListAsync(ct);
        if (rows.Count == 0) return [];

        var uIds = rows.Select(r => r.PerformedByUserId).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => uIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);
        var branches = await db.Branches.AsNoTracking().ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);

        return rows
            .GroupBy(r => (r.BranchId, r.PerformedByUserId))
            .Select(g => new LossSummaryDto(
                g.Key.BranchId, branches.GetValueOrDefault(g.Key.BranchId, ""),
                g.Key.PerformedByUserId, users.GetValueOrDefault(g.Key.PerformedByUserId, ""),
                -g.Where(r => r.Type == "INTERNAL_USE").Sum(r => r.QuantityDelta),
                -g.Where(r => r.Type == "DAMAGED").Sum(r => r.QuantityDelta),
                -g.Where(r => r.Type == "ADJUSTMENT" && r.QuantityDelta < 0).Sum(r => r.QuantityDelta),
                g.Where(r => r.Type == "ADJUSTMENT" && r.QuantityDelta > 0).Sum(r => r.QuantityDelta),
                g.Where(r => r.QuantityDelta < 0).Sum(r => -r.QuantityDelta * r.CostPrice)))
            .OrderByDescending(x => x.LossValue)
            .ToList();
    }

    // Gọi sau khi đã khóa dòng tồn của chi nhánh thao tác, để hai lần bấm đồng thời không ghi đôi.
    private async Task ValidateTransferAsync(
        string type, string refCode, Match match, int branchId, List<InventoryTxLineRequest> items, CancellationToken ct)
    {
        var from = int.Parse(match.Groups[1].Value);
        var to = int.Parse(match.Groups[2].Value);
        var isOut = type == "TRANSFER_OUT";
        if (from == to)
            throw new BusinessException("VALIDATION_ERROR", "Chi nhánh gửi và chi nhánh nhận phải khác nhau.");
        if (branchId != (isOut ? from : to))
            throw new BusinessException("VALIDATION_ERROR", "Mã chuyển kho không khớp chi nhánh đang thao tác.");
        if (await db.InventoryTransactions.AsNoTracking().AnyAsync(t => t.BranchId == branchId && t.Type == type && t.ReferenceCode == refCode, ct))
            throw new BusinessException("DUPLICATE_REFERENCE", $"Phiếu \"{refCode}\" đã được {(isOut ? "gửi" : "nhận")}.", 409);

        if (isOut)
        {
            if (!await db.Branches.AsNoTracking().AnyAsync(b => b.BranchId == to && b.IsActive, ct))
                throw new BusinessException("BRANCH_NOT_FOUND", "Chi nhánh nhận không tồn tại hoặc đã đóng.", 404);
            return;
        }

        var sent = await db.InventoryTransactions.AsNoTracking()
            .Where(t => t.BranchId == from && t.Type == "TRANSFER_OUT" && t.ReferenceCode == refCode)
            .ToListAsync(ct);
        if (sent.Count == 0)
            throw new BusinessException("TRANSFER_NOT_FOUND", "Không tìm thấy phiếu xuất tương ứng.", 404);

        var expected = sent.GroupBy(t => t.ProductId).ToDictionary(g => g.Key, g => -g.Sum(t => t.QuantityDelta));
        var actual = items.GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.Sum(i => i.QuantityDelta));
        if (expected.Count != actual.Count || expected.Any(e => actual.GetValueOrDefault(e.Key) != e.Value))
            throw new BusinessException("TRANSFER_MISMATCH", "Số lượng nhận phải đúng bằng phiếu xuất. Hàng thiếu hoặc hỏng: nhận đủ rồi ghi DAMAGED/ADJUSTMENT.", 409);
    }

    // Phiếu đã xuất nhưng chi nhánh nhận chưa bấm Nhận. BM thấy phiếu mình gửi và phiếu gửi đến mình.
    private async Task<List<PendingTransferDto>> GetPendingTransfersAsync(CancellationToken ct)
    {
        var rows = await db.InventoryTransactions.AsNoTracking()
            .Where(t => (t.Type == "TRANSFER_OUT" || t.Type == "TRANSFER_IN") && t.ReferenceCode != null)
            .ToListAsync(ct);
        var received = rows.Where(t => t.Type == "TRANSFER_IN").Select(t => (t.ReferenceCode!, t.BranchId)).ToHashSet();

        var open = new List<(int From, int To, List<InventoryTransaction> Lines)>();
        foreach (var g in rows.Where(t => t.Type == "TRANSFER_OUT").GroupBy(t => (Ref: t.ReferenceCode!, t.BranchId)))
        {
            var m = TransferRefRegex().Match(g.Key.Ref);
            if (!m.Success) continue;
            var from = int.Parse(m.Groups[1].Value);
            var to = int.Parse(m.Groups[2].Value);
            if (from != g.Key.BranchId || received.Contains((g.Key.Ref, to))) continue;
            if (currentUser.Role != "ADMIN" && currentUser.BranchId != from && currentUser.BranchId != to) continue;
            open.Add((from, to, g.ToList()));
        }
        if (open.Count == 0) return [];

        var pIds = open.SelectMany(o => o.Lines.Select(l => l.ProductId)).Distinct().ToList();
        var uIds = open.Select(o => o.Lines[0].PerformedByUserId).Distinct().ToList();
        var prods = await db.Products.AsNoTracking().Where(p => pIds.Contains(p.ProductId)).ToDictionaryAsync(p => p.ProductId, ct);
        var users = await db.Users.AsNoTracking().Where(u => uIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);
        var branches = await db.Branches.AsNoTracking().ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);

        return open
            .OrderBy(o => o.Lines[0].CreatedAt)
            .Select(o => new PendingTransferDto(
                o.Lines[0].ReferenceCode!,
                o.From, branches.GetValueOrDefault(o.From, ""),
                o.To, branches.GetValueOrDefault(o.To, ""),
                o.Lines[0].CreatedAt,
                users.GetValueOrDefault(o.Lines[0].PerformedByUserId, ""),
                o.Lines[0].Note,
                o.Lines.GroupBy(l => l.ProductId)
                    .Select(g => new PendingTransferLineDto(g.Key, prods[g.Key].Sku, prods[g.Key].Name, -g.Sum(l => l.QuantityDelta)))
                    .ToList()))
            .ToList();
    }

    // @ears .sdd/features/feat-006-payments-pos-inventory/SPEC.md#REQ-011
    public async Task<List<InventoryTransactionDto>> CreateTransactionsAsync(CreateInventoryTransactionRequest req, CancellationToken ct)
    {
        var type = req.Type?.Trim().ToUpperInvariant() ?? "";
        var note = req.Note?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(note) || note.Length > 300)
            throw new BusinessException("VALIDATION_ERROR", "Bắt buộc nhập ghi chú bút toán kho (<= 300 ký tự).");

        if (req.Items is null || req.Items.Count == 0)
            throw new BusinessException("VALIDATION_ERROR", "Cần ít nhất 1 sản phẩm trong bút toán kho.");

        if (type is not ("STOCK_IN" or "INTERNAL_USE" or "DAMAGED" or "ADJUSTMENT" or "TRANSFER_OUT" or "TRANSFER_IN"))
            throw new BusinessException("VALIDATION_ERROR", "Loại bút toán phải là STOCK_IN, INTERNAL_USE, DAMAGED, ADJUSTMENT, TRANSFER_OUT hoặc TRANSFER_IN.");

        var refCode = string.IsNullOrWhiteSpace(req.ReferenceCode) ? null : req.ReferenceCode.Trim().ToUpperInvariant();
        var isTransfer = type is "TRANSFER_OUT" or "TRANSFER_IN";
        var transferRef = TransferRefRegex().Match(refCode ?? "");
        if (isTransfer)
        {
            if (!transferRef.Success)
                throw new BusinessException("VALIDATION_ERROR", "Mã chuyển kho phải theo định dạng TRANSFER-CN<gửi>-CN<nhận>-<YYYYMMDD>.");
        }
        else if (refCode is null)
        {
            var prefix = type switch
            {
                "STOCK_IN" => "IN",
                "INTERNAL_USE" => "USE",
                "DAMAGED" => "DMG",
                "ADJUSTMENT" => "ADJ",
                _ => "INV"
            };
            refCode = $"{prefix}-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
        }

        if (refCode is { Length: > 60 })
            throw new BusinessException("VALIDATION_ERROR", "Mã tham chiếu tối đa 60 ký tự.");

        int targetBranchId;
        if (currentUser.Role == "ADMIN")
        {
            targetBranchId = req.BranchId
                ?? throw new BusinessException("VALIDATION_ERROR", "Admin cần chỉ định chi nhánh cho bút toán kho.");
            if (!await db.Branches.AsNoTracking().AnyAsync(b => b.BranchId == targetBranchId, ct))
                throw new BusinessException("BRANCH_NOT_FOUND", "Chi nhánh không tồn tại.", 404);
        }
        else
        {
            targetBranchId = currentUser.BranchId
                ?? throw new BusinessException("FORBIDDEN_BRANCH", "Tài khoản chưa gắn chi nhánh.", 403);
            if (req.BranchId.HasValue && req.BranchId.Value != targetBranchId)
                throw new BusinessException("FORBIDDEN_BRANCH", "Không có quyền thao tác kho chi nhánh khác.", 403);
        }

        var now = DateTime.Now;
        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var pIds = req.Items.Select(i => i.ProductId).Distinct().ToList();
        var prods = await db.Products.AsNoTracking().Where(p => pIds.Contains(p.ProductId)).ToDictionaryAsync(p => p.ProductId, ct);
        if (prods.Count != pIds.Count)
            throw new BusinessException("PRODUCT_NOT_FOUND", "Một hoặc nhiều sản phẩm không tồn tại.", 404);

        await db.LockBranchInventoryAsync(targetBranchId, pIds, ct);

        // Kiểm tra SAU khi khóa dòng: hai lần tải cùng một phiếu đồng thời thì lần sau phải chờ rồi mới thấy lần trước.
        if (type == "STOCK_IN" && await db.InventoryTransactions.AsNoTracking()
                .AnyAsync(t => t.BranchId == targetBranchId && t.Type == "STOCK_IN" && t.ReferenceCode == refCode, ct))
            throw new BusinessException("DUPLICATE_REFERENCE", $"Phiếu nhập \"{refCode}\" đã được ghi ở chi nhánh này.", 409);

        if (isTransfer)
            await ValidateTransferAsync(type, refCode!, transferRef, targetBranchId, req.Items, ct);

        var invs = await db.BranchInventories
            .Where(bi => bi.BranchId == targetBranchId && pIds.Contains(bi.ProductId))
            .ToDictionaryAsync(bi => bi.ProductId, ct);

        var created = new List<InventoryTransaction>(req.Items.Count);
        foreach (var line in req.Items)
        {
            var delta = line.QuantityDelta;
            if (delta == 0)
                throw new BusinessException("VALIDATION_ERROR", "Số lượng thay đổi không được bằng 0.");

            if (type is "STOCK_IN" or "TRANSFER_IN" && delta <= 0)
                throw new BusinessException("VALIDATION_ERROR", $"{type} yêu cầu số lượng dương (> 0).");
            if (type is "INTERNAL_USE" or "DAMAGED" or "TRANSFER_OUT")
                delta = -Math.Abs(delta);

            if (!invs.TryGetValue(line.ProductId, out var inv))
            {
                inv = new BranchInventory { BranchId = targetBranchId, ProductId = line.ProductId, StockQuantity = 0, UpdatedAt = now };
                db.BranchInventories.Add(inv);
                invs[line.ProductId] = inv;
            }

            if (inv.StockQuantity + delta < 0)
                throw new BusinessException("INSUFFICIENT_STOCK", $"Sản phẩm \"{prods[line.ProductId].Name}\" không đủ tồn kho (hiện có {inv.StockQuantity}).", 409);

            inv.StockQuantity += delta;
            inv.UpdatedAt = now;

            var row = new InventoryTransaction
            {
                BranchId = targetBranchId,
                ProductId = line.ProductId,
                Type = type,
                QuantityDelta = delta,
                ReferenceCode = refCode,
                Note = note,
                PerformedByUserId = currentUser.UserId,
                CreatedAt = now
            };
            db.InventoryTransactions.Add(row);
            created.Add(row);
        }

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        var branchName = await db.Branches.AsNoTracking().Where(b => b.BranchId == targetBranchId).Select(b => b.Name).FirstOrDefaultAsync(ct) ?? "";
        var userName = await db.Users.AsNoTracking().Where(u => u.UserId == currentUser.UserId).Select(u => u.FullName).FirstOrDefaultAsync(ct) ?? "";

        return created.Select(t => new InventoryTransactionDto(
            t.TransactionId, t.BranchId, branchName, t.ProductId,
            prods[t.ProductId].Sku, prods[t.ProductId].Name,
            t.Type, t.QuantityDelta, t.ReferenceCode, t.Note,
            t.PerformedByUserId, userName, t.CreatedAt)).ToList();
    }
}
