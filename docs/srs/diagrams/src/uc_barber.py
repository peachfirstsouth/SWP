import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from ucpage import uc_page
def make():
    return uc_page("UC-Barber", "Actor: Barber", [("g", [('UC-04', 'Sign In, Refresh Token & Sign Out'), ('UC-05', 'Reset Password via OTP'), ('UC-06', 'View & Update Personal Profile'), ('UC-39', 'View & Mark Notifications Read'), ('UC-23', 'View Barber Today Queue & Calendar'), ('UC-24', 'Write / Edit Private Technical BarberNote'), ('UC-31', 'Register Weekly Shift Availability'), ('UC-34', 'Request, Respond to & Approve Shift Swaps'), ('UC-35', 'Submit & Withdraw Leave Requests'), ('UC-37', 'Draft, Edit, Submit & Delete Blog Posts'), ('UC-40', 'View Barber Commissions & Leaderboard')])], actor="Barber")
