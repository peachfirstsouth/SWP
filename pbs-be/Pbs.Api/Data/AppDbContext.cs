using Microsoft.EntityFrameworkCore;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Data;

// Maps 1:1 to pbs-be/sql/01_schema_v4_2.sql (28 tables)
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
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
    public DbSet<BookingService> BookingServices => Set<BookingService>();
    public DbSet<Violation> Violations => Set<Violation>();

    public DbSet<BranchInventory> BranchInventories => Set<BranchInventory>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<WeeklyRoster> WeeklyRosters => Set<WeeklyRoster>();
    public DbSet<RosterRequirement> RosterRequirements => Set<RosterRequirement>();
    public DbSet<ShiftRegistration> ShiftRegistrations => Set<ShiftRegistration>();
    public DbSet<WorkSchedule> WorkSchedules => Set<WorkSchedule>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();

    public DbSet<BlogPost> BlogPosts => Set<BlogPost>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<PolicySetting> PolicySettings => Set<PolicySetting>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Branch>(e => { e.ToTable("Branches"); e.HasKey(x => x.BranchId); });
        b.Entity<BranchClosure>(e => { e.ToTable("BranchClosures"); e.HasKey(x => x.ClosureId); });
        b.Entity<User>(e => { e.ToTable("Users"); e.HasKey(x => x.UserId); });
        b.Entity<AuthToken>(e => { e.ToTable("AuthTokens"); e.HasKey(x => x.AuthTokenId); });
        b.Entity<Customer>(e => { e.ToTable("Customers"); e.HasKey(x => x.CustomerId); });
        b.Entity<Barber>(e => { e.ToTable("Barbers"); e.HasKey(x => x.BarberId); e.Property(x => x.BarberId).ValueGeneratedNever(); });

        b.Entity<Category>(e => { e.ToTable("Categories"); e.HasKey(x => x.CategoryId); });
        b.Entity<Service>(e => { e.ToTable("Services"); e.HasKey(x => x.ServiceId); e.Property(x => x.Price).HasColumnType("decimal(18,0)"); });
        b.Entity<BarberService>(e => { e.ToTable("BarberServices"); e.HasKey(x => new { x.BarberId, x.ServiceId }); });
        b.Entity<Product>(e => { e.ToTable("Products"); e.HasKey(x => x.ProductId); e.Property(x => x.UnitPrice).HasColumnType("decimal(18,0)"); e.Property(x => x.CostPrice).HasColumnType("decimal(18,0)"); });

        b.Entity<CancelReason>(e => { e.ToTable("CancelReasons"); e.HasKey(x => x.CancelReasonId); });
        b.Entity<Booking>(e =>
        {
            e.ToTable("Bookings");
            e.HasKey(x => x.BookingId);
            e.Property(x => x.Subtotal).HasColumnType("decimal(18,0)");
            e.Property(x => x.DiscountAmount).HasColumnType("decimal(18,0)");
            e.Property(x => x.FinalAmount).HasColumnType("decimal(18,0)");
            e.Property(x => x.CommissionAmount).HasColumnType("decimal(18,0)");
        });
        b.Entity<BookingService>(e => { e.ToTable("BookingServices"); e.HasKey(x => x.BookingServiceId); e.Property(x => x.UnitPrice).HasColumnType("decimal(18,0)"); });
        b.Entity<Violation>(e => { e.ToTable("Violations"); e.HasKey(x => x.ViolationId); });

        b.Entity<BranchInventory>(e => { e.ToTable("BranchInventories"); e.HasKey(x => new { x.BranchId, x.ProductId }); });
        b.Entity<InventoryTransaction>(e => { e.ToTable("InventoryTransactions"); e.HasKey(x => x.TransactionId); });
        b.Entity<Order>(e =>
        {
            e.ToTable("Orders");
            e.HasKey(x => x.OrderId);
            e.Property(x => x.Subtotal).HasColumnType("decimal(18,0)");
            e.Property(x => x.DiscountAmount).HasColumnType("decimal(18,0)");
            e.Property(x => x.FinalAmount).HasColumnType("decimal(18,0)");
        });
        b.Entity<OrderItem>(e => { e.ToTable("OrderItems"); e.HasKey(x => x.OrderItemId); e.Property(x => x.UnitPrice).HasColumnType("decimal(18,0)"); e.Property(x => x.UnitCost).HasColumnType("decimal(18,0)"); });
        b.Entity<Payment>(e => { e.ToTable("Payments"); e.HasKey(x => x.PaymentId); e.Property(x => x.Amount).HasColumnType("decimal(18,0)"); });

        b.Entity<Shift>(e => { e.ToTable("Shifts"); e.HasKey(x => x.ShiftId); });
        b.Entity<WeeklyRoster>(e => { e.ToTable("WeeklyRosters"); e.HasKey(x => x.RosterId); });
        b.Entity<RosterRequirement>(e => { e.ToTable("RosterRequirements"); e.HasKey(x => x.RequirementId); });
        b.Entity<ShiftRegistration>(e => { e.ToTable("ShiftRegistrations"); e.HasKey(x => x.RegistrationId); });
        b.Entity<WorkSchedule>(e => { e.ToTable("WorkSchedules"); e.HasKey(x => x.ScheduleId); });
        b.Entity<LeaveRequest>(e => { e.ToTable("LeaveRequests"); e.HasKey(x => x.LeaveRequestId); });

        b.Entity<BlogPost>(e => { e.ToTable("BlogPosts"); e.HasKey(x => x.PostId); });
        b.Entity<Notification>(e => { e.ToTable("Notifications"); e.HasKey(x => x.NotificationId); });
        b.Entity<PolicySetting>(e => { e.ToTable("PolicySettings"); e.HasKey(x => x.PolicyKey); });
    }
}
