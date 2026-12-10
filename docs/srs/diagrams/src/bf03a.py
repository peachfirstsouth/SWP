import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-03a", "", "", [("Staff", 560), ("PBS System / MinuteCronWorker", 430)], rows=10, pitch=96, main={0: 140})
    d = v.d
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("op", "manual", 0, 1, None, text="Open Reception Board\n(SCR-17)")
    v.put("bd", "data", 1, 2, None, text="Board shows bookings, traffic light\nand pendingConflicts[]")
    v.put("j2", "process", 1, 3, None, text="JOB-02: red alert if\nPENDING > 30 min")
    v.put("cf", "decision", 0, 4, None, w=150, h=64, text="Confirm?")
    v.put("rj", "process", 1, 4, None, text="REJECT: CANCELLED, no violation;\ncancel Lounge pre-order")
    v.fin("rje", 1, 4, 395)
    v.put("ok", "process", 1, 5, None, text="CONFIRM: re-check 1-slot barber\navailability; status CONFIRMED")
    v.put("lt", "decision", 0, 6, None, w=170, h=64, text="Late beyond\ngrace period?")
    v.put("ch", "manual", 0, 6, 430, text="Choose RESCHEDULE_BY_SHOP,\nCANCEL_BY_SHOP or NO_SHOW")
    v.put("ci", "manual", 0, 7, None, text="CHECK_IN (REC-05)")
    v.put("ap", "process", 1, 7, None, text="Apply action; NO_SHOW logs violation;\ncancel Lounge pre-order")
    v.fin("ape", 1, 7, 395)
    v.put("st", "process", 1, 8, None, text="CONFIRMED to CHECKED_IN;\nbroadcast ReceptionBoardChanged")
    v.put("end", "final", 1, 9, None, w=24, h=24)
    d.edge("e1", "start", "op"); d.edge("e2", "op", "bd", sp="r", dp="t"); d.edge("e3", "bd", "j2")
    d.edge("e4", "j2", "cf", sp="l", dp="t")
    d.edge("e5", "cf", "rj", sp="r", dp="l", label="No"); d.edge("e6", "rj", "rje", sp="r", dp="l")
    d.edge("e7", "cf", "ok", sp="b", dp="l", label="Yes")
    d.edge("e8", "ok", "lt", sp="b", dp="t")
    d.edge("e9", "lt", "ch", sp="r", dp="l", label="Yes"); d.edge("e10", "lt", "ci", label="No")
    d.edge("e11", "ch", "ap", sp="b", dp="l"); d.edge("e12", "ap", "ape", sp="r", dp="l")
    d.edge("e13", "ci", "st", sp="b", dp="l"); d.edge("e14", "st", "end")
    return d
