from dg import *

def uc_page(id, title, groups, actor="Admin", includes=(), secondaries=(), gaps=None):
    """Flat use-case page (no group frames, no title banner).
    includes: [(src, dst)] where dst sits directly below src (vertical dashed «include»).
    secondaries: [(node_id, label, [uids])] actors drawn right of the system box.
    gaps: {uid: extra px below that use case} (room for include labels)."""
    gaps = gaps or {}
    sec = bool(secondaries)
    W = 1000 if sec else 720
    pitch, eh = 66, 54
    d = Diagram(id, title, W, 400)
    d.node("banner", "banner", x=0, y=0, w=W, h=52, text=title)
    ucs = []; y = 100
    for gt, items in groups:
        for uid, name in items:
            ucs.append((uid, name, y + pitch / 2)); y += pitch + gaps.get(uid, 0)
    bottom = y + 16
    d.node("sys", "sysbox", x=210, y=64, w=480, h=bottom - 64, text="Phantom Barber Shop (PBS)")
    mid = (ucs[0][2] + ucs[-1][2]) / 2
    d.node("actor", "actor", x=50, y=mid - 60, w=60, h=62, text=actor)
    pos = {}
    for uid, name, cy in ucs:
        d.node(uid, "usecase", cx=450, cy=cy, w=360, h=eh, text=f"{uid}  {name}"); pos[uid] = cy
    for uid, name, cy in ucs:
        d.edge(f"a_{uid}", "actor", uid, sp="r@%d" % mid, dp="l", points=[], arrow="none")
    for s, t in includes:
        e = d.edge(f"i_{s}_{t}", s, t, sp="b", dp="t", dashed=True, label="«include»", lt=0.5)
        e.open_arrow = True
    if secondaries:
        for k, (sid, label, uids) in enumerate(secondaries):
            cy = sum(pos[u] for u in uids) / len(uids)
            d.node(sid, "actor", x=830, y=cy - 31, w=62, h=62, text=label)
            for uid in uids:
                d.edge(f"s_{sid}_{uid}", uid, sid, sp="r@%d" % pos[uid], dp="l@%d" % cy, points=[], arrow="none")
    d.h = int(bottom + 30); d.strict = False
    return d
