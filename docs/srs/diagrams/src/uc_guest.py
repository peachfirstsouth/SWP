import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from ucpage import uc_page
def make():
    ids = ["UC-01", "UC-02", "UC-10", "UC-11", "UC-12", "UC-03", "UC-05", "UC-08", "UC-07"]
    return uc_page("UC-Guest", "Actor: Guest", [("g", [('UC-01', 'Browse Public Catalog'), ('UC-02', 'Scan Face for AI Hair Style Suggestion'), ('UC-10', 'Look Up Guest Booking'), ('UC-11', 'View Bookings & Re-Book'), ('UC-12', 'Self-Cancel Booking'), ('UC-08', 'Book Online Appointment'), ('UC-07', 'Query Available Booking Slots'), ('UC-03', 'Register Customer Account'), ('UC-05', 'Reset Password via OTP')])], actor="Guest",
                   includes=[("UC-08", "UC-07")], gaps={"UC-08": 38},
                   secondaries=[("cf", "Cloudflare Turnstile", ["UC-03", "UC-08"]), ("otp", "OTP Delivery Gateway", ["UC-03", "UC-05"])])
