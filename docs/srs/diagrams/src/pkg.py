import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *

def make():
    W, IND, PW, GAP = 900, 44, 190, 10
    d = Diagram("PKG-1", "Package Diagram", W, 1400)
    d.node("banner", "banner", x=0, y=0, w=W, h=52, text="PHANTOM BARBER SHOP  ·  PACKAGE DIAGRAM\nFront-end (pbs-fe) and Back-end (pbs-be)")
    cur = {"y": 90}
    def pk(id, x, text, root=False):
        h = 56 if "\n" in text else 40
        n = d.node(id, "package", x=x, y=cur["y"], w=PW, h=h, text=text, root=root)
        cur["y"] += h + GAP
        return n
    def body_cy(n): return n.y + 14 + (n.h - 14) / 2
    def link(par, ch):
        sx = par.x + 18
        d.edge(f"t_{par.id}_{ch.id}", par.id, ch.id, sp=f"b@{sx}", dp=f"l@{body_cy(ch)}", points=[(sx, body_cy(ch))])
    def tree(par, kids, x):
        for kid in kids:
            node, sub = kid if isinstance(kid, tuple) else (kid, [])
            link(par, node); tree(node, sub, x + IND)
    # --- front-end
    fx = 30
    fe = pk("fe", fx, "pbs-fe\nReact 19 + TypeScript", root=True)
    src = pk("src", fx + IND, "src\nrouter.tsx · main.tsx")
    fe_kids = [pk("api", fx + 2 * IND, "api\n11 API modules"), pk("cmp", fx + 2 * IND, "components\nroute guards, paging"),
               pk("feat", fx + 2 * IND, "features\n23 screen folders"), pk("hooks", fx + 2 * IND, "hooks\nauth + SignalR hooks"),
               pk("lay", fx + 2 * IND, "layouts\n3 shell layouts"), pk("sty", fx + 2 * IND, "styles\nreset · design tokens"),
               pk("typ", fx + 2 * IND, "types\n8 DTO type files")]
    pub = pk("pub", fx + IND, "public\nimages · mediapipe")
    link(fe, src); link(fe, pub)
    for k in fe_kids: link(src, k)
    # --- back-end
    cur["y"] = 90; bx = 520
    be = pk("be", bx, "pbs-be\nASP.NET Core 8 + EF Core", root=True)
    api_ = pk("pa", bx + IND, "Pbs.Api\nmodular monolith")
    feats = pk("ft", bx + 2 * IND, "Features\n13 feature slices")
    names = ["Admin", "Auth", "Blog", "Bookings", "Inventory", "Leaves", "Notifications", "Payments", "PublicCatalog", "Reception", "Reports", "Rosters", "Uploads"]
    mods = [pk(f"m_{n}", bx + 3 * IND, n) for n in names]
    com = pk("com", bx + 2 * IND, "Common\nshared helpers")
    dat = pk("dat", bx + 2 * IND, "Data\nAppDbContext, Entities")
    hub = pk("hub", bx + 2 * IND, "Hubs\nReceptionHub (SignalR)")
    job = pk("job", bx + 2 * IND, "Jobs\nMinuteCronWorker")
    tst = pk("tst", bx + IND, "Pbs.Tests\nunit + SQL tests")
    sql = pk("sql", bx + IND, "sql\nDB scripts (31 tables)")
    link(be, api_); link(be, tst); link(be, sql)
    for k in (feats, com, dat, hub, job): link(api_, k)
    for k in mods: link(feats, k)
    d.edge("http", "api", "be", sp="r", dp="l", label="HTTPS · SignalR", ch=470, lseg=0)
    d.h = int(cur["y"] + 40)
    return d
