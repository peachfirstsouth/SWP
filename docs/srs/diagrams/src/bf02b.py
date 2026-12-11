import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-02b", "", "", [("Customer", 200), ("PBS System", 380), ("Reception Board (SignalR)", 190)], rows=11, pitch=96, wscale=1.15, main={1: 156})
    d = v.d; M, C2 = 110, 300
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("req", "manual", 0, 1, None, w=180, text="Select a booking and\nrequest reschedule")
    v.put("ok", "decision", 1, 2, None, w=150, h=64, text="Reschedule\nallowed?")
    v.fin("rej1", 1, 2, 360, "RESCHEDULE_TOO_LATE\nor limit reached")
    v.put("slots", "data", 1, 3, None, w=190, text="Return free slots\non the same branch")
    v.put("pick", "manual", 0, 4, None, w=180, text="Pick new StartAt and\noptional barber")
    v.put("val", "process", 1, 5, None, w=210, text="Open DB transaction; re-check\nclosure, overlap, 1-slot")
    v.put("ok2", "decision", 1, 6, None, w=130, h=64, text="Slot\nfree?")
    v.fin("rej2", 1, 6, 360, "SLOT_UNAVAILABLE")
    v.put("upd", "process", 1, 7, None, w=230, text="Update StartAt/EndAt; RescheduleCount\n+1; keep Lounge pre-order")
    v.put("com", "process", 1, 8, None, w=200, text="Commit; broadcast\nReceptionBoardChanged")
    v.put("bd", "data", 2, 8, 95, w=160, text="Board refreshes")
    v.put("done", "data", 1, 9, None, w=180, text="Reschedule confirmed")
    v.put("end", "final", 0, 10, None, w=24, h=24)
    d.edge("e1", "start", "req"); d.edge("e2", "req", "ok", sp="r", dp="t")
    d.edge("e3", "ok", "slots", label="Yes"); d.edge("e4", "ok", "rej1", sp="r", dp="l", label="No")
    d.edge("e5", "slots", "pick", sp="l", dp="t"); d.edge("e6", "pick", "val", sp="r", dp="t")
    d.edge("e7", "val", "ok2"); d.edge("e8", "ok2", "upd", label="Yes"); d.edge("e9", "ok2", "rej2", sp="r", dp="l", label="No")
    d.edge("e10", "upd", "com"); d.edge("e11", "com", "bd", sp="r", dp="l"); d.edge("e12", "com", "done")
    d.edge("e13", "done", "end", sp="l", dp="t")
    return d
