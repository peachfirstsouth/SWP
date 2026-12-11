import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from ucpage import uc_page
def make():
    return uc_page("UC-BM-1", "Actor: Branch Manager (1/2)", [("g", [('UC-04', 'Sign In, Refresh Token & Sign Out'), ('UC-05', 'Reset Password via OTP'), ('UC-06', 'View & Update Personal Profile'), ('UC-39', 'View & Mark Notifications Read'), ('UC-14', 'Monitor Realtime Reception Board'), ('UC-15', 'Search Bookings & Customer History'), ('UC-21', 'Pause / Resume Branch Walk-In Intake'), ('UC-22', 'Record & Acknowledge Shift Note'), ('UC-25', 'Collect Booking Payment (Cash / PayOS)'), ('UC-26', 'Process Retail POS Checkout (Cash / PayOS)')])], actor="Branch Manager", secondaries=[("payos", "PayOS Payment Gateway", ["UC-25", "UC-26"])])
