import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from swim import VSwim

def make():
    v = VSwim("BF-07", "", "", [("Branch Manager", 250), ("Admin (Read-Only)", 210), ("PBS System", 480)], rows=12, pitch=96, wscale=1.15, main={2: 177})
    d = v.d; M = 110
    v.put("start", "initial", 0, 0, None, w=22, h=22)
    v.put("op", "manual", 0, 1, None, w=190, text="Open /console/attendance\n(SCR-32)")
    v.put("ld", "data", 2, 2, None, w=250, text="Load today's WorkSchedules (HR-01)\nand manager records (HR-10)")
    v.put("tg", "manual", 0, 3, None, w=190, text="Toggle shift attendance\n(HR-09, present true/false)")
    v.put("pr", "decision", 2, 4, None, w=140, h=64, text="present?")
    v.put("at", "process", 2, 5, None, w=190, text="Write AttendedAt = now;\nAttendedByUserId = BM")
    v.put("cl", "process", 2, 5, 370, w=170, text="Clear AttendedAt and\nAttendedByUserId")
    v.put("lk", "process", 2, 6, None, w=240, text="Attended shifts locked against\nswaps (SHIFT_ATTENDED)")
    v.put("me", "manual", 0, 7, None, w=190, text="Record own attendance\n(HR-11)")
    v.put("up", "process", 2, 8, None, w=240, text="Upsert or remove today's\nManagerAttendances row")
    v.put("ad", "manual", 1, 9, None, w=190, text="Admin views attendance\nread-only (HR-01, HR-10)")
    v.put("wr", "manual", 1, 10, None, w=190, text="Admin tries to write\n(HR-09 / HR-11)")
    v.put("fb", "process", 2, 10, None, w=200, text="Reject: 403 FORBIDDEN")
    v.put("end", "final", 2, 11, None, w=24, h=24)
    d.edge("e1", "start", "op"); d.edge("e2", "op", "ld", sp="r", dp="t")
    d.edge("e3", "ld", "tg", sp="l", dp="t"); d.edge("e4", "tg", "pr", sp="r", dp="t")
    d.edge("e5", "pr", "at", label="Yes"); d.edge("e6", "pr", "cl", sp="r", dp="t", label="No")
    d.edge("e7", "at", "lk"); d.edge("e8", "cl", "lk", sp="b", dp="r")
    d.edge("e9", "lk", "me", sp="l", dp="t"); d.edge("e10", "me", "up", sp="r", dp="t")
    d.edge("e11", "up", "ad", sp="l", dp="t"); d.edge("e12", "ad", "wr")
    d.edge("e13", "wr", "fb", sp="r", dp="l"); d.edge("e14", "fb", "end")
    return d
