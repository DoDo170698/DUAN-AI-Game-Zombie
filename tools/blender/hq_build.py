"""Builds the library of high quality props from downloaded models: python -X utf8 -I tools/blender/hq_build.py <page or piece> ... [--step mesh,pack,export,table,sheet]

Table: hq_table.py. Steps: mesh (hq_mesh.py: place, hidden faces, detail levels), pack (hq_textures.py: atlas of the page), export (_fbx.py:
MS_Env_<piece>.fbx, the same tree Blender would write), table (EnvKit_HQ.json, same keys as EnvKit_Street.json) and sheet (a picture of
every piece of the page). Without --step everything runs. A piece whose row did not change is not worked out again; --fresh does it anyway.

Needs Python with numpy and Pillow, and Node for .tools/meshopt; no Blender, no graphics card.
Folders: GZ_ROOT the project (default: two folders up), GZ_HQ_WORK for work files (default .tmp/asset-work/hq), GZ_HQ_OUT where Assets/ is written
(default: the project).
"""
import hashlib
import json
import os
import re
import sys
import time
from concurrent.futures import ProcessPoolExecutor

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np

import _fbx
import hq_mesh
import hq_table
from hq_mesh import ROOT, WORK

OUT = os.environ.get("GZ_HQ_OUT") or ROOT
ART = "Assets/GameZombie/Art/"
VERSION = 5


def sign(row):
    keep = {k: (v.__name__ if callable(v) else v) for k, v in row.items() if k not in ("den", "grade", "page", "box", "note")}
    return hashlib.md5((str(VERSION) + repr(sorted(keep.items(), key=lambda t: t[0]))).encode()).hexdigest()


def one(name, fresh=False):
    row = hq_table.ROWS[name]
    path = os.path.join(WORK, "mesh", name + ".npz")
    if not fresh and os.path.exists(path) and hq_mesh.load(name)[2] == sign(row):
        return name, "có sẵn"
    t = time.time()
    levels, names = hq_mesh.build(name, row)
    hq_mesh.save(name, levels, names, sign(row))
    return name, "%s tam giác, %.1f s" % ("/".join(str(len(x.f)) for x in levels), time.time() - t)


def parts(names, row):
    """Material index -> what it is, for everything that does not go into the atlas."""
    out = {}
    for i, key in enumerate(names):
        label = key + "|" + hq_mesh.material(key)["name"]
        for kind in ("glass", "glow"):
            rule = row.get(kind)
            if rule and re.search(rule if isinstance(rule, str) else rule[0], label):
                out[i] = "GlassClear" if kind == "glass" else "GlowWarm" if isinstance(rule, str) else rule[1]
    return out


def unity(v): return np.stack([-v[:, 0], v[:, 2], -v[:, 1]], 1)


def pack(page, maps=True):
    """maps=False: the pictures of the page stay, only the meshes are laid on them again (a far level was rebuilt)."""
    import hq_textures
    data = {}
    for name, row in hq_table.ROWS.items():
        if row["page"] == page and not row.get("drop"):
            levels, names, _ = hq_mesh.load(name)
            size = float(np.ptp(levels[0].v, axis=0).max())                          # a small thing is held against the eye
            data[name] = (levels, names, {"den": hq_table.PAGES[page]["den"] * min(2.2, max(1.0, (0.7 / size) ** 0.6)), **row, "part": parts(names, row)})
    if maps:
        info = hq_textures.make(page, hq_table.PAGES[page], data, os.path.join(OUT, ART, "Textures", "HQ"))
    else:
        info = json.load(open(os.path.join(WORK, "pages", page + ".json"), encoding="utf-8")); before = {}
        for q in info.pop("pieces"):
            before[q["of"] or q["name"]] = before.get(q["of"] or q["name"], 0) + sum(q["triangles"])
        for name, (levels, names, row) in data.items():
            for i, key in enumerate(names):
                if i in row["part"] or before.get(name) == sum(len(x.f) for x in levels):
                    continue
                if key not in info["blocks"]:
                    raise SystemExit(f"{name}: {key} is not on the page, run the step pack")
                of = [x.uv[x.m == i] for x in levels if (x.m == i).any()]
                off = max(max(np.max(of[0].min(0) - u.min(0)), np.max(u.max(0) - of[0].max(0))) for u in of) * max(info["blocks"][key][:2]) * info["side"]
                if off > hq_textures.PAD:
                    raise SystemExit(f"{name}: a far level needs {off:.0f} more pixels of {key}, run the step pack")
    pieces, arrays = [], {}
    for name, (levels, names, row) in data.items():
        glass = [i for i, s in row["part"].items() if s.startswith("Glass")]
        for suffix in ("", "_Glass"):
            entry = dict(name=name + suffix, of=name if suffix else "", triangles=[], slots=[])
            for level, x in enumerate(levels):
                through = np.isin(x.m[x.f[:, 0]], glass)
                x = x.keep(through if suffix else ~through)
                if not len(x.f) or suffix and level:
                    continue
                kinds = np.array([row["part"].get(i, page) for i in range(len(names))])
                uv = x.uv.copy()
                for i, key in enumerate(names):
                    q = x.m == i
                    if key in info["blocks"] and i not in row["part"]:
                        t = info["blocks"][key]
                        uv[q] = uv[q] * t[:2] + t[2:]
                of = kinds[x.m[x.f[:, 0]]]
                entry["slots"] += [s for s in dict.fromkeys(of.tolist()) if s not in entry["slots"]]
                k = f"{name + suffix}/{level}/"
                arrays.update({k + "v": x.v.astype(np.float32), k + "n": x.n.astype(np.float32), k + "uv": uv.astype(np.float32), k + "f": x.f.astype(np.int32), k + "s": np.array([entry["slots"].index(s) for s in of], np.int16)})
                entry["triangles"].append(len(x.f))
                if level == 0:
                    u = unity(x.v)
                    entry.update(min=[round(float(a), 4) for a in u.min(0)], max=[round(float(a), 4) for a in u.max(0)])
            if entry["triangles"]:
                size = np.array(entry["max"]) - entry["min"]
                entry["lightmap"] = bool(size.max() > 0.9 and not suffix and not row.get("leaf"))
                boxes = row.get("box")
                if boxes is None and not suffix and row.get("on", "ground") == "ground" and size.max() > 0.45:
                    boxes = [dict(center=[round(float(a), 3) for a in (np.array(entry["min"]) + entry["max"]) / 2], size=[round(float(a), 3) for a in size])]
                entry["boxes"] = boxes or []
                pieces.append(entry)
    os.makedirs(os.path.join(WORK, "pages"), exist_ok=True)
    np.savez(os.path.join(WORK, "pages", page + ".npz"), **arrays)
    json.dump({**info, "pieces": pieces}, open(os.path.join(WORK, "pages", page + ".json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(f"{page}: {len(pieces)} mẫu, {len(info['blocks'])} khối, mật độ x{info['density']}, đầy {info['fill']:.0%}, độ sáng {info['mean']}")


def export(page):
    d = np.load(os.path.join(WORK, "pages", page + ".npz"))
    folder = os.path.join(OUT, ART, "Environment", "HQ"); os.makedirs(folder, exist_ok=True)
    pieces = json.load(open(os.path.join(WORK, "pages", page + ".json"), encoding="utf-8"))["pieces"]
    for p in pieces:
        full, count, objects = "MS_Env_" + p["name"], len(p["triangles"]), []
        for i in range(count):
            v, n, uv, f, s = (d[f"{p['name']}/{i}/{k}"] for k in ("v", "n", "uv", "f", "s"))
            c = f.reshape(-1)
            o = dict(name=full + ("_LOD%d" % i if count > 1 else ""), v=v, f=f, n=n[c], uv=[uv[c]], uvnames=["UVMap"], slots=["M_Env_" + x for x in p["slots"]], s=s)
            if p["lightmap"] and not i:
                o["uv"].append(hq_mesh.lightmap(hq_mesh.Mesh(v.astype(float), n, uv, s, f.astype(np.int64)))); o["uvnames"].append("Lightmap")
            objects.append(o)
        _fbx.write(os.path.join(folder, full + ".fbx"), objects)
    print(f"{page}: {len(pieces)} tệp FBX")


def material(name, kind, **more):
    return {**{"name": "M_Env_" + name, "kind": kind, "baseMap": "", "normalMap": "", "maskMap": "", "emissionMap": "", "baseColor": "", "emissionColor": "", "emissionIntensity": 0, "alphaClip": 0, "metresPerTile": 0}, **more}


def table():
    """EnvKit_HQ.json from every page that has been exported."""
    old = json.load(open(os.path.join(ROOT, ART, "Environment", "EnvKit.json"), encoding="utf-8"))
    shared = {m["name"][6:]: m for m in old["materials"]}
    shared.update({m["name"][6:]: m for m in json.load(open(os.path.join(ROOT, ART, "Environment", "EnvKit_K01.json"), encoding="utf-8"))["materials"] if m["kind"] == "glass"})
    materials, pieces, used = [], [], set()
    for page in hq_table.PAGES:
        path = os.path.join(WORK, "pages", page + ".json")
        if not os.path.exists(path):
            continue
        done = []
        for p in json.load(open(path, encoding="utf-8"))["pieces"]:
            file = f"{ART}Environment/HQ/MS_Env_{p['name']}.fbx"
            if not os.path.exists(os.path.join(OUT, file)):
                continue
            used.update(p["slots"])
            done.append({"name": p["name"], "path": file, "group": "đồ", "structural": False, "triangles": p["triangles"], "min": p["min"], "max": p["max"], "slots": ["M_Env_" + s for s in p["slots"]], "of": p["of"], "offset": [0, 0, 0], "boxes": p["boxes"]})
        if done:
            base = "T_Env_" + page
            leaf = hq_table.PAGES[page].get("leaf")
            materials.append(material(page, "atlas", baseMap=base + ("_BC.png" if leaf else "_BC.jpg"), normalMap=base + "_N.jpg", maskMap=base + "_MOS.png", alphaClip=leaf or 0))
            pieces += done
    for name in sorted(used - set(hq_table.PAGES)):
        if name not in shared:
            raise SystemExit("no such material in the kit: " + name)
        materials.append(shared[name])
    path = os.path.join(OUT, ART, "Environment", "EnvKit_HQ.json")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, "w", encoding="utf-8", newline="\n").write(json.dumps({"materials": materials, "pieces": pieces}, ensure_ascii=False, indent=1))
    print(f"EnvKit_HQ.json: {len(pieces)} mẫu, {len(materials)} vật liệu")


def main():
    words, steps, fresh = [], ["mesh", "pack", "export", "table", "sheet"], False
    args = iter(sys.argv[1:])
    for a in args:
        if a == "--step":
            steps = next(args).split(",")
        elif a == "--fresh":
            fresh = True
        else:
            words.append(a)
    names = [n for n, r in hq_table.ROWS.items() if (r["page"] in words or n in words or n[3:] in words) and not r.get("drop")]
    pages = list(dict.fromkeys(hq_table.ROWS[n]["page"] for n in names))
    if "mesh" in steps:
        with ProcessPoolExecutor(min(int(os.environ.get("GZ_JOBS", 4)), max(1, len(names)))) as pool:
            jobs = [(n, pool.submit(one, n, fresh)) for n in names]
            bad = 0
            for n, j in jobs:
                try:
                    print("  %-28s %s" % j.result(), flush=True)
                except Exception as e:
                    bad += 1
                    print("  !!", n, type(e).__name__, e, flush=True)
            if bad:
                raise SystemExit(1)
    for page in pages:
        if "pack" in steps or "remap" in steps:
            pack(page, "pack" in steps)
        if "export" in steps:
            export(page)
        if "sheet" in steps:
            import hq_sheet
            hq_sheet.page(page, OUT)
    if "table" in steps:
        table()


if __name__ == "__main__":
    main()
