import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-08b", "", "", [("Requester", 240), ("Branch Manager / Admin", 240), ("PBS System", 500)], rows=11, pitch=100, main={2: 135})
    d = v.d
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("sb", "manual", 0, 1, None, text="Submit leave request\n(HR-05)")
    v.put("ov", "decision", 2, 2, None, w=170, h=64, text="Dates overlap\nexisting leave?")
    v.fin("ove", 2, 2, None, "LEAVE_DATE_OVERLAP", cw=130, right=True, after="ov")
    v.put("sv", "process", 2, 3, None, text="Save request:\nstatus PENDING")
    v.put("rv", "manual", 1, 4, None, text="Review on SCR-34\n(HR-06, REVIEW)")
    v.put("ap", "decision", 1, 5, None, w=150, h=64, text="Approve?")
    v.put("rj", "process", 2, 5, None, text="Status REJECTED;\nnotify employee")
    v.fin("rje", 2, 5, None, after="rj", right=True)
    v.put("ob", "decision", 2, 6, None, w=180, h=64, text="Open bookings\non leave dates?")
    v.fin("obe", 2, 6, None, "LEAVE_BARBER_HAS_\nASSIGNED_BOOKINGS", cw=135, right=True, after="ob")
    v.put("cp", "decision", 2, 7, None, w=180, h=64, text="Remaining barbers\ncover capacity?")
    v.fin("cpe", 2, 7, None, "LEAVE_CAPACITY_\nCONFLICT", cw=135, right=True, after="cp")
    v.put("ok", "process", 2, 8, None, text="Remove affected WorkSchedules;\nstatus APPROVED; notify")
    v.put("dn", "data", 0, 9, None, text="Leave approved\nnotification")
    v.put("end", "final", 0, 10, None, w=24, h=24)
    E = d.edge
    E("e1", "start", "sb"); E("e2", "sb", "ov", sp="r", dp="t")
    E("e3", "ov", "sv", label="No"); E("e4", "ov", "ove", sp="r", dp="l", label="Yes")
    E("e5", "sv", "rv", sp="l", dp="t"); E("e6", "rv", "ap")
    E("e7", "ap", "rj", sp="r", dp="l", label="No"); E("e8", "rj", "rje", sp="r", dp="l")
    E("e9", "ap", "ob", sp="b", dp="l", label="Yes")
    E("e10", "ob", "cp", label="No"); E("e11", "ob", "obe", sp="r", dp="l", label="Yes")
    E("e12", "cp", "ok", label="Yes"); E("e13", "cp", "cpe", sp="r", dp="l", label="No")
    E("e14", "ok", "dn", sp="l", dp="t"); E("e15", "dn", "end")
    return d
