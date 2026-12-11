"""dg.py — diagram toolkit for the PBS SRS.

One in-memory model (nodes + orthogonal edges) -> validator -> SVG -> PNG (Chrome headless) and .drawio (mxGraph XML).
All geometry is decided here (grid placement, explicit ports, explicit waypoints) so the picture never depends on any
auto-layout. What is validated is exactly what is rendered/exported.
"""
import html, math, os, subprocess, re

# ------------------------------------------------------------------ palette (skill process-flow-diagram defaults)
NAVY, TEAL, GOLD, GREEN = "#1B4F6B", "#2E86AB", "#E8A838", "#1E5631"
INK, WHITE, NOTE, NOTEB, LANE = "#333333", "#FFFFFF", "#D6EAF8", "#85C1E9", "#F5F5F5"
GREY, ROSE = "#8A8F98", "#B5475A"

VP = True                              # Visual-Paradigm look: thin black lines, white fills, UML start/end nodes
FONT, CW, LH = 12, 6.7, 15          # font px, avg char width px (conservative for Arial), line height

# ------------------------------------------------------------------ text helpers
def wrap(text, width_px):
    """Greedy word wrap with the same metric used by the validator and the renderers."""
    maxc = max(3, int(width_px / CW))
    out, bad = [], False
    for para in str(text).split("\n"):
        cur = ""
        for wd in para.split(" "):
            if len(wd) > maxc:
                bad = True
            if not cur:
                cur = wd
            elif len(cur) + 1 + len(wd) <= maxc:
                cur += " " + wd
            else:
                out.append(cur); cur = wd
        out.append(cur)
    return out, bad

def tw(text):
    return len(text) * CW

# ------------------------------------------------------------------ model
# kinds drawn as flow shapes:  terminator process data manual decision
# kinds for other diagrams:    note ghost entity actor usecase screen box
# background kinds (never collide-checked): banner lanehead lanebody sysbox legend text
BG = {"banner", "lanehead", "lanebody", "sysbox", "frame", "legend", "text"}
FILL = {"terminator": NAVY, "process": TEAL, "data": TEAL, "manual": GOLD, "decision": GOLD}

# fraction of the box usable for text (width, height)
TEXT_AREA = {"terminator": (0.86, 0.80), "process": (0.94, 0.86), "data": (0.74, 0.86), "manual": (0.84, 0.80),
             "decision": (0.50, 0.52), "note": (0.94, 0.90), "usecase": (0.78, 0.62), "screen": (0.94, 0.90),
             "box": (0.94, 0.90), "ghost": (0.94, 0.80), "package": (0.92, 0.70), "bigellipse": (0.62, 0.40)}

class Node:
    def __init__(self, id, kind, cx=None, cy=None, w=160, h=60, text="", fill=None, x=None, y=None, **kw):
        self.id, self.kind, self.w, self.h, self.text = id, kind, w, h, text
        self.x = x if x is not None else cx - w / 2
        self.y = y if y is not None else cy - h / 2
        self.fill = fill or FILL.get(kind)
        self.kw = kw
    @property
    def cx(self): return self.x + self.w / 2
    @property
    def cy(self): return self.y + self.h / 2
    def box(self, pad=0): return (self.x - pad, self.y - pad, self.x + self.w + pad, self.y + self.h + pad)

class Edge:
    def __init__(self, id, src, dst, sp="b", dp="t", label=None, points=None, ch=None, dashed=False,
                 arrow="end", cs=None, cd=None, lseg=None, lt=0.5, ldx=0, ldy=0, color=INK, lw=2):
        self.id, self.src, self.dst, self.sp, self.dp = id, src, dst, sp, dp
        self.label, self.points, self.ch, self.dashed, self.arrow = label, points, ch, dashed, arrow
        self.cs, self.cd, self.lseg, self.lt, self.ldx, self.ldy = cs, cd, lseg, lt, ldx, ldy
        self.color, self.lw = color, lw
        self.pts = []

class Diagram:
    def __init__(self, id, title, w, h):
        self.id, self.title, self.w, self.h = id, title, w, h
        self.nodes, self.edges, self.order = {}, [], []
        self.strict = True
    def add(self, node):
        assert node.id not in self.nodes, "duplicate node " + node.id
        self.nodes[node.id] = node; self.order.append(node.id); return node
    def node(self, *a, **k): return self.add(Node(*a, **k))
    def edge(self, *a, **k):
        e = Edge(*a, **k); self.edges.append(e); return e

# ------------------------------------------------------------------ ports & routing
def port(n, spec):
    if spec.startswith("pt:"):                         # explicit absolute point, e.g. a spot on a circle
        a, b = spec[3:].split(","); return (float(a), float(b))
    if "@" in spec:                                   # absolute coordinate along the side, e.g. "l@380"
        side, _, ab = spec.partition("@"); ab = float(ab)
        return {"l": (n.x, ab), "r": (n.x + n.w, ab), "t": (ab, n.y), "b": (ab, n.y + n.h)}[side]
    side, _, frac = spec.partition(":")
    f = float(frac) if frac else 0.5
    if side == "t": return (n.x + n.w * f, n.y)
    if side == "b": return (n.x + n.w * f, n.y + n.h)
    if side == "l": return (n.x, n.y + n.h * f)
    if side == "r": return (n.x + n.w, n.y + n.h * f)
    raise ValueError(spec)

def _dedupe(pts):
    out = []
    for p in pts:
        p = (round(p[0], 1), round(p[1], 1))
        if out and out[-1] == p: continue
        out.append(p)
    changed = True
    while changed and len(out) > 2:                      # drop collinear middle points
        changed = False
        for i in range(1, len(out) - 1):
            a, b, c = out[i - 1], out[i], out[i + 1]
            if (a[0] == b[0] == c[0]) or (a[1] == b[1] == c[1]):
                del out[i]; changed = True; break
    return out

def route(e, N):
    a, b = N[e.src], N[e.dst]
    p0, p1 = port(a, e.sp), port(b, e.dp)
    sp, dp = e.sp[0], e.dp[0]
    if e.sp.startswith("pt:") or e.dp.startswith("pt:"):
        pts = [p0] + (list(e.points) if e.points else []) + [p1]
    elif e.points is not None:
        pts = [p0] + list(e.points) + [p1]
    elif sp in "bt" and dp in "bt":
        if abs(p0[0] - p1[0]) < 0.5: pts = [p0, p1]
        else:
            y = e.ch if e.ch is not None else (p0[1] + p1[1]) / 2
            pts = [p0, (p0[0], y), (p1[0], y), p1]
    elif sp in "lr" and dp in "lr":
        if abs(p0[1] - p1[1]) < 0.5: pts = [p0, p1]
        else:
            x = e.ch if e.ch is not None else (p0[0] + p1[0]) / 2
            pts = [p0, (x, p0[1]), (x, p1[1]), p1]
    elif sp in "lr":                                     # horizontal exit, vertical entry
        pts = [p0, (p1[0], p0[1]), p1]
    else:                                                # vertical exit, horizontal entry
        pts = [p0, (p0[0], p1[1]), p1]
    e.pts = _dedupe(pts)
    return e.pts

def route_all(d):
    for e in d.edges: route(e, d.nodes)

def segs(pts): return list(zip(pts[:-1], pts[1:]))
def seg_len(s): return abs(s[0][0] - s[1][0]) + abs(s[0][1] - s[1][1])
def is_h(s): return abs(s[0][1] - s[1][1]) < 0.5
def is_v(s): return abs(s[0][0] - s[1][0]) < 0.5

def label_rect(e):
    if not e.label: return None
    ss = segs(e.pts)
    idx = e.lseg if e.lseg is not None else max(range(len(ss)), key=lambda i: seg_len(ss[i]))
    (x0, y0), (x1, y1) = ss[idx]
    mx, my = x0 + (x1 - x0) * e.lt, y0 + (y1 - y0) * e.lt
    w, h = tw(e.label) + 10, 17
    if is_h(ss[idx]): cx, cy = mx + e.ldx, my - 11 + e.ldy
    else: cx, cy = mx + w / 2 + 6 + e.ldx, my + e.ldy
    return (cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2), (mx, my), idx

# ------------------------------------------------------------------ validation
def _inter(a, b, pad=0):
    return not (a[2] + pad <= b[0] or b[2] + pad <= a[0] or a[3] + pad <= b[1] or b[3] + pad <= a[1])

def _seg_hits_box(s, bx):
    (x0, y0), (x1, y1) = s
    lx, hx = min(x0, x1), max(x0, x1); ly, hy = min(y0, y1), max(y0, y1)
    return not (hx <= bx[0] or lx >= bx[2] or hy <= bx[1] or ly >= bx[3])

def _cross(s, t):
    """returns 'X' proper crossing, 'T' touch/overlap, or None for two axis-aligned segments"""
    if is_h(s) and is_v(t): h, v = s, t
    elif is_v(s) and is_h(t): h, v = t, s
    else:                                                # parallel
        if is_h(s) and is_h(t) and abs(s[0][1] - t[0][1]) < 0.5:
            lo = max(min(s[0][0], s[1][0]), min(t[0][0], t[1][0])); hi = min(max(s[0][0], s[1][0]), max(t[0][0], t[1][0]))
            return "T" if hi - lo > 0.5 else None
        if is_v(s) and is_v(t) and abs(s[0][0] - t[0][0]) < 0.5:
            lo = max(min(s[0][1], s[1][1]), min(t[0][1], t[1][1])); hi = min(max(s[0][1], s[1][1]), max(t[0][1], t[1][1]))
            return "T" if hi - lo > 0.5 else None
        return None
    hx0, hx1 = sorted((h[0][0], h[1][0])); vy0, vy1 = sorted((v[0][1], v[1][1]))
    hy, vx = h[0][1], v[0][0]
    if hx0 - 0.5 <= vx <= hx1 + 0.5 and vy0 - 0.5 <= hy <= vy1 + 0.5:
        inside = hx0 + 0.5 < vx < hx1 - 0.5 and vy0 + 0.5 < hy < vy1 - 0.5
        return "X" if inside else "T"
    return None

def text_problems(n):
    if n.kind in ("entity", "actor", "ghost_only", "initial", "final") or not str(n.text).strip(): return []
    fw, fh = TEXT_AREA.get(n.kind, (0.94, 0.9))
    lines, bad = wrap(n.text, n.w * fw - 6)
    probs = []
    if bad: probs.append("word wider than box")
    if len(lines) * LH > n.h * fh - 2: probs.append(f"{len(lines)} lines need {len(lines)*LH}px > {n.h*fh-2:.0f}px")
    return probs

def validate(d, strict_orthogonal=True):
    route_all(d)
    err = []
    N = d.nodes
    flow = [n for n in N.values() if n.kind not in BG]
    for n in flow:
        for p in text_problems(n): err.append(f"TEXT  {n.id}: {p} ('{str(n.text)[:30]}')")
        if n.kind == "entity":
            for row in n.kw.get("rows", []) + [n.text]:
                if tw(row) + 16 > n.w: err.append(f"TEXT  {n.id}: row too wide '{row}'")
        if n.x < 0 or n.y < 0 or n.x + n.w > d.w or n.y + n.h > d.h:
            err.append(f"PAGE  {n.id} outside page")
    for n in N.values():                                  # legends / loose text must stay on the page too
        if n.kind in ("legend", "text") and (n.x < 0 or n.y < 0 or n.x + n.w > d.w or n.y + n.h > d.h):
            err.append(f"PAGE  {n.id} outside page")
    flow = flow + [n for n in N.values() if n.kind in ("legend", "text")]
    for i, a in enumerate(flow):
        for b in flow[i + 1:]:
            if a.kind in ("note",) and b.kind in ("note",) and False: continue
            if _inter(a.box(), b.box(), pad=10): err.append(f"OVERLAP {a.id} <-> {b.id}")
    ES = []
    for e in d.edges:
        if e.src not in N or e.dst not in N: err.append(f"EDGE {e.id}: unknown endpoint"); continue
        ss = segs(e.pts)
        if strict_orthogonal:
            for s in ss:
                if not (is_h(s) or is_v(s)): err.append(f"DIAG  {e.id}: diagonal segment {s}")
        for s in ss:
            for n in flow:
                if n.id in (e.src, e.dst): continue
                if n.kind in ("note",) and False: continue
                if _seg_hits_box(s, n.box(-1.5)): err.append(f"THRU  {e.id} passes through {n.id}")
        for n in (N[e.src], N[e.dst]):                    # leaving through own box
            if n.kind in BG: continue
            for s in ss[1:-1] if len(ss) > 2 else []:
                if _seg_hits_box(s, n.box(-1.5)): err.append(f"THRU  {e.id} re-enters own endpoint {n.id}")
        ES.append((e, ss))
    for i, (e, s1) in enumerate(ES):
        for f, s2 in ES[i + 1:]:
            share = {e.src, e.dst} & {f.src, f.dst}
            for a in s1:
                for b in s2:
                    r = _cross(a, b)
                    if r == "X": err.append(f"CROSS {e.id} x {f.id}")
                    elif r == "T" and not share: err.append(f"TOUCH {e.id} ~ {f.id}")
    labs = []
    for e in d.edges:
        lr = label_rect(e)
        if not lr: continue
        rect = lr[0]; labs.append((e, rect))
        if rect[0] < 0 or rect[1] < 0 or rect[2] > d.w or rect[3] > d.h: err.append(f"PAGE  label {e.id} '{e.label}' outside page")
        for n in flow:
            if n.kind in ("bigellipse", "usecase"):           # round shapes: test against the ellipse, not its bounding box
                a, b = n.w / 2 + 2, n.h / 2 + 2
                qx = min(max(n.cx, rect[0]), rect[2]); qy = min(max(n.cy, rect[1]), rect[3])
                if ((qx - n.cx) / a) ** 2 + ((qy - n.cy) / b) ** 2 < 1: err.append(f"LABEL {e.id} '{e.label}' hits node {n.id}")
            elif _inter(rect, n.box(), pad=2): err.append(f"LABEL {e.id} '{e.label}' hits node {n.id}")
        for f, ss in ES:
            if f is e: continue
            for s in ss:
                if _seg_hits_box(s, (rect[0] - 1, rect[1] - 1, rect[2] + 1, rect[3] + 1)): err.append(f"LABEL {e.id} '{e.label}' hits edge {f.id}")
        for s in segs(e.pts):                              # label must sit beside its own line, not on a corner
            pass
    for i, (e, r) in enumerate(labs):
        for f, q in labs[i + 1:]:
            if _inter(r, q, pad=2): err.append(f"LABEL {e.id} overlaps label {f.id}")
    return err

# ------------------------------------------------------------------ SVG
def esc(s): return html.escape(str(s), quote=True)

def _poly(pts): return " ".join(f"{x:.1f},{y:.1f}" for x, y in pts)

def _text_block(cx, cy, lines, color=WHITE, size=FONT, bold=False, anchor="middle"):
    y0 = cy - (len(lines) - 1) * LH / 2
    out = []
    for i, ln in enumerate(lines):
        out.append(f'<text x="{cx:.1f}" y="{y0 + i * LH:.1f}" fill="{color}" font-size="{size}" '
                   f'font-weight="{"700" if bold else "400"}" text-anchor="{anchor}" dominant-baseline="central">{esc(ln)}</text>')
    return "".join(out)

def _end_symbol(p, q, kind, color=INK):
    """crow's foot symbol at p, line arriving from q (q is the next point along the edge)."""
    dx, dy = p[0] - q[0], p[1] - q[1]; L = math.hypot(dx, dy) or 1
    ux, uy = dx / L, dy / L; nx, ny = -uy, ux            # u points toward the entity
    def pt(t, s): return (p[0] - ux * t + nx * s, p[1] - uy * t + ny * s)
    g = []
    def line(a, b): g.append(f'<line x1="{a[0]:.1f}" y1="{a[1]:.1f}" x2="{b[0]:.1f}" y2="{b[1]:.1f}" stroke="{color}" stroke-width="2"/>')
    def bar(t): line(pt(t, -7), pt(t, 7))
    def foot():
        tip = pt(0, 0)
        line(pt(13, -8), tip); line(pt(13, 8), tip)
    def circle(t):
        c = pt(t, 0); g.append(f'<circle cx="{c[0]:.1f}" cy="{c[1]:.1f}" r="4.5" fill="#fff" stroke="{color}" stroke-width="2"/>')
    if kind == "1": bar(8); bar(13)
    elif kind == "0..1": bar(8); circle(17)
    elif kind == "0..N": foot(); circle(19)
    elif kind == "1..N": foot(); bar(17)
    return "".join(g)

def content_view(d, pad=16):
    """Tight view box around everything that is actually drawn (banner / frames / legend are not drawn in the VP look)."""
    if not VP: return (0, 0, d.w, d.h)
    hidden = ("banner", "frame", "legend")
    xs, ys = [], []
    for n in d.nodes.values():
        if n.kind in hidden: continue
        b = n.box(); xs += [b[0], b[2]]; ys += [b[1], b[3] + (34 if n.kind == "actor" else 0)]
    for e in d.edges:
        for x, y in e.pts: xs.append(x); ys.append(y)
        lr = label_rect(e)
        if lr: xs += [lr[0][0], lr[0][2]]; ys += [lr[0][1], lr[0][3]]
    x0, y0 = max(0, min(xs) - pad), max(0, min(ys) - pad)
    x1, y1 = min(d.w, max(xs) + pad), min(d.h, max(ys) + pad)
    return (int(x0), int(y0), int(x1 - x0), int(y1 - y0))

def to_svg(d):
    route_all(d)
    vx, vy, vw, vh = d.view = content_view(d)
    o = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{vw}" height="{vh}" viewBox="{vx} {vy} {vw} {vh}" font-family="Arial, Helvetica, sans-serif">',
         '<defs><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="8" markerHeight="8" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" fill="#333"/></marker>'
         '<marker id="op" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="9" markerHeight="9" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10" fill="none" stroke="#333" stroke-width="1.6"/></marker></defs>',
         f'<rect x="{vx}" y="{vy}" width="{vw}" height="{vh}" fill="#fff"/>']
    layer = lambda n: {"lanebody": 0, "sysbox": 0, "frame": 0, "lanehead": 1, "banner": 1}.get(n.kind, 2)
    for n in sorted(d.nodes.values(), key=lambda n: (layer(n), d.order.index(n.id))):
        o.append(_svg_node(n))
    for e in d.edges:
        dash = ' stroke-dasharray="7 5"' if e.dashed else ""
        mk = ""
        if e.arrow in ("end", "both"): mk += ' marker-end="url(#ar)"' if not e.kw_open() else ' marker-end="url(#op)"'
        if e.arrow == "both": mk += ' marker-start="url(#ar)"'
        o.append(f'<polyline points="{_poly(e.pts)}" fill="none" stroke="{e.color}" stroke-width="{e.lw}"{dash}{mk} stroke-linejoin="round"/>')
        if e.cs: o.append(_end_symbol(e.pts[0], e.pts[1], e.cs))
        if e.cd: o.append(_end_symbol(e.pts[-1], e.pts[-2], e.cd))
    for e in d.edges:
        lr = label_rect(e)
        if lr:
            r = lr[0]
            if not VP: o.append(f'<rect x="{r[0]:.1f}" y="{r[1]:.1f}" width="{r[2]-r[0]:.1f}" height="{r[3]-r[1]:.1f}" fill="#fff" rx="3"/>')
            o.append(_text_block((r[0] + r[2]) / 2, (r[1] + r[3]) / 2, [e.label], color=("#000" if VP else INK), size=(10 if VP else 11), bold=not VP))
    o.append("</svg>")
    svg = "\n".join(o)
    if VP:
        svg = (svg.replace('stroke="#333333" stroke-width="2"', 'stroke="#000000" stroke-width="1"').replace('markerWidth="8" markerHeight="8"', 'markerWidth="6" markerHeight="6"')
                  .replace('markerWidth="9" markerHeight="9"', 'markerWidth="7" markerHeight="7"').replace('fill="#333"', 'fill="#000"').replace('stroke="#333" stroke-width="1.6"', 'stroke="#000" stroke-width="1"')
                  .replace('stroke-dasharray="7 5"', 'stroke-dasharray="5 3"'))
    return svg

Edge.kw_open = lambda self: getattr(self, "open_arrow", False)

fw_pkg = TEXT_AREA["package"][0]

def _svg_node(n):
    return _svg_node_vp(n) if VP else _svg_node_flat(n)

VPUC, VPUCB, VPPUR, VPPURB = "#BDE7FB", "#2F7FB5", "#E6E0F8", "#6C5BB5"

def _svg_node_vp(n):
    x, y, w, h, k = n.x, n.y, n.w, n.h, n.kind
    fw, fh = TEXT_AREA.get(k, (0.94, 0.9))
    K = "#000000"
    def tb(lines, cx=None, cy=None, size=11, bold=False, color=K):
        return _text_block(x + w / 2 if cx is None else cx, y + h / 2 if cy is None else cy, lines, color=color, size=size, bold=bold)
    if k in ("banner", "frame"): return ""
    if k == "lanehead": return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="#fff" stroke="{K}" stroke-width="1"/>' + tb(wrap(n.text, w - 12)[0], size=12, bold=True)
    if k == "lanebody": return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="#fff" stroke="{K}" stroke-width="1"/>'
    if k == "sysbox":
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="#7FD0FA" stroke="{VPUCB}" stroke-width="1"/>' +
                f'<text x="{x + w/2}" y="{y + 18}" font-size="13" font-weight="700" text-anchor="middle" fill="{K}">{esc(n.text)}</text>')
    if k == "frame":
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="6" fill="#fff" fill-opacity="0.35" stroke="{VPUCB}" stroke-width="1" stroke-dasharray="5 3"/>' +
                f'<text x="{x + w - 12}" y="{y + 18}" font-size="11" font-weight="700" text-anchor="end" fill="{K}">{esc(n.text)}</text>')
    if k == "legend": return ""
    if k == "text": return tb(n.text.split("\n"), size=11, color=n.kw.get("color", K), bold=n.kw.get("bold", False))
    if k == "initial": return f'<circle cx="{x + w/2}" cy="{y + h/2}" r="{min(w, h)/2}" fill="{K}"/>'
    if k == "final":
        r = min(w, h) / 2
        return (f'<circle cx="{x + w/2}" cy="{y + h/2}" r="{r - 1}" fill="#fff" stroke="{K}" stroke-width="1.5"/>' +
                f'<circle cx="{x + w/2}" cy="{y + h/2}" r="{r - 5}" fill="{K}"/>')
    if k in ("terminator", "process", "data", "manual"):
        return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="10" fill="#fff" stroke="{K}" stroke-width="1"/>' + tb(wrap(n.text, w * fw - 6)[0])
    if k == "decision":
        return (f'<polygon points="{_poly([(x+w/2,y),(x+w,y+h/2),(x+w/2,y+h),(x,y+h/2)])}" fill="#fff" stroke="{K}" stroke-width="1"/>' + tb(wrap(n.text, w * fw - 6)[0], size=10))
    if k == "note":
        return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="#fff" stroke="{K}" stroke-width="1" stroke-dasharray="4 3"/>' + tb(wrap(n.text, w * fw - 6)[0], size=10)
    if k == "usecase":
        return (f'<ellipse cx="{x + w/2}" cy="{y + h/2}" rx="{w/2}" ry="{h/2}" fill="{VPUC}" stroke="{VPUCB}" stroke-width="1"/>' + tb(wrap(n.text, w * fw - 6)[0], size=10.5))
    if k == "bigellipse":
        return (f'<ellipse cx="{x + w/2}" cy="{y + h/2}" rx="{w/2}" ry="{h/2}" fill="{VPPUR}" stroke="{VPPURB}" stroke-width="1"/>' + tb(n.text.split("\n"), size=14, bold=True))
    if k == "box":
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{VPPUR}" stroke="{VPPURB}" stroke-width="1"/>' + tb(wrap(n.text, w * fw - 6)[0], size=11, bold=n.kw.get("bold", False)))
    if k == "screen":
        t, _, sub = n.text.partition("\n")
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="#fff" stroke="{K}" stroke-width="1"/>' +
                tb([t], cy=y + 18, size=11, bold=True) + tb(wrap(sub, w - 14)[0], cy=y + h / 2 + 9, size=10, color="#444"))
    if k == "package":
        lines = wrap(n.text, w * fw_pkg - 6)[0]; by = y + 14; cy = by + (h - 14) / 2
        o = [f'<rect x="{x}" y="{by}" width="{w}" height="{h-14}" fill="#fff" stroke="{K}" stroke-width="1.2"/>', f'<rect x="{x}" y="{y}" width="56" height="14" fill="#fff" stroke="{K}" stroke-width="1.2"/>']
        y0 = cy - (len(lines) - 1) * LH / 2
        for i, ln in enumerate(lines):
            o.append(f'<text x="{x + w/2:.1f}" y="{y0 + i*LH:.1f}" fill="{K}" font-size="{11.5 if i == 0 else 10}" font-weight="{700 if i == 0 else 400}" text-anchor="middle" dominant-baseline="central">{esc(ln)}</text>')
        return "".join(o)
    if k == "actor":
        cx = x + w / 2; top = y
        g = (f'<circle cx="{cx}" cy="{top + 9}" r="8" fill="#6BC3F0" stroke="{K}" stroke-width="1"/>'
             f'<line x1="{cx}" y1="{top+17}" x2="{cx}" y2="{top+42}" stroke="{K}" stroke-width="1"/><line x1="{cx-16}" y1="{top+26}" x2="{cx+16}" y2="{top+26}" stroke="{K}" stroke-width="1"/>'
             f'<line x1="{cx}" y1="{top+42}" x2="{cx-13}" y2="{top+62}" stroke="{K}" stroke-width="1"/><line x1="{cx}" y1="{top+42}" x2="{cx+13}" y2="{top+62}" stroke="{K}" stroke-width="1"/>')
        return g + _text_block(cx, top + 78, wrap(n.text, w + 40)[0], color=K, size=11, bold=True)
    if k == "entity":
        rows = n.kw.get("rows", []); hh = 26; rh = 18
        o = [f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="#fff" stroke="{K}" stroke-width="1"/>', f'<rect x="{x}" y="{y}" width="{w}" height="{hh}" fill="#E9E9E9" stroke="{K}" stroke-width="1"/>', tb([n.text], cy=y + hh / 2, size=12, bold=True)]
        for i, r in enumerate(rows):
            tag, _, name = r.partition("|"); ty = y + hh + 8 + rh * i + rh / 2
            if tag in ("PK", "FK"): o.append(f'<text x="{x+8}" y="{ty:.1f}" font-size="9" font-weight="700" fill="{K}" dominant-baseline="central">{tag}</text>')
            o.append(f'<text x="{x+32}" y="{ty:.1f}" font-size="11" fill="{K}" dominant-baseline="central" font-weight="{"700" if tag=="PK" else "400"}">{esc(name)}</text>')
        return "".join(o)
    return _svg_node_flat(n)

def _svg_node_flat(n):
    x, y, w, h, k = n.x, n.y, n.w, n.h, n.kind
    f = n.fill
    if k == "banner":
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{GREEN}"/>' +
                _text_block(x + w / 2, y + h / 2, n.text.split("\n"), bold=True, size=14))
    if k == "lanehead":
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{f or GREEN}" stroke="#fff" stroke-width="1"/>' +
                _text_block(x + w / 2, y + h / 2, wrap(n.text, w - 12)[0], bold=True, size=12))
    if k == "lanebody":
        return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{f or LANE}" stroke="#C9CDD2" stroke-width="1"/>'
    if k == "sysbox":
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="none" stroke="{INK}" stroke-width="2"/>' +
                f'<text x="{x + 14}" y="{y + 20}" font-size="14" font-weight="700" fill="{INK}">{esc(n.text)}</text>')
    if k == "frame":
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="10" fill="#F7FAFC" stroke="#B9C4CE" stroke-width="1.5" stroke-dasharray="6 4"/>' +
                f'<text x="{x + 14}" y="{y + 19}" font-size="12" font-weight="700" fill="#4A5560">{esc(n.text)}</text>')
    if k == "package":
        root = n.kw.get("root", False)
        fc, sc, tc = (NAVY, NAVY, WHITE) if root else ("#EAF4FB", TEAL, INK)
        lines = wrap(n.text, w * fw_pkg - 6)[0]
        by = y + 14; cy = by + (h - 14) / 2
        o = [f'<rect x="{x}" y="{by}" width="{w}" height="{h-14}" fill="{fc}" stroke="{sc}" stroke-width="2"/>',
             f'<rect x="{x}" y="{y}" width="56" height="14" fill="{fc}" stroke="{sc}" stroke-width="2"/>']
        y0 = cy - (len(lines) - 1) * LH / 2
        for i, ln in enumerate(lines):
            o.append(f'<text x="{x + w/2:.1f}" y="{y0 + i*LH:.1f}" fill="{tc}" font-size="{12 if i == 0 else 10.5}" font-weight="{700 if i == 0 else 400}" text-anchor="middle" dominant-baseline="central">{esc(ln)}</text>')
        return "".join(o)
    if k == "text":
        return _text_block(x + w / 2, y + h / 2, n.text.split("\n"), color=n.kw.get("color", INK), bold=n.kw.get("bold", False), anchor="middle")
    if k == "legend":
        return (f'<rect x="{x}" y="{y}" width="16" height="16" fill="{f}" rx="2"/>' +
                f'<text x="{x + 24}" y="{y + 9}" font-size="12" fill="{INK}" dominant-baseline="central">{esc(n.text)}</text>')
    fw, fh = TEXT_AREA.get(k, (0.94, 0.9))
    if k in ("terminator", "process", "data", "manual", "decision"):
        col = WHITE if k != "manual" and k != "decision" else WHITE
        if k == "terminator": shp = f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{h/2}" fill="{f}"/>'
        elif k == "process": shp = f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{f}"/>'
        elif k == "data": s = 14; shp = f'<polygon points="{_poly([(x+s,y),(x+w,y),(x+w-s,y+h),(x,y+h)])}" fill="{f}"/>'
        elif k == "manual": shp = f'<polygon points="{_poly([(x,y+12),(x+w,y),(x+w,y+h),(x,y+h)])}" fill="{f}"/>'
        else: shp = f'<polygon points="{_poly([(x+w/2,y),(x+w,y+h/2),(x+w/2,y+h),(x,y+h/2)])}" fill="{f}"/>'
        lines = wrap(n.text, w * fw - 6)[0]
        off = 5 if k == "manual" else 0
        return shp + _text_block(x + w / 2, y + h / 2 + off, lines, color=col)
    if k == "note":
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{NOTE}" stroke="{NOTEB}" stroke-width="1.5"/>' +
                _text_block(x + w / 2, y + h / 2, wrap(n.text, w * fw - 6)[0], color=INK, size=11))
    if k == "usecase":
        return (f'<ellipse cx="{x + w/2}" cy="{y + h/2}" rx="{w/2}" ry="{h/2}" fill="{f or TEAL}"/>' +
                _text_block(x + w / 2, y + h / 2, wrap(n.text, w * fw - 6)[0], size=11))
    if k == "screen":
        title, _, sub = n.text.partition("\n")
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{f or TEAL}" rx="6"/>' +
                _text_block(x + w / 2, y + 17, [title], bold=True, size=12) +
                _text_block(x + w / 2, y + h / 2 + 8, wrap(sub, w - 14)[0], size=10.5))
    if k == "box":
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{f or TEAL}" rx="6"/>' +
                _text_block(x + w / 2, y + h / 2, wrap(n.text, w * fw - 6)[0], bold=n.kw.get("bold", False)))
    if k == "ghost":
        return (f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="#fff" stroke="{GREY}" stroke-width="1.5" stroke-dasharray="6 4" rx="4"/>' +
                _text_block(x + w / 2, y + h / 2, [n.text], color=GREY, bold=True))
    if k == "actor":
        cx = x + w / 2; top = y
        g = (f'<circle cx="{cx}" cy="{top + 9}" r="8" fill="#fff" stroke="{INK}" stroke-width="2"/>'
             f'<line x1="{cx}" y1="{top+17}" x2="{cx}" y2="{top+42}" stroke="{INK}" stroke-width="2"/>'
             f'<line x1="{cx-16}" y1="{top+26}" x2="{cx+16}" y2="{top+26}" stroke="{INK}" stroke-width="2"/>'
             f'<line x1="{cx}" y1="{top+42}" x2="{cx-13}" y2="{top+62}" stroke="{INK}" stroke-width="2"/>'
             f'<line x1="{cx}" y1="{top+42}" x2="{cx+13}" y2="{top+62}" stroke="{INK}" stroke-width="2"/>')
        return g + _text_block(cx, top + 78, wrap(n.text, w + 40)[0], color=INK, bold=True)
    if k == "entity":
        rows = n.kw.get("rows", []); hh = 28; rh = 18
        o = [f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="#fff" stroke="{TEAL}" stroke-width="2"/>',
             f'<rect x="{x}" y="{y}" width="{w}" height="{hh}" fill="{f or TEAL}"/>',
             _text_block(x + w / 2, y + hh / 2, [n.text], bold=True, size=13)]
        for i, r in enumerate(rows):
            tag, _, name = r.partition("|")
            ty = y + hh + 5 + rh * i + rh / 2
            col = {"PK": GOLD, "FK": TEAL}.get(tag, "#fff")
            if tag in ("PK", "FK"):
                o.append(f'<text x="{x+8}" y="{ty:.1f}" font-size="10" font-weight="700" fill="{ "#9A6A0A" if tag=="PK" else TEAL}" dominant-baseline="central">{tag}</text>')
            o.append(f'<text x="{x+32}" y="{ty:.1f}" font-size="12" fill="{INK}" dominant-baseline="central" font-weight="{"700" if tag=="PK" else "400"}">{esc(name)}</text>')
        return "".join(o)
    raise ValueError("kind " + k)

# ------------------------------------------------------------------ .drawio (mxGraph XML)
def _style_for(n):
    f = n.fill or TEAL
    base = f"whiteSpace=wrap;html=1;fontSize=12;fontFamily=Arial;strokeColor=none;"
    k = n.kind
    col = f"fillColor={f};fontColor=#FFFFFF;"
    if k == "terminator": return base + col + "rounded=1;arcSize=50;"
    if k == "process": return base + col + "rounded=0;"
    if k == "data": return base + col + "shape=parallelogram;perimeter=parallelogramPerimeter;fixedSize=1;size=14;"
    if k == "manual": return base + col + "shape=manualInput;size=12;"
    if k == "decision": return base + col + "rhombus;"
    if k == "note": return base + f"fillColor={NOTE};strokeColor={NOTEB};strokeWidth=1.5;fontColor={INK};fontSize=11;rounded=0;"
    if k == "usecase": return base + col + "ellipse;fontSize=11;"
    if k == "screen": return base + col + "rounded=1;arcSize=8;"
    if k == "box": return base + col + "rounded=1;arcSize=8;" + ("fontStyle=1;" if n.kw.get("bold") else "")
    if k == "ghost": return base + f"fillColor=#FFFFFF;strokeColor={GREY};dashed=1;fontColor={GREY};fontStyle=1;rounded=1;arcSize=6;"
    if k == "banner": return base + f"fillColor={GREEN};fontColor=#FFFFFF;fontStyle=1;fontSize=14;"
    if k == "lanehead": return base + f"fillColor={f or GREEN};fontColor=#FFFFFF;fontStyle=1;strokeColor=#FFFFFF;"
    if k == "lanebody": return f"fillColor={f or LANE};strokeColor=#C9CDD2;html=1;"
    if k == "sysbox": return f"fillColor=none;strokeColor={INK};strokeWidth=2;html=1;verticalAlign=top;align=left;spacingLeft=12;spacingTop=4;fontStyle=1;fontSize=14;whiteSpace=wrap;"
    if k == "text": return f"text;html=1;strokeColor=none;fillColor=none;align=center;verticalAlign=middle;fontSize=12;fontColor={INK};"
    if k == "frame": return "rounded=1;arcSize=4;html=1;fillColor=#F7FAFC;strokeColor=#B9C4CE;dashed=1;verticalAlign=top;align=left;spacingLeft=12;spacingTop=2;fontStyle=1;fontSize=12;fontColor=#4A5560;whiteSpace=wrap;"
    if k == "package":
        fc, sc, tc = (NAVY, NAVY, "#FFFFFF") if n.kw.get("root") else ("#EAF4FB", TEAL, INK)
        return f"shape=folder;tabWidth=56;tabHeight=14;tabPosition=left;html=1;whiteSpace=wrap;fillColor={fc};strokeColor={sc};strokeWidth=2;fontColor={tc};fontSize=12;verticalAlign=middle;spacingTop=14;"
    if k == "legend": return base + f"fillColor={f};rounded=1;arcSize=10;"
    if k == "actor": return f"shape=umlActor;verticalLabelPosition=bottom;verticalAlign=top;html=1;outlineConnect=0;fontStyle=1;fontSize=12;fontColor={INK};strokeColor={INK};strokeWidth=2;fillColor=#FFFFFF;"
    if k == "entity": return f"rounded=0;html=1;whiteSpace=wrap;fillColor=#FFFFFF;strokeColor={TEAL};strokeWidth=2;align=left;verticalAlign=top;spacingLeft=8;fontSize=12;fontColor={INK};"
    raise ValueError(k)

def _style_vp(n):
    k = n.kind
    base = "html=1;whiteSpace=wrap;fontSize=11;fontFamily=Arial;fontColor=#000000;strokeColor=#000000;strokeWidth=1;"
    if k in ("terminator", "process", "data", "manual"): return base + "fillColor=#FFFFFF;rounded=1;arcSize=20;"
    if k == "initial": return "ellipse;html=1;fillColor=#000000;strokeColor=#000000;"
    if k == "final": return "ellipse;html=1;shape=endState;fillColor=#000000;strokeColor=#000000;"
    if k == "decision": return base + "fillColor=#FFFFFF;rhombus;fontSize=10;"
    if k == "note": return base + "fillColor=#FFFFFF;dashed=1;fontSize=10;"
    if k == "usecase": return base + "ellipse;fillColor=#BDE7FB;strokeColor=#2F7FB5;fontSize=10.5;"
    if k == "screen": return base + "fillColor=#FFFFFF;rounded=0;"
    if k == "box": return base + f"fillColor={VPPUR};strokeColor={VPPURB};rounded=0;" + ("fontStyle=1;" if n.kw.get("bold") else "")
    if k == "bigellipse": return base + f"ellipse;fillColor={VPPUR};strokeColor={VPPURB};fontStyle=1;fontSize=14;"
    if k == "banner": return "text;html=1;align=center;verticalAlign=middle;fontStyle=1;fontSize=13;fontColor=#000000;"
    if k == "lanehead": return base + "fillColor=#FFFFFF;fontStyle=1;fontSize=12;"
    if k == "lanebody": return "fillColor=#FFFFFF;strokeColor=#000000;strokeWidth=1;html=1;"
    if k == "sysbox": return "fillColor=#7FD0FA;strokeColor=#2F7FB5;strokeWidth=1;html=1;verticalAlign=top;fontStyle=1;fontSize=13;"
    if k == "frame": return "rounded=1;arcSize=3;html=1;fillColor=#FFFFFF;fillOpacity=35;strokeColor=#2F7FB5;dashed=1;verticalAlign=top;align=right;spacingRight=12;fontStyle=1;fontSize=11;whiteSpace=wrap;"
    if k == "text": return "text;html=1;strokeColor=none;fillColor=none;align=center;verticalAlign=middle;fontSize=11;fontColor=#000000;"
    if k == "legend": return "text;html=1;strokeColor=none;fillColor=none;fontSize=1;"
    if k == "actor": return "shape=umlActor;verticalLabelPosition=bottom;verticalAlign=top;html=1;outlineConnect=0;fontStyle=1;fontSize=11;fontColor=#000000;strokeColor=#000000;strokeWidth=1;fillColor=#6BC3F0;"
    if k == "package": return "shape=folder;tabWidth=56;tabHeight=14;tabPosition=left;html=1;whiteSpace=wrap;fillColor=#FFFFFF;strokeColor=#000000;strokeWidth=1.2;fontColor=#000000;fontSize=11;verticalAlign=middle;spacingTop=14;"
    if k == "entity": return "rounded=0;html=1;whiteSpace=wrap;fillColor=#FFFFFF;strokeColor=#000000;strokeWidth=1;align=left;verticalAlign=top;spacingLeft=8;fontSize=11;fontColor=#000000;"
    return _style_for(n)

def _val(n):
    k = n.kind
    if k in ("screen", "package"):
        t, _, sub = n.text.partition("\n"); return f"<b>{esc(t)}</b>" + (f"<br>{esc(sub)}" if sub else "")
    if k == "entity":
        rows = []
        for r in n.kw.get("rows", []):
            tag, _, name = r.partition("|")
            if tag in ("PK", "FK"): rows.append(f'<font style="font-size:10px" color="{"#9A6A0A" if tag=="PK" else TEAL}"><b>{tag}</b></font>&nbsp;&nbsp;{"<b>"+esc(name)+"</b>" if tag=="PK" else esc(name)}')
            else: rows.append("&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;" + esc(name))
        return "<br>".join(["<br>"] + rows)
    return esc(n.text).replace("\n", "<br>") if "\n" in str(n.text) else esc(n.text)

_ER = {"1": "ERmandOne", "0..1": "ERzeroToOne", "0..N": "ERzeroToMany", "1..N": "ERoneToMany"}

def to_drawio(d):
    route_all(d)
    cells = ['<mxCell id="0"/>', '<mxCell id="1" parent="0"/>']
    lay = lambda n: {"lanebody": 0, "sysbox": 0, "frame": 0, "lanehead": 1, "banner": 1}.get(n.kind, 2)
    for n in sorted(d.nodes.values(), key=lambda n: (lay(n), d.order.index(n.id))):
        if VP and n.kind in ("banner", "frame", "legend"): continue
        if n.kind == "entity":
            hh = 28
            cells.append(f'<mxCell id="{n.id}" value="{esc(_val(n))}" style="{(_style_vp(n) if VP else _style_for(n))}" vertex="1" parent="1"><mxGeometry x="{n.x:.0f}" y="{n.y:.0f}" width="{n.w}" height="{n.h}" as="geometry"/></mxCell>')
            cells.append(f'<mxCell id="{n.id}__h" value="{esc(n.text)}" style="html=1;fillColor={"#E9E9E9" if VP else (n.fill or TEAL)};strokeColor={"#000000" if VP else (n.fill or TEAL)};fontColor={"#000000" if VP else "#FFFFFF"};fontStyle=1;fontSize=13;" vertex="1" parent="1"><mxGeometry x="{n.x:.0f}" y="{n.y:.0f}" width="{n.w}" height="{hh}" as="geometry"/></mxCell>')
            continue
        val = _val(n) if n.kind not in ("lanebody",) else ""
        if n.kind in ("legend", "initial", "final"): val = ""
        cells.append(f'<mxCell id="{n.id}" value="{esc(val)}" style="{(_style_vp(n) if VP else _style_for(n))}" vertex="1" parent="1"><mxGeometry x="{n.x:.0f}" y="{n.y:.0f}" width="{n.w}" height="{n.h}" as="geometry"/></mxCell>')
    for e in d.edges:
        a, b = d.nodes[e.src], d.nodes[e.dst]
        def ex(n, spec, pre):
            if spec.startswith("pt:"):
                px, py = [float(v) for v in spec[3:].split(",")]
                return f"{pre}X={(px - n.x) / n.w:.4f};{pre}Y={(py - n.y) / n.h:.4f};{pre}Dx=0;{pre}Dy=0;{pre}Perimeter=0;"
            if "@" in spec:
                side, _, ab = spec.partition("@"); ab = float(ab)
                fr = (ab - n.y) / n.h if side in "lr" else (ab - n.x) / n.w
            else:
                side, _, fr = spec.partition(":"); fr = float(fr) if fr else 0.5
            xy = {"t": (fr, 0), "b": (fr, 1), "l": (0, fr), "r": (1, fr)}[side]
            return f"{pre}X={xy[0]};{pre}Y={xy[1]};{pre}Dx=0;{pre}Dy=0;{pre}Perimeter=0;"
        st = f"endArrow={'none' if e.arrow == 'none' else ('open' if getattr(e,'open_arrow',False) else 'block')};endFill={0 if getattr(e,'open_arrow',False) else 1};"
        st += f"startArrow={'block' if e.arrow == 'both' else 'none'};startFill=1;" if not e.cs else ""
        if e.cs: st += f"startArrow={_ER[e.cs]};startFill=0;startSize=14;"
        if e.cd: st += f"endArrow={_ER[e.cd]};endFill=0;endSize=14;"
        st += (f"strokeWidth=1;strokeColor=#000000;endSize=6;startSize=6;rounded=0;html=1;" if VP else f"strokeWidth={e.lw};strokeColor={e.color};rounded=0;html=1;") + ("dashed=1;" if e.dashed else "")
        st += ex(a, e.sp, "exit") + ex(b, e.dp, "entry")
        mids = e.pts[1:-1]
        pts = "".join(f'<mxPoint x="{x:.0f}" y="{y:.0f}"/>' for x, y in mids)
        arr = f'<Array as="points">{pts}</Array>' if pts else ""
        cells.append(f'<mxCell id="{e.id}" value="" style="{st}" edge="1" parent="1" source="{e.src}" target="{e.dst}"><mxGeometry relative="1" as="geometry">{arr}</mxGeometry></mxCell>')
        lr = label_rect(e)
        if lr:
            (rx0, ry0, rx1, ry1), (mx, my), idx = lr
            total = sum(seg_len(s) for s in segs(e.pts)) or 1
            before = sum(seg_len(s) for s in segs(e.pts)[:idx]) + math.hypot(mx - segs(e.pts)[idx][0][0], my - segs(e.pts)[idx][0][1])
            t = before / total
            lx = (rx0 + rx1) / 2 - mx; ly = (ry0 + ry1) / 2 - my
            cells.append(f'<mxCell id="{e.id}__l" value="{esc(e.label)}" style="edgeLabel;html=1;align=center;verticalAlign=middle;resizable=0;points=[];{"" if VP else "labelBackgroundColor=#FFFFFF;"}fontSize={10 if VP else 11};fontStyle={0 if VP else 1};fontColor={"#000000" if VP else INK};" vertex="1" connectable="0" parent="{e.id}"><mxGeometry x="{2*t-1:.4f}" relative="1" as="geometry"><mxPoint x="{lx:.0f}" y="{ly:.0f}" as="offset"/></mxGeometry></mxCell>')
    return (f'<mxfile host="app.diagrams.net"><diagram id="{d.id}" name="{esc(d.title)}"><mxGraphModel dx="{d.w}" dy="{d.h}" grid="1" gridSize="10" guides="1" tooltips="1" connect="1" arrows="1" fold="1" page="1" pageScale="1" pageWidth="{d.w}" pageHeight="{d.h}" math="0" shadow="0"><root>'
            + "".join(cells) + "</root></mxGraphModel></diagram></mxfile>")

# ------------------------------------------------------------------ PNG via Chrome headless
CHROME = [r"C:\Program Files\Google\Chrome\Application\chrome.exe", r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"]

def render_png(svg_path, png_path, w, h, scale=2):
    exe = next(p for p in CHROME if os.path.exists(p))
    html_path = svg_path[:-4] + ".html"
    with open(html_path, "w", encoding="utf-8") as fh:
        fh.write(f'<!doctype html><meta charset="utf-8"><style>html,body{{margin:0;background:#fff}}</style><img src="{os.path.basename(svg_path)}" width="{w}" height="{h}" style="display:block">')
    prof = os.path.join(os.path.dirname(svg_path), ".chrome-profile")
    cmd = [exe, "--headless=new", "--disable-gpu", "--hide-scrollbars", f"--user-data-dir={prof}", f"--force-device-scale-factor={scale}",
           f"--window-size={w},{h}", f"--screenshot={png_path}", "file:///" + html_path.replace("\\", "/")]
    subprocess.run(cmd, check=True, capture_output=True, timeout=90)
    os.remove(html_path)

def build(d, outdir, strict_orthogonal=None, png=True):
    if strict_orthogonal is None: strict_orthogonal = d.strict
    os.makedirs(outdir, exist_ok=True)
    err = validate(d, strict_orthogonal)
    svg = to_svg(d)
    sp = os.path.join(outdir, d.id + ".svg")
    open(sp, "w", encoding="utf-8").write(svg)
    open(os.path.join(outdir, d.id + ".drawio"), "w", encoding="utf-8").write(to_drawio(d))
    if png: render_png(sp, os.path.join(outdir, d.id + ".png"), d.view[2], d.view[3])
    return err
