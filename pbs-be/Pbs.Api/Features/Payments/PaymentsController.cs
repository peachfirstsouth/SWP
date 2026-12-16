using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pbs.Api.Common;

namespace Pbs.Api.Features.Payments;

[ApiController]
[Route("api/v1")]
public sealed class PaymentsController(PaymentService service) : ControllerBase
{
    // API_ID: PAY-01
    [HttpPost("payments")]
    [Authorize(Roles = "STAFF,BRANCH_MANAGER")]
    public async Task<ActionResult<ApiResponse<CreatePaymentResponse>>> CreatePayment(
        [FromBody] CreatePaymentRequest req,
        CancellationToken ct) =>
        Ok(ApiResponse<CreatePaymentResponse>.Ok(await service.CreatePaymentAsync(req, ct)));

    // API_ID: PAY-02
    [HttpPost("payments/webhooks/payos")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PayosWebhookResponse>>> PayosWebhook(
        [FromBody] PayosWebhookRequest req,
        CancellationToken ct) =>
        Ok(ApiResponse<PayosWebhookResponse>.Ok(await service.HandlePayosWebhookAsync(req, ct)));

    // API_ID: PAY-03
    [HttpGet("payments")]
    [Authorize(Roles = "STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<IActionResult> GetPayments(
        [FromQuery] long? payosOrderCode,
        [FromQuery] int? branchId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] string? method,
        [FromQuery] string? purpose,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (payosOrderCode.HasValue)
            return Ok(ApiResponse<PayosOrderStatusDto>.Ok(await service.GetPayosStatusAsync(payosOrderCode.Value, ct)));

        var (items, total) = await service.ListPaymentsAsync(branchId, fromDate, toDate, method, purpose, page, pageSize, ct);
        return Ok(ApiResponse<List<PaymentItemDto>>.Ok(items, new ApiMeta(Math.Max(1, page), Math.Clamp(pageSize, 1, 50), total)));
    }

    // API_ID: PAY-04
    [HttpGet("pos/orders")]
    [Authorize(Roles = "STAFF,BRANCH_MANAGER,ADMIN")]
    public async Task<ActionResult<ApiResponse<List<OrderListItemDto>>>> GetOrders(
        [FromQuery] int? orderId,
        [FromQuery] int? branchId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var (items, total) = await service.ListOrdersAsync(orderId, branchId, fromDate, toDate, page, pageSize, ct);
        return Ok(ApiResponse<List<OrderListItemDto>>.Ok(items, new ApiMeta(Math.Max(1, page), Math.Clamp(pageSize, 1, 50), total)));
    }
}
