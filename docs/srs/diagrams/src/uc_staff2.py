import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from ucpage import uc_page
def make():
    return uc_page("UC-Staff-2", "Actor: Staff (2/2)", [("g", [('UC-19', 'Update In-Chair Services & Lounge Pre-Order'), ('UC-20', 'Reschedule, Mark No-Show or Cancel by Shop'), ('UC-22', 'Record & Acknowledge Shift Note'), ('UC-25', 'Collect Booking Payment (Cash / PayOS)'), ('UC-26', 'Process Retail POS Checkout (Cash / PayOS)'), ('UC-27', 'View Payment Transactions & Retail Orders'), ('UC-28', 'View Branch Inventory & Low-Stock Alerts'), ('UC-49', 'Report Customer Violation for Admin Review'), ('UC-31', 'Register Weekly Shift Availability'), ('UC-34', 'Request, Respond to & Approve Shift Swaps'), ('UC-35', 'Submit & Withdraw Leave Requests'), ('UC-37', 'Draft, Edit, Submit & Delete Blog Posts')])], actor="Staff", secondaries=[("payos", "PayOS Payment Gateway", ["UC-25", "UC-26"])])
