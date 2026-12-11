import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *

def make():
    W, H = 1340, 970
    d = Diagram("SF-Staff", "Screen Flow - Staff (Receptionist)", W, H)
    d.node("banner", "banner", x=0, y=0, w=W, h=52, text="PHANTOM BARBER SHOP  ·  SCREEN FLOW\nStaff (Receptionist) Console")
    cx = [30, 290, 580, 840, 1100]; w, h, pitch, y0 = 210, 50, 68, 90
    REC, RET, PER = TEAL, GOLD, GREEN
    def S(id, col, row, title, route, fill):
        return d.node(id, "screen", x=cx[col], y=y0 + row * pitch, w=190 if col == 0 else 220 if col == 1 else w, h=h, text=f"{title}\n{route}", fill=fill)
    rows = [("s19", "SCR-19 · Bookings List", "/console/bookings", REC),
            ("s21", "SCR-21 · Customers", "/console/customers", REC), ("s18", "SCR-18 · Shift Notes", "/console/handover", REC),
            ("s12", "SCR-12 · Phone Booking", "/book", REC), ("s26", "SCR-26 · Retail POS", "/console/pos", RET),
            ("s29", "SCR-29 · Inventory (read)", "/console/inventory", RET), ("s30", "SCR-30 · My Shifts", "/console/my-shifts", PER),
            ("s33", "SCR-33 · My Leaves", "/console/my-leaves", PER), ("s35", "SCR-35 · Blog Editor", "/console/blog/write", PER),
            ("s37", "SCR-37 · Notifications", "/console/notifications", PER), ("s38", "SCR-38 · Profile", "/console/profile", PER)]
    for i, (id, t, r, f) in enumerate(rows): S(id, 2, i, t, r, f)
    mid = 5
    S("login", 0, mid, "SCR-09 · Login", "/login", NAVY)
    S("hub", 1, mid, "SCR-17 · Reception Board", "/console/reception", NAVY)
    S("s20", 3, 0, "SCR-20 · Booking Detail", "/console/bookings/:id", REC)
    S("s27", 3, 4, "SCR-27 · Orders History", "/console/orders", RET)
    S("s28", 4, 4, "SCR-28 · Payments & VietQR", "/console/payments", RET)
    N = d.nodes; trunk = 545
    d.edge("l1", "login", "hub", sp="r", dp="l")
    for id, *_ in rows:
        d.edge(f"h_{id}", "hub", id, sp="r", dp="l", points=[(trunk, N["hub"].cy), (trunk, N[id].cy)])
    d.edge("c1", "s19", "s20", sp="r", dp="l")
    d.edge("c2", "s26", "s27", sp="r", dp="l")
    d.edge("c3", "s27", "s28", sp="r", dp="l")
    ly = y0 + 11.5 * pitch
    for i, (t, c) in enumerate((("Reception & bookings", REC), ("POS, orders & stock", RET), ("HR, content & personal", PER), ("Entry / landing", NAVY))):
        d.node(f"lg{i}", "legend", x=30 + i * 260, y=ly, w=200, h=16, text=t, fill=c)
    return d
