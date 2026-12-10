import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-04a", "", "", [("Staff / Branch Manager", 270), ("PBS System", 620)], rows=9, pitch=100, main={1: 175})
    d = v.d
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("sel", "manual", 0, 1, None, text="Select CASH or PAYOS\n(PAY-01)")
    v.put("cap", "decision", 1, 2, None, w=170, h=64, text="Discount\n> 0?")
    v.fin("dd", 1, 2, None, "400 DISCOUNT_DISABLED\n(vouchers turned off)", cw=170, right=True, after="cap")
    v.put("me", "decision", 1, 3, None, w=150, h=64, text="Method =\nCASH?")
    v.put("po", "process", 1, 3, 475, text="PAYOS: continue in\nBF-04b")
    v.put("pu", "decision", 1, 4, None, w=150, h=64, text="Purpose?")
    v.put("bk", "process", 1, 5, None, w=310, h=76, text="BOOKING: insert Payments; status COMPLETED;\ncommission snapshot; close Lounge order;\ndeduct stock under UPDLOCK")
    v.put("pt", "process", 1, 5, 475, w=235, h=76, text="POS: deduct BranchInventories;\ninsert Orders, Payments")
    v.put("cm", "process", 1, 6, None, text="Commit; broadcast\nReceptionBoardChanged")
    v.put("rc", "data", 0, 7, None, text="Receipt shown;\nbooking COMPLETED")
    v.put("end", "final", 0, 8, None, w=24, h=24)
    E = d.edge
    E("e1", "start", "sel"); E("e2", "sel", "cap", sp="r", dp="t")
    E("e3", "cap", "dd", sp="r", dp="l", label="Yes"); E("e4", "cap", "me", label="No")
    E("e6", "me", "po", sp="r", dp="l", label="No"); E("e7", "me", "pu", label="Yes")
    E("e8", "pu", "bk", label="BOOKING"); E("e9", "pu", "pt", sp="r", dp="t", label="POS")
    E("e10", "bk", "cm"); E("e11", "pt", "cm", sp="b", dp="r")
    E("e12", "cm", "rc", sp="l", dp="t"); E("e13", "rc", "end")
    return d
