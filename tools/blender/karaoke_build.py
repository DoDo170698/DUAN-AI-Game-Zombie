"""Builds the meshes of the karaoke house: every Kr_ piece that stands in karaoke_layout.py, and the sign over the way into it.

    blender -b --factory-startup --python-exit-code 1 --python tools/blender/karaoke_build.py -- [part of a name] ...

Builds what is new or whose source has changed; with names only those pieces, whether they changed or not. Writes
MS_Env_Kr_*.fbx and karaoke.json into .tmp/asset-work/stage/karaoke; karaoke_export.py takes them from there. KR_SECONDS (240)
ends a turn in time for the next in the queue: exit code 3 says that some are left, and the next run goes on with them.
"""
import hashlib
import inspect
import json
import os
import sys
import time
import traceback

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402

from karaoke_lib import S, WORK  # noqa: E402
import karaoke_house  # noqa: E402,F401  registers its pieces
import karaoke_front  # noqa: E402,F401
import karaoke_props  # noqa: E402,F401
import karaoke_layout as Y  # noqa: E402

ALSO = ("Kr_Sign_Way",)
LIST = os.path.join(WORK, "karaoke.json")



def lightmap_uv(ob, margin=0.004):
    """As in stage_lib, for a room: hundreds of small islands, nearly all of them rectangles. Packed by their boxes, for by their
    outlines it takes a minute each; the margin of the shop pieces would eat most of the light map."""
    me = ob.data
    me.uv_layers.active = me.uv_layers.new(name="Lightmap")
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=margin, area_weight=0.0, correct_aspect=False, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(shape_method="AABB", rotate=True, margin_method="FRACTION", margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")
    me.uv_layers.active = me.uv_layers[0]; me.uv_layers[0].active_render = True


S.lightmap_uv = lightmap_uv


HERE = os.path.dirname(os.path.abspath(__file__))
# The big things first: they are what a room cannot do without.
ORDER = ("Shell", "Trim", "Front", "Frame", "Hole", "Door", "Desk", "Drinks", "Sofa", "Table", "Cabinet", "TV", "Selector", "Neon", "Speaker", "Chandelier", "MirrorBall", "Set")


def digest(*names):
    return hashlib.md5(b"".join(open(os.path.join(HERE, n + ".py"), "rb").read() for n in names)).hexdigest()


SHARED = digest("env_lib", "stage_lib", "karaoke_lib", "karaoke_materials") + hashlib.md5(open(os.path.join(WORK, "tex", "rects.json"), "rb").read()).hexdigest()


def source(name, f):
    """What a piece is made of: its own lines, the shared ones, and the whole file where one function draws many pieces."""
    module = sys.modules[f.__module__].__name__
    return hashlib.md5((name + SHARED + inspect.getsource(f) + ("" if module == "karaoke_props" else digest(module, "karaoke_plan"))).encode()).hexdigest()


def rank(name):
    return next((i for i, w in enumerate(ORDER) if name.startswith("Kr_" + w)), len(ORDER)), name


def main():
    words = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    placed = sorted({p["piece"] for p in Y.PLACES if p["piece"].startswith("Kr_")} | set(ALSO))
    unknown = [n for n in placed if n not in S.PIECES]
    if unknown:
        sys.exit("KHONG CO MAU: " + ", ".join(unknown))
    old = json.load(open(LIST, encoding="utf-8")) if os.path.exists(LIST) else {}
    done, broken, left, t0, limit = {}, [], [], time.time(), float(os.environ.get("KR_SECONDS", "240"))
    for name in sorted(placed, key=rank):
        fn, meta = S.PIECES[name]; spec = fn()
        assert set(spec) == {""}, name                      # one mesh for each piece; glass is a slot of it
        f, opt = spec[""] if isinstance(spec[""], tuple) else (spec[""], {}); made = source(name, f)
        fresh = name in old and old[name].get("source") == made and os.path.isfile(os.path.join(WORK, old[name]["file"]))
        if not any(w.lower() in name.lower() for w in words) if words else fresh:
            if name in old:
                done[name] = old[name]
            continue
        if time.time() - t0 > limit:
            left.append(name)
            if name in old:
                done[name] = old[name]
            continue
        t = time.time()
        try:
            e = S.build_part(name, f, **opt)
            done[name] = dict(group=meta.get("group", ""), structural=bool(meta.get("structural")), source=made, **{k: e[k] for k in ("file", "triangles", "materials", "boundsMin", "boundsMax")})
            print("MAU %-28s %s %.1f s" % (name, e["triangles"], time.time() - t), flush=True)
        except Exception:                                   # the others are still worth having
            broken.append(name); print("HONG %s\n%s" % (name, traceback.format_exc()), flush=True)
        for o in list(bpy.data.objects):
            bpy.data.objects.remove(o)
        for me in list(bpy.data.meshes):
            bpy.data.meshes.remove(me)
        json.dump({**old, **done}, open(LIST, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    json.dump(done, open(LIST, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    if broken:
        print("HONG %d MAU: %s" % (len(broken), " ".join(broken)), flush=True)
    if left:
        print("CON %d MAU: %s" % (len(left), " ".join(left)), flush=True)
    print("XONG %d mau, %d tam giac o muc gan, %.0f s" % (len(done), sum(d["triangles"][0] for d in done.values()), time.time() - t0), flush=True)
    sys.exit(1 if broken else 3 if left else 0)


main()
