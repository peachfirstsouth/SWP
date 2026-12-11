"""Vertical swimlane scaffolding: lanes are COLUMNS, flow runs top -> bottom."""
from dg import *

class VSwim:
    def __init__(self, id, title1, title2, lanes, rows, pitch=84, margin=10, legend=False, extra_h=0, wscale=1.0, main=None):
        lanes = [(n, int(w * wscale)) for n, w in lanes]
        # lanes: [(name, width)]
        self.pitch, self.rows, self.margin = pitch, rows, margin
        self.main_over = main or {}
        W = margin * 2 + sum(w for _, w in lanes)
        self.head_y, self.head_h = 60, 34
        self.body_y = self.head_y + self.head_h
        self.body_h = rows * pitch + 26 + extra_h
        legend_h = 44 if legend else 10
        H = self.body_y + self.body_h + legend_h
        self.d = Diagram(id, f"{title1} - {title2}", W, H)
        d = self.d
        d.node("banner", "banner", x=0, y=0, w=W, h=52, text=f"{title1}\n{title2}")
        self.lx, x = [], margin
        for i, (name, w) in enumerate(lanes):
            self.lx.append((x, w))
            d.node(f"lh{i}", "lanehead", x=x, y=self.head_y, w=w, h=self.head_h, text=name)
            d.node(f"lb{i}", "lanebody", x=x, y=self.body_y, w=w, h=self.body_h, fill=LANE if i % 2 == 0 else "#FFFFFF")
            x += w
        if legend:
            ly = self.body_y + self.body_h + 14; lxp = margin
            for t, c in (("Human action", GOLD), ("System action / display", TEAL), ("Start / End", NAVY)):
                d.node(f"lg_{c[1:]}", "legend", x=lxp, y=ly, w=16 + 8 + int(tw(t)) + 8, h=16, text=t, fill=c)
                lxp += 16 + 8 + int(tw(t)) + 40
    def y(self, row): return self.body_y + 40 + self.pitch * row
    def x(self, lane, off): return self.lx[lane][0] + off          # off measured from the lane's left edge
    def put(self, id, kind, lane, row, off, w=130, h=48, text="", **kw):
        if text and kind in TEXT_AREA:
            fw, fh = TEXT_AREA[kind]; lines = text.split("\n")
            w = max(w, int(max(tw(l) for l in lines) / fw) + 22)
            h = max(h, int(len(lines) * LH / fh) + 6)
        lw = self.lx[lane][1]
        if off is None: off = self.main_over.get(lane, lw / 2)
        lo, hi = w / 2 + 10, lw - w / 2 - 10
        if kind not in ("initial", "final") and (off < lo - 0.5 or off > hi + 0.5):
            print(f"   NUDGE {id}: lane {lane} width {lw}; node w={int(w)} at off={off:.0f} is outside the lane")
        return self.d.node(id, kind, cx=self.x(lane, off), cy=self.y(row), w=w, h=h, text=text, **kw)

    def fin(self, id, lane, row, off, cap="", cw=None, right=False, after=None, gap=58):
        """final node with a short caption underneath (or to its right); after=<node id> puts it gap px right of that node"""
        if after is not None:
            a = self.d.nodes[after]; off = (a.x + a.w) - self.lx[lane][0] + gap + 12
        n = self.put(id, "final", lane, row, off, w=24, h=24, text="")
        if cap:
            lines = cap.split("\n"); w = cw or int(max(tw(l) for l in lines)) + 14
            cx0 = n.cx + 12 + 10 + w / 2 if right else n.cx
            cy0 = n.cy if right else self.y(row) + 26 + 8 * len(lines)
            if right and cx0 + w / 2 > self.lx[lane][0] + self.lx[lane][1]: print(f"   WIDEN {id}: lane {lane} needs +{int(cx0 + w / 2 - self.lx[lane][0] - self.lx[lane][1]) + 8}px")
            self.d.node(id + "_t", "text", cx=cx0, cy=cy0, w=w, h=16 * len(lines), text=cap)
        return n
