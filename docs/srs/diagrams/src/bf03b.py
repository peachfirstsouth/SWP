import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-03b", "", "", [("Staff", 270), ("Barber", 260), ("Branch Manager", 220), ("PBS System", 440)], rows=16, pitch=96, main={3: 135})
    d = v.d
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("wi", "manual", 0, 1, None, text="Create WALK_IN\nbooking (REC-04)")
    v.put("pz", "decision", 3, 2, None, w=150, h=64, text="Walk-ins\npaused today?")
    v.fin("pze", 3, 2, None, "Rejected", right=True, after="pz")
    v.put("in", "process", 3, 3, None, text="Insert booking: CHECKED_IN, or\nIN_PROGRESS if barber set")
    v.put("as", "manual", 0, 4, None, text="Assign barber or accept\nearly pull-up (REC-05)")
    v.put("nb", "process", 3, 5, None, text="Notify barber via HUB-01\nand Notifications")
    v.put("sr", "manual", 0, 6, None, text="Click START\n(CHECKED_IN to IN_PROGRESS)")
    v.put("ip", "process", 3, 7, None, text="Require BarberId;\nstatus = IN_PROGRESS")
    v.put("up", "manual", 0, 8, None, text="Update services, pre-order;\nmark Lounge served")
    v.put("vn", "manual", 1, 9, None, text="View last BarberNotes and\nallergy warning (SCR-20/22)")
    v.put("sn", "manual", 1, 10, None, text="Save BarberNote\n(500 characters max)")
    v.put("sb", "process", 3, 11, None, text="Store BarberNote (during\nIN_PROGRESS or within 24 h)")
    v.put("ho", "manual", 2, 12, None, text="Outgoing user saves\nHandoverNote (SCR-18)")
    v.put("hs", "data", 3, 13, None, text="HandoverNote stored")
    v.put("ak", "manual", 0, 14, None, text="Incoming user (different)\nacknowledges (ACK_HANDOVER)")
    v.put("end", "final", 0, 15, None, w=24, h=24)
    E = d.edge
    E("e1", "start", "wi"); E("e2", "wi", "pz", sp="r", dp="t")
    E("e3", "pz", "in", label="No"); E("e4", "pz", "pze", sp="r", dp="l", label="Yes")
    E("e5", "in", "as", sp="l", dp="t"); E("e6", "as", "nb", sp="r", dp="t")
    E("e7", "nb", "sr", sp="l", dp="t"); E("e8", "sr", "ip", sp="r", dp="t")
    E("e9", "ip", "up", sp="l", dp="t"); E("e10", "up", "vn", sp="r", dp="t")
    E("e11", "vn", "sn"); E("e12", "sn", "sb", sp="r", dp="t")
    E("e13", "sb", "ho", sp="l", dp="t"); E("e14", "ho", "hs", sp="r", dp="t")
    E("e15", "hs", "ak", sp="l", dp="t"); E("e16", "ak", "end")
    return d
