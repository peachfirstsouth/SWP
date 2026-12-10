import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from ucpage import uc_page
def make():
    return uc_page("UC-BM-2", "Actor: Branch Manager (2/2)", [("g", [('UC-27', 'View Payment Transactions & Retail Orders'), ('UC-28', 'View Branch Inventory & Low-Stock Alerts'), ('UC-29', 'Record Stock-In, Adjustment & Transfer'), ('UC-49', 'Report Customer Violation for Admin Review'), ('UC-30', 'Create Weekly Roster & Headcount Requirements'), ('UC-32', 'Publish Official Weekly Work Schedules'), ('UC-33', 'Record Shift Attendance & BM Self-Attendance'), ('UC-34', 'Request, Respond to & Approve Shift Swaps'), ('UC-36', 'Review Leave Requests with Capacity Check'), ('UC-41', 'View Management Dashboard & 3-Anchor Reports')])], actor="Branch Manager")
