namespace Pbs.Api.Features.Bookings;

public sealed record SeatRequest(List<int> ServiceIds, int? BarberId);

public sealed record SlotQueryRequest(
    int BranchId,
    DateOnly Date,
    List<SeatRequest> Seats);

public sealed record SlotItemDto(
    string Time,
    DateTime StartAt,
    bool Available,
    string? DisabledReason,
    List<int>? FreeBarberIds = null);

public sealed record SlotQueryResponse(
    int BranchId,
    DateOnly Date,
    int TotalDurationMinutes,
    bool IsClosed,
    string? ClosureReason,
    List<SlotItemDto> Slots);

public sealed record RefreshmentItemRequest(
    int ProductId,
    int Quantity,
    string? PrepNote = null);

public sealed record CreateBookingRequest(
    int BranchId,
    DateTime StartAt,
    List<SeatRequest> Seats,
    string? FullName = null,
    string? MobilePhone = null,
    string? CustomerNote = null,
    string? TurnstileToken = null,
    string? Honeypot = null,
    List<RefreshmentItemRequest>? Refreshments = null,
    bool ConfirmAge18 = false,
    string? AllergyTags = null,
    string? AllergyNote = null,
    bool ChemicalAlertAck = false);

public sealed record BookingServiceDto(
    int ServiceId,
    string ServiceName,
    int DurationMinutes,
    decimal UnitPrice,
    bool HasChemical);

public sealed record PreOrderItemDto(
    int ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    string? PrepNote,
    bool RequiresAge18);

public sealed record PreOrderSummaryDto(
    int OrderId,
    string OrderCode,
    string Status,
    bool Age18Confirmed,
    decimal Subtotal,
    decimal FinalAmount,
    List<PreOrderItemDto> Items);

// Strictly omits BarberNote for Guest and Customer (REQ-006, REQ-008, REQ-009)
public sealed record CustomerBookingDto(
    int BookingId,
    string BookingCode,
    string? GroupCode,
    int BranchId,
    string BranchName,
    int? BarberId,
    string? BarberName,
    string BookingSource,
    string Status,
    DateTime StartAt,
    DateTime EndAt,
    int TotalDurationMinutes,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal FinalAmount,
    int RescheduleCount,
    string? CustomerNote,
    bool ChemicalAlertAck,
    DateTime? ConfirmedAt,
    DateTime? CheckedInAt,
    DateTime? CompletedAt,
    DateTime? CancelledAt,
    DateTime CreatedAt,
    bool CanReschedule,
    bool CanCancel,
    bool IsLateCancelWarning,
    List<BookingServiceDto> Services,
    PreOrderSummaryDto? PreOrder);

public sealed record CreateBookingResponse(
    string? GroupCode,
    List<CustomerBookingDto> Bookings,
    PreOrderSummaryDto? PreOrder);

public sealed record GuestLookupRequest(
    string MobilePhone,
    string Code,
    string? TurnstileToken = null);

public sealed record PatchMyBookingRequest(
    string Action,
    int? CancelReasonId = null,
    DateTime? StartAt = null,
    int? BarberId = null);
