"""The mesh of a zombie out of its FBX without Blender, for the texture tools: rest pose, UV, normals, bone weights.

    python -X utf8 -I tools/zombie_mesh.py Special_Helmet Special_Guard ... [--lod 0] [--from <folder>] [--to <folder>]

Writes .tmp/art/outfits/src/<Body>.npz as zombie_mesh_dump.py does (that one also measures how open each point is to the sky; without it
zombie_paint.py works that out itself). X = the body's left, Y = back, Z = up, metres.
"""
import importlib.util
import os
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = Path(os.environ.get("GZ_ROOT") or HERE.parent)
ART = ROOT / "Assets/GameZombie/Art/Characters/Zombies"
CLEAN = ROOT / ".tmp/asset-staging/processed/zombies"                      # the ordinary bodies as they were before zombie_shape.py
SRC = ROOT / ".tmp/art/outfits/src"
sys.dont_write_bytecode = True


def fbx():
    path = next(p for p in (HERE / "blender/_fbx.py", ROOT / "tools/blender/_fbx.py") if p.exists())
    spec = importlib.util.spec_from_file_location("_fbx", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def kid(node, name):
    return next((k for k in node[2] if k[0] == name), None)


def value(node, name):
    k = kid(node, name)
    return None if k is None else k[1][0]


def turn(a):
    """From the Y-up axes of the file to the Z-up axes of the tools."""
    a = np.asarray(a, np.float64)
    return np.stack((a[..., 0], -a[..., 2], a[..., 1]), -1)


def read(path, lod=0):
    tree = {n[0]: n for n in fbx().read(str(path))}
    objects = {n[1][0]: n for n in tree["Objects"][2] if n[1]}
    above, below = {}, {}
    for _, (kind, a, b, *_rest), _k in tree["Connections"][2]:
        above.setdefault(a, []).append(b)
        below.setdefault(b, []).append(a)
    title = lambda n: n[1][1].split("\0")[0]
    geo = next(n for n in objects.values() if n[0] == "Geometry" and title(n).endswith(f"_LOD{lod}"))
    v = value(geo, "Vertices").reshape(-1, 3)
    loop = value(geo, "PolygonVertexIndex")
    ends = np.flatnonzero(loop < 0)
    corner = np.where(loop < 0, ~loop, loop)
    assert (np.diff(np.r_[-1, ends]) == 3).all(), "triangles only"
    tri = corner.reshape(-1, 3).astype(np.int32)
    def layer(name, data, index, width):
        n = kid(geo, name)
        a = value(n, data).reshape(-1, width)
        i = value(n, index)
        per = value(n, "MappingInformationType")
        a = a if i is None else a[i]
        return a if per == "ByPolygonVertex" else a[corner]
    uv = layer("LayerElementUV", "UV", "UVIndex", 2).reshape(-1, 3, 2).astype(np.float32)
    n_ = layer("LayerElementNormal", "Normals", "NormalsIndex", 3)
    skins = [objects[i] for i in below[geo[1][0]] if objects[i][0] == "Deformer"]
    bones, w, heads, world = [], [], [], None
    for c in below[skins[0][1][0]]:
        c = objects[c]
        if c[0] != "Deformer" or c[1][2] != "Cluster":
            continue
        link = value(c, "TransformLink").reshape(4, 4).T
        world = link @ value(c, "Transform").reshape(4, 4).T
        i, a = value(c, "Indexes"), value(c, "Weights")
        col = np.zeros(len(v), np.float32)
        if i is not None:
            col[i] = a
        bones.append(title(c)); w.append(col); heads.append(link[:3, 3])
    pos = turn(v @ world[:3, :3].T + world[:3, 3])
    nor = np.zeros_like(pos)
    np.add.at(nor, corner, turn(n_ @ world[:3, :3].T))
    nor /= np.maximum(np.linalg.norm(nor, axis=1, keepdims=True), 1e-9)
    mat = kid(geo, "LayerElementMaterial")
    part = value(mat, "Materials")
    return dict(pos=pos.astype(np.float32), tri=tri, uv=uv, w=np.stack(w, 1), bones=np.array(bones), heads=turn(np.array(heads)).astype(np.float32),
                nor=nor.astype(np.float32), part=np.broadcast_to(part, len(tri)).astype(np.int16))


def main():
    a, lod, source, to = sys.argv[1:], 0, None, SRC
    if "--to" in a:
        i = a.index("--to")
        to, a = Path(a[i + 1]), a[:i] + a[i + 2:]
    if "--lod" in a:
        i = a.index("--lod")
        lod, a = int(a[i + 1]), a[:i] + a[i + 2:]
    if "--from" in a:
        i = a.index("--from")
        source, a = Path(a[i + 1]), a[:i] + a[i + 2:]
    to.mkdir(parents=True, exist_ok=True)
    for name in a:
        d = read((source or (ART if name.startswith("Special_") else CLEAN)) / name / f"MS_{name}.fbx", lod)
        np.savez_compressed(to / f"{name}.npz", **d)
        print(name, len(d["pos"]), "points", len(d["tri"]), "triangles", len(d["bones"]), "bones, parts", np.unique(d["part"]), d["pos"].min(0).round(2), d["pos"].max(0).round(2))


if __name__ == "__main__":
    main()
