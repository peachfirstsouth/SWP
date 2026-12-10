import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-04b", "", "", [("Staff / Branch Manager", 250), ("PBS System", 480), ("PayOS Gateway", 230)], rows=14, pitch=100, main={1: 140})
    d = v.d
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("qr", "manual", 0, 1, None, text="Select PAYOS;\nclick Create QR (PAY-01)")
    v.put("sn", "process", 1, 2, None, text="Reject 0 VND (PAYOS_ZERO_AMOUNT);\nsave PayosPendingOrders snapshot")
    v.put("ca", "process", 1, 3, None, text="Call PayOS (outside DB txn;\n15 s timeout)")
    v.put("lk", "process", 2, 4, None, text="Create VietQR\npayment link")
    v.put("ru", "data", 1, 5, None, text="Return QR URL")
    v.put("sc", "manual", 0, 6, None, text="Show QR; customer\nscans and pays")
    v.put("wh", "process", 2, 7, None, text="Send webhook\n(PAY-02)")
    v.put("vf", "process", 1, 8, None, text="Verify HMAC checksum;\ncheck idempotency")
    v.put("am", "decision", 1, 9, None, w=160, h=64, text="Amount equals\nsnapshot?")
    v.fin("ame", 1, 9, None, "409 PAYOS_\nAMOUNT_MISMATCH", cw=130, right=True, after="am")
    v.put("ap", "process", 1, 10, None, text="Apply snapshot amount;\nrun atomic settlement;\ndelete snapshot")
    v.put("bc", "process", 1, 11, None, text="Broadcast\nReceptionBoardChanged")
    v.put("dn", "data", 0, 12, None, text="Board shows\nCOMPLETED")
    v.put("end", "final", 0, 13, None, w=24, h=24)
    E = d.edge
    E("e1", "start", "qr"); E("e2", "qr", "sn", sp="r", dp="t"); E("e3", "sn", "ca")
    E("e4", "ca", "lk", sp="r", dp="t"); E("e5", "lk", "ru", sp="b", dp="r")
    E("e6", "ru", "sc", sp="l", dp="t"); E("e7", "sc", "wh", sp="r", dp="t")
    E("e8", "wh", "vf", sp="l", dp="t"); E("e9", "vf", "am")
    E("e10", "am", "ap", label="Yes"); E("e11", "am", "ame", sp="r", dp="l", label="No")
    E("e12", "ap", "bc"); E("e13", "bc", "dn", sp="l", dp="t"); E("e14", "dn", "end")
    return d
