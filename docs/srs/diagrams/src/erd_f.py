import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *
from erd import *

def make():
    d = Diagram("ERD-F", "Zone F", 1200, 720)
    ghost(d, "User", 480, 240, 240, "User")
    ent(d, "BlogPost", 30, 120, 280, "BlogPost", ["PK|PostId", "|Slug", "|Title", "|Status", "FK|AuthorUserId", "FK|ReviewedByUserId", "|PublishedAt"])
    ent(d, "Notification", 890, 120, 280, "Notification", ["PK|NotificationId", "FK|UserId", "|Type", "|Title", "|IsRead", "|CreatedAt"])
    ent(d, "PolicySetting", 460, 460, 280, "PolicySetting", ["PK|PolicyKey", "|PolicyValue", "|Description", "FK|UpdatedByUserId", "|UpdatedAt"])
    rel(d, "e1", "User", "BlogPost", "l", "r@260", "authoring / reviewing", "1", "0..N")
    rel(d, "e2", "User", "Notification", "r", "l@260", "receiving", "1", "0..N")
    rel(d, "e3", "User", "PolicySetting", "b", "t", "updating", "0..1", "0..N")
    return d
