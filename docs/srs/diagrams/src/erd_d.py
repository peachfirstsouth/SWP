import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from erd import *

def make():
    d = Diagram("ERD-D", "Zone D", 1180, 1120)
    ghost(d, "Booking", 40, 40, 260, "Booking"); ghost(d, "Branch", 860, 40, 240, "Branch")
    ent(d, "Order", 40, 200, 260, "Order", ["PK|OrderId", "|OrderCode", "FK|BranchId", "FK|BookingId", "|Status", "|FinalAmount"])
    ent(d, "Payment", 440, 200, 280, "Payment", ["PK|PaymentId", "FK|BookingId", "FK|OrderId", "|Purpose", "|Method", "|Status", "|Amount", "|PayosOrderCode"])
    ent(d, "OrderItem", 40, 470, 260, "OrderItem", ["PK|OrderItemId", "FK|OrderId", "FK|ProductId", "|Quantity", "|UnitPrice", "|UnitCost"])
    ghost(d, "Product", 440, 540, 280, "Product")
    ent(d, "BranchInventory", 860, 330, 260, "BranchInventory", ["PK|BranchId", "PK|ProductId", "|StockQuantity"])
    ent(d, "InventoryTransaction", 860, 640, 260, "InventoryTransaction", ["PK|TransactionId", "FK|BranchId", "FK|ProductId", "|Type", "|QuantityDelta", "|ReferenceCode"])
    ent(d, "PayosPendingOrder", 40, 800, 260, "PayosPendingOrder", ["PK|OrderCode", "|Purpose", "|BranchId", "|PayloadJson", "|ExpiresAt"])
    rel(d, "e1", "Booking", "Order", "b", "t", "attaching", "0..1", "0..N")
    rel(d, "e2", "Booking", "Payment", "r@60", "t:0.3", "paid by", "0..1", "0..N")
    rel(d, "e3", "Order", "Payment", "r@320", "l@320", "paid by", "0..1", "0..N")
    rel(d, "e4", "Order", "OrderItem", "b", "t", "containing", "1", "1..N")
    rel(d, "e5", "OrderItem", "Product", "r@560", "l@560", "sold in", "0..N", "1")
    rel(d, "e6", "Branch", "BranchInventory", "b", "t", "holding", "1", "0..N")
    rel(d, "e7", "Product", "BranchInventory", "r@560", "l@460", "tracked in", "1", "0..N")
    rel(d, "e8", "Product", "InventoryTransaction", "b", "l@740", "recorded in", "1", "0..N")
    return d
