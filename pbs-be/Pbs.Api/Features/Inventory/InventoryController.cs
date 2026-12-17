using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Inventory;

[ApiController]
[Route("api/v1/inventory")]
public sealed class InventoryController(InventoryService service) : ControllerBase
{
    // API_ID: INV-01
    [HttpGet("stocks")]
    [Authorize(Roles = "STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<List<InventoryStockItemDto>>>> GetStocks(
        [FromQuery] int? branchId,
        CancellationToken ct) =>
        Ok(ApiResponse<List<InventoryStockItemDto>>.Ok(await service.GetStocksAsync(branchId, ct)));

    // API_ID: INV-02
    [HttpGet("transactions")]
    [Authorize(Roles = "BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<InventoryTransactionsResponse>>> GetTransactions(
        [FromQuery] int? branchId,
        [FromQuery] int? productId,
        [FromQuery] string? type,
        [FromQuery] string? referenceCode,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var (data, total) = await service.GetTransactionsAsync(branchId, productId, type, referenceCode, fromDate, toDate, page, pageSize, ct);
        return Ok(ApiResponse<InventoryTransactionsResponse>.Ok(data, new ApiMeta(Math.Max(1, page), Math.Clamp(pageSize, 1, 50), total)));
    }

    // API_ID: INV-03
    [HttpPost("transactions")]
    [Authorize(Roles = "BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<List<InventoryTransactionDto>>>> CreateTransactions(
        [FromBody] CreateInventoryTransactionRequest req,
        CancellationToken ct) =>
        Ok(ApiResponse<List<InventoryTransactionDto>>.Ok(await service.CreateTransactionsAsync(req, ct)));
}
