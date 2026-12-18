import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

# BF-11 (2026-12-17): Staff/BM báo cáo khách vi phạm -> Admin duyệt / từ chối. Hệ thống không tự khóa.
def make():
    v = VSwim("BF-11", "", "", [("Staff / Branch Manager", 250), ("PBS System", 540), ("Admin", 270)], rows=11, pitch=96, main={1: 160})
    d = v.d
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("op", "manual", 0, 1, None, w=220, text="Open Customers (SCR-21)\nor Booking Detail (SCR-20)")
    v.put("sb", "manual", 0, 2, None, w=220, text="Pick reason, describe the\nincident, submit (REC-08)")
    v.put("ck", "decision", 1, 3, None, w=190, h=70, text="Valid and no open\nreport by this user?")
    v.fin("er", 1, 3, 445, "VALIDATION_ERROR or\nREPORT_ALREADY_PENDING", cw=170)
    v.put("sv", "process", 1, 4, None, w=250, text="Save CustomerReports (PENDING);\nnotify every active Admin")
    v.put("rv", "manual", 2, 5, None, w=230, text="Open \"Staff reports\" tab\n(SCR-51, ADM-19) and review")
    v.put("dc", "decision", 2, 6, None, w=150, h=64, text="Decision?")
    v.put("ap", "process", 1, 7, None, w=250, text="Add Violation STAFF_REPORT;\noptional BlockedUntilAt (N days)")
    v.put("rj", "process", 1, 8, 420, w=150, text="Mark REJECTED\n(note required)")
    v.put("nt", "process", 1, 9, None, w=250, text="Notify reporter\n(CUSTOMER_REPORT_REVIEWED)")
    v.fin("end", 0, 10, None, "Reporter reads the\nresult in Notifications", cw=170)
    d.edge("e1", "start", "op"); d.edge("e2", "op", "sb"); d.edge("e3", "sb", "ck", sp="r", dp="t")
    d.edge("e4", "ck", "er", sp="r", dp="l", label="No"); d.edge("e5", "ck", "sv", label="Yes")
    d.edge("e6", "sv", "rv", sp="r", dp="t"); d.edge("e7", "rv", "dc")
    d.edge("e8", "dc", "ap", sp="l", dp="t", label="APPROVE"); d.edge("e9", "dc", "rj", sp="b", dp="r", label="REJECT")
    d.edge("e10", "ap", "nt"); d.edge("e11", "rj", "nt", sp="b", dp="r")
    d.edge("e12", "nt", "end", sp="l", dp="t")
    return d
