namespace Pbs.Api.Data.Entities;

// 1. Organization & People (6 tables)
public class Branch
{
    public int BranchId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public TimeSpan OpenTime { get; set; }
    public TimeSpan CloseTime { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public class BranchClosure
{
    public int ClosureId { get; set; }
    public int? BranchId { get; set; }
    public DateOnly ClosureDate { get; set; }
    public string Reason { get; set; } = "";
    public int CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class User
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

public class AuthToken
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

public class Customer
{
    public int CustomerId { get; set; }
    public int? UserId { get; set; }
    public string? GuestFullName { get; set; }
    public string? GuestMobilePhone { get; set; }
    public int CompletedBookingCount { get; set; }
    public DateTime? BlockedUntilAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public class Barber
{
    public int BarberId { get; set; }
    public string TierLevel { get; set; } = "JUNIOR";
    public string? Bio { get; set; }
    public bool IsWorking { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

// 2. Catalog & Capability (4 tables)
public class Category
{
    public int CategoryId { get; set; }
    public string Type { get; set; } = "SERVICE";
    public string Name { get; set; } = "";
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public class Service
{
    public int ServiceId { get; set; }
    public int CategoryId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public class BarberService
{
    public int BarberId { get; set; }
    public int ServiceId { get; set; }
}

public class Product
{
    public int ProductId { get; set; }
    public int CategoryId { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal CostPrice { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

// 3. Bookings & Violations (4 tables)
public class CancelReason
{
    public int CancelReasonId { get; set; }
    public string Code { get; set; } = "";
    public string Label { get; set; } = "";
    public string ApplicableTo { get; set; } = "BOTH";
    public bool HasViolation { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Booking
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
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? CheckedInAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public int? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public class BookingService
{
    public int BookingServiceId { get; set; }
    public int BookingId { get; set; }
    public int ServiceId { get; set; }
    public string ServiceNameSnapshot { get; set; } = "";
    public int DurationMinutesSnapshot { get; set; }
    public decimal UnitPrice { get; set; }
}

public class Violation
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

// 4. POS, Inventory & Payments (5 tables)
public class BranchInventory
{
    public int BranchId { get; set; }
    public int ProductId { get; set; }
    public int StockQuantity { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public class InventoryTransaction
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

public class Order
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public int BranchId { get; set; }
    public int StaffUserId { get; set; }
    public int? CustomerId { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? DiscountReason { get; set; }
    public int? DiscountByUserId { get; set; }
    public decimal FinalAmount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class OrderItem
{
    public int OrderItemId { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal UnitCost { get; set; }
}

public class Payment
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

// 5. Rosters & Leaves (6 tables)
public class Shift
{
    public int ShiftId { get; set; }
    public string Name { get; set; } = "";
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public bool IsActive { get; set; } = true;
}

public class WeeklyRoster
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

public class RosterRequirement
{
    public int RequirementId { get; set; }
    public int RosterId { get; set; }
    public DateOnly WorkDate { get; set; }
    public int ShiftId { get; set; }
    public int RequiredBarbers { get; set; }
    public int RequiredStaff { get; set; }
}

public class ShiftRegistration
{
    public int RegistrationId { get; set; }
    public int RosterId { get; set; }
    public int UserId { get; set; }
    public DateOnly WorkDate { get; set; }
    public int ShiftId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class WorkSchedule
{
    public int ScheduleId { get; set; }
    public int BranchId { get; set; }
    public int? RosterId { get; set; }
    public int UserId { get; set; }
    public DateOnly WorkDate { get; set; }
    public int ShiftId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class LeaveRequest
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

// 6. Content & Policy (3 tables)
public class BlogPost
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

public class Notification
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

public class PolicySetting
{
    public string PolicyKey { get; set; } = "";
    public string PolicyValue { get; set; } = "";
    public string? Description { get; set; }
    public int? UpdatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
