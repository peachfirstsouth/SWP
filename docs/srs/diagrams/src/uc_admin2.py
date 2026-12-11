import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from ucpage import uc_page
def make():
    return uc_page("UC-Admin-2", "Actor: Admin  (2/2 - HR, Content & Chain Administration)", [
        ("HR & Attendance", [("UC-30", "Create Weekly Roster & Headcount Requirements"), ("UC-32", "Publish Official Weekly Work Schedules"), ("UC-33", "Staff & BM Shift Attendance (view-only)"), ("UC-36", "Review Leave Requests with Capacity Check")]),
        ("Content & Reports", [("UC-37", "Draft, Edit, Submit & Delete Blog Posts"), ("UC-38", "Approve or Reject Submitted Blog Posts"), ("UC-41", "View Management Dashboard & 3-Anchor Reports")]),
        ("Chain Administration", [("UC-42", "Manage Branches & Branch Closures"), ("UC-43", "Manage Categories, Services & Products Catalog"), ("UC-44", "Manage Shift Templates"), ("UC-45", "Manage Team Accounts & Barber Skills"), ("UC-46", "Manage Cancel Reasons"), ("UC-47", "Configure 21 System Policy Settings"), ("UC-48", "Review Violations, Excuse Offenses & Manual Block"), ("UC-50", "Review Staff Violation Reports")])])
