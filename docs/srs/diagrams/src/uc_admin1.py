import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from ucpage import uc_page
def make():
    return uc_page("UC-Admin-1", "Actor: Admin  (1/2 - Account, Reception & Operations)", [
        ("Account & Notifications", [("UC-04", "Sign In, Refresh Token & Sign Out"), ("UC-05", "Reset Password via OTP"), ("UC-06", "View & Update Personal Profile"), ("UC-39", "View & Mark Notifications Read")]),
        ("Reception Oversight", [("UC-14", "Monitor Realtime Reception Board"), ("UC-15", "Search Bookings & Customer History"), ("UC-16", "Approve or Reject Pending Booking"), ("UC-20", "Reschedule, Mark No-Show or Cancel by Shop"), ("UC-21", "Pause / Resume Branch Walk-In Intake")]),
        ("Payments & Inventory", [("UC-27", "View Payment Transactions & Retail Orders"), ("UC-28", "View Branch Inventory & Low-Stock Alerts"), ("UC-29", "Record Stock-In, Adjustment & Inter-Branch Transfer")])])
