using Microsoft.EntityFrameworkCore;
using Pbs.Api.Data;

namespace Pbs.Api.Common;

public static class InventoryLock
{
    // Khóa dòng tồn kho (UPDLOCK) trong transaction hiện tại để bán hàng và bút toán kho không ghi đè nhau.
    // Gọi TRƯỚC khi đọc StockQuantity. Chỉ có tác dụng với SQL Server; InMemory (test) bỏ qua.
    public static async Task LockBranchInventoryAsync(this AppDbContext db, int branchId, IEnumerable<int> productIds, CancellationToken ct)
    {
        if (!db.Database.IsRelational() || db.Database.CurrentTransaction is null) return;
        // Khóa theo thứ tự ProductId tăng dần để tránh deadlock giữa hai giao dịch.
        foreach (var pid in productIds.Distinct().Order())
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT ProductId FROM dbo.BranchInventories WITH (UPDLOCK, ROWLOCK) WHERE BranchId = {branchId} AND ProductId = {pid}", ct);
        }
    }
}
