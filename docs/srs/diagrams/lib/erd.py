"""ERD helpers: entity boxes and dashed 'ghost' references to entities drawn on another page."""
from dg import *

def ent(d, id, x, y, w, title, rows):
    h = 28 + 10 + 18 * len(rows)
    return d.node(id, "entity", x=x, y=y, w=w, h=h, text=title, rows=rows, fill=TEAL)

def ghost(d, id, x, y, w, title, h=40):
    return d.node(id, "ghost", x=x, y=y, w=w, h=h, text=title)

def rel(d, id, a, b, sp, dp, label, ca, cb, **kw):
    return d.edge(id, a, b, sp=sp, dp=dp, label=label, cs=ca, cd=cb, arrow="none", **kw)

def page(id, w, h):
    d = Diagram(id, id, w, h)
    return d
