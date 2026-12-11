import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "lib"))
from dg import *

def tree_page(id, W, groups, links=(), login_label=("SCR-09 · Login", "/login")):
    """groups: [(hub_id, hub_title, hub_route, [(id, title, route)])]; each hub has its children stacked in one column.
    links: [(src_child_id, dst_id, title, route, col)] extra screens to the right of a child."""
    pitch, h, y0 = 64, 50, 40
    d = Diagram(id, id, W, 400)
    d.node("hubdummy", "text", x=0, y=0, w=1, h=1, text="")
    row = 0; hubs = []
    for hub_id, ht, hr, kids in groups:
        r0 = row
        for kid_id, t, r in kids:
            d.node(kid_id, "screen", x=580, y=y0 + row * pitch, w=300, h=h, text=f"{t}\n{r}"); row += 1
        mid = y0 + ((r0 + row - 1) / 2) * pitch
        d.node(hub_id, "screen", x=270, y=mid, w=250, h=h, text=f"{ht}\n{hr}")
        d.nodes[hub_id].y = mid; hubs.append(hub_id)
        row += 1
    N = d.nodes
    lmid = (N[hubs[0]].cy + N[hubs[-1]].cy) / 2
    d.node("login", "screen", x=30, y=lmid - h / 2, w=190, h=h, text=f"{login_label[0]}\n{login_label[1]}")
    for hb in hubs:
        d.edge(f"l_{hb}", "login", hb, sp="r", dp="l", points=[(255, N["login"].cy), (255, N[hb].cy)])
    k = 0
    for hub_id, ht, hr, kids in groups:
        for kid_id, *_ in kids:
            d.edge(f"h_{kid_id}", hub_id, kid_id, sp="r", dp="l", points=[(550, N[hub_id].cy), (550, N[kid_id].cy)])
    for lk in links:
        src, dst, t, r, col = lk[:5]; dy = lk[5] if len(lk) > 5 else 0
        d.node(dst, "screen", x=col, y=N[src].y + dy * pitch, w=280, h=h, text=f"{t}\n{r}")
        if dy: d.edge(f"x_{dst}", src, dst, sp="b", dp="t")
        else: d.edge(f"x_{dst}", src, dst, sp="r", dp="l")
    d.h = int(y0 + row * pitch + 20); d.strict = False
    return d
