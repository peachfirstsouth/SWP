import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *

UCS = [("UC-01", "Browse Public Catalog"), ("UC-02", "Scan Face for AI Hair Style"), ("UC-04", "Sign In, Refresh & Sign Out"),
       ("UC-05", "Reset Password via OTP"), ("UC-06", "View & Update Profile"), ("UC-08", "Book Online Appointment"),
       ("UC-07", "Query Available Slots"), ("UC-13", "Self-Reschedule Booking"), ("UC-11", "View Bookings & Re-Book"),
       ("UC-12", "Self-Cancel Booking"), ("UC-39", "View & Mark Notifications")]

def make():
    d = Diagram("UC-Customer", "Use Case - Customer", 700, 1000)
    d.node("banner", "banner", x=0, y=0, w=700, h=52, text="PHANTOM BARBER SHOP  ·  USE CASE DIAGRAM\nActor: Customer")
    y, ys = 130, {}
    gaps = {"UC-08": 104, "UC-07": 104}                      # extra room for the «include» labels
    for uid, name in UCS:
        ys[uid] = y
        y += gaps.get(uid, 66)
    bottom = ys[UCS[-1][0]] + 26 + 30
    d.node("sys", "sysbox", x=190, y=70, w=470, h=bottom - 70, text="Phantom Barber Shop (PBS)")
    mid = (ys["UC-01"] + ys["UC-39"]) / 2
    d.node("actor", "actor", x=50, y=mid - 60, w=60, h=62, text="Customer")
    for uid, name in UCS:
        d.node(uid, "usecase", cx=425, cy=ys[uid], w=290, h=52, text=f"{uid}  {name}")
    trunk = 150
    for uid, _ in UCS:
        cy = ys[uid]
        d.edge(f"a_{uid}", "actor", uid, sp="r@%d" % (mid), dp="l", points=[], arrow="none")
    for src in ("UC-08", "UC-13"):
        e = d.edge(f"i_{src}", src, "UC-07", sp="b" if src == "UC-08" else "t", dp="t" if src == "UC-08" else "b", dashed=True, label="«include»")
        e.open_arrow = True
    d.h = int(bottom + 30); d.strict = False
    return d
