namespace Pbs.Api.Features.Bookings;

public sealed record TimeWindow(DateTime Start, DateTime End);

public sealed record BarberAvailabilityInput(
    int BarberId,
    string TierLevel,
    HashSet<int> ServiceIds,
    List<TimeWindow> ShiftSegments,
    List<TimeWindow> OccupiedIntervals);

public sealed record SeatCalcInput(
    int DurationMinutes,
    List<int> ServiceIds,
    int? BarberId);

public sealed record SlotDayContext(
    DateOnly Date,
    TimeOnly OpenTime,
    TimeOnly CloseTime,
    int SlotBaseUnitMinutes,
    int MinSlotGapMinutes,
    int MinBookingLeadMinutes,
    DateTime Now,
    List<BarberAvailabilityInput> Barbers,
    List<TimeWindow> UnassignedOccupiedIntervals);

public static class SlotCalculator
{
    // @ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-001
    // @ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-002
    // @ears .sdd/features/feat-004-online-booking/SPEC.md#REQ-003
    public static List<SlotItemDto> ComputeSlots(SlotDayContext ctx, List<SeatCalcInput> seats)
    {
        var unit = Math.Max(20, ctx.SlotBaseUnitMinutes);
        var openDt = ctx.Date.ToDateTime(ctx.OpenTime);
        var closeDt = ctx.Date.ToDateTime(ctx.CloseTime);
        var minStart = ctx.Now.AddMinutes(ctx.MinBookingLeadMinutes);
        var results = new List<SlotItemDto>();

        var firstTick = AlignUpToUnit(openDt, unit);
        for (var tick = firstTick; tick < closeDt; tick = tick.AddMinutes(unit))
        {
            var reason = EvaluateTick(ctx, seats, tick, closeDt, minStart, unit);
            var freeBarberIds = ctx.Barbers
                .Where(b => CanBarberFitFreely(b, tick, unit))
                .Select(b => b.BarberId)
                .ToList();
            results.Add(new SlotItemDto(
                tick.ToString("HH:mm"),
                tick,
                reason is null,
                reason,
                freeBarberIds));
        }

        return results;
    }

    public static string? ValidateStartAt(SlotDayContext ctx, List<SeatCalcInput> seats, DateTime startAt)
    {
        var unit = Math.Max(20, ctx.SlotBaseUnitMinutes);
        if (startAt.Second != 0 || startAt.Millisecond != 0 || startAt.Minute % unit != 0)
            return "INVALID_SLOT_ALIGNMENT";

        var openDt = ctx.Date.ToDateTime(ctx.OpenTime);
        var closeDt = ctx.Date.ToDateTime(ctx.CloseTime);
        if (startAt < openDt || startAt >= closeDt)
            return "OUTSIDE_OPERATING_HOURS";

        var minStart = ctx.Now.AddMinutes(ctx.MinBookingLeadMinutes);
        return EvaluateTick(ctx, seats, startAt, closeDt, minStart, unit);
    }

    private static string? EvaluateTick(
        SlotDayContext ctx,
        List<SeatCalcInput> seats,
        DateTime tick,
        DateTime closeDt,
        DateTime minStart,
        int unit)
    {
        if (tick < minStart)
            return "LEAD_TIME";

        // Một mốc [tick, tick + unit) không giới hạn tổng thời lượng dịch vụ (có thể vượt cuối ca / giờ đóng cửa / mốc sau).
        var slotEnd = tick.AddMinutes(unit);
        var barberMap = ctx.Barbers.ToDictionary(b => b.BarberId);
        var usedBarbers = new HashSet<int>();

        // 1. Validate all specifically requested barbers first
        foreach (var seat in seats.Where(s => s.BarberId.HasValue))
        {
            var bId = seat.BarberId!.Value;
            if (!barberMap.TryGetValue(bId, out var barber) || !seat.ServiceIds.All(barber.ServiceIds.Contains))
                return "BARBER_INELIGIBLE";

            if (!CanBarberTakeSeat(barber, tick, ctx.MinSlotGapMinutes, unit))
                return "BARBER_UNAVAILABLE";

            usedBarbers.Add(bId);
        }

        // 2. Validate unassigned seats ("Để tiệm sắp xếp"): kiểm tra theo mốc [tick, tick + unit),
        //    không áp luật Pre-slotting chống phân mảnh và không giới hạn tổng thời lượng dịch vụ.
        var unassignedSeats = seats.Where(s => !s.BarberId.HasValue).ToList();
        if (unassignedSeats.Count == 0)
            return null;

        var existingUnassigned = ctx.UnassignedOccupiedIntervals
            .Count(w => w.Start < slotEnd && w.End > tick);
        var requestUnassigned = unassignedSeats.Count;

        var freeWorkingBarbers = ctx.Barbers.Count(b =>
            !usedBarbers.Contains(b.BarberId)
            && IsInAnySegment(b.ShiftSegments, tick)
            && !OverlapsAny(b.OccupiedIntervals, tick, slotEnd));

        if (existingUnassigned + requestUnassigned > freeWorkingBarbers)
            return "CAPACITY_FULL";

        // Exact distinct-barber matching (N <= 3) satisfying BarberServices
        var candidatesPerSeat = new List<List<int>>(unassignedSeats.Count);
        foreach (var seat in unassignedSeats)
        {
            var eligible = ctx.Barbers
                .Where(b => !usedBarbers.Contains(b.BarberId)
                    && seat.ServiceIds.All(b.ServiceIds.Contains)
                    && CanBarberFitFreely(b, tick, unit))
                .Select(b => b.BarberId)
                .ToList();

            if (eligible.Count == 0)
                return "NO_ELIGIBLE_BARBER";

            candidatesPerSeat.Add(eligible);
        }

        return HasDistinctMatching(candidatesPerSeat, 0, new HashSet<int>())
            ? null
            : "NO_ELIGIBLE_BARBER";
    }

    private static bool CanBarberTakeSeat(
        BarberAvailabilityInput barber,
        DateTime start,
        int minGapMinutes,
        int unit)
    {
        var slotEnd = start.AddMinutes(unit);
        var segment = barber.ShiftSegments.FirstOrDefault(s => start >= s.Start && start < s.End);
        if (segment is null)
            return false;

        if (OverlapsAny(barber.OccupiedIntervals, start, slotEnd))
            return false;

        var prevEnd = segment.Start;
        var nextStart = segment.End;
        foreach (var occ in barber.OccupiedIntervals)
        {
            if (occ.End <= start && occ.End > prevEnd)
                prevEnd = occ.End;
            if (occ.Start >= slotEnd && occ.Start < nextStart)
                nextStart = occ.Start;
        }

        if (prevEnd == start && (int)(nextStart - prevEnd).TotalMinutes == unit)
            return true;

        var offsetFromShift = (int)(start - segment.Start).TotalMinutes;
        var stride = Math.Max(unit, minGapMinutes);
        return offsetFromShift % stride == 0;
    }

    // Dùng cho ghế "Để tiệm sắp xếp": thợ đang trong ca tại mốc start và không trùng lịch tại mốc [start, start + unit).
    private static bool CanBarberFitFreely(BarberAvailabilityInput barber, DateTime start, int unit)
    {
        var slotEnd = start.AddMinutes(unit);
        return IsInAnySegment(barber.ShiftSegments, start)
            && !OverlapsAny(barber.OccupiedIntervals, start, slotEnd);
    }

    private static bool IsInAnySegment(List<TimeWindow> segments, DateTime start) =>
        segments.Any(s => start >= s.Start && start < s.End);

    private static bool OverlapsAny(List<TimeWindow> windows, DateTime start, DateTime end) =>
        windows.Any(w => w.Start < end && w.End > start);

    private static bool HasDistinctMatching(List<List<int>> candidates, int idx, HashSet<int> chosen)
    {
        if (idx == candidates.Count) return true;
        foreach (var bId in candidates[idx])
        {
            if (!chosen.Add(bId)) continue;
            if (HasDistinctMatching(candidates, idx + 1, chosen)) return true;
            chosen.Remove(bId);
        }
        return false;
    }

    private static DateTime AlignUpToUnit(DateTime dt, int unit)
    {
        var rem = dt.Minute % unit;
        return rem == 0 && dt.Second == 0
            ? new DateTime(dt.Year, dt.Month, dt.Day, dt.Hour, dt.Minute, 0, dt.Kind)
            : new DateTime(dt.Year, dt.Month, dt.Day, dt.Hour, dt.Minute, 0, dt.Kind).AddMinutes(unit - rem);
    }
}
