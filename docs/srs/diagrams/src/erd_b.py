import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from erd import *

def make():
    d = Diagram("ERD-B", "Zone B", 1000, 1060)
    ent(d, "Category", 380, 40, 240, "Category", ["PK|CategoryId", "|Type", "|Name", "|DisplayOrder", "|IsActive"])
    ent(d, "Service", 60, 290, 260, "Service", ["PK|ServiceId", "FK|CategoryId", "|Name", "|DurationMinutes", "|Price", "|HasChemical", "|IsActive"])
    ent(d, "Product", 680, 290, 260, "Product", ["PK|ProductId", "FK|CategoryId", "|Sku", "|Name", "|UnitPrice", "|CostPrice", "|RequiresAge18", "|IsPreorderable"])
    ent(d, "BarberService", 60, 590, 260, "BarberService", ["PK|BarberId", "PK|ServiceId"])
    ghost(d, "Barber", 60, 760, 260, "Barber")
    ent(d, "CancelReason", 680, 590, 260, "CancelReason", ["PK|CancelReasonId", "|Code", "|Label", "|ApplicableTo", "|HasViolation"])
    ghost(d, "Booking", 680, 830, 260, "Booking")
    rel(d, "e1", "Category", "Service", "b:0.2", "t:0.5", "grouping", "1", "0..N")
    rel(d, "e2", "Category", "Product", "b:0.8", "t:0.5", "grouping", "1", "0..N")
    rel(d, "e3", "Service", "BarberService", "b", "t", "mapping", "1", "0..N")
    rel(d, "e4", "BarberService", "Barber", "b", "t", "qualifying for", "0..N", "1")
    rel(d, "e5", "CancelReason", "Booking", "b", "t", "explaining", "0..1", "0..N")
    return d
