using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;
using Pbs.Api.Features.Blog;
using Pbs.Api.Features.Leaves;
using Pbs.Api.Features.Notifications;
using Pbs.Api.Features.PublicCatalog;
using Pbs.Api.Features.Rosters;

namespace Pbs.Tests;

public sealed class Phase6Tests
{
    private static AppDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(opts);

        db.Branches.Add(new Branch
        {
            BranchId = 1, Code = "PB-Q1", Name = "Phantom Q1", Address = "Q1", Phone = "0900000001",
            OpenTime = new(9, 0), CloseTime = new(21, 0), IsActive = true
        });
        db.Shifts.AddRange(
            new Shift { ShiftId = 1, Name = "Ca Sáng", StartTime = new(9, 0), EndTime = new(13, 0), IsActive = true },
            new Shift { ShiftId = 2, Name = "Ca Chiều", StartTime = new(14, 0), EndTime = new(21, 0), IsActive = true },
            new Shift { ShiftId = 3, Name = "Ca Trưa Sát", StartTime = new(13, 30), EndTime = new(18, 0), IsActive = true }
        );
        db.Users.AddRange(
            new User { UserId = 1, Role = "ADMIN", BranchId = null, FullName = "Admin", MobilePhone = "0900000000", PasswordHash = "x", IsActive = true },
            new User { UserId = 2, Role = "BRANCH_MANAGER", BranchId = 1, FullName = "BM Q1", MobilePhone = "0900000002", PasswordHash = "x", IsActive = true },
            new User { UserId = 3, Role = "STAFF", BranchId = 1, FullName = "Staff 1", MobilePhone = "0900000003", PasswordHash = "x", IsActive = true },
            new User { UserId = 4, Role = "BARBER", BranchId = 1, FullName = "Barber A", MobilePhone = "0900000004", PasswordHash = "x", IsActive = true },
            new User { UserId = 5, Role = "BARBER", BranchId = 1, FullName = "Barber B", MobilePhone = "0900000005", PasswordHash = "x", IsActive = true }
        );
        db.Barbers.AddRange(
            new Barber { BarberId = 4, TierLevel = "SENIOR", IsWorking = true },
            new Barber { BarberId = 5, TierLevel = "MASTER", IsWorking = true }
        );
        db.Customers.Add(new Customer { CustomerId = 100, GuestFullName = "Khách", GuestMobilePhone = "0911111111" });
        db.SaveChanges();
        return db;
    }

    private sealed class FakeHttpContextAccessor(HttpContext ctx) : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; } = ctx;
    }

    private static CurrentUser AsRole(int userId, string role, int? branchId = 1)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId.ToString()), new(ClaimTypes.Role, role) };
        if (branchId.HasValue) claims.Add(new Claim("branchId", branchId.Value.ToString()));
        return new CurrentUser(new FakeHttpContextAccessor(
            new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) }));
    }

    private static DateOnly NextMonday()
    {
        var d = DateOnly.FromDateTime(DateTime.Now).AddDays(1);
        while (d.DayOfWeek != DayOfWeek.Monday) d = d.AddDays(1);
        return d;
    }

    [Fact]
    public async Task Roster_CreateRegisterPublish_WarnsUnderMin_ThenWritesSchedulesAndNotifications()
    {
        using var db = CreateDb();
        var monday = NextMonday();
        var bmSvc = new RosterService(db, AsRole(2, "BRANCH_MANAGER", 1));
        var barberSvc = new RosterService(db, AsRole(4, "BARBER", 1));

        // Non-Monday rejected
        var nonMon = await Assert.ThrowsAsync<BusinessException>(() =>
            bmSvc.CreateRosterAsync(new CreateWeeklyRosterRequest(1, monday.AddDays(1), DateTime.Now.AddDays(2), 1, null), default));
        Assert.Equal("VALIDATION_ERROR", nonMon.Code);

        // Create Monday roster
        var roster = await bmSvc.CreateRosterAsync(new CreateWeeklyRosterRequest(
            1, monday, DateTime.Now.AddDays(2), 1, [new RosterRequirementInput(monday, 1, 2, 1)]), default);
        Assert.Equal("OPEN", roster.Status);

        // Barber registers shift
        await barberSvc.PatchRosterAsync(roster.RosterId, new PatchRosterRequest(
            "REGISTER", Items: [new RosterShiftItemInput(monday, 1)]), default);
        Assert.Equal(1, await db.ShiftRegistrations.CountAsync());

        // Publish without confirmUnderMin -> 409 ROSTER_UNDER_MIN_SHIFTS (Staff 1 & Barber B have 0 < 1)
        var underMin = await Assert.ThrowsAsync<BusinessException>(() =>
            bmSvc.PatchRosterAsync(roster.RosterId, new PatchRosterRequest(
                "PUBLISH", Assignments: [new RosterAssignmentInput(4, monday, 1)], ConfirmUnderMin: false), default));
        Assert.Equal("ROSTER_UNDER_MIN_SHIFTS", underMin.Code);
        Assert.Equal(409, underMin.StatusCode);

        // Publish with confirmUnderMin = true -> writes WorkSchedules, locks roster, notifies
        await bmSvc.PatchRosterAsync(roster.RosterId, new PatchRosterRequest(
            "PUBLISH", Assignments: [new RosterAssignmentInput(4, monday, 1)], ConfirmUnderMin: true), default);

        var schedules = await bmSvc.GetSchedulesAsync(1, 4, monday, monday.AddDays(6), default);
        Assert.Single(schedules);
        Assert.Equal("PUBLISHED", (await db.WeeklyRosters.FirstAsync()).Status);
        Assert.True(await db.Notifications.AnyAsync(n => n.UserId == 4 && n.Type == "ROSTER_PUBLISHED"));
    }

    [Fact]
    public async Task ShiftSwap_RejectsCrossRole_GuardsOverlapLunchAssignedBookings_AndSwapsAtomically()
    {
        using var db = CreateDb();
        var monday = NextMonday();
        var tuesday = monday.AddDays(1);

        var roster = new WeeklyRoster { RosterId = 10, BranchId = 1, WeekStartDate = monday, RegistrationDeadline = DateTime.Now.AddDays(-1), Status = "PUBLISHED" };
        db.WeeklyRosters.Add(roster);
        var sBarberA = new WorkSchedule { ScheduleId = 101, BranchId = 1, RosterId = 10, UserId = 4, WorkDate = monday, ShiftId = 1 };
        var sBarberB = new WorkSchedule { ScheduleId = 102, BranchId = 1, RosterId = 10, UserId = 5, WorkDate = tuesday, ShiftId = 1 };
        var sStaff = new WorkSchedule { ScheduleId = 103, BranchId = 1, RosterId = 10, UserId = 3, WorkDate = tuesday, ShiftId = 1 };
        var sLunchConflict = new WorkSchedule { ScheduleId = 104, BranchId = 1, RosterId = 10, UserId = 5, WorkDate = monday, ShiftId = 3 };
        db.WorkSchedules.AddRange(sBarberA, sBarberB, sStaff, sLunchConflict);
        await db.SaveChangesAsync();

        var swapA = new ShiftSwapService(db, AsRole(4, "BARBER", 1));
        var swapB = new ShiftSwapService(db, AsRole(5, "BARBER", 1));
        var swapBm = new ShiftSwapService(db, AsRole(2, "BRANCH_MANAGER", 1));

        // Cross-role BARBER <-> STAFF rejected
        var roleErr = await Assert.ThrowsAsync<BusinessException>(() =>
            swapA.CreateSwapAsync(new CreateShiftSwapRequest(101, 103, "Đổi giúp"), default));
        Assert.Equal("SWAP_ROLE_MISMATCH", roleErr.Code);

        // Valid BARBER <-> BARBER swap
        var created = await swapA.CreateSwapAsync(new CreateShiftSwapRequest(101, 102, "Bận việc gia đình"), default);
        Assert.Equal("PENDING_PEER", created.Status);

        // Peer accepts -> PENDING_MANAGER
        await swapB.PatchSwapAsync(created.SwapId, new PatchShiftSwapRequest("PEER_ACCEPT"), default);

        // Guard: lunch break violation (Barber B already has Shift 3 13:30-18:00 on Monday; Shift 1 ends 13:00 -> 30m < 60m)
        var lunchErr = await Assert.ThrowsAsync<BusinessException>(() =>
            swapBm.PatchSwapAsync(created.SwapId, new PatchShiftSwapRequest("MANAGER_APPROVE"), default));
        Assert.Equal("SWAP_LUNCH_BREAK_VIOLATION", lunchErr.Code);

        // Remove lunch conflict, add assigned booking for Barber A on Monday 10:00 -> blocked
        db.WorkSchedules.Remove(sLunchConflict);
        var bk = new Booking
        {
            BookingId = 50, BookingCode = "BK-50", BranchId = 1, CustomerId = 100, BarberId = 4, Status = "CONFIRMED",
            StartAt = monday.ToDateTime(new(10, 0)), EndAt = monday.ToDateTime(new(10, 40)), TotalDurationMinutes = 40
        };
        db.Bookings.Add(bk);
        await db.SaveChangesAsync();

        var bkErr = await Assert.ThrowsAsync<BusinessException>(() =>
            swapBm.PatchSwapAsync(created.SwapId, new PatchShiftSwapRequest("MANAGER_APPROVE"), default));
        Assert.Equal("SWAP_BARBER_HAS_ASSIGNED_BOOKINGS", bkErr.Code);

        // Reassign booking, now approve succeeds atomically
        bk.BarberId = null;
        await db.SaveChangesAsync();

        await swapBm.PatchSwapAsync(created.SwapId, new PatchShiftSwapRequest("MANAGER_APPROVE"), default);

        Assert.True(await db.WorkSchedules.AnyAsync(w => w.UserId == 4 && w.WorkDate == tuesday && w.ShiftId == 1));
        Assert.True(await db.WorkSchedules.AnyAsync(w => w.UserId == 5 && w.WorkDate == monday && w.ShiftId == 1));
        var swaps = await swapBm.GetSwapsAsync(1, "APPROVED", default);
        Assert.Single(swaps);
    }

    [Fact]
    public async Task Leave_OverlapGuard_AssignedBookingAndCapacityBlocker_ThenApproveDeletesSchedules()
    {
        using var db = CreateDb();
        var day = NextMonday();
        db.WorkSchedules.AddRange(
            new WorkSchedule { ScheduleId = 1, BranchId = 1, UserId = 4, WorkDate = day, ShiftId = 1 },
            new WorkSchedule { ScheduleId = 2, BranchId = 1, UserId = 5, WorkDate = day, ShiftId = 1 }
        );
        // 2 concurrent bookings at 10:00 (one assigned to Barber 4, one unassigned)
        var bk1 = new Booking
        {
            BookingId = 1, BookingCode = "BK-1", BranchId = 1, CustomerId = 100, BarberId = 4, Status = "CONFIRMED",
            StartAt = day.ToDateTime(new(10, 0)), EndAt = day.ToDateTime(new(10, 40)), TotalDurationMinutes = 40
        };
        var bk2 = new Booking
        {
            BookingId = 2, BookingCode = "BK-2", BranchId = 1, CustomerId = 100, BarberId = null, Status = "CONFIRMED",
            StartAt = day.ToDateTime(new(10, 0)), EndAt = day.ToDateTime(new(10, 40)), TotalDurationMinutes = 40
        };
        db.Bookings.AddRange(bk1, bk2);
        await db.SaveChangesAsync();

        var barberLeave = new LeaveService(db, AsRole(4, "BARBER", 1));
        var bmLeave = new LeaveService(db, AsRole(2, "BRANCH_MANAGER", 1));

        var req1 = await barberLeave.CreateLeaveAsync(new CreateLeaveRequest(day, day, "Về quê"), default);
        Assert.Equal("PENDING", req1.Status);

        // Duplicate/overlapping dates -> 409 LEAVE_DATE_OVERLAP
        var dupErr = await Assert.ThrowsAsync<BusinessException>(() =>
            barberLeave.CreateLeaveAsync(new CreateLeaveRequest(day, day.AddDays(1), "Trùng"), default));
        Assert.Equal("LEAVE_DATE_OVERLAP", dupErr.Code);

        // Assigned booking blocks approval
        var assignedErr = await Assert.ThrowsAsync<BusinessException>(() =>
            bmLeave.PatchLeaveAsync(req1.LeaveRequestId, new PatchLeaveRequest("REVIEW", "APPROVED"), default));
        Assert.Equal("LEAVE_BARBER_HAS_ASSIGNED_BOOKINGS", assignedErr.Code);

        // Unassign bk1, still 2 concurrent bookings for only 1 remaining barber -> capacity conflict
        bk1.BarberId = null;
        await db.SaveChangesAsync();
        var capErr = await Assert.ThrowsAsync<BusinessException>(() =>
            bmLeave.PatchLeaveAsync(req1.LeaveRequestId, new PatchLeaveRequest("REVIEW", "APPROVED"), default));
        Assert.Equal("LEAVE_CAPACITY_CONFLICT", capErr.Code);

        // Cancel bk2 -> now 1 booking <= 1 remaining barber -> approval succeeds & removes Barber 4's schedule
        bk2.Status = "CANCELLED";
        await db.SaveChangesAsync();
        await bmLeave.PatchLeaveAsync(req1.LeaveRequestId, new PatchLeaveRequest("REVIEW", "APPROVED"), default);

        Assert.False(await db.WorkSchedules.AnyAsync(w => w.UserId == 4 && w.WorkDate == day));
        Assert.True(await db.Notifications.AnyAsync(n => n.UserId == 4 && n.Type == "LEAVE_APPROVED"));
    }

    [Fact]
    public async Task BlogAndNotifications_TwoStepWorkflow_EvictsPublicBlogCache_AndIsolatesNotifications()
    {
        using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var pubSvc = new PublicCatalogService(db, new PolicyService(db, cache), cache);
        var staffBlog = new BlogManageService(db, cache, AsRole(3, "STAFF", 1));
        var adminBlog = new BlogManageService(db, cache, AsRole(1, "ADMIN", null));

        // Prime public blog cache (0 published posts)
        var (initialPosts, _) = await pubSvc.GetPostsAsync(1, 10, default);
        Assert.Empty(initialPosts);

        // Staff submits PENDING post
        var post = await staffBlog.CreatePostAsync(new CreateBlogRequest(
            "Bí quyết chọn sáp vuốt tóc", null, "Tóm tắt", "Nội dung chi tiết", null, "PENDING"), default);
        Assert.Equal("PENDING", post.Status);

        // Admin rejects without reason -> 400 REJECT_REASON_REQUIRED
        var noReason = await Assert.ThrowsAsync<BusinessException>(() =>
            adminBlog.PatchPostAsync(post.PostId, new PatchBlogRequest("REVIEW", Decision: "REJECTED"), default));
        Assert.Equal("REJECT_REASON_REQUIRED", noReason.Code);

        // Admin rejects with reason -> author notified -> staff edits & resubmits -> Admin approves -> cache evicted
        await adminBlog.PatchPostAsync(post.PostId, new PatchBlogRequest("REVIEW", Decision: "REJECTED", RejectReason: "Cần bổ sung ảnh"), default);
        await staffBlog.PatchPostAsync(post.PostId, new PatchBlogRequest("UPDATE", Content: "Nội dung đã bổ sung", Status: "PENDING"), default);
        await adminBlog.PatchPostAsync(post.PostId, new PatchBlogRequest("REVIEW", Decision: "PUBLISHED"), default);

        // Public catalog immediately sees newly published post (cache evicted)
        var (afterPublish, totalAfter) = await pubSvc.GetPostsAsync(1, 10, default);
        Assert.Equal(1, totalAfter);
        Assert.Single(afterPublish);

        // Notifications isolated to Staff (UserId 3)
        var staffNotif = new NotificationsService(db, AsRole(3, "STAFF", 1));
        var otherNotif = new NotificationsService(db, AsRole(4, "BARBER", 1));
        var staffList = await staffNotif.GetMyNotificationsAsync(50, default);
        Assert.Equal(2, staffList.UnreadCount);
        Assert.Equal(0, (await otherNotif.GetMyNotificationsAsync(50, default)).UnreadCount);

        await staffNotif.MarkReadAsync(new MarkNotificationsReadRequest(All: true), default);
        Assert.Equal(0, (await staffNotif.GetMyNotificationsAsync(50, default)).UnreadCount);
    }

    [Fact]
    public async Task LeaveApprove_BlocksPendingSwap_AndDetachesFinishedSwap()
    {
        using var db = CreateDb();
        var targetDate = DateOnly.FromDateTime(DateTime.Now).AddDays(5);
        var otherDate = targetDate.AddDays(1);

        var s1 = new WorkSchedule { ScheduleId = 101, BranchId = 1, UserId = 4, WorkDate = targetDate, ShiftId = 1, CreatedAt = DateTime.Now };
        var s2 = new WorkSchedule { ScheduleId = 102, BranchId = 1, UserId = 5, WorkDate = otherDate, ShiftId = 1, CreatedAt = DateTime.Now };
        db.WorkSchedules.AddRange(s1, s2);

        var swap = new ShiftSwapRequest
        {
            SwapId = 201,
            BranchId = 1,
            RequesterUserId = 4,
            TargetUserId = 5,
            FromScheduleId = 101,
            ToScheduleId = 102,
            Status = "PENDING_PEER",
            Reason = "Có việc bận",
            CreatedAt = DateTime.Now
        };
        db.ShiftSwapRequests.Add(swap);

        var leave = new LeaveRequest
        {
            LeaveRequestId = 301,
            BranchId = 1,
            UserId = 4,
            StartDate = targetDate,
            EndDate = targetDate,
            Reason = "Xin nghỉ phép",
            Status = "PENDING",
            CreatedAt = DateTime.Now
        };
        db.LeaveRequests.Add(leave);
        await db.SaveChangesAsync();

        var bmLeave = new LeaveService(db, AsRole(2, "BRANCH_MANAGER", 1));

        // 1. Đơn đổi ca đang PENDING_PEER -> chặn duyệt nghỉ bằng 409 LEAVE_SWAP_PENDING
        var pendingErr = await Assert.ThrowsAsync<BusinessException>(() =>
            bmLeave.PatchLeaveAsync(301, new PatchLeaveRequest("REVIEW", Decision: "APPROVED"), default));
        Assert.Equal(409, pendingErr.StatusCode);
        Assert.Equal("LEAVE_SWAP_PENDING", pendingErr.Code);

        // 2. Đơn đổi ca đã REJECTED -> duyệt nghỉ thành công, FromScheduleId được gỡ về NULL, WorkSchedule bị xóa
        swap.Status = "REJECTED";
        await db.SaveChangesAsync();

        await bmLeave.PatchLeaveAsync(301, new PatchLeaveRequest("REVIEW", Decision: "APPROVED"), default);

        Assert.Equal("APPROVED", (await db.LeaveRequests.FindAsync(301))!.Status);
        Assert.Null(await db.WorkSchedules.FindAsync(101));
        Assert.Null((await db.ShiftSwapRequests.FindAsync(201))!.FromScheduleId);
        Assert.Equal(102, (await db.ShiftSwapRequests.FindAsync(201))!.ToScheduleId);
    }
}
