import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *

def ent(d, id, x, y, w, title, rows, fill=TEAL):
    h = 28 + 10 + 18 * len(rows)
    return d.node(id, "entity", x=x, y=y, w=w, h=h, text=title, rows=rows, fill=fill)

def make():
    d = Diagram("ERD-A", "ERD Zone A - Identity, Auth & Branch", 1000, 720)
    d.node("banner", "banner", x=0, y=0, w=1000, h=52, text="PHANTOM BARBER SHOP  ·  ERD ZONE A\nIdentity, Authentication & Branch Management")
    ent(d, "Branch", 370, 76, 250, "Branch", ["PK|BranchId", "|Code", "|Name", "|HandoverNote", "FK|HandoverByUserId", "FK|HandoverAckByUserId"])
    ent(d, "BranchClosure", 730, 76, 240, "BranchClosure", ["PK|ClosureId", "FK|BranchId", "|ClosureDate", "|ClosureEndDate", "|Reason"])
    ent(d, "User", 370, 330, 250, "User", ["PK|UserId", "FK|BranchId", "|Role", "|FullName", "|MobilePhone", "|Email", "|LockoutEndAt", "|IsActive"])
    ent(d, "AuthToken", 30, 330, 240, "AuthToken", ["PK|AuthTokenId", "FK|UserId", "|TokenType", "|TokenHash", "|ExpiresAt", "|RevokedAt"])
    ent(d, "Customer", 730, 330, 240, "Customer", ["PK|CustomerId", "FK|UserId", "|GuestFullName", "|GuestMobilePhone", "|AllergyTags", "|CompletedBookingCount", "|BlockedUntilAt"])
    ent(d, "Barber", 370, 580, 250, "Barber", ["PK|BarberId (= UserId)", "|TierLevel", "|Bio", "|IsWorking"])
    N = d.nodes
    d.edge("e1", "Branch", "BranchClosure", sp="r@130", dp="l@130", label="scheduling", cs="0..1", cd="0..N", arrow="none")
    d.edge("e2", "Branch", "User", sp="b:0.25", dp="t:0.25", label="assigning", cs="0..1", cd="0..N", arrow="none")
    d.edge("e3", "User", "Branch", sp="t:0.75", dp="b:0.75", label="handover", cs="0..1", cd="0..N", arrow="none")
    d.edge("e4", "User", "AuthToken", sp="l@395", dp="r@395", label="owning", cs="0..1", cd="0..N", arrow="none")
    d.edge("e5", "User", "Customer", sp="r@395", dp="l@395", label="linking", cs="0..1", cd="0..1", arrow="none")
    d.edge("e6", "User", "Barber", sp="b", dp="t", label="extending", cs="1", cd="0..1", arrow="none")
    return d
