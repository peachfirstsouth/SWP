import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-09", "", "", [("Author (Barber / Staff / Admin)", 230), ("Admin (Moderator)", 220), ("PBS System", 450)], rows=10, pitch=96, wscale=1.15, main={2: 160})
    d = v.d; M = 110
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("up", "manual", 0, 1, None, w=200, text="Upload optional cover image\n(CNT-05)")
    v.put("vi", "process", 2, 2, None, w=230, text="Validate type and size (5 MB);\nsave file, return URL")
    v.put("sv", "manual", 0, 3, None, w=200, text="Save as DRAFT or submit\nas PENDING (CNT-02)")
    v.put("st", "decision", 2, 4, None, w=150, h=64, text="Submitted as\nPENDING?")
    v.fin("dr", 2, 4, 320, "Stays DRAFT")
    v.put("rv", "manual", 1, 5, None, w=200, text="Review on SCR-36\n(CNT-03, REVIEW)")
    v.put("ap", "decision", 1, 6, None, w=140, h=64, text="Approve?")
    v.put("pub", "process", 2, 6, None, w=240, text="Status = PUBLISHED; PublishedAt = now;\nevict CAT-05 / CAT-06 cache")
    v.fin("pe", 2, 6, 445, "Public on /blog")
    v.put("rr", "manual", 1, 7, None, w=190, text="Enter RejectReason\n(required)")
    v.put("rj", "process", 2, 7, None, w=230, text="Status = REJECTED;\nnotify the author")
    v.put("rs", "manual", 0, 8, None, w=200, text="Revise and resubmit\n(CNT-03, UPDATE)")
    v.put("end", "final", 0, 9, None, w=24, h=24)
    d.edge("e1", "start", "up"); d.edge("e2", "up", "vi", sp="r", dp="t")
    d.edge("e3", "vi", "sv", sp="l", dp="t"); d.edge("e4", "sv", "st", sp="r", dp="t")
    d.edge("e5", "st", "rv", sp="b", dp="r", label="Yes"); d.edge("e6", "st", "dr", sp="r", dp="l", label="No")
    d.edge("e7", "rv", "ap"); d.edge("e8", "ap", "pub", sp="r", dp="l", label="Yes")
    d.edge("e9", "pub", "pe", sp="r", dp="l"); d.edge("e10", "ap", "rr", label="No")
    d.edge("e11", "rr", "rj", sp="r", dp="l"); d.edge("e12", "rj", "rs", sp="b", dp="r")
    d.edge("e13", "rs", "end")
    return d
