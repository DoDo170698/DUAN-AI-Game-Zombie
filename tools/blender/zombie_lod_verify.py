"""Re-import an exported zombie FBX and check it against its JSON report and the budget.

  tools\\blender.cmd -b --factory-startup --python-exit-code 1 \
      --python tools\\blender\\zombie_lod_verify.py -- --report DIR\\MS_X.json

Results are written to the "verification" section of the same JSON. Exit code 1 on failure.
"""
import argparse
import datetime
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _atlas as atlas  # noqa: E402
import _clips as clips  # noqa: E402
import _lodlib as lib  # noqa: E402


def raw_fbx_facts(path):
    """Read axis, unit and node transforms straight from the file, without any importer conversion."""
    from io_scene_fbx import parse_fbx
    root, version = parse_fbx.parse(path)

    def props(elem):
        out = {}
        for block in elem.elems:
            if block and block.id == b"Properties70":
                for p in block.elems:
                    out[p.props[0]] = p.props[4:]
        return out

    facts = {"version": version, "models": {}, "geometryY": None}
    lo, hi = np.inf, -np.inf
    for top in root.elems:
        if top is None:
            continue
        if top.id == b"GlobalSettings":
            p = props(top)
            facts["unitScaleFactor"] = p[b"UnitScaleFactor"][0]
            facts["upAxis"], facts["upSign"] = p[b"UpAxis"][0], p[b"UpAxisSign"][0]
        if top.id == b"Objects":
            for ob in top.elems:
                if ob and ob.id == b"Model" and ob.props[2] != b"LimbNode":
                    p = props(ob)
                    name = ob.props[1].split(b"\0")[0].decode()
                    facts["models"][name] = {
                        "translation": [round(x, 6) for x in p.get(b"Lcl Translation", (0, 0, 0))],
                        "rotation": [round(x, 6) for x in p.get(b"Lcl Rotation", (0, 0, 0))],
                        "scale": [round(x, 6) for x in p.get(b"Lcl Scaling", (1, 1, 1))]}
                if ob and ob.id == b"Geometry":
                    for e in ob.elems:
                        if e and e.id == b"Vertices":
                            y = np.array(e.props[0]).reshape(-1, 3)[:, 1]
                            lo, hi = min(lo, y.min()), max(hi, y.max())
    facts["geometryY"] = [round(float(lo), 4), round(float(hi), 4)]
    return facts


def signed_volume(co, tris):
    return sum(co[a].dot(co[b].cross(co[c])) for a, b, c in tris) / 6.0


def corner_uvs(mesh):
    out = np.empty(len(mesh.loops) * 2, np.float32)
    mesh.uv_layers[0].data.foreach_get("uv", out)
    return out.reshape(-1, 3, 2)


def uv_overlap(mesh, size=1024):
    """Shares of drawn texels used twice: (by mistake, on purpose).

    Purpose = two loose parts sharing one picture: eyeballs, front and back copies of a hair card.
    Anything overlapping within one part, or with the body itself, is a mistake.
    """
    uv = corner_uvs(mesh) * size
    parts = lib.islands(mesh)
    biggest = max(p[0] for p in parts)
    solid, loose = np.zeros((size, size), np.int32), np.zeros((size, size), np.int32)
    bad = np.zeros((size, size), bool)
    for count, _, faces in parts:
        cover = atlas.coverage(uv[faces], size, size)
        bad |= cover > 1
        if count >= 0.1 * biggest:
            solid += cover > 0
        else:
            loose += cover > 0
    bad |= (solid > 1) | ((solid > 0) & (loose > 0))
    used = max(1, int(((solid + loose) > 0).sum()))
    return round(float(bad.sum()) / used, 5), round(float(((loose > 1) & ~bad).sum()) / used, 5)


def atlas_colour_error(report, folder, lod0):
    """Colour at every LOD0 triangle centre: source texture through source UVs against atlas through atlas UVs."""
    bc = next((m for m in report["atlas"]["maps"] if m["file"].endswith("_BC.png")), None)
    if not bc or report["source"]["triangles"] != len(lod0.polygons) or not os.path.exists(report["source"]["file"]):
        return None
    new_uv = corner_uvs(lod0).mean(axis=1)
    picture = atlas.read_image(bpy.data.images.load(os.path.join(folder, bc["file"])))
    lib.import_model(os.path.abspath(report["source"]["file"]))
    skip = {l["mesh"] for l in report["lods"]}
    found = [o for o in bpy.data.objects if o.type == "MESH" and o.name not in skip and o.find_armature()]
    if len(found) != 1 or len(found[0].data.polygons) != len(lod0.polygons):
        return None
    mesh = found[0].data
    old_uv = corner_uvs(mesh).mean(axis=1)
    slot = np.array([p.material_index for p in mesh.polygons])

    def sample(img, uv):
        h, w = img.shape[:2]
        # 3x3 source texels average out the size difference between source and atlas.
        x, y = (uv[:, 0] * w).astype(int), (uv[:, 1] * h).astype(int)
        return np.mean([img[np.clip(y + b, 0, h - 1), np.clip(x + a, 0, w - 1)]
                        for a in (-1, 0, 1) for b in (-1, 0, 1)], axis=0)

    got = sample(picture, new_uv)
    want = np.zeros_like(got)
    seen = np.zeros(len(slot), bool)
    for m, info in enumerate(report["sourceMaterials"]):
        tex = info["textures"].get("Base Color")
        if tex and tex["path"]:
            f = slot == m
            want[f] = sample(atlas.read_image(bpy.data.images.load(os.path.abspath(tex["path"]))), old_uv[f])
            if "Alpha" not in info["textures"]:
                want[f, 3] = 1
            seen |= f
    d = np.abs(got - want)[seen].max(axis=1) * 255
    return {"median": round(float(np.median(d)), 1), "p95": round(float(np.percentile(d, 95)), 1),
            "triangles": int(seen.sum())}


def check_clip(file, clip, report, body):
    """Largest joint distance between the re-imported clip and the poses written down by the build, in metres."""
    new = clips.import_with_animation(file)
    arm = next(o for o in new if o.type == "ARMATURE")
    if sorted(b.name for b in arm.data.bones) != sorted(report["skeleton"]["names"]):
        return float("inf")
    for b in arm.data.bones:  # same rest pose as the body, or the clip plays wrong on it
        here, there = arm.matrix_world @ b.matrix_local, body.matrix_world @ body.data.bones[b.name].matrix_local
        if max(abs(x - y) for r, s in zip(here, there) for x, y in zip(r, s)) > 1e-3:
            print(f"CLIP {clip['name']}: rest pose of {b.name} differs from the body")
            return float("inf")
    action = arm.animation_data.action
    start, worst = action.frame_range[0], 0.0
    if int(round(action.frame_range[1] - start)) + 1 != clip["frames"]:
        return float("inf")
    for frame, joints in clip["jointCheck"].items():
        bpy.context.scene.frame_set(int(round(start + int(frame))))
        for name, p in joints.items():
            here = (arm.matrix_world @ arm.pose.bones[name].matrix).translation
            worst = max(worst, (here - Vector((p[0], -p[2], p[1]))).length)  # Y up -> Z up
    for ob in new:
        bpy.data.objects.remove(ob)
    return worst


def main():
    p = argparse.ArgumentParser(prog="zombie_lod_verify")
    p.add_argument("--report", required=True)
    args = p.parse_args(lib.script_args())
    path = os.path.abspath(args.report)
    report = lib.load_report(path)
    budget = report["budget"]
    fbx = os.path.join(os.path.dirname(path), report["fbx"])
    failures, per_lod = [], []

    def check(ok, message):
        if not ok:
            failures.append(message)
        return bool(ok)

    raw = raw_fbx_facts(fbx)
    identity = all(m["translation"] == [0, 0, 0] and m["rotation"] == [0, 0, 0] and m["scale"] == [1, 1, 1]
                   for m in raw["models"].values())
    check(raw["unitScaleFactor"] == 100.0, f"UnitScaleFactor {raw['unitScaleFactor']}, expected 100 (metres)")
    check(raw["upAxis"] == 1 and raw["upSign"] == 1, "file is not Y up")
    check(identity, "root nodes carry a transform")

    lib.reset_scene()
    lib.import_model(fbx)
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name)
    check(len(arms) == 1, f"{len(arms)} armatures")
    check([m.name for m in meshes] == [l["mesh"] for l in report["lods"]], "mesh names differ from the report")
    arm = arms[0]
    names = [b.name for b in arm.data.bones]
    check(sorted(names) == sorted(report["skeleton"]["names"]), "bone names changed")
    check(len(names) <= budget["bones"], f"{len(names)} bones over budget")
    drift = max((arm.matrix_world @ b.head_local - Vector(report["boneRest"][b.name])).length
                for b in arm.data.bones)
    check(drift < 1e-4, f"bone rest positions moved by {drift * 1000:.3f} mm")

    lag = lib.pose_vs_rest(arm)
    check(lag < 1e-4, f"bone nodes differ from the bind pose by {lag:.5f}")
    moved = max((ob.matrix_world @ v.co - p).length for ob in meshes
                for v, p in zip(ob.data.vertices, lib.posed_coords(ob)))
    check(moved < 1e-4, f"skinning moves the undisturbed mesh by {moved * 1000:.3f} mm")

    rest = {}
    for i, ob in enumerate(meshes):
        me, expected = ob.data, report["lods"][i]
        co = [ob.matrix_world @ v.co for v in me.vertices]
        surface = lib.Surface(me, co)
        rest[ob.name] = surface
        weights = lib.weights_of(me)
        sums = [sum(w for _, w in g) for g in weights]
        most = max(len(g) for g in weights)
        lo, hi = lib.bounds(co)
        tris = lib.triangle_count(me)
        turn = ob.matrix_world.to_3x3().normalized()

        reference = rest[meshes[0].name]
        against_shading = lib.faces_against_shading(surface, turn)
        parts = lib.islands(me)
        biggest = max(p[0] for p in parts)
        loose = {f for p in parts if p[0] < 0.1 * biggest for f in p[2]}
        flipped, zero_area = lib.flipped_faces(reference, co, surface.tris, loose)  # the FBX holds triangles only
        against_lod0 = len(flipped)
        entry = {
            "mesh": ob.name, "triangles": tris, "maxInfluences": most,
            "unweightedVertices": sum(s <= 1e-4 for s in sums),
            "badWeightSums": sum(abs(s - 1) > 1e-3 for s in sums),
            "flippedVsLod0": int(against_lod0), "flippedVsShadingNormal": int(against_shading),
            "zeroAreaTriangles": zero_area,
            "signedVolumeLitres": round(signed_volume(co, surface.tris) * 1000, 2),
            "height": round(float(hi[2] - lo[2]), 4), "minHeight": round(float(lo[2]), 4),
            "uvLayers": len(me.uv_layers), "materials": len(me.materials),
            "boundToSharedSkeleton": ob.find_armature() == arm}
        uv = corner_uvs(me)
        entry["uvRange"] = [round(float(uv.min()), 4), round(float(uv.max()), 4)]
        entry["uvOverlapUnintended"], entry["uvOverlapShared"] = uv_overlap(me)
        per_lod.append(entry)
        tag = f"LOD{i}: "
        check(tris == expected["triangles"], f"{tag}{tris} triangles, report says {expected['triangles']}")
        check(tris <= budget["triangles"][i], f"{tag}over triangle budget")
        check(most <= budget["influences"][i], f"{tag}{most} influences")
        check(entry["unweightedVertices"] == 0, f"{tag}unweighted vertices")
        check(entry["badWeightSums"] == 0, f"{tag}weights not normalised")
        check(against_lod0 == 0, f"{tag}{against_lod0} flipped faces")
        check(against_shading == 0, f"{tag}{against_shading} faces wound against their shading normal")
        check(entry["signedVolumeLitres"] > 0, f"{tag}inside out")
        check(entry["boundToSharedSkeleton"], f"{tag}not bound to the shared skeleton")
        check(entry["uvLayers"] == 1, f"{tag}{entry['uvLayers']} UV sets")
        check(entry["materials"] == budget["materials"] and [m.name for m in me.materials] == [report["material"]],
              f"{tag}materials {[m.name for m in me.materials]}")
        check(uv.min() >= 0 and uv.max() <= 1, f"{tag}UV outside 0-1: {entry['uvRange']}")
        # A source with mirrored UVs overlaps from the start; a LOD may only not make it worse.
        overlap = per_lod[0]["uvOverlapUnintended"] + 0.02 if budget.get("mirroredUv") else 0.001
        # A remeshed LOD looks its UVs up on LOD0, so neighbouring faces share texels by design; recorded, not judged.
        looked_up = budget.get("remeshedLast") and i == len(meshes) - 1
        check(looked_up or entry["uvOverlapUnintended"] <= overlap, f"{tag}UV overlap {entry['uvOverlapUnintended']:.2%}")
        if budget["height"] > 0:
            check(abs(entry["height"] - budget["height"]) < 0.02, f"{tag}height {entry['height']}")
    # Bending the shared skeleton: how far does each LOD stray from LOD0?
    lib.apply_test_pose(arm, report["skeleton"]["humanoidRoles"])
    posed = {ob.name: lib.Surface(ob.data, lib.posed_coords(ob)) for ob in meshes}
    first = posed[meshes[0].name]
    for ob, entry in zip(meshes, per_lod):
        entry["posedDistanceToLod0_mm"] = lib.distance_stats_mm(first.distances(posed[ob.name].co))

    folder = os.path.dirname(path)
    clip_error = {}
    for clip in report.get("clips", []):
        file = os.path.join(folder, clip["fbx"])
        if not check(os.path.exists(file), f"missing {clip['fbx']}"):
            continue
        clip_error[clip["name"]] = round(check_clip(file, clip, report, arm) * 1000, 3)
        check(clip_error[clip["name"]] < 1.0, f"{clip['fbx']}: joints off by {clip_error[clip['name']]} mm")
    for item in report["atlas"]["maps"] + [report["atlas"]["mask"]]:
        file = os.path.join(folder, item["file"])
        if check(os.path.exists(file), f"missing {item['file']}"):
            image = bpy.data.images.load(file)
            check(list(image.size) == [report["atlas"]["size"]] * 2, f"{item['file']} is {list(image.size)}")
    colour = atlas_colour_error(report, folder, meshes[0].data)
    if colour:
        check(colour["median"] <= 6, f"atlas colour differs from the source: {colour}")

    gaps = []
    if not report["head"]["withinTolerance"]:
        gaps.append("rest-pose head centre is outside the 0.10 m tolerance")
    report["verification"] = {
        "passed": not failures, "failures": failures, "budgetGaps": gaps,
        "date": datetime.date.today().isoformat(), "bones": len(names),
        "boneRestDrift_mm": round(drift * 1000, 4),
        "bindPoseError_mm": round(moved * 1000, 4), "rawFbx": raw, "lods": per_lod,
        "atlasColourError_8bit": colour, "clipJointError_mm": clip_error, "unityImportChecked": False}
    lib.save_report(path, report)
    print("ATLAS colour error (0-255):", colour)
    print("CLIP joint error, mm:", clip_error)
    print("VERIFY", "OK" if not failures else "FAILED", report["name"], failures, "gaps:", gaps)
    for e in per_lod:
        print("  ", {k: e[k] for k in ("triangles", "maxInfluences", "flippedVsLod0", "flippedVsShadingNormal",
                                       "zeroAreaTriangles", "signedVolumeLitres", "posedDistanceToLod0_mm", "uvOverlapUnintended",
                                       "uvOverlapShared")})
    if failures:
        raise SystemExit(1)


main()
