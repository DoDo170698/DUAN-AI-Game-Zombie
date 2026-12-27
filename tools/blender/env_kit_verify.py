"""Reads every exported file back and checks it against kit.json, 07-rendering-plan.md section 5 and the grey-box sizes.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\env_kit_verify.py
Writes verify.json beside kit.json. Exit code 1 when a check fails.
"""
import glob, json, os, struct, sys
import bpy
from io_scene_fbx import parse_fbx

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
ENV = os.path.join(ROOT, ".tmp", "asset-staging", "processed", "environment")
KIT = json.load(open(os.path.join(ENV, "kit.json"), encoding="utf-8"))
MODULE = {"tường", "mặt tiền", "khung cửa", "tầng trên", "nền", "mái", "cổng", "biển hiệu"}
MAX = {"vật cản lớn": 15000, "đạo cụ lớn": 15000}          # 07 5.1: large 8-15k; modules and small props 3k
WALL_FACE, SLACK = 0.15, 0.051                               # 03 section 4: art may differ from the collider by 5 cm
errors, report = [], {}


def err(piece, text):
    errors.append(f"{piece}: {text}")


def raw_nodes(path):
    root, _ = parse_fbx.parse(path)
    unit, scales = None, []
    for e in root.elems:
        if e.id == b"GlobalSettings":
            for p in e.elems[1].elems if len(e.elems) > 1 else e.elems[0].elems:
                if p.props and p.props[0] == b"UnitScaleFactor":
                    unit = p.props[-1]
        if e.id == b"Objects":
            for m in e.elems:
                if m.id == b"Model":
                    for q in m.elems:
                        if q.id == b"Properties70":
                            for p in q.elems:
                                if p.props[0] in (b"Lcl Scaling", b"Lcl Rotation"):
                                    scales.append((p.props[0].decode(), tuple(round(x, 4) for x in p.props[-3:])))
    return unit, scales


def png_size(path):
    with open(path, "rb") as f:
        return struct.unpack(">II", f.read(24)[16:24])


# Textures.
used, vram = set(), 0.0
for name, d in KIT["materials"].items():
    for key in ("baseMap", "normalMap", "maskMap", "emissionMap"):
        if key in d:
            p = os.path.join(ENV, "Materials", d[key])
            if not os.path.exists(p):
                err(name, "thiếu " + d[key]); continue
            used.add(d[key])
            w, h = png_size(p)
            if w != h or w & (w - 1) or w > 2048:
                err(name, f"{d[key]} cỡ {w}x{h}")
            if key == "baseMap" and "metresPerTile" in d and not 500 <= w / d["metresPerTile"] <= 1100:
                err(name, f"mật độ {w / d['metresPerTile']:.0f} px/m")
for f in used:
    vram += (png_size(os.path.join(ENV, "Materials", f))[0] / 1024) ** 2 * 4 / 3
UNITY_ONLY = ("T_Env_PaintWorn_", "T_Env_Puddle_")            # materials made by EnvMaterials.cs, not by a mesh of this kit
extra = sorted(f for f in set(os.path.basename(p) for p in glob.glob(os.path.join(ENV, "Materials", "*.png"))) - used if not f.startswith(UNITY_ONLY))
if extra:
    err("Materials", "tệp thừa: " + ", ".join(extra))

on_disk = {os.path.relpath(p, ENV).replace("\\", "/") for p in glob.glob(os.path.join(ENV, "Meshes", "**", "*.fbx"), recursive=True)}
listed = {p["file"] for p in KIT["pieces"].values()} | {p["collision"]["file"] for p in KIT["pieces"].values() if "collision" in p}
if on_disk != listed:
    err("Meshes", f"lệch với kit.json: {sorted(on_disk ^ listed)}")

bpy.ops.wm.read_factory_settings(use_empty=True)
total = 0
for name, d in KIT["pieces"].items():
    path = os.path.join(ENV, d["file"])
    unit, scales = raw_nodes(path)
    if unit != 100.0:
        err(name, f"UnitScaleFactor {unit}")
    for k, v in scales:
        if v != ((1.0, 1.0, 1.0) if k == "Lcl Scaling" else (0.0, 0.0, 0.0)):
            err(name, f"{k} = {v}")
    bpy.ops.import_scene.fbx(filepath=path, use_anim=False)
    obs = sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name)
    bpy.context.view_layer.update()
    tris = [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs]
    if tris != d["triangles"]:
        err(name, f"tam giác {tris} khác kit.json {d['triangles']}")
    if len(obs) > 1 and [o.name for o in obs] != [f"MS_Env_{name}_LOD{i}" for i in range(len(obs))]:
        err(name, "tên LOD sai")
    if tris[0] > MAX.get(d["group"], 3000):
        err(name, f"{tris[0]} tam giác, vượt {MAX.get(d['group'], 3000)}")
    if tris[0] >= 500 and len(tris) < 2:
        err(name, "từ 500 tam giác mà thiếu LOD")
    if len(d["materialSlots"]) > 8:
        err(name, f"{len(d['materialSlots'])} khe vật liệu")
    for o in obs:
        me = o.data
        slots = [m.name.split(".")[0] for m in me.materials]
        if any(s not in KIT["materials"] for s in slots) or not set(slots) <= set(d["materialSlots"]):
            err(name, f"khe vật liệu lạ {slots}")
        used_slots = {p.material_index for p in me.polygons}
        if o is obs[0] and slots != d["materialSlots"]:
            err(name, "thứ tự khe khác kit.json")
        if len(me.uv_layers) != (2 if d["lightmapUV"] else 1):
            err(name, f"{len(me.uv_layers)} lớp UV")
        for p in me.polygons:
            if slots[p.material_index] in ("M_Env_Swatch", "M_Env_Signs", "M_Env_Home", "M_Env_TVStatic"):
                if any(not -0.001 <= c <= 1.001 for i in p.loop_indices for c in me.uv_layers[0].data[i].uv):
                    err(name, "UV atlas ra ngoài 0..1"); break
        if d["lightmapUV"] and any(not -0.001 <= c <= 1.001 for l in me.uv_layers[1].data for c in l.uv):
            err(name, "UV2 ra ngoài 0..1")
        if sum(1 for p in me.polygons if p.area < 1e-9):
            err(name, "có tam giác suy biến")
    v = [obs[0].matrix_world @ x.co for x in obs[0].data.vertices]
    U = [(-p.x, p.z, -p.y) for p in v]
    lo, hi = [min(p[i] for p in U) for i in range(3)], [max(p[i] for p in U) for i in range(3)]
    if any(abs(a - b) > 0.002 for a, b in zip(lo + hi, d["boundsMin"] + d["boundsMax"])):
        err(name, "hộp bao khác kit.json")
    # Relief of wall fronts at body height, and blocking props against the collider they replace.
    if d["group"] in ("tường", "mặt tiền") and d["pivot"].startswith("giữa đáy, trên trục"):
        z = max((p[2] for p in U if p[1] < 2.4), default=0)
        d_out = z - WALL_FACE
        if d_out > SLACK:
            err(name, f"nhô {d_out:.3f} m dưới 2,4 m")
        report.setdefault("wallRelief", {})[name] = round(d_out, 3)
    if d["group"] == "vật cản lớn":
        b = d["collision"]["boxes"][0]
        over = 0.0
        for p in U:
            if p[1] < min(1.9, b["size"][1] + 0.05):
                over = max(over, *(abs(p[i] - b["center"][i]) - b["size"][i] / 2 for i in (0, 2)))
        report.setdefault("propOverCollider", {})[name] = round(over, 3)
        if over > SLACK:
            err(name, f"nhô khỏi collider {over:.3f} m")
    elif d["cover"] and d["group"] == "đạo cụ lớn" and "collision" not in d:
        err(name, "che chắn mà thiếu va chạm")
    total += tris[0]
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)

groups = {}
for d in KIT["pieces"].values():
    g = groups.setdefault(d["group"], dict(pieces=0, maxLOD0=0)); g["pieces"] += 1; g["maxLOD0"] = max(g["maxLOD0"], d["triangles"][0])
report.update(pieces=len(KIT["pieces"]), materials=len(KIT["materials"]), textures=len(used), vramMB=round(vram, 1), lod0Total=total, groups=groups, errors=errors)
json.dump(report, open(os.path.join(ENV, "verify.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("VERIFY", json.dumps({k: v for k, v in report.items() if k != "errors"}, ensure_ascii=False))
print("\n".join("VERIFY LỖI " + e for e in errors) or "VERIFY ĐẠT")
sys.exit(1 if errors else 0)
