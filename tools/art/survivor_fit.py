"""Checks on a survivor with gear, without Unity and without Blender.

    python -X utf8 -I tools/art/survivor_fit.py poses Nurse [--states low,aim] [--deep 15]
    python -X utf8 -I tools/art/survivor_fit.py rig Nurse --new <folder with Survivor_*>

poses: how far gear and body go through each other in every pose, on top of what already touches in the bind pose; and how far
       behind the chest joint a gun must hang so that it lies on the bag and not in it (SurvivorGear.cs).
rig:   the FBX keeps the nodes, rest transforms, bind matrices, mesh names and vertex groups of the file the game has now.
"""
import argparse
import importlib
import os
import sys
import types

import numpy as np
from scipy.spatial import cKDTree

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), "blender")]
import survivor_pose as sp  # noqa: E402
from _wrinkles import unit  # noqa: E402

ROOT = os.environ.get("GZ_ROOT") or os.path.dirname(os.path.dirname(HERE))
WORK = os.path.join(ROOT, ".tmp", "asset-work", "gear")
SURVIVORS = sp.originals()
STATES = "low,ready,aim,walk,sprint,crouch,crouchwalk,revive,heal,air,downed,dead,falling,turned"
PHASES = {"walk": (0, .25, .5, .75), "sprint": (0, .25, .5, .75), "crouchwalk": (0, .5)}
LENGTH = {"Rifle": (.30, .62), "Shotgun": (.30, .66)}            # metres of gun behind and before its own middle


class Skin:
    def __init__(self, co, tri, w, step=.012):
        self.co, self.tri, self.w = co.astype(float), tri, w / w.sum(1, keepdims=True)
        p = self.co[tri]
        long = np.max([np.linalg.norm(p[:, a] - p[:, b], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))], 0)
        k = np.clip(np.ceil(long / step).astype(int), 1, 40)
        self.t, self.b = [], []
        for n in np.unique(k):
            g = np.array([(i, j, n - i - j) for i in range(n + 1) for j in range(n + 1 - i)], float) / n
            on = np.flatnonzero(k == n)
            self.t.append(np.repeat(on, len(g)))
            self.b.append(np.tile(g, (len(on), 1)))
        self.t, self.b = np.concatenate(self.t), np.concatenate(self.b)

    def put(self, M):
        """Vertices, sample points on the skin and their normals in a pose."""
        blend = np.einsum("vb,bij->vij", self.w, M)
        v = np.einsum("vij,vj->vi", blend, np.c_[self.co, np.ones(len(self.co))])[:, :3]
        f = v[self.tri]
        n = unit(np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0]))
        return v, (f[self.t] * self.b[..., None]).sum(1), n[self.t]


def inside(points, samples, normals, reach=.10):
    """Depth of points under a surface (0 outside), from the nearest samples that agree about the side."""
    d, i = cKDTree(samples).query(points, 6, distance_upper_bound=reach)
    ok = np.isfinite(d)
    j = np.where(ok, i, 0)
    side = np.einsum("qkc,qkc->qk", points[:, None] - samples[j], normals[j])
    under = ok[:, 0] & (np.where(ok, side, -9).max(1) < 0)         # behind all of the nearest pieces of surface
    return np.where(under, np.where(ok[:, 0], d[:, 0], 0), 0)


def poses(a):
    folder = os.path.join(WORK, a.name)
    z, g = np.load(os.path.join(folder, "body.npz")), np.load(os.path.join(folder, "low.npz"))
    bones = [str(b) for b in z["bones"]]
    path = os.path.join(folder, "cloth.npz")
    c = np.load(path) if os.path.exists(path) else None
    body = Skin(c["co0"], c["tri0"], c["w0"]) if c is not None else Skin(z["co"], z["tri"], z["w"])
    gear = Skin(g["co"], g["tri"], g["w"])
    names = [str(n) for n in g["names"]]
    piece = np.zeros(len(g["co"]), int)
    piece[g["tri"].ravel()] = np.repeat(g["piece"], 3)
    limb = body.w[:, [i for i, b in enumerate(bones) if any(x in b for x in ("Arm", "Forearm", "Hand", "Finger", "Thigh", "Calf"))]].sum(1) > .5
    who = sp.Body(a.name)
    main = body.w.argmax(1)

    def depths(M):
        gv, gs, gn = gear.put(M)
        bv, bs, bn = body.put(M)
        return inside(gv, bs, bn), inside(bv, gs, gn, .16), bv, gs
    rest = depths(np.tile(np.eye(4), (len(bones), 1, 1)))
    bad = 0
    print(f"POSES {a.name}: {len(gear.co)} gear and {len(body.co)} body points; bind pose: gear {rest[0].max() * 1000:.0f} mm under the clothes at most")
    for state in a.states.split(","):
        worst, arms, what = {}, 0.0, ""
        for phase in PHASES.get(state, (.2,)):
            moves = who.pose(state, a.gun, phase=phase)
            M = np.array([moves.get(b, np.eye(4)) for b in bones])
            in_body, in_gear, bv, gs = depths(M)
            more = (in_body - rest[0]) * 1000
            for k, n in enumerate(names):
                on = piece == k
                if on.any() and more[on].max() > a.deep:
                    worst[n] = max(worst.get(n, (0, 0)), (more[on].max(), int((more[on] > a.deep).sum())))
            extra = (in_gear - rest[1]) * 1000
            k = np.flatnonzero(limb)[extra[limb].argmax()]
            if extra[k] > arms:
                arms = extra[k]
                what = f" ({bones[main[k]].replace('Bip01 ', '')} in {names[g['piece'][gear.t[cKDTree(gs).query(bv[k])[1]]]]}, {int((extra[limb] > 20).sum())} points over 20 mm)"
        bad += len(worst) + (arms > 40)
        print(f"  {state:10s} arms and legs {arms:3.0f} mm into the gear" + ("" if arms <= 40 else " !") + (what if arms > 20 else "") + "; "
              + (", ".join(f"{n} {d:.0f} mm ({k})" for n, (d, k) in sorted(worst.items(), key=lambda q: -q[1][0])) or "gear stays out of the body"))
    # a gun across the back: along the line SurvivorBody.Stow uses, how far back is the bag?
    chest = z["heads"][bones.index("Bip01 Spine2")]
    ahead, r = np.array([.42, 0, -.9]) / np.hypot(.42, .9), a.radius      # Blender's axes: Unity's x is mirrored
    at = chest + np.array([-.07, 0, .02])
    back, front = LENGTH.get(a.gun, (.30, .62))
    line = at + ahead * np.linspace(-back, front, 60)[:, None]
    _, gs, _ = gear.put(np.tile(np.eye(4), (len(bones), 1, 1)))
    _, bs, _ = body.put(np.tile(np.eye(4), (len(bones), 1, 1)))
    trunk = np.vstack([gs, bs])
    trunk = trunk[(np.abs(trunk[:, 0]) < .30)]
    far = 0
    for q in line:
        off = np.hypot(trunk[:, 0] - q[0], trunk[:, 2] - q[2])
        on = off < r
        if on.any():
            far = max(far, (trunk[on, 1] - chest[1] + np.sqrt(np.maximum(r * r - off[on] ** 2, 0)) * .8).max())
    print(f"STOW {a.name}: z = -{far:.3f} (chest joint at {chest.round(3)})")
    print("POSES", "OK" if not bad else f"{bad} to look at", a.name)


def fbx(path):
    """Nodes, bind matrices and meshes of a binary FBX, with Blender's own reader."""
    folder = os.path.join(ROOT, ".tools", "blender", "4.5", "scripts", "addons_core", "io_scene_fbx")
    if "fbxread" not in sys.modules:
        q = types.ModuleType("fbxread")                              # its __init__ wants Blender, the reader itself does not
        q.__path__ = [folder]
        sys.modules["fbxread"] = q
    root, _ = importlib.import_module("fbxread.parse_fbx").parse(path)
    find = lambda e, name: [x for x in e.elems if x and x.id == name]
    text = lambda b: b.split(b"\x00\x01")[0].decode()
    objects = find(root, b"Objects")[0]
    model, geometry, cluster = {}, {}, {}
    for e in objects.elems:
        if e.id == b"Model":
            props = {}
            for q in find(e, b"Properties70"):
                for r in q.elems:
                    if r.props[0].startswith(b"Lcl ") or r.props[0] in (b"PreRotation", b"PostRotation", b"RotationOrder"):
                        props[r.props[0].decode()] = np.array(r.props[4:], float)
            model[e.props[0]] = (text(e.props[1]), e.props[2].decode(), props)
        elif e.id == b"Geometry":
            slots = find(e, b"LayerElementMaterial")
            geometry[e.props[0]] = len(np.unique(np.array(find(slots[0], b"Materials")[0].props[0]))) if slots else 1
        elif e.id == b"Deformer" and e.props[2] == b"Cluster":
            m = lambda n: np.array(find(e, n)[0].props[0], float)
            cluster[e.props[0]] = m(b"TransformLink"), m(b"Transform")
    up, bone_of = {}, {}
    for c in find(root, b"Connections")[0].elems:
        child, parent = c.props[1], c.props[2]
        if child in model and parent in model:
            up[model[child][0]] = model[parent][0]
        if child in model and parent in cluster:
            bone_of[parent] = model[child][0]
    scale = {p.props[0].decode(): p.props[4] for q in find(find(root, b"GlobalSettings")[0], b"Properties70") for p in q.elems if p.props[0] in (b"UnitScaleFactor", b"UpAxis", b"FrontAxis", b"CoordAxis")}
    return dict(nodes={n: (t, up.get(n, ""), p) for n, t, p in model.values()}, links={bone_of[k]: v for k, v in cluster.items() if k in bone_of}, slots=sorted(geometry.values()), settings=scale)


def rig(a):
    name = f"Survivor_{a.name}"
    old, new = (fbx(os.path.join(f, name, f"MS_{name}.fbx")) for f in (SURVIVORS, a.new))
    faults = []
    if old["settings"] != new["settings"]:
        faults.append(f"settings {old['settings']} -> {new['settings']}")
    lost, more = set(old["nodes"]) - set(new["nodes"]), set(new["nodes"]) - set(old["nodes"])
    if lost or more:
        faults.append(f"nodes lost {sorted(lost)}, new {sorted(more)}")
    shift = turn = 0.0
    for n in set(old["nodes"]) & set(new["nodes"]):
        (t0, u0, p0), (t1, u1, p1) = old["nodes"][n], new["nodes"][n]
        if (t0, u0) != (t1, u1):
            faults.append(f"{n}: {t0} under {u0} -> {t1} under {u1}")
        for k in set(p0) | set(p1):
            usual = np.full(3, 1.0 if "Scal" in k else 0.0)          # what a file leaves out
            d = np.abs(p0.get(k, usual) - p1.get(k, usual)).max()
            if k == "Lcl Rotation" and d > 180:
                d = abs(d - 360)
            if "Trans" in k:
                shift = max(shift, d)
            else:
                turn = max(turn, d)
    link = 0.0
    for n in set(old["links"]) & set(new["links"]):
        link = max(link, np.abs(old["links"][n][0] - new["links"][n][0]).max())
    gone = set(old["links"]) - set(new["links"])
    if gone:
        faults.append(f"bones without skin now: {sorted(gone)}")
    if shift > .002 or turn > .01 or link > .002:
        faults.append("transforms moved")
    print(f"RIG {a.name}: {len(new['nodes'])} nodes, {len(new['links'])} skinned bones, unit {new['settings'].get('UnitScaleFactor')}; largest change: place {shift:.5f}, turn {turn:.5f}, bind matrix {link:.5f}; "
          f"slots per mesh {old['slots']} -> {new['slots']}")
    print("RIG", "OK" if not faults else "FAILED", a.name, *faults, sep="\n   " if faults else " ")
    return 1 if faults else 0


def main():
    p = argparse.ArgumentParser()
    p.add_argument("what", choices=("poses", "rig"))
    p.add_argument("name")
    p.add_argument("--states", default=STATES)
    p.add_argument("--gun", default="Rifle")
    p.add_argument("--deep", type=float, default=15, help="millimetres that count")
    p.add_argument("--radius", type=float, default=.045, help="half the thickness of a gun on the back")
    p.add_argument("--new", default=os.path.join(ROOT, ".tmp", "v07", "people", "out", "Assets", "GameZombie", "Art", "Characters", "Survivors"))
    a = p.parse_args()
    sys.exit(poses(a) if a.what == "poses" else rig(a))


if __name__ == "__main__":
    main()
