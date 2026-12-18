using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Features.Admin;
using Pbs.Api.Features.Reception;
using Pbs.Api.Hubs;

namespace Pbs.Tests;

/// <summary>Staff/BM báo cáo khách vi phạm (REC-08) → Admin xem (ADM-19) và duyệt/từ chối (ADM-20).</summary>
public sealed class Phase8CustomerReportTests
{
    private static AppDbContext CreateDb()
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        foreach (var (k, v) in new Dictionary<string, string>
                 {
                     ["VIOLATION_WINDOW_DAYS"] = "90",
                     ["BLOCK_VIOLATION_THRESHOLD"] = "2",
                     ["BLOCK_DURATION_DAYS"] = "30",
                     ["GRACE_PERIOD_CUSTOMER_MINUTES"] = "15",
                 })
            db.PolicySettings.Add(new PolicySetting { PolicyKey = k, PolicyValue = v });

        db.Branches.AddRange(
            new Branch { BranchId = 1, Code = "PB-Q1", Name = "Phantom Q1", Address = "Q1", Phone = "0900000001", OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true },
            new Branch { BranchId = 2, Code = "PB-Q3", Name = "Phantom Q3", Address = "Q3", Phone = "0900000009", OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true });
        db.Users.AddRange(
            new User { UserId = 1, Role = "ADMIN", FullName = "Admin 1", MobilePhone = "0900000001", PasswordHash = "x", IsActive = true },
            new User { UserId = 6, Role = "ADMIN", FullName = "Admin 2", MobilePhone = "0900000006", PasswordHash = "x", IsActive = true },
            new User { UserId = 7, Role = "ADMIN", FullName = "Admin nghỉ", MobilePhone = "0900000007", PasswordHash = "x", IsActive = false },
            new User { UserId = 2, Role = "BRANCH_MANAGER", BranchId = 1, FullName = "BM Q1", MobilePhone = "0900000002", PasswordHash = "x", IsActive = true },
            new User { UserId = 3, Role = "STAFF", BranchId = 1, FullName = "Staff Q1", MobilePhone = "0900000003", PasswordHash = "x", IsActive = true },
            new User { UserId = 4, Role = "BARBER", BranchId = 1, FullName = "Barber Q1", MobilePhone = "0900000004", PasswordHash = "x", IsActive = true });
        db.Customers.AddRange(
            new Customer { CustomerId = 100, GuestFullName = "Khách A", GuestMobilePhone = "0912345678" },
            new Customer { CustomerId = 101, GuestFullName = "Khách B", GuestMobilePhone = "0912345679" });
        var start = DateTime.Today.AddHours(10);
        db.Bookings.AddRange(
            new Booking { BookingId = 1, BookingCode = "BK-1", BranchId = 1, CustomerId = 100, BarberId = 4, Status = "CONFIRMED", StartAt = start, EndAt = start.AddMinutes(40), TotalDurationMinutes = 40, Subtotal = 200000, FinalAmount = 200000 },
            new Booking { BookingId = 2, BookingCode = "BK-2", BranchId = 1, CustomerId = 101, BarberId = 4, Status = "CONFIRMED", StartAt = start, EndAt = start.AddMinutes(40), TotalDurationMinutes = 40, Subtotal = 200000, FinalAmount = 200000 },
            new Booking { BookingId = 3, BookingCode = "BK-3", BranchId = 2, CustomerId = 100, BarberId = 4, Status = "CONFIRMED", StartAt = start, EndAt = start.AddMinutes(40), TotalDurationMinutes = 40, Subtotal = 200000, FinalAmount = 200000 });
        db.SaveChanges();
        return db;
    }

    private static CurrentUser As(int userId, string role, int? branchId = 1)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId.ToString()), new(ClaimTypes.Role, role) };
        if (branchId.HasValue) claims.Add(new Claim("branchId", branchId.Value.ToString()));
        return new CurrentUser(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) }
        });
    }

    private static ReceptionService Reception(AppDbContext db, IMemoryCache cache, CurrentUser user)
    {
        var policies = new PolicyService(db, cache);
        return new ReceptionService(db, policies, user, new ReceptionQueryService(db, policies, user), new FakeNotifier());
    }

    private static AdminViolationService Admin(AppDbContext db, IMemoryCache cache) =>
        new(db, new PolicyService(db, cache), As(1, "ADMIN", null));

    [Fact]
    public async Task StaffReport_CreatesPending_NotifiesActiveAdmins_AndBlocksDuplicate()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var staff = Reception(db, cache, As(3, "STAFF"));

        var res = await staff.CreateCustomerReportAsync(new CreateCustomerReportRequest(100, "abusive", "  Chửi nhân viên  ", 1), default);

        Assert.Equal("PENDING", res.Status);
        var report = await db.CustomerReports.AsNoTracking().SingleAsync();
        Assert.Equal(("ABUSIVE", "Chửi nhân viên", 1, 3), (report.ReasonCode, report.Note, report.BranchId, report.ReportedByUserId));
        Assert.Empty(db.Violations); // báo cáo chưa duyệt KHÔNG phải vi phạm
        var notified = await db.Notifications.Where(n => n.Type == "CUSTOMER_REPORT").Select(n => n.UserId).OrderBy(x => x).ToListAsync();
        Assert.Equal([1, 6], notified); // chỉ Admin đang hoạt động

        var dup = await Assert.ThrowsAsync<BusinessException>(() =>
            staff.CreateCustomerReportAsync(new CreateCustomerReportRequest(100, "OTHER", "Lần nữa"), default));
        Assert.Equal("REPORT_ALREADY_PENDING", dup.Code);

        // Người khác (BM) vẫn được báo cáo cùng khách
        await Reception(db, cache, As(2, "BRANCH_MANAGER")).CreateCustomerReportAsync(new CreateCustomerReportRequest(100, "FAKE_INFO", "SĐT ảo"), default);
        Assert.Equal(2, await db.CustomerReports.CountAsync());
    }

    [Fact]
    public async Task StaffReport_RejectsInvalidInput_WrongBooking_AndBarber()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var staff = Reception(db, cache, As(3, "STAFF"));

        async Task<string> Code(ReceptionService svc, CreateCustomerReportRequest req) =>
            (await Assert.ThrowsAsync<BusinessException>(() => svc.CreateCustomerReportAsync(req, default))).Code;

        Assert.Equal("VALIDATION_ERROR", await Code(staff, new(100, "RUDE", "x")));
        Assert.Equal("VALIDATION_ERROR", await Code(staff, new(100, "ABUSIVE", "   ")));
        Assert.Equal("VALIDATION_ERROR", await Code(staff, new(100, "ABUSIVE", new string('a', 501))));
        Assert.Equal("CUSTOMER_NOT_FOUND", await Code(staff, new(999, "ABUSIVE", "x")));
        Assert.Equal("VALIDATION_ERROR", await Code(staff, new(100, "ABUSIVE", "x", 2))); // lịch của khách khác
        Assert.Equal("VALIDATION_ERROR", await Code(staff, new(100, "ABUSIVE", "x", 3))); // lịch chi nhánh khác
        Assert.Equal("FORBIDDEN", await Code(Reception(db, cache, As(4, "BARBER")), new(100, "ABUSIVE", "x")));
        Assert.Empty(db.CustomerReports);
    }

    [Fact]
    public async Task AdminApprove_WithoutBlock_AddsStaffReportViolation_AndNotifiesReporter()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var created = await Reception(db, cache, As(3, "STAFF")).CreateCustomerReportAsync(new(100, "SPAM_BOOKING", "Đặt 5 lịch không đến", 1), default);
        var admin = Admin(db, cache);

        var list = await admin.GetCustomerReportsAsync(null, null, default);
        Assert.Equal(1, list.PendingCount);
        var item = Assert.Single(list.Items);
        Assert.Equal(("Khách A", "0912345678", "Staff Q1", "Phantom Q1", "BK-1"),
            (item.CustomerName, item.CustomerPhone, item.ReportedByName, item.BranchName, item.BookingCode));

        var dto = await admin.ReviewCustomerReportAsync(created.ReportId, new ReviewCustomerReportRequest("APPROVE"), default);

        Assert.Equal("APPROVED", dto.Status);
        Assert.Equal("Admin 1", dto.ReviewedByName);
        Assert.Equal(1, dto.ActiveViolations90d);
        Assert.Null(dto.BlockedUntilAt); // duyệt không tự khóa
        var v = await db.Violations.SingleAsync();
        Assert.Equal(("STAFF_REPORT", 100, (int?)1), (v.ViolationType, v.CustomerId, v.BookingId));
        Assert.Equal(v.ViolationId, (await db.CustomerReports.SingleAsync()).ViolationId);
        Assert.Null((await db.Customers.SingleAsync(c => c.CustomerId == 100)).BlockedUntilAt);
        Assert.Single(db.Notifications.Where(n => n.Type == "CUSTOMER_REPORT_REVIEWED" && n.UserId == 3));

        var again = await Assert.ThrowsAsync<BusinessException>(() =>
            admin.ReviewCustomerReportAsync(created.ReportId, new ReviewCustomerReportRequest("REJECT", "x"), default));
        Assert.Equal("REPORT_NOT_PENDING", again.Code);
        Assert.Equal(0, (await admin.GetCustomerReportsAsync("PENDING", null, default)).PendingCount);
        Assert.Single((await admin.GetCustomerReportsAsync("APPROVED", null, default)).Items);
    }

    [Fact]
    public async Task AdminApprove_WithBlockDays_ExtendsBlock_NeverShortens()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        // HttpContextAccessor dùng AsyncLocal chung: tạo service ngay trước khi gọi để đúng danh tính
        var r1 = await Reception(db, cache, As(3, "STAFF")).CreateCustomerReportAsync(new(100, "ABUSIVE", "Lần 1"), default);
        var r2 = await Reception(db, cache, As(2, "BRANCH_MANAGER")).CreateCustomerReportAsync(new(100, "ABUSIVE", "Lần 2"), default);
        var admin = Admin(db, cache);

        await admin.ReviewCustomerReportAsync(r1.ReportId, new ReviewCustomerReportRequest("APPROVE", "Xác minh camera", 30), default);
        var until = (await db.Customers.AsNoTracking().SingleAsync(c => c.CustomerId == 100)).BlockedUntilAt;
        Assert.NotNull(until);
        Assert.InRange(until!.Value, DateTime.Now.AddDays(29.9), DateTime.Now.AddDays(30.1));

        await admin.ReviewCustomerReportAsync(r2.ReportId, new ReviewCustomerReportRequest("APPROVE", null, 7), default);
        Assert.Equal(until, (await db.Customers.AsNoTracking().SingleAsync(c => c.CustomerId == 100)).BlockedUntilAt);
        Assert.Equal(2, await db.Violations.CountAsync(v => v.ViolationType == ViolationTypes.StaffReport));
    }

    [Fact]
    public async Task AdminReject_RequiresNote_AndCreatesNoViolation()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var created = await Reception(db, cache, As(3, "STAFF")).CreateCustomerReportAsync(new(101, "OTHER", "Khó tính"), default);
        var admin = Admin(db, cache);

        var noNote = await Assert.ThrowsAsync<BusinessException>(() =>
            admin.ReviewCustomerReportAsync(created.ReportId, new ReviewCustomerReportRequest("REJECT", "  "), default));
        Assert.Equal("REVIEW_NOTE_REQUIRED", noNote.Code);
        var badDays = await Assert.ThrowsAsync<BusinessException>(() =>
            admin.ReviewCustomerReportAsync(created.ReportId, new ReviewCustomerReportRequest("APPROVE", null, 0), default));
        Assert.Equal("VALIDATION_ERROR", badDays.Code);

        var dto = await admin.ReviewCustomerReportAsync(created.ReportId, new ReviewCustomerReportRequest("reject", "Không đủ căn cứ"), default);
        Assert.Equal(("REJECTED", "Không đủ căn cứ"), (dto.Status, dto.ReviewNote));
        Assert.Empty(db.Violations);
        Assert.Null((await db.Customers.SingleAsync(c => c.CustomerId == 101)).BlockedUntilAt);

        // Sau khi xử lý, Staff được báo cáo lại cùng khách
        await Reception(db, cache, As(3, "STAFF")).CreateCustomerReportAsync(new(101, "OTHER", "Tái diễn"), default);
        Assert.Equal(1, (await admin.GetCustomerReportsAsync(null, null, default)).PendingCount);
    }

    [Fact]
    public async Task NoShow_WritesViolationTypeMatchingDbCheckConstraint()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var b = await db.Bookings.SingleAsync(x => x.BookingId == 1);
        b.StartAt = DateTime.Now.AddHours(-1);
        b.EndAt = b.StartAt.AddMinutes(40);
        await db.SaveChangesAsync();

        await Reception(db, cache, As(3, "STAFF")).PatchBookingAsync(1, new PatchConsoleBookingRequest("NO_SHOW"), default);

        Assert.Equal("NO_SHOW", (await db.Violations.SingleAsync()).ViolationType);
    }

    private sealed class FakeNotifier : IReceptionNotifier
    {
        public Task NotifyPendingBookingCreatedAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyBoardChangedAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyBarberAssignedAsync(int barberId, object payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyReceptionAlertAsync(int branchId, object payload, CancellationToken ct = default) => Task.CompletedTask;
    }
}
