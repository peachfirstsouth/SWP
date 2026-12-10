from sf_tree import *
def make():
    return tree_page("SF-2", 1260, [
        ("hub17", "SCR-17 · Reception Live Board", "/console/reception", [
            ("s18", "SCR-18 · Shift Notes", "/console/handover"), ("s19", "SCR-19 · Console Bookings List", "/console/bookings"),
            ("s21", "SCR-21 · Customers Directory", "/console/customers"), ("s12", "SCR-12 · Phone Booking Wizard", "/book"),
            ("s26", "SCR-26 · Retail POS Checkout", "/console/pos"), ("s29", "SCR-29 · Branch Inventory & Ledger", "/console/inventory"),
            ("s37", "SCR-37 · Notifications Center", "/console/notifications"), ("s38", "SCR-38 · Console Profile", "/console/profile")]),
        ("hub22", "SCR-22 · Barber Today Queue", "/console/barber/today", [
            ("s23", "SCR-23 · Barber Schedule Calendar", "/console/barber/calendar"), ("s24", "SCR-24 · Barber Commissions", "/console/barber/commissions"),
            ("s25", "SCR-25 · Barber Leaderboard", "/console/leaderboard"), ("s20b", "SCR-20 · Console Booking Detail", "/console/bookings/:id")])],
        links=[("s19", "s20", "SCR-20 · Console Booking Detail", "/console/bookings/:id", 940),
               ("s26", "s27", "SCR-27 · Retail Orders History", "/console/orders", 940),
               ("s27", "s28", "SCR-28 · Payments & VietQR", "/console/payments", 940, 1)])
