import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-06", "", "", [("Branch Manager / Admin", 250), ("Barber / Staff", 215), ("PBS System", 400)], rows=11, pitch=96, wscale=1.15)
    d = v.d; M = 110
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("mk", "manual", 0, 1, None, w=190, text="Create weekly roster:\nMonday, deadline, headcount")
    v.put("sv", "process", 2, 2, None, w=220, text="Save WeeklyRosters and\nRosterRequirements (HR-02)")
    v.put("reg", "manual", 1, 3, None, w=180, text="Submit or update\npreferred shifts (HR-03)")
    v.put("dl", "decision", 2, 4, None, w=150, h=64, text="Before\ndeadline?")
    v.fin("rej", 2, 4, 395, "REGISTRATION_\nDEADLINE_PASSED")
    v.put("sr", "process", 2, 5, None, w=210, text="Save ShiftRegistrations")
    v.put("rv", "manual", 0, 6, None, w=190, text="Review registrations vs\nrequirements (SCR-31)")
    v.put("pb", "manual", 0, 7, None, w=190, text="Check min shifts and lunch\nbreak; click PUBLISH")
    v.put("lk", "process", 2, 8, None, w=240, text="One DB txn: lock roster PUBLISHED;\nwrite WorkSchedules")
    v.put("nt", "process", 2, 9, None, w=210, text="Send schedule\nnotifications")
    v.put("rc", "data", 1, 9, None, w=170, text="Notification\nreceived")
    v.put("end", "final", 2, 10, None, w=24, h=24)
    d.edge("e1", "start", "mk"); d.edge("e2", "mk", "sv", sp="r", dp="t")
    d.edge("e3", "sv", "reg", sp="l", dp="t"); d.edge("e4", "reg", "dl", sp="r", dp="t")
    d.edge("e5", "dl", "sr", label="Yes"); d.edge("e6", "dl", "rej", sp="r", dp="l", label="No")
    d.edge("e7", "sr", "rv", sp="l", dp="t"); d.edge("e8", "rv", "pb"); d.edge("e9", "pb", "lk", sp="r", dp="t")
    d.edge("e10", "lk", "nt"); d.edge("e11", "nt", "rc", sp="l", dp="r"); d.edge("e12", "nt", "end")
    return d
