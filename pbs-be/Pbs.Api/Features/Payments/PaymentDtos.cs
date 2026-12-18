using System.Text.Json;

namespace Pbs.Api.Features.Payments;

public sealed record PosCartItemRequest(int ProductId, int Quantity);

public sealed record CreatePaymentRequest(
    string Purpose,
    string Method,
    int? BookingId = null,
    List<PosCartItemRequest>? Items = null,
    int? CustomerId = null,
    decimal DiscountAmount = 0,
    string? DiscountReason = null);

public sealed record CreatePaymentResponse(
    string Purpose,
    string Method,
    string Status,
    decimal Amount,
    decimal ServiceAmount,
    decimal PreOrderAmount,
    int? PaymentId = null,
    int? PreOrderPaymentId = null,
    int? BookingId = null,
    int? OrderId = null,
    string? OrderCode = null,
    decimal? CommissionAmount = null,
    long? PayosOrderCode = null,
    string? CheckoutUrl = null,
    string? QrCode = null,
    DateTime? ExpiresAt = null);

public sealed record PayosWebhookRequest(
    string? Code,
    string? Desc,
    bool Success,
    JsonElement Data,
    string? Signature);

public sealed record PayosWebhookResponse(
    bool Processed,
    bool Duplicate,
    long? OrderCode,
    string? Purpose);

public sealed record PayosOrderStatusDto(
    long OrderCode,
    string Status,
    int? PaymentId,
    int? BookingId,
    int? OrderId,
    DateTime? PaidAt);

public sealed record PaymentItemDto(
    int PaymentId,
    int BranchId,
    string BranchName,
    int? BookingId,
    string? BookingCode,
    int? OrderId,
    string? OrderCode,
    string Purpose,
    string Method,
    string Status,
    decimal Amount,
    long? PayosOrderCode,
    DateTime? PaidAt,
    DateTime CreatedAt,
    decimal DiscountAmount = 0,
    string? DiscountReason = null,
    string? StaffName = null);

public sealed record OrderItemDetailDto(
    int ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal? UnitCost,
    string? PrepNote);

public sealed record OrderListItemDto(
    int OrderId,
    string OrderCode,
    int BranchId,
    string BranchName,
    int? BookingId,
    int? StaffUserId,
    string? StaffName,
    int? CustomerId,
    string Status,
    bool Age18Confirmed,
    decimal Subtotal,
    decimal DiscountAmount,
    string? DiscountReason,
    decimal FinalAmount,
    DateTime CreatedAt,
    List<OrderItemDetailDto> Items);
