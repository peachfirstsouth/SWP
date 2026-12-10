import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from erd import *

def make():
    d = Diagram("ERD-C", "Zone C", 1300, 960)
    ent(d, "Booking", 330, 240, 560, "Booking", ["PK|BookingId", "|BookingCode", "FK|BranchId", "FK|CustomerId", "FK|BarberId", "FK|CancelReasonId", "|BookingSource", "|Status", "|StartAt", "|FinalAmount"])
    for id, f, t in (("Branch", 0.12, "Branch"), ("Barber", 0.37, "Barber"), ("CancelReason", 0.63, "CancelReason"), ("Customer", 0.88, "Customer")):
        ghost(d, id, 330 + 560 * f - 65, 40, 130, t)
    ent(d, "BookingServiceItem", 20, 280, 200, "BookingServiceItem", ["PK|BookingServiceId", "FK|BookingId", "FK|ServiceId", "|UnitPrice"])
    ghost(d, "Service", 20, 560, 200, "Service")
    ent(d, "Violation", 1010, 360, 260, "Violation", ["PK|ViolationId", "FK|CustomerId", "FK|BookingId", "|ViolationType", "|IsExcused", "|ExcusedReason"])
    rel(d, "e1", "Branch", "Booking", "b", "t:0.12", "hosting", "1", "0..N", lt=0.5)
    rel(d, "e2", "Barber", "Booking", "b", "t:0.37", "serving", "0..1", "0..N")
    rel(d, "e3", "CancelReason", "Booking", "b", "t:0.63", "explaining", "0..1", "0..N")
    rel(d, "e4", "Customer", "Booking", "b", "t:0.88", "placing", "1", "0..N")
    rel(d, "e5", "Booking", "BookingServiceItem", "l@330", "r@330", "including", "1", "1..N")
    rel(d, "e6", "BookingServiceItem", "Service", "b", "t", "referencing", "0..N", "1")
    rel(d, "e7", "Booking", "Violation", "r@420", "l@420", "triggering", "0..1", "0..N")
    rel(d, "e8", "Customer", "Violation", "r", "t", "incurring", "1", "0..N")
    # 2026-12-17: Staff/BM báo cáo khách vi phạm; Admin duyệt -> sinh 1 Violation (STAFF_REPORT)
    ent(d, "CustomerReport", 560, 600, 300, "CustomerReport", ["PK|ReportId", "FK|CustomerId", "FK|BookingId", "FK|ReportedByUserId", "FK|ViolationId", "|ReasonCode", "|Status", "|ReviewNote"])
    ghost(d, "Customer2", 300, 652, 150, "Customer")
    ghost(d, "User", 635, 880, 150, "User")
    rel(d, "e9", "Booking", "CustomerReport", "b@666", "t@666", "concerning", "0..1", "0..N")
    rel(d, "e10", "Customer2", "CustomerReport", "r", "l@672", "reported in", "1", "0..N")
    rel(d, "e11", "Violation", "CustomerReport", "b", "r", "originating", "0..1", "0..1")
    rel(d, "e12", "User", "CustomerReport", "t", "b", "filing", "1", "0..N")
    return d
