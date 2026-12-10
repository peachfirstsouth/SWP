import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from erd import *

def make():
    d = Diagram("ERD-E", "Zone E", 1330, 1230)
    W = 230; X = [30, 380, 730, 1080]
    ghost(d, "Branch", X[0], 60, W, "Branch")
    ent(d, "WeeklyRoster", X[1], 40, W, "WeeklyRoster", ["PK|RosterId", "FK|BranchId", "|WeekStartDate", "|RegistrationDeadline", "|Status"])
    ent(d, "RosterRequirement", X[0], 310, W, "RosterRequirement", ["PK|RequirementId", "FK|RosterId", "FK|ShiftId", "|WorkDate", "|RequiredBarbers", "|RequiredStaff"])
    ent(d, "ShiftRegistration", X[1], 310, W, "ShiftRegistration", ["PK|RegistrationId", "FK|RosterId", "FK|UserId", "FK|ShiftId", "|WorkDate"])
    ent(d, "WorkSchedule", X[2], 310, W, "WorkSchedule", ["PK|ScheduleId", "FK|RosterId", "FK|UserId", "FK|ShiftId", "|WorkDate", "|AttendedAt"])
    ent(d, "ShiftSwapRequest", X[3], 310, W, "ShiftSwapRequest", ["PK|SwapId", "FK|FromScheduleId", "FK|ToScheduleId", "|Status", "|Reason"])
    ent(d, "Shift", X[1], 640, W, "Shift", ["PK|ShiftId", "|Name", "|StartTime", "|EndTime"])
    ent(d, "LeaveRequest", X[2], 640, W, "LeaveRequest", ["PK|LeaveRequestId", "FK|UserId", "|StartDate", "|EndDate", "|Status"])
    ent(d, "ManagerAttendance", X[0], 800, W, "ManagerAttendance", ["PK|AttendanceId", "FK|UserId", "|WorkDate", "|AttendedAt"])
    ghost(d, "User", X[0], 1070, W, "User")
    rel(d, "e1", "Branch", "WeeklyRoster", "r@80", "l@80", "opening", "1", "0..N")
    rel(d, "e2", "WeeklyRoster", "RosterRequirement", "b:0.2", "t:0.5", "defining", "1", "0..N")
    rel(d, "e3", "WeeklyRoster", "ShiftRegistration", "b:0.5", "t:0.5", "collecting", "1", "0..N", lt=0.75)
    rel(d, "e4", "WeeklyRoster", "WorkSchedule", "b:0.8", "t:0.5", "publishing", "0..1", "0..N")
    rel(d, "e5", "RosterRequirement", "Shift", "b:0.5", "t:0.2", "templating", "0..N", "1")
    rel(d, "e6", "ShiftRegistration", "Shift", "b:0.5", "t:0.5", "templating", "0..N", "1", lt=0.25)
    rel(d, "e7", "WorkSchedule", "Shift", "b:0.2", "t:0.8", "templating", "0..N", "1")
    rel(d, "e8", "WorkSchedule", "ShiftSwapRequest", "r@340", "l@340", "swapping via", "1", "0..N")
    rel(d, "e9", "ManagerAttendance", "User", "b", "t", "recording", "0..N", "1")
    rel(d, "e10", "User", "LeaveRequest", "r@1090", "b:0.5", "requesting", "1", "0..N")
    return d
