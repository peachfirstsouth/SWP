import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-05", "", "", [("Source Branch Manager", 210), ("Target Branch Manager / Admin", 220), ("PBS System", 380)], rows=10, pitch=96, wscale=1.15)
    d = v.d; M = 110
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("rev", "manual", 0, 1, None, w=180, text="Open Inventory (SCR-29);\nreview branch stock")
    v.put("show", "data", 2, 2, None, w=210, text="Show stock; flag items\nat or below threshold (5)")
    v.put("sub", "manual", 0, 3, None, w=190, text="Enter type, Note and\nReferenceCode; submit")
    v.put("tr", "decision", 2, 4, None, w=140, h=64, text="Type is\nTRANSFER?")
    v.put("tin", "manual", 1, 4, None, w=200, text="Target branch records\nTRANSFER_IN, same code")
    v.put("chk", "process", 2, 5, None, w=220, text="Other types: check stock\nstays at or above 0")
    v.put("upd", "process", 2, 6, None, w=240, text="One DB txn: update BranchInventories;\nappend InventoryTransactions")
    v.put("ret", "data", 2, 7, None, w=190, text="Return updated stock\nand ledger rows")
    v.put("aud", "manual", 0, 8, None, w=190, text="Audit history by\nReferenceCode (INV-02)")
    v.put("end", "final", 0, 9, None, w=24, h=24)
    d.edge("e1", "start", "rev"); d.edge("e2", "rev", "show", sp="r", dp="t")
    d.edge("e3", "show", "sub", sp="l", dp="t"); d.edge("e4", "sub", "tr", sp="r", dp="t")
    d.edge("e5", "tr", "tin", sp="l", dp="r", label="Yes"); d.edge("e6", "tr", "chk", label="No")
    d.edge("e7", "chk", "upd"); d.edge("e8", "tin", "upd", sp="b", dp="l")
    d.edge("e9", "upd", "ret"); d.edge("e10", "ret", "aud", sp="l", dp="t"); d.edge("e11", "aud", "end")
    return d
