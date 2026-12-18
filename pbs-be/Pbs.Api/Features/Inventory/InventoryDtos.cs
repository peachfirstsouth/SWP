namespace Pbs.Api.Features.Inventory;

public sealed record InventoryStockItemDto(
    int BranchId,
    string BranchName,
    int ProductId,
    string Sku,
    string ProductName,
    decimal UnitPrice,
    decimal? CostPrice,
    bool IsPreorderable,
    bool RequiresAge18,
    int StockQuantity,
    bool IsLowStock,
    DateTime UpdatedAt);

public sealed record InventoryTransactionDto(
    int TransactionId,
    int BranchId,
    string BranchName,
    int ProductId,
    string Sku,
    string ProductName,
    string Type,
    int QuantityDelta,
    string? ReferenceCode,
    string Note,
    int PerformedByUserId,
    string PerformedByName,
    DateTime CreatedAt);

public sealed record ImbalancedTransferDto(
    string ReferenceCode,
    int ProductId,
    string ProductName,
    int NetQuantityDelta);

public sealed record InventoryTransactionsResponse(
    List<InventoryTransactionDto> Transactions,
    List<ImbalancedTransferDto> ImbalancedTransfers,
    List<PendingTransferDto> PendingTransfers,
    List<LossSummaryDto> LossSummary);

/// <summary>Số lượng và giá trị hàng bị ghi giảm ngoài bán hàng, theo chi nhánh và người ghi (chỉ ADMIN).</summary>
public sealed record LossSummaryDto(
    int BranchId,
    string BranchName,
    int UserId,
    string UserName,
    int InternalUseQty,
    int DamagedQty,
    int AdjustDownQty,
    int AdjustUpQty,
    decimal LossValue);

public sealed record PendingTransferLineDto(int ProductId, string Sku, string ProductName, int Quantity);

public sealed record PendingTransferDto(
    string ReferenceCode,
    int FromBranchId,
    string FromBranchName,
    int ToBranchId,
    string ToBranchName,
    DateTime SentAt,
    string SentByName,
    string Note,
    List<PendingTransferLineDto> Items);

public sealed record InventoryTxLineRequest(int ProductId, int QuantityDelta);

public sealed record CreateInventoryTransactionRequest(
    string Type,
    int? BranchId = null,
    string? ReferenceCode = null,
    string Note = "",
    List<InventoryTxLineRequest>? Items = null);
