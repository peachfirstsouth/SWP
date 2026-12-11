import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from ucpage import uc_page
def make():
    return uc_page("UC-Staff-1", "Actor: Staff (1/2)", [("g", [('UC-04', 'Sign In, Refresh Token & Sign Out'), ('UC-05', 'Reset Password via OTP'), ('UC-06', 'View & Update Personal Profile'), ('UC-39', 'View & Mark Notifications Read'), ('UC-07', 'Query Available Booking Slots'), ('UC-09', 'Create Phone Booking on Behalf of Caller'), ('UC-14', 'Monitor Realtime Reception Board'), ('UC-15', 'Search Bookings & Customer History'), ('UC-16', 'Approve or Reject Pending Booking'), ('UC-17', 'Create Walk-In Booking'), ('UC-18', 'Check-In, Assign Barber & Start Service')])], actor="Staff")
