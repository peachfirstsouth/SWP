using Microsoft.EntityFrameworkCore;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<BranchClosure> BranchClosures => Set<BranchClosure>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AuthToken> AuthTokens => Set<AuthToken>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Barber> Barbers => Set<Barber>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<BarberService> BarberServices => Set<BarberService>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<CancelReason> CancelReasons => Set<CancelReason>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingServiceItem> BookingServices => Set<BookingServiceItem>();
    public DbSet<Violation> Violations => Set<Violation>();
    public DbSet<CustomerReport> CustomerReports => Set<CustomerReport>();
    public DbSet<BranchInventory> BranchInventories => Set<BranchInventory>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PayosPendingOrder> PayosPendingOrders => Set<PayosPendingOrder>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<WeeklyRoster> WeeklyRosters => Set<WeeklyRoster>();
    public DbSet<RosterRequirement> RosterRequirements => Set<RosterRequirement>();
    public DbSet<ShiftRegistration> ShiftRegistrations => Set<ShiftRegistration>();
    public DbSet<WorkSchedule> WorkSchedules => Set<WorkSchedule>();
    public DbSet<ManagerAttendance> ManagerAttendances => Set<ManagerAttendance>();
    public DbSet<ShiftSwapRequest> ShiftSwapRequests => Set<ShiftSwapRequest>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<BlogPost> BlogPosts => Set<BlogPost>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<PolicySetting> PolicySettings => Set<PolicySetting>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Branch>().ToTable("Branches").HasKey(x => x.BranchId);
        model.Entity<BranchClosure>().ToTable("BranchClosures").HasKey(x => x.ClosureId);
        model.Entity<User>().ToTable("Users").HasKey(x => x.UserId);
        model.Entity<AuthToken>().ToTable("AuthTokens").HasKey(x => x.AuthTokenId);
        model.Entity<Customer>().ToTable("Customers").HasKey(x => x.CustomerId);
        model.Entity<Barber>().ToTable("Barbers").HasKey(x => x.BarberId);
        model.Entity<Barber>().Property(x => x.BarberId).ValueGeneratedNever();

        model.Entity<Category>().ToTable("Categories").HasKey(x => x.CategoryId);
        model.Entity<Service>(e =>
        {
            e.ToTable("Services").HasKey(x => x.ServiceId);
            e.Property(x => x.Price).HasColumnType("decimal(18,0)");
        });
        model.Entity<BarberService>().ToTable("BarberServices").HasKey(x => new { x.BarberId, x.ServiceId });
        model.Entity<Product>(e =>
        {
            e.ToTable("Products").HasKey(x => x.ProductId);
            e.Property(x => x.UnitPrice).HasColumnType("decimal(18,0)");
            e.Property(x => x.CostPrice).HasColumnType("decimal(18,0)");
        });

        model.Entity<CancelReason>().ToTable("CancelReasons").HasKey(x => x.CancelReasonId);
        model.Entity<Booking>(e =>
        {
            e.ToTable("Bookings").HasKey(x => x.BookingId);
            e.Property(x => x.Subtotal).HasColumnType("decimal(18,0)");
            e.Property(x => x.DiscountAmount).HasColumnType("decimal(18,0)");
            e.Property(x => x.FinalAmount).HasColumnType("decimal(18,0)");
            e.Property(x => x.CommissionAmount).HasColumnType("decimal(18,0)");
        });
        model.Entity<BookingServiceItem>(e =>
        {
            e.ToTable("BookingServices").HasKey(x => x.BookingServiceId);
            e.Property(x => x.UnitPrice).HasColumnType("decimal(18,0)");
        });
        model.Entity<Violation>().ToTable("Violations").HasKey(x => x.ViolationId);
        model.Entity<CustomerReport>().ToTable("CustomerReports").HasKey(x => x.ReportId);

        model.Entity<BranchInventory>().ToTable("BranchInventories").HasKey(x => new { x.BranchId, x.ProductId });
        model.Entity<InventoryTransaction>().ToTable("InventoryTransactions").HasKey(x => x.TransactionId);
        model.Entity<Order>(e =>
        {
            e.ToTable("Orders").HasKey(x => x.OrderId);
            e.Property(x => x.Subtotal).HasColumnType("decimal(18,0)");
            e.Property(x => x.DiscountAmount).HasColumnType("decimal(18,0)");
            e.Property(x => x.FinalAmount).HasColumnType("decimal(18,0)");
        });
        model.Entity<OrderItem>(e =>
        {
            e.ToTable("OrderItems").HasKey(x => x.OrderItemId);
            e.Property(x => x.UnitPrice).HasColumnType("decimal(18,0)");
            e.Property(x => x.UnitCost).HasColumnType("decimal(18,0)");
        });
        model.Entity<Payment>(e =>
        {
            e.ToTable("Payments").HasKey(x => x.PaymentId);
            e.Property(x => x.Amount).HasColumnType("decimal(18,0)");
        });

        model.Entity<PayosPendingOrder>().ToTable("PayosPendingOrders").HasKey(x => x.OrderCode);
        model.Entity<PayosPendingOrder>().Property(x => x.OrderCode).ValueGeneratedNever();

        model.Entity<Shift>().ToTable("Shifts").HasKey(x => x.ShiftId);
        model.Entity<WeeklyRoster>().ToTable("WeeklyRosters").HasKey(x => x.RosterId);
        model.Entity<RosterRequirement>().ToTable("RosterRequirements").HasKey(x => x.RequirementId);
        model.Entity<ShiftRegistration>().ToTable("ShiftRegistrations").HasKey(x => x.RegistrationId);
        model.Entity<WorkSchedule>().ToTable("WorkSchedules").HasKey(x => x.ScheduleId);
        model.Entity<ManagerAttendance>().ToTable("ManagerAttendances").HasKey(x => x.AttendanceId);
        model.Entity<ShiftSwapRequest>().ToTable("ShiftSwapRequests").HasKey(x => x.SwapId);
        model.Entity<LeaveRequest>().ToTable("LeaveRequests").HasKey(x => x.LeaveRequestId);

        model.Entity<BlogPost>().ToTable("BlogPosts").HasKey(x => x.PostId);
        model.Entity<Notification>().ToTable("Notifications").HasKey(x => x.NotificationId);
        model.Entity<PolicySetting>().ToTable("PolicySettings").HasKey(x => x.PolicyKey);
    }
}
