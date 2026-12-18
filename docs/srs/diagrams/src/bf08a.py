import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-08a", "", "", [("Requester", 240), ("Target Peer", 240), ("Branch Manager / Admin", 240), ("PBS System", 480)], rows=12, pitch=100, main={3: 165})
    d = v.d
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("pr", "manual", 0, 1, None, text="Propose a swap of two\nunattended shifts (HR-07)")
    v.put("sm", "decision", 3, 2, None, w=160, h=64, text="Same branch and\nsame role?")
    v.fin("sme", 3, 2, None, "Rejected", right=True, after="sm")
    v.put("cr", "process", 3, 3, None, text="Create swap: PENDING_PEER;\nnotify peer")
    v.put("pa", "decision", 1, 4, None, w=150, h=64, text="Peer\naccepts?")
    v.put("pj", "process", 3, 4, None, text="PEER_REJECT:\nstatus REJECTED")
    v.fin("pje", 3, 4, None, after="pj", right=True)
    v.put("pm", "process", 3, 5, None, text="PEER_ACCEPT: status\nPENDING_MANAGER")
    v.put("ma", "decision", 2, 6, None, w=150, h=64, text="Manager\napproves?")
    v.put("mj", "process", 3, 6, None, text="MANAGER_REJECT:\nstatus REJECTED")
    v.fin("mje", 3, 6, None, after="mj", right=True)
    v.put("ck", "process", 3, 7, None, text="One txn: no overlap, lunch break\nkept, not attended, no open bookings")
    v.put("ok", "decision", 3, 8, None, w=150, h=64, text="All checks\npass?")
    v.fin("oke", 3, 8, None, "SHIFT_ATTENDED or\nSWAP_BARBER_HAS_\nASSIGNED_BOOKINGS", cw=135, right=True, after="ok")
    v.put("sw", "process", 3, 9, None, text="Swap WorkSchedules.UserId;\nnotify both users")
    v.put("dn", "data", 0, 10, None, text="Swap approved;\nschedules updated")
    v.put("end", "final", 0, 11, None, w=24, h=24)
    E = d.edge
    E("e1", "start", "pr"); E("e2", "pr", "sm", sp="r", dp="t")
    E("e3", "sm", "cr", label="Yes"); E("e4", "sm", "sme", sp="r", dp="l", label="No")
    E("e5", "cr", "pa", sp="l", dp="t")
    E("e6", "pa", "pj", sp="r", dp="l", label="No"); E("e7", "pj", "pje", sp="r", dp="l")
    E("e8", "pa", "pm", sp="b", dp="l", label="Yes")
    E("e9", "pm", "ma", sp="b", dp="t")
    E("e10", "ma", "mj", sp="r", dp="l", label="No"); E("e11", "mj", "mje", sp="r", dp="l")
    E("e12", "ma", "ck", sp="b", dp="l", label="Yes")
    E("e13", "ck", "ok"); E("e14", "ok", "sw", label="Yes"); E("e15", "ok", "oke", sp="r", dp="l", label="No")
    E("e16", "sw", "dn", sp="l", dp="t"); E("e17", "dn", "end")
    return d
