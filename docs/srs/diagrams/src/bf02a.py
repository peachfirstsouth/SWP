import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-02a", "PHANTOM BARBER SHOP  ·  BF-02a", "Guest Lookup & Self-Cancellation",
              [("Guest / Customer", 190), ("PBS System", 330), ("Cloudflare Turnstile", 170), ("Reception Board (SignalR)", 170)], rows=13, pitch=84)
    d = v.d
    M, C2 = 100, 270                              # main column / right "exception" column offsets inside lane 1
    v.put("start", "initial", 0, 0, 95, w=22, h=22, text="")
    v.put("enter", "manual", 0, 1, 95, text="Enter phone and\nbooking code")
    v.put("send", "process", 1, 2, M, text="Send CAPTCHA\ntoken")
    v.put("verify", "process", 2, 2, 85, text="Verify CAPTCHA\ntoken")
    v.put("match", "process", 1, 3, M, text="Match phone/code;\nset guest cookie")
    v.put("show", "data", 1, 4, M, w=150, text="Booking details\n(no BarberNote)")
    v.put("reqc", "manual", 0, 5, 95, text="Request\ncancellation")
    v.put("valid", "decision", 1, 6, M, w=130, h=72, text="Status\nvalid?")
    v.put("rej", "final", 1, 6, C2, w=24, h=24, text="")
    d.node("rejt", "text", cx=v.x(1, C2), cy=v.y(6) + 34, w=110, h=16, text="Rejected")
    v.put("setc", "process", 1, 7, M, text="Set CANCELLED;\ncancel pre-order")
    v.put("late", "decision", 1, 8, M, w=130, h=72, text="Late\ncancel?")
    v.put("viol", "process", 1, 9, M, w=165, text="Insert LateCancel\nviolation (< 120 min)")
    v.put("commit", "process", 1, 10, M, text="Commit; broadcast\nBoardChanged")
    v.put("board", "data", 3, 10, 85, w=150, text="Reception board\nrefreshes")
    v.put("conf", "data", 1, 11, M, w=150, text="Cancellation\nconfirmed")
    v.put("end", "final", 0, 12, 95, w=24, h=24, text="")
    N = d.nodes
    d.edge("e1", "start", "enter")
    d.edge("e2", "enter", "send", sp="r", dp="t")
    d.edge("e3", "send", "verify", sp="r", dp="l")
    d.edge("e4", "verify", "match", sp="b", dp="r")
    d.edge("e5", "match", "show")
    d.edge("e6", "show", "reqc", sp="l", dp="t")
    d.edge("e7", "reqc", "valid", sp="r", dp="t")
    d.edge("e8", "valid", "setc", label="Yes")
    d.edge("e9", "valid", "rej", sp="r", dp="l", label="No")
    d.edge("e10", "setc", "late")
    d.edge("e11", "late", "viol", label="Yes")
    chy = (N["viol"].y + N["viol"].h + N["commit"].y) / 2
    xt = N["commit"].x + N["commit"].w * 0.90
    colx = v.x(1, C2)
    d.edge("e12", "late", "commit", sp="r", dp="t:0.90", points=[(colx, N["late"].cy), (colx, chy), (xt, chy)], label="No", lseg=0)
    d.edge("e13", "viol", "commit")
    d.edge("e14", "commit", "board", sp="r", dp="l")
    d.edge("e15", "commit", "conf")
    d.edge("e16", "conf", "end", sp="l", dp="t")
    return d
