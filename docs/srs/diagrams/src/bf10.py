import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-10", "", "", [("Admin", 240), ("PBS System / MinuteCronWorker", 450)], rows=13, pitch=96, wscale=1.15, main={1: 137})
    d = v.d; M = 120
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("rv", "manual", 0, 1, None, w=210, text="Review 90-day violations\n(SCR-51)")
    v.put("ch", "manual", 0, 2, None, w=210, text="Choose EXCUSE (note) or\nSET_BLOCK (reason)")
    v.put("ac", "decision", 1, 3, None, w=150, h=64, text="Action?")
    v.put("ex", "process", 1, 4, None, w=230, text="Mark IsExcused; recount 90 days;\nclear block if count < 2")
    v.put("bl", "process", 1, 4, 385, w=170, text="Set or clear\nBlockedUntilAt")
    v.put("jb", "process", 1, 5, None, w=240, text="JOB-01 every 60 s clears\nexpired BlockedUntilAt")
    v.put("cl", "manual", 0, 7, None, w=220, text="Create branch or chain\nclosure range (SCR-44)")
    v.put("ck", "decision", 1, 8, None, w=170, h=64, text="Open bookings\nor overlap?")
    v.fin("rj", 1, 8, 385, "CLOSURE_HAS_OPEN_BOOKINGS\nor CLOSURE_ALREADY_EXISTS", cw=210)
    v.put("sv", "process", 1, 9, None, w=240, text="Save BranchClosures;\nevict CAT-01 cache")
    v.put("bk", "data", 1, 10, None, w=230, text="/book disables the\nclosed dates")
    v.put("end", "final", 0, 11, None, w=24, h=24)
    d.edge("e1", "start", "rv"); d.edge("e2", "rv", "ch"); d.edge("e3", "ch", "ac", sp="r", dp="t")
    d.edge("e4", "ac", "ex", label="EXCUSE"); d.edge("e5", "ac", "bl", sp="r", dp="t", label="SET_BLOCK")
    d.edge("e6", "ex", "jb"); d.edge("e7", "bl", "jb", sp="b", dp="r")
    d.edge("e8", "jb", "cl", sp="l", dp="t"); d.edge("e9", "cl", "ck", sp="r", dp="t")
    d.edge("e10", "ck", "sv", label="No"); d.edge("e11", "ck", "rj", sp="r", dp="l", label="Yes")
    d.edge("e12", "sv", "bk"); d.edge("e13", "bk", "end", sp="l", dp="t")
    return d
