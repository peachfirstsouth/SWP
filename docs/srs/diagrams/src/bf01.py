import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-01", "PHANTOM BARBER SHOP  ·  BF-01", "Online & Phone Booking with Lounge Pre-Order",
              [("Guest / Customer / Staff", 200), ("PBS System", 400), ("Cloudflare Turnstile", 190), ("Reception Board (SignalR)", 190)],
              rows=15, pitch=92)
    d = v.d; N = d.nodes
    M, C2, A = 110, 295, 100
    v.put("start", "initial", 0, 0, A, w=22, h=22, text="")
    v.put("r1", "manual", 0, 1, A, w=170, text="Select branch and\ngroup size (1-3)")
    v.put("r2", "manual", 0, 2, A, w=170, text="Choose barber and\ndate; query slots")
    v.put("r3", "data", 1, 3, M, w=190, text="Return free 20-min\nslots (BOOK-01)")
    v.put("r4", "manual", 0, 4, A, w=170, text="Pick slot, services;\nadd Lounge items")
    v.put("r5", "manual", 0, 5, A, w=170, text="Enter contact; tick\nallergy / 18+ boxes")
    v.put("g", "decision", 1, 6, M, w=130, h=64, text="Guest\nbooking?")
    v.put("ts", "process", 2, 6, 95, w=170, text="Verify CAPTCHA token\n(outside DB txn)")
    v.put("r7", "process", 1, 7, M, w=180, text="Open DB transaction;\nre-check overlap, slot")
    v.put("sf", "decision", 1, 8, M, w=130, h=64, text="Slot\nfree?")
    v.put("rej", "final", 1, 8, C2, w=24, h=24, text="")
    d.node("rejt", "text", cx=v.x(1, C2), cy=v.y(8) + 34, w=160, h=16, text="Reject: SLOT_UNAVAILABLE")
    v.put("ac", "decision", 1, 9, M, w=130, h=64, text="Auto-\nconfirm?")
    v.put("st1", "process", 1, 10, M, w=170, text="Status = CONFIRMED\n(hard lock)")
    v.put("st2", "process", 1, 10, C2, w=170, text="PENDING_CONFIRMATION\n(soft lock)")
    v.put("r11", "process", 1, 11, M, w=180, text="Save booking, services\nand Lounge pre-order")
    v.put("r12", "process", 1, 12, M, w=180, text="Commit; issue cookie;\nbroadcast SignalR")
    v.put("bd", "data", 3, 12, 95, w=170, text="Alert + board\nrefresh")
    v.put("r13", "data", 1, 13, M, w=190, text="Return booking code\n+ guest cookie")
    v.put("end", "final", 0, 14, A, w=24, h=24, text="")
    d.edge("e1", "start", "r1"); d.edge("e2", "r1", "r2")
    d.edge("e3", "r2", "r3", sp="r", dp="t")
    d.edge("e4", "r3", "r4", sp="l", dp="t")
    d.edge("e5", "r4", "r5")
    d.edge("e6", "r5", "g", sp="r", dp="t")
    d.edge("e7", "g", "ts", sp="r", dp="l", label="Yes")
    d.edge("e8", "g", "r7", label="No")
    d.edge("e9", "ts", "r7", sp="b", dp="r")
    d.edge("e10", "r7", "sf")
    d.edge("e11", "sf", "rej", sp="r", dp="l", label="No")
    d.edge("e12", "sf", "ac", label="Yes")
    d.edge("e13", "ac", "st1", label="Yes")
    d.edge("e14", "ac", "st2", sp="r", dp="t", label="No")
    d.edge("e15", "st1", "r11")
    d.edge("e16", "st2", "r11", sp="b", dp="r")
    d.edge("e17", "r11", "r12")
    d.edge("e18", "r12", "bd", sp="r", dp="l")
    d.edge("e19", "r12", "r13")
    d.edge("e20", "r13", "end", sp="l", dp="t")
    return d
