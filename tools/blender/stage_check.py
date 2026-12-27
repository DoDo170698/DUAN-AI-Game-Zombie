"""Reads the stage props back from FBX and compares them with their table. -- <set folder>
Writes .tmp/asset-work/stage/_uv2.json for the overlap test (tools/blender/stage_uv_check.py)."""
import json, os, sys
import bpy
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
STAGE = os.path.join(ROOT, ".tmp", "asset-work", "stage")
name = sys.argv[sys.argv.index("--") + 1]
data = json.load(open(os.path.join(STAGE, name, name + ".json"), encoding="utf-8"))["pieces"]
bad, uv2, n, mats = 0, {}, 0, set()
for piece, d in data.items():
    for part, e in d["parts"].items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=os.path.join(STAGE, name, e["file"]), use_anim=False)
        obs = sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name)
        say = []
        if [len(o.data.polygons) for o in obs] != e["triangles"]: say.append("triangles %s" % [len(o.data.polygons) for o in obs])
        p = [obs[0].matrix_world @ v.co for v in obs[0].data.vertices]
        lo = [round(min(-q[0] for q in p), 3), round(min(q[2] for q in p), 3), round(min(-q[1] for q in p), 3)]
        if max(abs(a - b) for a, b in zip(lo, e["boundsMin"])) > 0.002: say.append("bounds %s %s" % (lo, e["boundsMin"]))
        for o in obs:
            m = {x.name.split(".")[0] for x in o.data.materials}; mats |= m
            if not m <= set(e["materials"]): say.append("materials %s" % m)
            for l in o.data.uv_layers[:1]:
                if o.data.materials and any(q.uv[0] != q.uv[0] for q in l.data): say.append("NaN")
            if e["lightmapUV"]:
                if len(o.data.uv_layers) != 2: say.append("no UV2"); continue
                l = o.data.uv_layers[1].data
                uv2[o.name] = [[list(l[i].uv) for i in f.loop_indices] for f in o.data.polygons]
        n += 1; bad += bool(say)
        if say: print("SAI", e["file"], say)
json.dump(uv2, open(os.path.join(STAGE, "_uv2.json"), "w"))
print("CHECK", n, "files, wrong:", bad, "| materials:", sorted(mats))
