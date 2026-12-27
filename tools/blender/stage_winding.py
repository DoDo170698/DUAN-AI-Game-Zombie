"""Do the faces of every kind of goods look outwards? Each one is close to convex, so a face must point away from its middle."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stage_lib as S
from env_lib import Vector
import env_lib as L
S.read_swatches(); wrong = 0
for kind in S.KINDS:
    for full in (False, True):
        for lod in (0, 1):
            P = L.Piece("t", lod, 1); S.goods(P, kind, full, True)
            lo = [min(v[i] for v in P.verts) for i in range(3)]; hi = [max(v[i] for v in P.verts) for i in range(3)]
            axis = Vector([(a + b) / 2 for a, b in zip(lo, hi)]); bad = 0
            for f in P.faces:
                p = [P.verts[i] for i in f]; n = sum((p[i].cross(p[(i + 1) % len(p)]) for i in range(len(p))), Vector())
                c = sum(p, Vector()) / len(p); d = c - axis
                if S.KINDS[kind][3] == "bottle": d.z = 0 if abs(n.normalized().z) < .9 else d.z
                bad += n.normalized().dot(d) < -1e-4
            if bad: wrong += 1; print("SAI", kind, full, lod, bad, "of", len(P.faces))
print("CHECK winding, wrong:", wrong)
