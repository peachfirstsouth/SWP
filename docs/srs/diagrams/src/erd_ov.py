import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from erd import *

def make():
    d = Diagram("ERD-Overview", "Overview", 1230, 900)
    W = 200; X = [30, 340, 650, 960]
    ent(d, "Branch", X[1], 40, W, "Branch", ["PK|BranchId", "|Code", "|Name", "|OpenTime"])
    ent(d, "User", X[2], 40, W, "User", ["PK|UserId", "FK|BranchId", "|Role", "|FullName"])
    ent(d, "WorkSchedule", X[3], 40, W, "WorkSchedule", ["PK|ScheduleId", "FK|UserId", "|WorkDate", "FK|ShiftId"])
    ent(d, "Customer", X[0], 270, W, "Customer", ["PK|CustomerId", "|GuestFullName", "|BlockedUntilAt"])
    ent(d, "Booking", X[1], 270, W, "Booking", ["PK|BookingId", "FK|BranchId", "FK|CustomerId", "FK|BarberId", "|Status", "|FinalAmount"])
    ent(d, "Barber", X[2], 270, W, "Barber", ["PK|BarberId", "|TierLevel", "|IsWorking"])
    ent(d, "Service", X[0], 530, W, "Service", ["PK|ServiceId", "|Name", "|DurationMinutes", "|Price"])
    ent(d, "Order", X[1], 530, W, "Order", ["PK|OrderId", "FK|BookingId", "|Status", "|FinalAmount"])
    ent(d, "Product", X[2], 530, W, "Product", ["PK|ProductId", "|Sku", "|Name", "|UnitPrice"])
    ent(d, "Payment", X[1], 740, W, "Payment", ["PK|PaymentId", "FK|BookingId", "FK|OrderId", "|Amount"])
    rel(d, "e1", "Branch", "User", "r@95", "l@95", "employing", "1", "0..N")
    rel(d, "e2", "User", "WorkSchedule", "r@95", "l@95", "working", "1", "0..N")
    rel(d, "e3", "Branch", "Booking", "b", "t", "hosting", "1", "0..N")
    rel(d, "e4", "Customer", "Booking", "r@305", "l@305", "placing", "1", "0..N")
    rel(d, "e5", "Booking", "Barber", "r@305", "l@305", "serving", "0..N", "0..1")
    rel(d, "e6", "Booking", "Order", "b:0.5", "t:0.5", "attaching", "0..1", "0..N")
    N = d.nodes
    rel(d, "e7", "Booking", "Service", "l@" + str(N["Booking"].y + 120), "t", "including", "0..N", "1")
    rel(d, "e8", "Order", "Product", "r@" + str(N["Order"].y + 55), "l@" + str(N["Order"].y + 55), "selling", "0..N", "1")
    rel(d, "e9", "Order", "Payment", "b:0.5", "t:0.5", "settled via", "0..1", "0..N")
    rel(d, "e10", "Booking", "Payment", "l@" + str(N["Booking"].y + 135), "l@" + str(N["Payment"].y + 50), "settled via", "0..1", "0..N", ch=300, lseg=1, lt=0.85, ldx=-90)
    return d
