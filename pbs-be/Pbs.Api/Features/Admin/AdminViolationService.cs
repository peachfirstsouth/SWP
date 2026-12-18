using Microsoft.EntityFrameworkCore;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Data.Entities;

namespace Pbs.Api.Features.Admin;

public sealed record CustomerReportDto(
    int ReportId,
    int CustomerId,
    string CustomerName,
    string CustomerPhone,
    int ActiveViolations90d,
    DateTime? BlockedUntilAt,
    int? BookingId,
    string? BookingCode,
    int BranchId,
    string BranchName,
    string ReportedByName,
    string ReasonCode,
    string Note,
    string Status,
    string? ReviewedByName,
    string? ReviewNote,
    DateTime? ReviewedAt,
    DateTime CreatedAt);

public sealed record CustomerReportsResponse(int PendingCount, List<CustomerReportDto> Items);

public sealed record ReviewCustomerReportRequest(
    string Decision,
    string? ReviewNote = null,
    int? BlockDays = null);

public sealed record ViolationItemDto(
    int ViolationId,
    int CustomerId,
    string CustomerName,
    string CustomerPhone,
    int? BookingId,
    string? BookingCode,
    string ViolationType,
    bool IsExcused,
    string? ExcusedReason,
    DateTime? ExcusedAt,
    DateTime CreatedAt);

public sealed record BlockedCustomerDto(
    int CustomerId,
    string CustomerName,
    string CustomerPhone,
    int ActiveViolations90d,
    DateTime BlockedUntilAt);

public sealed record AdminCustomerSummaryDto(
    int CustomerId,
    string CustomerName,
    string CustomerPhone,
    string? Email,
    bool IsMember,
    int CompletedBookingCount,
    string? AllergyTags,
    string? AllergyNote,
    int ActiveViolations90d,
    int TotalViolations,
    DateTime? BlockedUntilAt,
    DateTime CreatedAt);

public sealed record AdminViolationsResponse(
    List<ViolationItemDto> Violations,
    List<BlockedCustomerDto> BlockedCustomers,
    List<AdminCustomerSummaryDto> Customers);

public sealed record PatchViolationRequest(
    string Action,
    int? ViolationId = null,
    int? CustomerId = null,
    bool? Blocked = null,
    int? BlockDays = null,
    string? Reason = null);

public sealed class AdminViolationService(AppDbContext db, PolicyService policies, CurrentUser currentUser)
{
    // @ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-013
    public async Task<AdminViolationsResponse> GetAllAsync(CancellationToken ct)
    {
        var now = DateTime.Now;
        var windowDays = await policies.GetIntAsync("VIOLATION_WINDOW_DAYS", 90, ct);
        var since = now.AddDays(-windowDays);

        var rawViolations = await db.Violations.AsNoTracking()
            .OrderByDescending(v => v.CreatedAt)
            .Take(500)
            .ToListAsync(ct);

        var allCustomers = await (
            from c in db.Customers.AsNoTracking()
            join u in db.Users.AsNoTracking() on c.UserId equals u.UserId into uj
            from u in uj.DefaultIfEmpty()
            select new
            {
                c.CustomerId,
                Name = u != null ? u.FullName : (c.GuestFullName ?? "Khách"),
                Phone = u != null ? u.MobilePhone : (c.GuestMobilePhone ?? ""),
                Email = u != null ? u.Email : null,
                IsMember = c.UserId != null,
                c.CompletedBookingCount,
                c.AllergyTags,
                c.AllergyNote,
                c.BlockedUntilAt,
                c.CreatedAt
            }
        ).ToListAsync(ct);

        var custMap = allCustomers.ToDictionary(x => x.CustomerId);

        var bIds = rawViolations.Where(v => v.BookingId.HasValue).Select(v => v.BookingId!.Value).Distinct().ToList();
        var bookingMap = bIds.Count == 0
            ? []
            : await db.Bookings.AsNoTracking()
                .Where(b => bIds.Contains(b.BookingId))
                .ToDictionaryAsync(b => b.BookingId, b => b.BookingCode, ct);

        var violationStats = await db.Violations.AsNoTracking()
            .GroupBy(v => v.CustomerId)
            .Select(g => new
            {
                CustomerId = g.Key,
                Total = g.Count(),
                Active90d = g.Count(v => !v.IsExcused && v.CreatedAt >= since)
            })
            .ToDictionaryAsync(x => x.CustomerId, ct);

        var violations = rawViolations.Select(v =>
        {
            custMap.TryGetValue(v.CustomerId, out var c);
            return new ViolationItemDto(
                v.ViolationId,
                v.CustomerId,
                c?.Name ?? "Khách",
                c?.Phone ?? "",
                v.BookingId,
                v.BookingId.HasValue ? bookingMap.GetValueOrDefault(v.BookingId.Value) : null,
                v.ViolationType,
                v.IsExcused,
                v.ExcusedReason,
                v.ExcusedAt,
                v.CreatedAt);
        }).ToList();

        var blocked = allCustomers
            .Where(c => c.BlockedUntilAt != null && c.BlockedUntilAt > now)
            .OrderByDescending(c => c.BlockedUntilAt)
            .Select(c => new BlockedCustomerDto(
                c.CustomerId,
                c.Name,
                c.Phone,
                violationStats.TryGetValue(c.CustomerId, out var st) ? st.Active90d : 0,
                c.BlockedUntilAt!.Value))
            .ToList();

        var customers = allCustomers
            .Select(c =>
            {
                violationStats.TryGetValue(c.CustomerId, out var st);
                return new AdminCustomerSummaryDto(
                    c.CustomerId,
                    c.Name,
                    c.Phone,
                    c.Email,
                    c.IsMember,
                    c.CompletedBookingCount,
                    c.AllergyTags,
                    c.AllergyNote,
                    st?.Active90d ?? 0,
                    st?.Total ?? 0,
                    c.BlockedUntilAt != null && c.BlockedUntilAt > now ? c.BlockedUntilAt : null,
                    c.CreatedAt);
            })
            .OrderByDescending(c => c.BlockedUntilAt.HasValue)
            .ThenByDescending(c => c.ActiveViolations90d)
            .ThenByDescending(c => c.CreatedAt)
            .ToList();

        return new AdminViolationsResponse(violations, blocked, customers);
    }

    // @ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-013
    public async Task<object> PatchAsync(PatchViolationRequest req, CancellationToken ct)
    {
        var action = req.Action?.Trim().ToUpperInvariant() ?? "";
        var reason = req.Reason?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(reason))
            throw new BusinessException("VALIDATION_ERROR", "Vui lòng nhập ghi chú lý do xử lý.");

        var now = DateTime.Now;
        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (action == "EXCUSE")
        {
            if (!req.ViolationId.HasValue)
                throw new BusinessException("VALIDATION_ERROR", "Thiếu violationId.");

            var v = await db.Violations.FirstOrDefaultAsync(x => x.ViolationId == req.ViolationId.Value, ct)
                ?? throw new BusinessException("VIOLATION_NOT_FOUND", "Không tìm thấy vi phạm.", 404);
            if (v.IsExcused)
                throw new BusinessException("ALREADY_EXCUSED", "Vi phạm này đã được ân xá trước đó.", 409);

            v.IsExcused = true;
            v.ExcusedByUserId = currentUser.UserId;
            v.ExcusedReason = reason;
            v.ExcusedAt = now;
            await db.SaveChangesAsync(ct);

            var windowDays = await policies.GetIntAsync("VIOLATION_WINDOW_DAYS", 90, ct);
            var threshold = await policies.GetIntAsync("BLOCK_VIOLATION_THRESHOLD", 2, ct);
            var remaining = await db.Violations.CountAsync(
                x => x.CustomerId == v.CustomerId && !x.IsExcused && x.CreatedAt >= now.AddDays(-windowDays), ct);

            var unblocked = false;
            if (remaining < threshold)
            {
                var cust = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == v.CustomerId, ct);
                if (cust is not null && cust.BlockedUntilAt.HasValue)
                {
                    cust.BlockedUntilAt = null;
                    cust.UpdatedAt = now;
                    unblocked = true;
                }
            }

            await db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);
            return new { v.ViolationId, v.CustomerId, remainingViolations90d = remaining, unblocked };
        }

        if (action == "SET_BLOCK")
        {
            if (!req.CustomerId.HasValue || !req.Blocked.HasValue)
                throw new BusinessException("VALIDATION_ERROR", "Thiếu customerId hoặc trạng thái blocked.");

            var cust = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == req.CustomerId.Value, ct)
                ?? throw new BusinessException("CUSTOMER_NOT_FOUND", "Không tìm thấy khách hàng.", 404);

            if (req.Blocked.Value)
            {
                var defaultDays = await policies.GetIntAsync("BLOCK_DURATION_DAYS", 30, ct);
                var days = Math.Clamp(req.BlockDays ?? defaultDays, 1, 365);
                cust.BlockedUntilAt = now.AddDays(days);
            }
            else
            {
                cust.BlockedUntilAt = null;
            }
            cust.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);
            return new { cust.CustomerId, cust.BlockedUntilAt };
        }

        throw new BusinessException("VALIDATION_ERROR", "Hành động phải là EXCUSE hoặc SET_BLOCK.");
    }

    // ADM-19: danh sách báo cáo của Staff/BM (mặc định chỉ PENDING), mới nhất trước
    public async Task<CustomerReportsResponse> GetCustomerReportsAsync(string? status, int? branchId, CancellationToken ct)
    {
        var st = string.IsNullOrWhiteSpace(status) ? CustomerReportStatuses.Pending : status.Trim().ToUpperInvariant();
        if (st is not (CustomerReportStatuses.Pending or CustomerReportStatuses.Approved or CustomerReportStatuses.Rejected or "ALL"))
            throw new BusinessException("VALIDATION_ERROR", "Trạng thái phải là PENDING, APPROVED, REJECTED hoặc ALL.");

        var query = db.CustomerReports.AsNoTracking().AsQueryable();
        if (st != "ALL") query = query.Where(r => r.Status == st);
        if (branchId.HasValue) query = query.Where(r => r.BranchId == branchId.Value);
        var reports = await query.OrderByDescending(r => r.CreatedAt).Take(300).ToListAsync(ct);

        var pendingCount = await db.CustomerReports.CountAsync(r => r.Status == CustomerReportStatuses.Pending, ct);
        return new CustomerReportsResponse(pendingCount, await BuildReportDtosAsync(reports, ct));
    }

    // ADM-20: APPROVE -> 1 Violations(STAFF_REPORT) + tùy chọn khóa N ngày; REJECT -> bắt buộc ghi chú. Không tự khóa.
    public async Task<CustomerReportDto> ReviewCustomerReportAsync(int reportId, ReviewCustomerReportRequest req, CancellationToken ct)
    {
        var decision = req.Decision?.Trim().ToUpperInvariant() ?? "";
        if (decision is not ("APPROVE" or "REJECT"))
            throw new BusinessException("VALIDATION_ERROR", "Quyết định phải là APPROVE hoặc REJECT.");
        var reviewNote = string.IsNullOrWhiteSpace(req.ReviewNote) ? null : req.ReviewNote.Trim();
        if (reviewNote is { Length: > 300 })
            throw new BusinessException("VALIDATION_ERROR", "Ghi chú tối đa 300 ký tự.");
        if (decision == "REJECT" && reviewNote is null)
            throw new BusinessException("REVIEW_NOTE_REQUIRED", "Vui lòng ghi lý do từ chối báo cáo.");
        if (req.BlockDays is < 1 or > 365)
            throw new BusinessException("VALIDATION_ERROR", "Số ngày khóa phải từ 1 đến 365.");

        var now = DateTime.Now;
        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var report = await db.CustomerReports.FirstOrDefaultAsync(r => r.ReportId == reportId, ct)
            ?? throw new BusinessException("REPORT_NOT_FOUND", "Không tìm thấy báo cáo.", 404);
        if (report.Status != CustomerReportStatuses.Pending)
            throw new BusinessException("REPORT_NOT_PENDING", "Báo cáo này đã được xử lý.", 409);

        report.ReviewedByUserId = currentUser.UserId;
        report.ReviewNote = reviewNote;
        report.ReviewedAt = now;

        string resultText;
        if (decision == "APPROVE")
        {
            var violation = new Violation
            {
                CustomerId = report.CustomerId,
                BookingId = report.BookingId,
                ViolationType = ViolationTypes.StaffReport,
                IsExcused = false,
                CreatedAt = now
            };
            db.Violations.Add(violation);
            await db.SaveChangesAsync(ct);
            report.ViolationId = violation.ViolationId;
            report.Status = CustomerReportStatuses.Approved;
            resultText = "đã được duyệt, khách bị ghi 1 vi phạm";

            if (req.BlockDays.HasValue)
            {
                var cust = await db.Customers.FirstAsync(c => c.CustomerId == report.CustomerId, ct);
                var until = now.AddDays(req.BlockDays.Value);
                if (!cust.BlockedUntilAt.HasValue || cust.BlockedUntilAt.Value < until)
                    cust.BlockedUntilAt = until;
                cust.UpdatedAt = now;
                resultText += $" và bị khóa đặt online {req.BlockDays.Value} ngày";
            }
        }
        else
        {
            report.Status = CustomerReportStatuses.Rejected;
            resultText = "đã bị từ chối";
        }

        db.Notifications.Add(new Notification
        {
            UserId = report.ReportedByUserId,
            Type = "CUSTOMER_REPORT_REVIEWED",
            Title = decision == "APPROVE" ? "Báo cáo vi phạm đã được duyệt" : "Báo cáo vi phạm bị từ chối",
            Body = $"Báo cáo #{report.ReportId} {resultText}." + (reviewNote is null ? "" : $" Ghi chú: {reviewNote}"),
            ReferenceId = report.ReportId,
            CreatedAt = now
        });

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        return (await BuildReportDtosAsync([report], ct))[0];
    }

    private async Task<List<CustomerReportDto>> BuildReportDtosAsync(List<CustomerReport> reports, CancellationToken ct)
    {
        if (reports.Count == 0) return [];
        var now = DateTime.Now;
        var since = now.AddDays(-await policies.GetIntAsync("VIOLATION_WINDOW_DAYS", 90, ct));

        var customerIds = reports.Select(r => r.CustomerId).Distinct().ToList();
        var userIds = reports.Select(r => r.ReportedByUserId)
            .Concat(reports.Where(r => r.ReviewedByUserId.HasValue).Select(r => r.ReviewedByUserId!.Value))
            .Distinct().ToList();
        var branchIds = reports.Select(r => r.BranchId).Distinct().ToList();
        var bookingIds = reports.Where(r => r.BookingId.HasValue).Select(r => r.BookingId!.Value).Distinct().ToList();

        var customers = await (
            from c in db.Customers.AsNoTracking()
            where customerIds.Contains(c.CustomerId)
            join u in db.Users.AsNoTracking() on c.UserId equals u.UserId into uj
            from u in uj.DefaultIfEmpty()
            select new
            {
                c.CustomerId,
                Name = u != null ? u.FullName : (c.GuestFullName ?? "Khách"),
                Phone = u != null ? u.MobilePhone : (c.GuestMobilePhone ?? ""),
                c.BlockedUntilAt
            }).ToDictionaryAsync(x => x.CustomerId, ct);
        var activeCounts = await db.Violations.AsNoTracking()
            .Where(v => customerIds.Contains(v.CustomerId) && !v.IsExcused && v.CreatedAt >= since)
            .GroupBy(v => v.CustomerId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var userNames = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.UserId))
            .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);
        var branchNames = await db.Branches.AsNoTracking().Where(b => branchIds.Contains(b.BranchId))
            .ToDictionaryAsync(b => b.BranchId, b => b.Name, ct);
        var bookingCodes = bookingIds.Count == 0
            ? []
            : await db.Bookings.AsNoTracking().Where(b => bookingIds.Contains(b.BookingId))
                .ToDictionaryAsync(b => b.BookingId, b => b.BookingCode, ct);

        return reports.Select(r =>
        {
            customers.TryGetValue(r.CustomerId, out var c);
            var blocked = c?.BlockedUntilAt is { } until && until > now ? until : (DateTime?)null;
            return new CustomerReportDto(
                r.ReportId,
                r.CustomerId,
                c?.Name ?? "Khách",
                c?.Phone ?? "",
                activeCounts.GetValueOrDefault(r.CustomerId),
                blocked,
                r.BookingId,
                r.BookingId.HasValue ? bookingCodes.GetValueOrDefault(r.BookingId.Value) : null,
                r.BranchId,
                branchNames.GetValueOrDefault(r.BranchId, ""),
                userNames.GetValueOrDefault(r.ReportedByUserId, ""),
                r.ReasonCode,
                r.Note,
                r.Status,
                r.ReviewedByUserId.HasValue ? userNames.GetValueOrDefault(r.ReviewedByUserId.Value) : null,
                r.ReviewNote,
                r.ReviewedAt,
                r.CreatedAt);
        }).ToList();
    }
}
