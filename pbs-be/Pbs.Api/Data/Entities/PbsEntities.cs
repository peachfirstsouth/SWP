namespace Pbs.Api.Data.Entities;

public sealed class Branch
{
    public int BranchId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public TimeOnly OpenTime { get; set; }
    public TimeOnly CloseTime { get; set; }
    public DateOnly? WalkInPausedDate { get; set; }
    public string? HandoverNote { get; set; }
    public DateOnly? HandoverDate { get; set; }
    public int? HandoverByUserId { get; set; }
    public int? HandoverAckByUserId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class BranchClosure
{
    public int ClosureId { get; set; }
    public int? BranchId { get; set; }
    public DateOnly ClosureDate { get; set; }
    public DateOnly ClosureEndDate { get; set; }
    public string Reason { get; set; } = "";
    public int CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class User
{
    public int UserId { get; set; }
    public string Role { get; set; } = "CUSTOMER";
    public int? BranchId { get; set; }
    public string FullName { get; set; } = "";
    public string MobilePhone { get; set; } = "";
    public string? Email { get; set; }
    public string PasswordHash { get; set; } = "";
    public string? AvatarUrl { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutEndAt { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class AuthToken
{
    public int AuthTokenId { get; set; }
    public int? UserId { get; set; }
    public string TokenHash { get; set; } = "";
    public string TokenType { get; set; } = "";
    public string? TargetPhone { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class Customer
{
    public int CustomerId { get; set; }
    public int? UserId { get; set; }
    public string? GuestFullName { get; set; }
    public string? GuestMobilePhone { get; set; }
    public string? AllergyTags { get; set; }
    public string? AllergyNote { get; set; }
    public int CompletedBookingCount { get; set; }
    public DateTime? BlockedUntilAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class Barber
{
    public int BarberId { get; set; }
    public string TierLevel { get; set; } = "JUNIOR";
    public string? Bio { get; set; }
    public bool IsWorking { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class Category
{
    public int CategoryId { get; set; }
    public string Type { get; set; } = "SERVICE";
    public string Name { get; set; } = "";
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class Service
{
    public int ServiceId { get; set; }
    public int CategoryId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public bool HasChemical { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class BarberService
{
    public int BarberId { get; set; }
    public int ServiceId { get; set; }
}

public sealed class Product
{
    public int ProductId { get; set; }
    public int CategoryId { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal CostPrice { get; set; }
    public bool RequiresAge18 { get; set; }
    public bool IsPreorderable { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class CancelReason
{
    public int CancelReasonId { get; set; }
    public string Code { get; set; } = "";
    public string Label { get; set; } = "";
    public string ApplicableTo { get; set; } = "BOTH";
    public bool HasViolation { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Booking
{
    public int BookingId { get; set; }
    public string BookingCode { get; set; } = "";
    public string? GroupCode { get; set; }
    public int BranchId { get; set; }
    public int CustomerId { get; set; }
    public int? BarberId { get; set; }
    public string BookingSource { get; set; } = "ONLINE_CUSTOMER";
    public string Status { get; set; } = "PENDING_CONFIRMATION";
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public int TotalDurationMinutes { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? DiscountReason { get; set; }
    public int? DiscountByUserId { get; set; }
    public decimal FinalAmount { get; set; }
    public int CommissionPercentSnapshot { get; set; }
    public decimal CommissionAmount { get; set; }
    public string? GuestAccessToken { get; set; }
    public int RescheduleCount { get; set; }
    public int? RescheduledByUserId { get; set; }
    public DateTime? RescheduledAt { get; set; }
    public string? RescheduleReason { get; set; }
    public int? CancelReasonId { get; set; }
    public string? CustomerNote { get; set; }
    public string? BarberNote { get; set; }
    public bool ChemicalAlertAck { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? CheckedInAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public int? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class BookingServiceItem
{
    public int BookingServiceId { get; set; }
    public int BookingId { get; set; }
    public int ServiceId { get; set; }
    public string ServiceNameSnapshot { get; set; } = "";
    public int DurationMinutesSnapshot { get; set; }
    public decimal UnitPrice { get; set; }
}

/// <summary>Giá trị hợp lệ của Violations.ViolationType — phải khớp CK_Violations_Type trong SQL.</summary>
public static class ViolationTypes
{
    public const string NoShow = "NO_SHOW";
    public const string LateCancel = "LATE_CANCEL";
    public const string AbuseCancel = "ABUSE_CANCEL";
    public const string StaffReport = "STAFF_REPORT";
}

public sealed class Violation
{
    public int ViolationId { get; set; }
    public int CustomerId { get; set; }
    public int? BookingId { get; set; }
    public string ViolationType { get; set; } = "";
    public bool IsExcused { get; set; }
    public int? ExcusedByUserId { get; set; }
    public string? ExcusedReason { get; set; }
    public DateTime? ExcusedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Staff/BM báo cáo khách vi phạm; Admin duyệt (sinh Violations STAFF_REPORT) hoặc từ chối.</summary>
public sealed class CustomerReport
{
    public int ReportId { get; set; }
    public int CustomerId { get; set; }
    public int? BookingId { get; set; }
    public int BranchId { get; set; }
    public int ReportedByUserId { get; set; }
    public string ReasonCode { get; set; } = "";
    public string Note { get; set; } = "";
    public string Status { get; set; } = CustomerReportStatuses.Pending;
    public int? ReviewedByUserId { get; set; }
    public string? ReviewNote { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public int? ViolationId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public static class CustomerReportStatuses
{
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
}

public static class CustomerReportReasons
{
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
        { "ABUSIVE", "FAKE_INFO", "SPAM_BOOKING", "OTHER" };
}

public sealed class BranchInventory
{
    public int BranchId { get; set; }
    public int ProductId { get; set; }
    public int StockQuantity { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class InventoryTransaction
{
    public int TransactionId { get; set; }
    public int BranchId { get; set; }
    public int ProductId { get; set; }
    public string Type { get; set; } = "";
    public int QuantityDelta { get; set; }
    public string? ReferenceCode { get; set; }
    public string Note { get; set; } = "";
    public int PerformedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class Order
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public int BranchId { get; set; }
    public int? BookingId { get; set; }
    public int? StaffUserId { get; set; }
    public int? CustomerId { get; set; }
    public string Status { get; set; } = "COMPLETED";
    public bool Age18Confirmed { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? DiscountReason { get; set; }
    public int? DiscountByUserId { get; set; }
    public decimal FinalAmount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class OrderItem
{
    public int OrderItemId { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal UnitCost { get; set; }
    public string? PrepNote { get; set; }
}

public sealed class Payment
{
    public int PaymentId { get; set; }
    public int BranchId { get; set; }
    public int? BookingId { get; set; }
    public int? OrderId { get; set; }
    public string Purpose { get; set; } = "";
    public string Method { get; set; } = "";
    public string Status { get; set; } = "";
    public decimal Amount { get; set; }
    public long? PayosOrderCode { get; set; }
    public DateTime? PaidAt { get; set; }
    public int? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class PayosPendingOrder
{
    public long OrderCode { get; set; }
    public string Purpose { get; set; } = "";
    public int BranchId { get; set; }
    public string PayloadJson { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class Shift
{
    public int ShiftId { get; set; }
    public string Name { get; set; } = "";
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class WeeklyRoster
{
    public int RosterId { get; set; }
    public int BranchId { get; set; }
    public DateOnly WeekStartDate { get; set; }
    public DateTime RegistrationDeadline { get; set; }
    public int MinShiftsPerStaff { get; set; }
    public string Status { get; set; } = "OPEN";
    public int? PublishedByUserId { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class RosterRequirement
{
    public int RequirementId { get; set; }
    public int RosterId { get; set; }
    public DateOnly WorkDate { get; set; }
    public int ShiftId { get; set; }
    public int RequiredBarbers { get; set; }
    public int RequiredStaff { get; set; }
}

public sealed class ShiftRegistration
{
    public int RegistrationId { get; set; }
    public int RosterId { get; set; }
    public int UserId { get; set; }
    public DateOnly WorkDate { get; set; }
    public int ShiftId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class WorkSchedule
{
    public int ScheduleId { get; set; }
    public int BranchId { get; set; }
    public int? RosterId { get; set; }
    public int UserId { get; set; }
    public DateOnly WorkDate { get; set; }
    public int ShiftId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? AttendedAt { get; set; }
    public int? AttendedByUserId { get; set; }
}

public sealed class ManagerAttendance
{
    public int AttendanceId { get; set; }
    public int UserId { get; set; }
    public int BranchId { get; set; }
    public DateOnly WorkDate { get; set; }
    public DateTime AttendedAt { get; set; } = DateTime.Now;
    public int AttendedByUserId { get; set; }
}

public sealed class ShiftSwapRequest
{
    public int SwapId { get; set; }
    public int BranchId { get; set; }
    public int RequesterUserId { get; set; }
    public int TargetUserId { get; set; }
    public int? FromScheduleId { get; set; }
    public int? ToScheduleId { get; set; }
    public string Status { get; set; } = "PENDING_PEER";
    public string? Reason { get; set; }
    public int? ReviewedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class LeaveRequest
{
    public int LeaveRequestId { get; set; }
    public int BranchId { get; set; }
    public int UserId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "PENDING";
    public int? ReviewedByUserId { get; set; }
    public string? ReviewNote { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class BlogPost
{
    public int PostId { get; set; }
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Summary { get; set; }
    public string Content { get; set; } = "";
    public string? ThumbnailUrl { get; set; }
    public string Status { get; set; } = "DRAFT";
    public int AuthorUserId { get; set; }
    public int? ReviewedByUserId { get; set; }
    public string? RejectReason { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class Notification
{
    public int NotificationId { get; set; }
    public int UserId { get; set; }
    public string Type { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public int? ReferenceId { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class PolicySetting
{
    public string PolicyKey { get; set; } = "";
    public string PolicyValue { get; set; } = "";
    public string? Description { get; set; }
    public int? UpdatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
