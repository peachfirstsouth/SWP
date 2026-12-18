using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Features.Reports;

namespace Pbs.Tests;

public sealed class Phase7Tests
{
    private static AppDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(opts);

        db.Branches.AddRange(
            new Branch { BranchId = 1, Code = "PB-Q1", Name = "Phantom Q1", Address = "Q1", Phone = "0900000001", OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true },
            new Branch { BranchId = 2, Code = "PB-Q3", Name = "Phantom Q3", Address = "Q3", Phone = "0900000002", OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true }
        );
        db.Users.AddRange(
            new User { UserId = 1, Role = "ADMIN", BranchId = null, FullName = "Admin", MobilePhone = "0900000000", PasswordHash = "x", IsActive = true },
            new User { UserId = 2, Role = "BRANCH_MANAGER", BranchId = 1, FullName = "BM Q1", MobilePhone = "0900000002", PasswordHash = "x", IsActive = true },
            new User { UserId = 4, Role = "BARBER", BranchId = 1, FullName = "Barber A", MobilePhone = "0900000004", PasswordHash = "x", IsActive = true },
            new User { UserId = 5, Role = "BARBER", BranchId = 1, FullName = "Barber B", MobilePhone = "0900000005", PasswordHash = "x", IsActive = true },
            new User { UserId = 6, Role = "BARBER", BranchId = 2, FullName = "Barber Q3", MobilePhone = "0900000006", PasswordHash = "x", IsActive = true }
        );
        db.Barbers.AddRange(
            new Barber { BarberId = 4, TierLevel = "SENIOR", IsWorking = true },
            new Barber { BarberId = 5, TierLevel = "MASTER", IsWorking = true },
            new Barber { BarberId = 6, TierLevel = "JUNIOR", IsWorking = true }
        );
        db.PolicySettings.Add(new PolicySetting { PolicyKey = "BARBER_MONTHLY_KPI_BOOKINGS", PolicyValue = "2" });
        db.SaveChanges();
        return db;
    }

    private sealed class FakeHttpContextAccessor(HttpContext ctx) : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; } = ctx;
    }

    private static ReportService CreateService(AppDbContext db, int userId, string role, int? branchId)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Role, role)
        };
        if (branchId.HasValue) claims.Add(new Claim("branchId", branchId.Value.ToString()));
        var currentUser = new CurrentUser(new FakeHttpContextAccessor(
            new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) }));
        var policy = new PolicyService(db, new MemoryCache(new MemoryCacheOptions()));
        return new ReportService(db, currentUser, policy);
    }

    [Fact]
    public async Task Cashflow_FiltersByPaidAtAndBranch_AndRejectsRangeOver365Days()
    {
        using var db = CreateDb();
        db.Payments.AddRange(
            new Payment { PaymentId = 1, BranchId = 1, BookingId = 1, Purpose = "BOOKING", Method = "CASH", Status = "PAID", Amount = 200_000m, PaidAt = new DateTime(2026, 12, 10, 10, 0, 0), CreatedAt = new DateTime(2026, 12, 1, 10, 0, 0) },
            new Payment { PaymentId = 2, BranchId = 1, OrderId = 1, Purpose = "POS", Method = "PAYOS", Status = "PAID", Amount = 150_000m, PaidAt = new DateTime(2026, 12, 11, 15, 0, 0) },
            // Out of PaidAt range
            new Payment { PaymentId = 3, BranchId = 1, BookingId = 2, Purpose = "BOOKING", Method = "CASH", Status = "PAID", Amount = 999_000m, PaidAt = new DateTime(2026, 11, 30, 10, 0, 0) },
            // Different branch
            new Payment { PaymentId = 4, BranchId = 2, BookingId = 3, Purpose = "BOOKING", Method = "CASH", Status = "PAID", Amount = 500_000m, PaidAt = new DateTime(2026, 12, 10, 12, 0, 0) },
            // Pending payment ignored
            new Payment { PaymentId = 5, BranchId = 1, BookingId = 4, Purpose = "BOOKING", Method = "PAYOS", Status = "PENDING", Amount = 300_000m, PaidAt = new DateTime(2026, 12, 10, 14, 0, 0) }
        );
        await db.SaveChangesAsync();

        var bmSvc = CreateService(db, 2, "BRANCH_MANAGER", 1);

        // 366-day range rejected -> 400 VALIDATION_ERROR
        var exRange = await Assert.ThrowsAsync<BusinessException>(() =>
            bmSvc.GetManagementReportAsync("cashflow", new DateOnly(2025, 12, 1), new DateOnly(2026, 12, 2), null, null));
        Assert.Equal("VALIDATION_ERROR", exRange.Code);
        Assert.Equal(400, exRange.StatusCode);

        // Cross-branch request by BM rejected -> 403 FORBIDDEN_BRANCH
        var exBranch = await Assert.ThrowsAsync<BusinessException>(() =>
            bmSvc.GetManagementReportAsync("cashflow", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 13), 2, null));
        Assert.Equal("FORBIDDEN_BRANCH", exBranch.Code);
        Assert.Equal(403, exBranch.StatusCode);

        var report = Assert.IsType<CashflowReportDto>(
            await bmSvc.GetManagementReportAsync("cashflow", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 13), null, null));

        Assert.Equal("Payments.PaidAt", report.TimeAxis);
        Assert.Equal(350_000m, report.TotalAmount);
        Assert.Equal(200_000m, report.CashTotal);
        Assert.Equal(150_000m, report.PayosTotal);
        Assert.Equal(200_000m, report.BookingTotal);
        Assert.Equal(150_000m, report.PosTotal);
    }

    [Fact]
    public async Task Revenue_ComputesGrossProfit_ExcludesNonCompletedOrders_AndListsDiscountAudit()
    {
        using var db = CreateDb();
        db.Bookings.Add(new Booking
        {
            BookingId = 1, BookingCode = "BK-001", BranchId = 1, CustomerId = 10, BarberId = 4, Status = "COMPLETED",
            StartAt = new DateTime(2026, 11, 30, 10, 0, 0),
            EndAt = new DateTime(2026, 11, 30, 11, 0, 0),
            CompletedAt = new DateTime(2026, 12, 5, 11, 0, 0), // Inside range on CompletedAt
            Subtotal = 300_000m, DiscountAmount = 50_000m, DiscountReason = "VIP Voucher", DiscountByUserId = 2,
            FinalAmount = 250_000m, CommissionPercentSnapshot = 10, CommissionAmount = 25_000m
        });
        db.Orders.AddRange(
            new Order
            {
                OrderId = 1, OrderCode = "ORD-001", BranchId = 1, Status = "COMPLETED",
                Subtotal = 200_000m, DiscountAmount = 0m, FinalAmount = 200_000m,
                CreatedAt = new DateTime(2026, 12, 6, 14, 0, 0)
            },
            // Non-COMPLETED pre-order MUST be excluded from revenue & COGS
            new Order
            {
                OrderId = 2, OrderCode = "ORD-002", BranchId = 1, Status = "PREORDER_PENDING",
                Subtotal = 400_000m, DiscountAmount = 0m, FinalAmount = 400_000m,
                CreatedAt = new DateTime(2026, 12, 6, 15, 0, 0)
            }
        );
        db.OrderItems.AddRange(
            new OrderItem { OrderItemId = 1, OrderId = 1, ProductId = 1, ProductNameSnapshot = "Wax", Quantity = 2, UnitPrice = 100_000m, UnitCost = 40_000m },
            new OrderItem { OrderItemId = 2, OrderId = 2, ProductId = 1, ProductNameSnapshot = "Wax", Quantity = 4, UnitPrice = 100_000m, UnitCost = 40_000m }
        );
        await db.SaveChangesAsync();

        var adminSvc = CreateService(db, 1, "ADMIN", null);
        var report = Assert.IsType<RevenueReportDto>(
            await adminSvc.GetManagementReportAsync("revenue", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 13), 1, null));

        Assert.Equal(250_000m, report.ServiceRevenue);
        Assert.Equal(200_000m, report.PosRevenue);
        Assert.Equal(80_000m, report.Cogs);
        Assert.Equal(370_000m, report.GrossProfit); // (250k + 200k) - 80k
        Assert.Equal(25_000m, report.TotalCommission);
        var audit = Assert.Single(report.DiscountedBills);
        Assert.Equal("BK-001", audit.Code);
        Assert.Equal("VIP Voucher", audit.DiscountReason);
        Assert.Equal("BM Q1", audit.DiscountByName);

        var detail = Assert.IsType<RevenueDetailDto>(
            await adminSvc.GetManagementReportAsync("revenue-detail", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 13), 1, null));
        Assert.Equal(new[] { "BK-001", "ORD-001" }, detail.Lines.Select(l => l.Code));
        Assert.Equal(report.TotalRevenue, detail.Lines.Sum(l => l.Revenue));
        Assert.Equal(report.Cogs, detail.Lines.Sum(l => l.Cogs));
        Assert.Equal(new DateOnly(2026, 12, 5), detail.Lines[0].Date);
    }

    [Fact]
    public async Task Payroll_CountsAbsentShifts_SumsCommission_AndScopesBranch()
    {
        using var db = CreateDb();
        db.Shifts.Add(new Shift { ShiftId = 90, Name = "Ca sáng", StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(12, 0) });
        db.WorkSchedules.AddRange(
            new WorkSchedule { ScheduleId = 1, BranchId = 1, UserId = 4, ShiftId = 90, WorkDate = new DateOnly(2026, 1, 5), AttendedAt = new DateTime(2026, 1, 5, 8, 0, 0) },
            new WorkSchedule { ScheduleId = 2, BranchId = 1, UserId = 4, ShiftId = 90, WorkDate = new DateOnly(2026, 1, 6) });
        db.LeaveRequests.Add(new LeaveRequest { LeaveRequestId = 1, BranchId = 1, UserId = 4, Status = "APPROVED", Reason = "x", StartDate = new DateOnly(2025, 12, 30), EndDate = new DateOnly(2026, 1, 2) });
        db.Bookings.Add(new Booking { BookingId = 1, BookingCode = "BK-P1", BranchId = 1, CustomerId = 10, BarberId = 4, Status = "COMPLETED", StartAt = new DateTime(2026, 1, 5, 9, 0, 0), EndAt = new DateTime(2026, 1, 5, 10, 0, 0), CompletedAt = new DateTime(2026, 1, 5, 10, 0, 0), FinalAmount = 200_000m, CommissionAmount = 20_000m });
        await db.SaveChangesAsync();

        var bmSvc = CreateService(db, 2, "BRANCH_MANAGER", 1);
        var payroll = Assert.IsType<PayrollDto>(
            await bmSvc.GetManagementReportAsync("payroll", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, null));

        var barber = Assert.Single(payroll.People, p => p.UserId == 4);
        Assert.Equal(2, barber.ScheduledShifts);
        Assert.Equal(1, barber.PresentShifts);
        Assert.Equal(1, barber.AbsentShifts);
        Assert.Equal(2, barber.LeaveDays);
        Assert.Equal(20_000m, barber.Commission);
        Assert.Equal(barber.Commission, payroll.Commissions.Sum(c => c.Commission));
        Assert.DoesNotContain(payroll.People, p => p.Role != "BARBER" && p.Role != "STAFF");

        await Assert.ThrowsAsync<BusinessException>(() =>
            bmSvc.GetManagementReportAsync("payroll", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), 2, null));
    }

    [Fact]
    public async Task Productivity_FiltersByStartAt_ReadsSnapshotCommission_AndComputesRetentionRate()
    {
        using var db = CreateDb();
        db.Bookings.AddRange(
            // Customer 101 returns twice to Barber 4 -> returning
            new Booking
            {
                BookingId = 1, BookingCode = "BK-1", BranchId = 1, CustomerId = 101, BarberId = 4, Status = "COMPLETED",
                StartAt = new DateTime(2026, 12, 2, 10, 0, 0), EndAt = new DateTime(2026, 12, 2, 11, 0, 0),
                CompletedAt = new DateTime(2026, 12, 2, 11, 0, 0), FinalAmount = 200_000m, CommissionAmount = 20_000m
            },
            new Booking
            {
                BookingId = 2, BookingCode = "BK-2", BranchId = 1, CustomerId = 101, BarberId = 4, Status = "COMPLETED",
                StartAt = new DateTime(2026, 12, 8, 10, 0, 0), EndAt = new DateTime(2026, 12, 8, 11, 0, 0),
                CompletedAt = new DateTime(2026, 12, 8, 11, 0, 0), FinalAmount = 200_000m, CommissionAmount = 20_000m
            },
            // Customer 102 visits once -> non-returning
            new Booking
            {
                BookingId = 3, BookingCode = "BK-3", BranchId = 1, CustomerId = 102, BarberId = 4, Status = "COMPLETED",
                StartAt = new DateTime(2026, 12, 9, 10, 0, 0), EndAt = new DateTime(2026, 12, 9, 11, 0, 0),
                CompletedAt = new DateTime(2026, 12, 9, 11, 0, 0), FinalAmount = 150_000m, CommissionAmount = 15_000m
            },
            // StartAt outside range even though CompletedAt inside -> MUST be excluded
            new Booking
            {
                BookingId = 4, BookingCode = "BK-4", BranchId = 1, CustomerId = 103, BarberId = 4, Status = "COMPLETED",
                StartAt = new DateTime(2026, 11, 29, 10, 0, 0), EndAt = new DateTime(2026, 11, 29, 11, 0, 0),
                CompletedAt = new DateTime(2026, 12, 1, 11, 0, 0), FinalAmount = 500_000m, CommissionAmount = 50_000m
            }
        );
        await db.SaveChangesAsync();

        var bmSvc = CreateService(db, 2, "BRANCH_MANAGER", 1);
        var report = Assert.IsType<ProductivityReportDto>(
            await bmSvc.GetManagementReportAsync("productivity", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 13), null, null));

        Assert.Equal("Bookings.StartAt", report.TimeAxis);
        var row = Assert.Single(report.Rows);
        Assert.Equal(4, row.BarberId);
        Assert.Equal(3, row.CompletedBookings);
        Assert.Equal(55_000m, row.CommissionAmount);
        Assert.Equal(2, row.UniqueCustomers);
        Assert.Equal(1, row.ReturningCustomers);
        Assert.Equal(50.0m, row.RetentionRate);
    }

    [Fact]
    public async Task BarberReport_LeaderboardStrictlyOmitsCommissionAmount_AndCommissionsReturnsOwnOnly()
    {
        using var db = CreateDb();
        var today = DateTime.Today.AddHours(10);
        db.Bookings.AddRange(
            new Booking { BookingId = 1, BookingCode = "BK-A1", BranchId = 1, CustomerId = 101, BarberId = 4, Status = "COMPLETED", StartAt = today, EndAt = today.AddHours(1), CompletedAt = today.AddHours(1), FinalAmount = 200_000m, CommissionPercentSnapshot = 10, CommissionAmount = 20_000m },
            new Booking { BookingId = 2, BookingCode = "BK-A2", BranchId = 1, CustomerId = 102, BarberId = 4, Status = "COMPLETED", StartAt = today.AddHours(1), EndAt = today.AddHours(2), CompletedAt = today.AddHours(2), FinalAmount = 300_000m, CommissionPercentSnapshot = 10, CommissionAmount = 30_000m },
            new Booking { BookingId = 3, BookingCode = "BK-B1", BranchId = 1, CustomerId = 103, BarberId = 5, Status = "COMPLETED", StartAt = today, EndAt = today.AddHours(1), CompletedAt = today.AddHours(1), FinalAmount = 400_000m, CommissionPercentSnapshot = 10, CommissionAmount = 40_000m },
            new Booking { BookingId = 4, BookingCode = "BK-Q3", BranchId = 2, CustomerId = 104, BarberId = 6, Status = "COMPLETED", StartAt = today, EndAt = today.AddHours(1), CompletedAt = today.AddHours(1), FinalAmount = 500_000m, CommissionPercentSnapshot = 10, CommissionAmount = 50_000m }
        );
        await db.SaveChangesAsync();

        var barberSvc = CreateService(db, 4, "BARBER", 1);

        // Barber commissions returns own only
        var comm = Assert.IsType<BarberCommissionsReportDto>(
            await barberSvc.GetBarberReportAsync("commissions", DateOnly.FromDateTime(today), DateOnly.FromDateTime(today), null));
        Assert.Equal(2, comm.CompletedBookings);
        Assert.Equal(50_000m, comm.TotalCommission);

        // Barber leaderboard omits CommissionAmount completely & scopes to branch 1
        var lb = Assert.IsType<BarberLeaderboardDto>(
            await barberSvc.GetBarberReportAsync("leaderboard", null, null, "month"));
        Assert.Equal(2, lb.Rows.Count);
        Assert.Equal(4, lb.Rows[0].BarberId);
        Assert.True(lb.Rows[0].AchievedKpi);
        Assert.Equal(100.0m, lb.Rows[0].KpiPercent);

        var json = JsonSerializer.Serialize(lb, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        Assert.DoesNotContain("commission", json, StringComparison.OrdinalIgnoreCase);

        // BM leaderboard on RPT-01 sees own branch only WITH CommissionAmount
        var bmSvc = CreateService(db, 2, "BRANCH_MANAGER", 1);
        var bmLb = Assert.IsType<ManagementLeaderboardDto>(
            await bmSvc.GetManagementReportAsync("leaderboard", null, null, null, "month"));
        Assert.Equal(2, bmLb.Rows.Count);
        Assert.Equal(50_000m, bmLb.Rows.First(r => r.BarberId == 4).CommissionAmount);
        Assert.Equal(40_000m, bmLb.Rows.First(r => r.BarberId == 5).CommissionAmount);
    }
}
