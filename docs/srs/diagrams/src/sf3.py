from sf_tree import *
def make():
    return tree_page("SF-3", 1260, [
        ("hub39", "SCR-39 · Management Dashboard", "/console/dashboard", [
            ("s40", "SCR-40 · Cashflow Report", "/console/reports/cashflow"), ("s41", "SCR-41 · Revenue & COGS Report", "/console/reports/revenue"),
            ("s42", "SCR-42 · Barber Productivity Report", "/console/reports/productivity"), ("s30", "SCR-30 · My Shifts & Shift Swap", "/console/my-shifts"),
            ("s31", "SCR-31 · Weekly Roster Management", "/console/rosters"), ("s32", "SCR-32 · Daily & Manager Attendance", "/console/attendance"),
            ("s33", "SCR-33 · My Leave Requests", "/console/my-leaves"), ("s34", "SCR-34 · Leave Request Approval", "/console/leaves"),
            ("s35", "SCR-35 · Blog Editor & My Posts", "/console/blog/write"), ("s36", "SCR-36 · Blog Approval Queue", "/console/blog/approval")]),
        ("hub43", "SCR-43 · Admin System Policies", "/console/admin/policies", [
            ("s44", "SCR-44 · Admin Branches & Closures", "/console/admin/branches"), ("s45", "SCR-45 · Admin Categories", "/console/admin/categories"),
            ("s46", "SCR-46 · Admin Services Catalog", "/console/admin/catalog"), ("s47", "SCR-47 · Admin Products Catalog", "/console/admin/products"),
            ("s48", "SCR-48 · Admin Team & Barber Skills", "/console/admin/team"), ("s49", "SCR-49 · Admin Shifts", "/console/admin/shifts"),
            ("s50", "SCR-50 · Admin Cancel Reasons", "/console/admin/cancel-reasons"), ("s51", "SCR-51 · Admin Violations & Blocks", "/console/admin/violations")])])
