import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *

def make():
    W, H = 1340, 900
    d = Diagram("SF-1", "Screen Flow - Public & Customer Account", W, H)
    d.node("banner", "banner", x=0, y=0, w=W, h=52, text="PHANTOM BARBER SHOP  ·  SCREEN FLOW\nPublic & Customer Account (SCR-01 … SCR-16)")
    cols = [40, 290, 560, 850]; w, h, pitch, y0 = 190, 50, 72, 100
    def S(id, col, row, title, route, fill=TEAL):
        return d.node(id, "screen", x=cols[col], y=y0 + row * pitch, w=w, h=h, text=f"{title}\n{route}", fill=fill)
    AUTH = GOLD
    S("s01", 0, 4.5, "SCR-01 · Home", "/", fill=NAVY)
    S("s02", 1, 0, "SCR-02 · Branches", "/branches")
    S("s03", 1, 1, "SCR-03 · Services", "/services")
    S("s06", 1, 2, "SCR-06 · AI Style", "/styles")
    S("s04", 1, 3, "SCR-04 · Shop", "/shop")
    S("s07", 1, 4, "SCR-07 · Blog", "/blog")
    S("s13", 1, 5, "SCR-13 · Guest Lookup", "/lookup")
    S("s09", 1, 7, "SCR-09 · Login", "/login")
    S("s12", 2, 1.5, "SCR-12 · Online Booking", "/book")
    S("s05", 2, 3, "SCR-05 · Product Detail", "/shop/:id")
    S("s08", 2, 4, "SCR-08 · Blog Detail", "/blog/:slug")
    S("s10", 2, 6, "SCR-10 · Register", "/register")
    S("s11", 2, 7, "SCR-11 · Reset Password", "/reset-password")
    S("s15", 2, 8, "SCR-15 · My Bookings", "/account/bookings", fill=AUTH)
    S("s14", 2, 9, "SCR-14 · Profile", "/account/profile", fill=AUTH)
    S("s16", 3, 8, "SCR-16 · Booking Detail", "/account/bookings/:id", fill=AUTH)
    N = d.nodes
    # Home -> first-level screens through one shared trunk
    trunk = 265
    for t in ("s02", "s03", "s06", "s04", "s07", "s13", "s09"):
        d.edge(f"h_{t}", "s01", t, sp="r", dp="l", points=[(trunk, N["s01"].cy), (trunk, N[t].cy)] if abs(N[t].cy - N["s01"].cy) > 1 else [])
    d.edge("c1", "s03", "s12", sp="r", dp="l", points=[(525, N["s03"].cy), (525, N["s12"].cy)])
    d.edge("c2", "s06", "s12", sp="r", dp="l", points=[(525, N["s06"].cy), (525, N["s12"].cy)])
    d.edge("c3", "s04", "s05", sp="r", dp="l")
    d.edge("c4", "s07", "s08", sp="r", dp="l")
    d.edge("c5", "s09", "s10", sp="r", dp="l", arrow="both", points=[(525, N["s09"].cy), (525, N["s10"].cy)])
    d.edge("c6", "s09", "s11", sp="r", dp="l", arrow="both")
    d.edge("c7", "s09", "s15", sp="r", dp="l", points=[(525, N["s09"].cy), (525, N["s15"].cy)])
    d.edge("c8", "s09", "s14", sp="r", dp="l", points=[(525, N["s09"].cy), (525, N["s14"].cy)])
    d.edge("c9", "s15", "s16", sp="r", dp="l")
    far = 1110
    d.edge("c10", "s16", "s12", sp="r", dp="r", ch=far, label="Re-Book  /book?rebook=:id", lseg=1, lt=0.5)
    # legend
    ly = y0 + 10.4 * pitch
    for i, (t, c) in enumerate((("Public screen", TEAL), ("Authenticated Customer screen", GOLD), ("Entry point", NAVY))):
        d.node(f"lg{i}", "legend", x=40 + i * 250, y=ly, w=200, h=16, text=t, fill=c)
    return d
