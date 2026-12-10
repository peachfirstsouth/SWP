import sys, os, math
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *

def make():
    R, CX, CY = 330, 830, 470
    W, H = 1660, 950
    d = Diagram("CTX-1", "Context Diagram", W, H)
    d.node("banner", "banner", x=0, y=0, w=W, h=40, text="")
    d.node("sys", "bigellipse", x=CX - R, y=CY - R, w=2 * R, h=2 * R, text="Phantom Barber Shop\n(PBS) System")
    def half(y): return math.sqrt(max(0.0, R * R - (y - CY) ** 2))
    L = [("guest", "Guest", ["Submit booking", "Lookup booking", "Request OTP"], ["Service catalog", "Booking code"]),
         ("cust", "Customer", ["Sign in", "Book appointment", "Cancel or reschedule"], ["Booking history", "Notifications"]),
         ("barb", "Barber", ["Register shifts", "Submit leave request", "Write BarberNote"], ["Today queue", "Commission summary"])]
    Rt = [("staff", "Staff", ["Dispatch bookings", "Checkout at POS", "Collect payment"], ["Live board feed", "Order history"]),
          ("bm", "Branch Manager", ["Manage rosters", "Approve leave", "Record stock transfer"], ["Branch dashboard", "Alerts"]),
          ("adm", "Admin", ["Configure policies", "Manage catalog", "Manage accounts"], ["Management reports", "Violation audit"])]
    cys = [CY - 185, CY, CY + 185]
    offs = [-65, -39, -13, 13, 39]
    def place(rows, left):
        for i, (id, name, outs, ins) in enumerate(rows):
            x = 40 if left else W - 210
            d.node(id, "box", x=x, y=cys[i] - 75, w=170, h=150, bold=True, text=name)
            for k, lab in enumerate(outs):
                y = cys[i] + offs[k]; ex = CX - half(y) if left else CX + half(y)
                d.edge(f"{id}o{k}", id, "sys", sp=f"{'r' if left else 'l'}@{y}", dp=f"pt:{ex:.1f},{y}", label=lab)
            for k, lab in enumerate(ins):
                y = cys[i] + offs[len(outs) + k]; ex = CX - half(y) if left else CX + half(y)
                d.edge(f"{id}i{k}", "sys", id, sp=f"pt:{ex:.1f},{y}", dp=f"{'r' if left else 'l'}@{y}", label=lab)
    place(L, True); place(Rt, False)
    EXT = [("pay", "PayOS Payment Gateway", CX - 210, ["Create payment link"], ["Payment webhook"], "bottom"),
           ("cf", "Cloudflare Turnstile", CX, ["Verify CAPTCHA token"], ["Verification result"], "top"),
           ("otp", "OTP Delivery Gateway", CX + 210, ["Send OTP code"], [], "bottom")]
    for id, name, cx, outs, ins, where in EXT:
        top = where == "top"
        ey = 10 if top else CY + R + 45
        d.node(id, "box", cx=cx, cy=ey + 32, w=170, h=64, bold=True, text=name)
        both = bool(ins)
        xo = cx - 13 if both else cx; xi = cx + 13
        sgn = -1 if top else 1
        yb = lambda x: CY + sgn * math.sqrt(max(0.0, R * R - (x - CX) ** 2))
        near, far = ("b", "t") if top else ("t", "b")
        for lab in outs:
            e = d.edge(f"{id}o", "sys", id, sp=f"pt:{xo},{yb(xo):.1f}", dp=f"{near}@{xo}", label=lab)
            if both: e.ldx = -(tw(lab) * 0.9 + 10 + 12)
        for lab in ins:
            d.edge(f"{id}i", id, "sys", sp=f"{near}@{xi}", dp=f"pt:{xi},{yb(xi):.1f}", label=lab, lt=(0.2 if id == "pay" else 0.5))
    return d
