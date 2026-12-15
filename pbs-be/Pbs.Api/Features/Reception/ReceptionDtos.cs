using Pbs.Api.Features.Bookings;

namespace Pbs.Api.Features.Reception;

public sealed record HandoverNoteDto(
    string Note,
    DateOnly HandoverDate,
    int? HandoverByUserId,
    string? HandoverByName,
    int? HandoverAckByUserId,
    string? HandoverAckByName,
    bool IsAcknowledged);

public sealed record BoardBarberDto(
    int BarberId,
    string FullName,
    string TierLevel,
    bool IsBusy,
    string? CurrentBookingCode,
    List<int> ServiceIds);

public sealed record EarlyPullUpSuggestionDto(
    int BarberId,
    string BarberName,
    int BookingId,
    string BookingCode,
    string CustomerName,
    DateTime CheckedInAt,
    string Reason);

public sealed record ConflictBookingDto(
    int BookingId,
    string BookingCode,
    string CustomerName,
    string Status,
    DateTime StartAt,
    DateTime EndAt);

public sealed record FreeBarberSuggestionDto(
    int BarberId,
    string FullName,
    string TierLevel);

/// <summary>Báo trùng giờ cho 1 lịch đang chờ duyệt (chỉ đọc — không thay đổi dữ liệu).</summary>
public sealed record PendingConflictDto(
    int BookingId,
    List<ConflictBookingDto> Locked,
    List<ConflictBookingDto> PendingOthers,
    List<FreeBarberSuggestionDto> FreeBarbers);

public sealed record ConsoleBookingCardDto(
    int BookingId,
    string BookingCode,
    string? GroupCode,
    int BranchId,
    string BranchName,
    int CustomerId,
    string CustomerName,
    string CustomerPhone,
    bool IsRegularCustomer,
    int ActiveViolations90d,
    string? LastViolationType,
    int? BarberId,
    string? BarberName,
    string BookingSource,
    string Status,
    DateTime StartAt,
    DateTime EndAt,
    int TotalDurationMinutes,
    decimal FinalAmount,
    string? CustomerNote,
    string? BarberNote,
    bool ChemicalSafetyAlert,
    string? AllergyTags,
    string? AllergyNote,
    bool ChemicalAlertAck,
    bool IsOverdueConfirm,
    bool IsOverdueGrace,
    DateTime? ConfirmedAt,
    DateTime? CheckedInAt,
    DateTime? CompletedAt,
    DateTime CreatedAt,
    List<BookingServiceDto> Services,
    PreOrderSummaryDto? PreOrder);

public sealed record ReceptionBoardResponse(
    int BranchId,
    string BranchName,
    DateOnly Date,
    bool WalkInPaused,
    HandoverNoteDto? HandoverNote,
    int HangingCount,
    List<ConsoleBookingCardDto> PendingConfirmation,
    List<ConsoleBookingCardDto> CheckedIn,
    List<ConsoleBookingCardDto> InProgress,
    List<ConsoleBookingCardDto> Confirmed,
    List<BoardBarberDto> Barbers,
    List<EarlyPullUpSuggestionDto> EarlyPullUpSuggestions,
    List<PendingConflictDto> PendingConflicts);

public sealed record BarberBoardResponse(
    int BarberId,
    DateOnly FromDate,
    DateOnly ToDate,
    List<ConsoleBookingCardDto> Bookings);

public sealed record ConsoleBoardResponse(
    string View,
    ReceptionBoardResponse? Reception,
    BarberBoardResponse? Barber);

public sealed record BarberNoteHistoryItemDto(
    int BookingId,
    string BookingCode,
    string BranchName,
    string? BarberName,
    DateTime? CompletedAt,
    string BarberNote);

public sealed record ConsoleBookingDetailDto(
    ConsoleBookingCardDto Booking,
    bool CanEditBarberNote,
    List<BarberNoteHistoryItemDto> CustomerBarberNoteHistory);

public sealed record WalkInBookingRequest(
    string FullName,
    string MobilePhone,
    List<int> ServiceIds,
    int? BarberId = null,
    bool StartImmediately = false,
    string? CustomerNote = null);

public sealed record UpdatePreOrderItemRequest(int ProductId, int Quantity);

public sealed record PatchConsoleBookingRequest(
    string Action,
    int? BarberId = null,
    DateTime? StartAt = null,
    List<int>? ServiceIds = null,
    List<UpdatePreOrderItemRequest>? Items = null,
    string? RescheduleReason = null,
    bool ForceCapacityOverride = false,
    int? CancelReasonId = null,
    string? BarberNote = null,
    bool ConfirmGroup = false);

public sealed record PatchConsoleBookingResponse(
    ConsoleBookingCardDto Booking,
    List<ConsoleBookingCardDto>? SuggestedWalkInCandidates = null);

public sealed record ConsoleCustomerItemDto(
    int CustomerId,
    int? UserId,
    string FullName,
    string MobilePhone,
    bool IsRegularCustomer,
    int CompletedBookingCount,
    int ActiveViolations90d,
    DateTime? BlockedUntilAt,
    string? AllergyTags,
    string? AllergyNote,
    string? LatestBarberNote,
    List<ConsoleBookingCardDto> RecentBookings);

public sealed record BranchOpsRequest(
    string Action,
    int? BranchId = null,
    bool? Paused = null,
    string? HandoverNote = null);

public sealed record BranchOpsResponse(
    int BranchId,
    bool WalkInPaused,
    HandoverNoteDto? HandoverNote);

// REC-08: Staff/BM báo cáo khách vi phạm (Admin duyệt ở ADM-19/20)
public sealed record CreateCustomerReportRequest(
    int CustomerId,
    string ReasonCode,
    string Note,
    int? BookingId = null);

public sealed record CreateCustomerReportResponse(
    int ReportId,
    string Status,
    DateTime CreatedAt);
