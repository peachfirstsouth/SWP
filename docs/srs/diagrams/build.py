import sys, os, importlib
here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(here, "lib")); sys.path.insert(0, os.path.join(here, "src"))
import dg
ids = sys.argv[1:] or []
out = os.path.join(here, "out"); bad = 0
for i in ids:
    d = importlib.import_module(i).make()
    err = dg.build(d, out)
    print(f"{d.id}: {len(d.nodes)} nodes, {len(d.edges)} edges, {d.w}x{d.h}px  ->  {'OK 0 errors' if not err else str(len(err))+' ERRORS'}")
    for e in err: print("   ", e)
    bad += len(err)
sys.exit(1 if bad else 0)
