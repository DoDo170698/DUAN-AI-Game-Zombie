"""Turn one rigged human model into a single FBX (LOD0..LODn on one reduced skeleton) and one texture atlas.

Run through tools\\blender\\zombie-lod.cmd, or directly:
  tools\\blender.cmd -b --factory-startup --python-exit-code 1 \
      --python tools\\blender\\zombie_lod_build.py -- Zombie_A --input X.fbx --out DIR [options]

Budgets come from docs/team/first-playable/07-rendering-plan.md section 3.3; body height and
head centre from 03-architecture.md section 3.10. Output data is Y up, facing +Z, in metres,
with identity node transforms (07 section 8).
"""
import argparse
import json
import os
import re
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _atlas as atlas  # noqa: E402
import _clips as clips  # noqa: E402
import _covers  # noqa: E402
import _lodlib as lib  # noqa: E402
from _simplify import Simplifier  # noqa: E402

FAR_FROM = 2  # --far-from
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
DROP_BONES = (r"finger|thumb|index|middle|ring|pinky|little|eye|brow|lid|cheek|nose|lip|mouth|tongue|teeth|"
              r"masseter|caninus|hair|nub|twist|roll|ik\b|pole|weapon|prop|headend|(top_)?end$|_end\b")


def parse_args():
    p = argparse.ArgumentParser(prog="zombie_lod_build")
    p.add_argument("name", help="ASCII body name; the output is <out>/<name>/MS_<name>.fbx")
    p.add_argument("--input", required=True, help="FBX, GLB or glTF with one skinned character")
    p.add_argument("--out", default=os.path.join(ROOT, ".tmp", "asset-staging", "processed", "zombies"))
    p.add_argument("--textures", help="folder searched (recursively) for the textures named by the model")
    p.add_argument("--tris", default="14000,6000,2200,700", help="triangle ceiling per LOD")
    p.add_argument("--influences", default="4,4,2,1", help="maximum bones per vertex per LOD")
    p.add_argument("--min-detail", default="0,0,0.04,0.04",
                   help="per LOD, drop loose parts whose bounding diagonal is below this (metres)")
    p.add_argument("--max-bones", type=int, default=40)
    p.add_argument("--drop-bones", default=DROP_BONES, help="regex; matches merge into the nearest kept parent")
    p.add_argument("--keep-bones", default=r"jaw", help="regex; wins over --drop-bones")
    p.add_argument("--role", action="append", default=[], metavar="ROLE=BONE",
                   help="fix humanoid detection, e.g. left.upperArm=Bone_07 (repeatable)")
    p.add_argument("--height", type=float, default=1.8, help="uniform scale to this height; 0 keeps the size")
    p.add_argument("--yaw", type=float, default=0.0, help="degrees around up, if the model does not face forward")
    p.add_argument("--atlas", type=int, default=2048, help="atlas size in pixels")
    p.add_argument("--padding", type=int, default=16, help="minimum gap between UV islands in atlas pixels")
    p.add_argument("--default-roughness", type=float, default=0.7,
                   help="used where the source has some material maps but no roughness")
    p.add_argument("--atlas-balance", type=float, default=0.6,
                   help="0 keeps source proportions, 1 gives every material the same texels per metre")
    p.add_argument("--mirrored-uv", action="store_true",
                   help="the source shares texture space between left and right on purpose; do not fail on it")
    p.add_argument("--weld", type=float, default=0.0,
                   help="metres; join vertices split at hard edges or part borders, and drop inner linings that lie "
                        "exactly on the outer faces (otherwise far LODs crack along those borders)")
    p.add_argument("--drop-materials", default="", help="regex, a comma means or; faces of these source materials are deleted")
    p.add_argument("--socket", action="append", default=[], metavar="NAME=ROLE",
                   help="add an unweighted bone at the palm (or bone middle) of a humanoid role, e.g. Socket_Weapon_R=right.hand")
    p.add_argument("--cover", default="", help="face cover from _covers.KINDS; the jaw then moves with the head")
    p.add_argument("--leaf-hat", action="store_true", help="add a conical leaf hat")
    p.add_argument("--far-from", type=int, default=2,
                   help="first LOD reduced by build_far_lod; 1 when skin shows through a cap at LOD1")
    p.add_argument("--remesh-last", action="store_true",
                   help="build the last LOD from a closed voxel skin (many open layers, Decimate eats the head)")
    p.add_argument("--clips", action="store_true", help="also export every clip of the input as A_<name>_<clip>.fbx")
    p.add_argument("--credit", default="", help="attribution line copied into the JSON")
    p.add_argument("--head-center", type=float, default=1.64, help="hit sphere centre height")
    return p.parse_args(lib.script_args())


def activate(ob):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def gather(objects):
    """Pick the armature and join every mesh it drives into one object."""
    skinned = {}
    for ob in objects:
        if ob.type != "MESH":
            continue
        arm = ob.find_armature()
        if arm is None and ob.parent and ob.parent.type == "ARMATURE" and ob.parent_type == "BONE":
            arm = ob.parent
            world, bone = ob.matrix_world.copy(), ob.parent_bone
            ob.vertex_groups.clear()
            ob.vertex_groups.new(name=bone).add(range(len(ob.data.vertices)), 1.0, "REPLACE")
            ob.parent = None
            ob.matrix_world = world
        if arm:
            skinned.setdefault(arm, []).append(ob)
    if not skinned:
        raise SystemExit("No mesh driven by an armature in the input")
    arm = max(skinned, key=lambda a: sum(len(o.data.vertices) for o in skinned[a]))
    meshes = skinned[arm]
    if len(skinned) > 1:
        print(f"WARNING: {len(skinned)} armatures, using '{arm.name}'")
    for ob in meshes:
        if ob.data.users > 1:
            ob.data = ob.data.copy()
        if ob.data.shape_keys:
            ob.shape_key_clear()
        for mod in list(ob.modifiers):
            ob.modifiers.remove(mod)
        for uv in list(ob.data.uv_layers)[1:]:
            ob.data.uv_layers.remove(uv)
        if ob.data.uv_layers:
            ob.data.uv_layers[0].name = "UVMap"
        world = ob.matrix_world.copy()
        ob.parent = None
        ob.matrix_world = world
    activate(meshes[0])
    for ob in meshes:
        ob.select_set(True)
    if len(meshes) > 1:
        bpy.ops.object.join()
    body = bpy.context.view_layer.objects.active
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
        for con in list(pb.constraints):
            pb.constraints.remove(con)
    arm.data.pose_position = "POSE"
    return arm, body


def bake_transform(arm, body, extra):
    """Move object transforms into the data so both objects end at identity."""
    arm_world, body_world = arm.matrix_world.copy(), body.matrix_world.copy()
    arm.parent = None
    arm.data.transform(extra @ arm_world)
    body.data.transform(extra @ body_world)
    if (extra @ body_world).determinant() < 0:
        body.data.flip_normals()
    arm.matrix_world = Matrix.Identity(4)
    body.matrix_world = Matrix.Identity(4)
    bpy.context.view_layer.update()


def drop_materials(body, pattern):
    """Delete the faces and slots of source materials whose name matches."""
    mesh = body.data
    gone = {i for i, m in enumerate(mesh.materials) if m and re.search(pattern, m.name, re.I)}
    if not gone:
        raise SystemExit(f"--drop-materials {pattern}: nothing matches {[m.name for m in mesh.materials]}")
    activate(body)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in gone], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(mesh)
    bm.free()
    for i in sorted(gone, reverse=True):
        body.active_material_index = i
        bpy.ops.object.material_slot_remove()


def add_sockets(arm, roles, items):
    """Unweighted child bones that carry held objects; same orientation as the bone they hang on."""
    activate(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    for item in items:
        name, _, role = item.partition("=")
        parent = eb[roles[role]]
        knuckles = [c.head for c in parent.children]
        palm = sum(knuckles, Vector()) / len(knuckles) if len(knuckles) > 1 else (parent.head + parent.tail) / 2
        bone = eb.new(name)
        bone.head = parent.head.lerp(palm, 0.75)
        bone.tail = bone.head + (parent.tail - parent.head).normalized() * 0.05
        bone.roll = parent.roll
        bone.parent = parent
    bpy.ops.object.mode_set(mode="OBJECT")


def reduce_skeleton(arm, body, roles, args):
    """Choose the kept bones, move weights to the nearest kept parent, delete the rest."""
    drop, keep = re.compile(args.drop_bones, re.I), re.compile(args.keep_bones, re.I)
    protected = set(roles.values())
    bones = arm.data.bones
    load = dict.fromkeys(bones.keys(), 0.0)
    names = [g.name for g in body.vertex_groups]
    for groups in lib.weights_of(body.data):
        for index, w in groups:
            if names[index] in load:
                load[names[index]] += w

    kept = {b.name for b in bones
            if b.name in protected or keep.search(b.name) or not drop.search(b.name)}

    def kept_children(name):
        return any(c.name in kept for c in bones[name].children_recursive)

    # Unweighted leaves carry nothing; then the lightest leaves go until the budget fits.
    while True:
        leaves = [n for n in kept if n not in protected and not kept_children(n)]
        idle = [n for n in leaves if load[n] <= 0.0]
        if idle:
            kept -= set(idle)
        elif len(kept) > args.max_bones:
            if not leaves:
                raise SystemExit(f"Cannot reach {args.max_bones} bones: {len(kept)} are humanoid or their parents")
            kept.remove(min(leaves, key=lambda n: (load[n], n)))
        else:
            break

    target = {}
    for b in bones:
        chain = [b] + b.parent_recursive
        target[b.name] = next((c.name for c in chain if c.name in kept), roles["hips"])

    merged = []
    for groups in lib.weights_of(body.data):
        acc = {}
        for index, w in groups:
            if names[index] in target:
                acc[target[names[index]]] = acc.get(target[names[index]], 0.0) + w
        merged.append(acc)

    activate(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    for bone in eb:
        if bone.name in kept:
            parent = bone.parent
            while parent and parent.name not in kept:
                parent = parent.parent
            if parent != bone.parent:
                bone.use_connect = False
                bone.parent = parent
    for name in [b.name for b in eb if b.name not in kept]:
        eb.remove(eb[name])
    bpy.ops.object.mode_set(mode="OBJECT")
    for b in arm.data.bones:
        b.use_deform = True

    removed = {n: t for n, t in target.items() if n != t}
    return merged, removed


def write_weights(ob, weights, bone_names, limit):
    """Keep the `limit` strongest influences per vertex, normalised. Returns repaired vertex count."""
    ob.vertex_groups.clear()
    groups = {n: ob.vertex_groups.new(name=n) for n in bone_names}
    order = {n: i for i, n in enumerate(bone_names)}
    good = [i for i, w in enumerate(weights) if sum(w.values()) > 1e-4]
    if not good:
        raise SystemExit("The mesh has no usable bone weights")
    repaired = [i for i, w in enumerate(weights) if sum(w.values()) <= 1e-4]
    if repaired:
        from mathutils.kdtree import KDTree
        tree = KDTree(len(good))
        for i in good:
            tree.insert(ob.data.vertices[i].co, i)
        tree.balance()
        for i in repaired:
            weights[i] = dict(weights[tree.find(ob.data.vertices[i].co)[1]])
    for i, w in enumerate(weights):
        top = sorted(w.items(), key=lambda kv: (-kv[1], order[kv[0]]))[:limit]
        top = [kv for kv in top if kv[1] >= 0.01 * top[0][1]]
        total = sum(v for _, v in top)
        for name, value in top:
            groups[name].add((i,), value / total, "REPLACE")
    return len(repaired)


def named_weights(ob):
    names = [g.name for g in ob.vertex_groups]
    return [{names[g]: w for g, w in groups} for groups in lib.weights_of(ob.data)]


def face_normals_outward(mesh):
    """Mirror shading normals that point into the triangle's back side; returns the triangle count.

    Rocketbox shares front normals with the back copies of hair cards, which light up black.
    """
    normals = [Vector(n.vector) for n in mesh.corner_normals]
    fixed = 0
    for p in mesh.polygons:
        if p.area < 1e-10 or sum((normals[k] for k in p.loop_indices), Vector()).dot(p.normal) >= 0.0:
            continue
        fixed += 1
        for k in p.loop_indices:
            n = -normals[k]
            normals[k] = n if n.dot(p.normal) > 0.0 else p.normal.copy()
    if fixed:
        set_normals(mesh, normals)
    return fixed


def triangulate(body):
    """Triangulate with the authored normals kept. Returns the count of zero-area triangles.

    Those stay in LOD0: their corners carry different weights, so removing them could open cracks in motion.
    """
    mod = body.modifiers.new("tri", "TRIANGULATE")
    mod.keep_custom_normals = True
    activate(body)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return sum(1 for p in body.data.polygons if p.area < 1e-10)


def weld(body, arm, distance):
    """Merge coincident vertices, keep the authored corner normals. Returns (vertices merged, lining faces dropped)."""
    mesh = body.data
    names = [g.name for g in body.vertex_groups]
    top = [names[max(g, key=lambda x: x[1])[0]] for g in lib.weights_of(mesh)]
    same = {}
    for p in mesh.polygons:
        key = tuple(sorted(tuple(round(c / distance) for c in mesh.vertices[v].co) for v in p.vertices))
        same.setdefault(key, []).append(p.index)

    def outward(i):
        p = mesh.polygons[i]
        bone = arm.data.bones[top[p.vertices[0]]]
        a, d = bone.head_local, bone.tail_local - bone.head_local
        t = min(1.0, max(0.0, (p.center - a).dot(d) / max(d.length_squared, 1e-12)))
        return p.normal.dot((p.center - a - d * t).normalized())

    lining = {i for group in same.values() if len(group) > 1 for i in sorted(group, key=outward)[:-1]}
    store = mesh.attributes.new("cn", "FLOAT_VECTOR", "CORNER")
    store.data.foreach_set("vector", [x for n in mesh.corner_normals for x in n.vector])
    before = len(mesh.vertices)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in lining], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    left = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=distance)
    merged = left - len(bm.verts)
    bm.to_mesh(mesh)
    bm.free()
    normals = [Vector(d.vector).normalized() for d in mesh.attributes["cn"].data]
    mesh.attributes.remove(mesh.attributes["cn"])
    set_normals(mesh, normals)
    print(f"WELD {before} -> {len(mesh.vertices)} vertices, {len(lining)} lining faces dropped")
    return merged, len(lining)


def set_normals(mesh, normals):
    if mesh.has_custom_normals:
        activate_mesh = next(o for o in bpy.data.objects if o.data == mesh)
        activate(activate_mesh)
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for name in ("sharp_edge", "sharp_face"):
        if name in mesh.attributes:
            mesh.attributes.remove(mesh.attributes[name])
    mesh.normals_split_custom_set(normals)
    mesh.update()


def extract(source, faces, name):
    """Copy of `source` with only `faces`, plain smooth shading."""
    ob = source.copy()
    ob.data = source.data.copy()
    ob.name = name
    bpy.context.collection.objects.link(ob)
    ob.data.attributes.new("src_vertex", "INT", "POINT").data.foreach_set("value", range(len(ob.data.vertices)))
    keep = set(faces)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(ob.data)
    bm.free()
    activate(ob)
    if ob.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for attr in ("sharp_edge", "sharp_face"):
        if attr in ob.data.attributes:
            ob.data.attributes.remove(ob.data.attributes[attr])
    return ob


def face_ints(mesh, name):
    out = np.empty(len(mesh.polygons), np.int32)
    mesh.attributes[name].data.foreach_get("value", out)
    return out


def corner_uvs(mesh):
    out = np.empty(len(mesh.loops) * 2, np.float32)
    mesh.uv_layers[0].data.foreach_get("uv", out)
    return out.reshape(-1, 3, 2)  # triangles only


def decimate(ob, target, bone_names, head_bones):
    """Seam-preserving reduction; Blender's Decimate only finishes the job if seams block the target."""
    mesh = ob.data
    order = {n: i for i, n in enumerate(bone_names)}
    named = named_weights(ob)
    dense = np.zeros((len(mesh.vertices), len(bone_names)))
    for i, w in enumerate(named):
        for n, value in w.items():
            dense[i, order[n]] = value
    simp = Simplifier([tuple(v.co) for v in mesh.vertices], [tuple(p.vertices) for p in mesh.polygons],
                      corner_uvs(mesh), dense,
                      1.0 + 2.0 * dense[:, [order[n] for n in head_bones]].sum(axis=1))
    simp.run(target)
    faces = [i for i, alive in enumerate(simp.alive) if alive]
    used = sorted({v for i in faces for v in simp.faces[i]})
    index = {v: k for k, v in enumerate(used)}
    new = bpy.data.meshes.new(mesh.name)
    new.from_pydata([tuple(mesh.vertices[v].co) for v in used], [], [[index[v] for v in simp.faces[i]] for i in faces])
    for mat in mesh.materials:
        new.materials.append(mat)
    new.polygons.foreach_set("material_index", [mesh.polygons[i].material_index for i in faces])
    tag = face_ints(mesh, "uv_cluster")
    new.attributes.new("uv_cluster", "INT", "FACE").data.foreach_set("value", [int(tag[i]) for i in faces])
    origin = mesh.attributes["src_vertex"].data
    new.attributes.new("src_vertex", "INT", "POINT").data.foreach_set("value", [origin[v].value for v in used])
    new.uv_layers.new(name="UVMap").data.foreach_set("uv", [x for i in faces for c in simp.uv[i] for x in c])
    new.shade_smooth()
    ob.data = new
    write_weights(ob, [named[v] for v in used], bone_names, len(bone_names))
    left = lib.triangle_count(new)
    if left > target:
        print(f"WARNING: seams stopped at {left}, Decimate finishes to {target}")
        activate(ob)
        for _ in range(6):
            now = lib.triangle_count(ob.data)
            if now <= target:
                break
            mod = ob.modifiers.new("dec", "DECIMATE")
            mod.ratio = max(0.0, (target - 0.5) / now)
            mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod.name)
    return lib.triangle_count(ob.data), left > target


def transfer_normals(mesh, surface):
    """Sample LOD0 shading, then share one normal per vertex wherever corners nearly agree."""
    corner = [None] * len(mesh.loops)
    fallback = 0
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            co = mesh.vertices[mesh.loops[li].vertex_index].co
            point = co.lerp(poly.center, 0.1)
            score, index, loc = surface.facing_dot(point, poly.normal, poly.material_index)
            n = surface.normal_at(index, loc) if index is not None else None
            if n is None or n.dot(poly.normal) < 0.15:
                n = poly.normal.copy()
                fallback += 1
            corner[li] = n
    by_vertex = {}
    for loop in mesh.loops:
        by_vertex.setdefault(loop.vertex_index, []).append(loop.index)
    for loops in by_vertex.values():
        clusters = []
        for li in loops:
            for c in clusters:
                if c[0].normalized().dot(corner[li]) > 0.8:
                    c[0] += corner[li]
                    c[1].append(li)
                    break
            else:
                clusters.append([corner[li].copy(), [li]])
        for total, members in clusters:
            for li in members:
                corner[li] = total.normalized()
    set_normals(mesh, corner)
    return fallback


def keep_vertex_normals(mesh, surface, reshade):
    """Surviving vertices reuse their own LOD0 normals, so shading does not change between LODs.

    reshade mixes in the smooth normal of the reduced shape (0-1): a crease such as a mouth corner would
    otherwise smear its dark shading across the large triangles of the far LODs.
    """
    source = {}
    for tri, loops in zip(surface.tris, surface.loops):
        for v, l in zip(tri, loops):
            source.setdefault(v, []).append(surface.corner_normals[l])
    choices = {}
    for i, item in enumerate(mesh.attributes["src_vertex"].data):
        groups = []
        for n in source[item.value]:
            hit = next((g for g in groups if g.normalized().dot(n) > 0.7), None)
            if hit is None:
                groups.append(n.copy())
            else:
                hit += n
        choices[i] = [g.normalized() for g in groups]
    around = {}
    for poly in mesh.polygons:
        for v in poly.vertices:
            around.setdefault(v, []).append(poly.normal * poly.area)
    corner, bent = [None] * len(mesh.loops), 0
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            v = mesh.loops[li].vertex_index
            n = max(choices[v], key=lambda c: c.dot(poly.normal))
            if reshade:
                smooth = sum((a for a in around[v] if a.dot(poly.normal) > 0.3 * a.length), Vector()).normalized()
                n = (n * (1 - reshade) + smooth * reshade).normalized()
            if n.dot(poly.normal) < 0.1:
                n = (n - poly.normal * n.dot(poly.normal) + poly.normal * 0.3).normalized()
                bent += 1
            corner[li] = n
    set_normals(mesh, corner)
    return bent


def covered_vertices(mesh, surface, reach=0.025):
    """Vertices lying just under another layer in LOD0 (waistband under a shirt) -> their LOD0 normal."""
    normal = {}
    for tri, loops in zip(surface.tris, surface.loops):
        for v, l in zip(tri, loops):
            normal[v] = normal.get(v, Vector()) + surface.corner_normals[l]
    out = {}
    for i, item in enumerate(mesh.attributes["src_vertex"].data):
        n = normal[item.value].normalized()
        hit = surface.bvh.ray_cast(surface.co[item.value] + n * 5e-4, n, reach)
        if hit[0] is not None and hit[1].dot(n) > 0.2:
            out[i] = n
    return out


def restore_volume(mesh, surface, faces, tuck, limit=0.02):
    """Chords cut inside round limbs; push vertices out until the faces straddle the LOD0 surface.

    Covered layers go the other way by `tuck` metres, or they would show through the coarser layer above.
    """
    covered = covered_vertices(mesh, surface)
    for i, n in covered.items():
        mesh.vertices[i].co -= n * tuck
    for _ in range(4):
        shift, total = {}, {}
        for f in faces:
            poly = mesh.polygons[f]
            a, b, c = (mesh.vertices[v].co for v in poly.vertices)
            n = poly.normal
            for w in ((1, 1, 1), (4, 1, 1), (1, 4, 1), (1, 1, 4)):
                p = (a * w[0] + b * w[1] + c * w[2]) / sum(w)
                best = None
                for direction in (n, -n):
                    hit = surface.bvh.ray_cast(p - direction * 1e-5, direction, limit * 2)
                    if hit[0] is not None and hit[1].dot(n) > 0.3 and (best is None or hit[3] < abs(best)):
                        best = (hit[0] - p).dot(n)
                if best is None:
                    continue
                for v, k in zip(poly.vertices, w):
                    shift[v] = shift.get(v, Vector()) + n * (best * k * poly.area)
                    total[v] = total.get(v, 0.0) + k * poly.area
        for v, s in shift.items():
            if v in covered:
                continue
            vert = mesh.vertices[v]
            origin = surface.co[mesh.attributes["src_vertex"].data[v].value]
            moved = vert.co + s * (0.7 / total[v]) - origin
            if moved.length > limit:
                moved *= limit / moved.length
            vert.co = origin + moved
        mesh.update()
    undo_flips(mesh, surface)


def undo_flips(mesh, surface):
    """Pushing vertices can turn a sliver over; put the corners of such faces back on their LOD0 position."""
    parts = lib.islands(mesh)
    big = max(p[0] for p in parts)
    loose = {f for p in parts if p[0] < 0.1 * big for f in p[2]}
    source = [d.value for d in mesh.attributes["src_vertex"].data]
    for _ in range(8):
        bad, _ = lib.flipped_faces(surface, [v.co for v in mesh.vertices], [tuple(p.vertices) for p in mesh.polygons],
                                   loose)
        ring = {v for f in bad for v in mesh.polygons[f].vertices}
        if all((mesh.vertices[v].co - surface.co[source[v]]).length < 1e-6 for v in ring):  # grow around the face
            ring |= {v for p in mesh.polygons if ring & set(p.vertices) for v in p.vertices}
        if not bad:
            return
        for v in ring:
            mesh.vertices[v].co = surface.co[source[v]]
        mesh.update()
    for f in bad:
        p = mesh.polygons[f]
        print("WARNING: flipped face stays at", [round(x, 3) for x in p.center], "area mm2", round(p.area * 1e6, 1))


def gpu_vertices(mesh):
    """Vertices after splitting by position, normal, UV and material, as an engine stores them."""
    uv = mesh.uv_layers[0].data if mesh.uv_layers else None
    seen = set()
    for p in mesh.polygons:
        for li in p.loop_indices:
            n = mesh.corner_normals[li].vector
            seen.add((mesh.loops[li].vertex_index, p.material_index,
                      tuple(round(x, 2) for x in n), tuple(round(x, 5) for x in uv[li].uv) if uv else ()))
    return len(seen)


def collapse_to(ob, target):
    """Blender's Decimate, repeated because one pass can stop a little above the target."""
    activate(ob)
    for _ in range(6):
        now = lib.triangle_count(ob.data)
        if now <= target:
            return
        mod = ob.modifiers.new("dec", "DECIMATE")
        mod.ratio = max(0.0, (target - 0.5) / now)
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)


def drop_twin_faces(mesh):
    """Two faces on the same three vertices: importers keep only one of them."""
    seen, twins = set(), []
    for p in mesh.polygons:
        key = frozenset(p.vertices)
        twins += [p.index] if key in seen else []
        seen.add(key)
    if twins:
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in twins], context="FACES")
        bm.to_mesh(mesh)
        bm.free()
        print(f"{mesh.name}: {len(twins)} twin faces dropped")


def build_remeshed_lod(lod0, surface, level, target, limit, bone_names, name):
    """Last LOD from a closed voxel skin of LOD0, for sources whose many open layers make Decimate eat the head.

    UVs are looked up again: every face takes one UV island of LOD0, its corners the nearest point on that island.
    """
    best = None
    for voxel in (0.012, 0.010, 0.015, 0.008, 0.018):
        ob = extract(lod0, range(len(lod0.data.polygons)), name)
        activate(ob)
        mod = ob.modifiers.new("skin", "REMESH")
        mod.mode, mod.voxel_size = "VOXEL", voxel
        bpy.ops.object.modifier_apply(modifier=mod.name)
        parts = lib.islands(ob.data)
        big = max(p[1] for p in parts)
        keep = {f for p in parts if p[1] >= 0.05 * big for f in p[2]}
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context="FACES")
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bm.to_mesh(ob.data)
        bm.free()
        collapse_to(ob, target)
        drop_twin_faces(ob.data)
        turned = lib.flipped_faces(surface, [v.co for v in ob.data.vertices],
                                   [tuple(p.vertices) for p in ob.data.polygons], set())[0]
        gap = float(lib.Surface(ob.data).distances(surface.co).mean())
        print(f"LOD{level} try: voxel {voxel * 1000:.0f} mm, flipped {len(turned)}, LOD0 off by {gap * 1000:.1f} mm")
        if best is None or (len(turned), gap) < best[0]:
            if best:
                bpy.data.objects.remove(best[1])
            best = ((len(turned), gap), ob, voxel)
        else:
            bpy.data.objects.remove(ob)
        if not turned:
            break
    _, ob, voxel = best
    old, mesh = lod0.data, ob.data
    cluster, uvs = face_ints(old, "uv_cluster"), corner_uvs(old)
    trees = {}
    # Eyeballs and teeth would smear over the large faces around them.
    tiny = {f for p in lib.islands(old) if p[1] < 0.06 for f in p[2]}
    outer = [f for f in range(len(surface.tris)) if f not in tiny]
    skin = lib.Surface(old, surface.co)
    skin.tris, skin.material = [surface.tris[f] for f in outer], [surface.material[f] for f in outer]
    skin.bvh = BVHTree.FromPolygons(skin.co, skin.tris, all_triangles=True)
    for c in set(cluster[outer].tolist()):
        members = [f for f in outer if cluster[f] == c]
        trees[c] = members, BVHTree.FromPolygons(surface.co, [surface.tris[f] for f in members], all_triangles=True)
    for layer in list(mesh.uv_layers):
        mesh.uv_layers.remove(layer)
    layer = mesh.uv_layers.new(name="UVMap")
    tags, slots = [], []
    for poly in mesh.polygons:
        tri = outer[skin.facing_dot(poly.center, poly.normal)[1]]
        c = int(cluster[tri])
        tags.append(c)
        slots.append(old.polygons[tri].material_index)
        for li in poly.loop_indices:
            loc, _, hit, _ = trees[c][1].find_nearest(mesh.vertices[mesh.loops[li].vertex_index].co)
            f = trees[c][0][hit]
            w = poly_3d_calc([surface.co[v] for v in surface.tris[f]], loc)
            layer.data[li].uv = [float(sum(w[k] * uvs[f][k][a] for k in range(3))) for a in (0, 1)]
    if "uv_cluster" in mesh.attributes:
        mesh.attributes.remove(mesh.attributes["uv_cluster"])
    mesh.attributes.new("uv_cluster", "INT", "FACE").data.foreach_set("value", tags)
    if "src_vertex" in mesh.attributes:
        mesh.attributes.remove(mesh.attributes["src_vertex"])
    mesh.materials.clear()
    for mat in old.materials:
        mesh.materials.append(mat)
    mesh.polygons.foreach_set("material_index", slots)
    mesh.shade_smooth()
    source, nearest = named_weights(lod0), []
    for v in mesh.vertices:
        loc, _, f, _ = surface.bvh.find_nearest(v.co)
        nearest.append(source[min(surface.tris[f], key=lambda i: (surface.co[i] - loc).length)])
    mesh.name = name
    write_weights(ob, nearest, bone_names, limit)
    fallback = transfer_normals(mesh, surface)
    print(f"LOD{level}: {lib.triangle_count(mesh)} tris (voxel skin, normals from face {fallback}/{len(mesh.loops)})")
    return ob, 0, f"voxel skin {voxel * 1000:.0f} mm, then Decimate"


def build_far_lod(lod0, surface, level, target, limit, min_detail, bone_names, head_bones, name):
    """Two stages: straight hems first (seams locked, `head_start` x target), then Decimate places the last vertices.

    Locked seams alone cost too many triangles below ~2 000 (the head collapses); Decimate alone bends the hems.
    """
    parts = lib.islands(lod0.data)
    biggest = max(p[0] for p in parts)
    kept = [p for p in parts if p[0] >= 0.1 * biggest or p[1] >= min_detail]
    best = None
    lo, hi = lib.bounds(surface.co)
    full_height = float(hi[2] - lo[2])
    for head_start in (1.8, 2.4, 1.5, 3.2, 1000):  # 1000: Decimate alone
        ob = extract(lod0, [f for p in kept for f in p[2]], name)
        decimate(ob, int(target * head_start), bone_names, head_bones)
        collapse_to(ob, target)
        ob.data.attributes.remove(ob.data.attributes["src_vertex"])
        here = lib.islands(ob.data)
        big = max(p[0] for p in here)
        turned = lib.flipped_faces(surface, [v.co for v in ob.data.vertices],
                                   [tuple(p.vertices) for p in ob.data.polygons],
                                   {f for p in here if p[0] < 0.1 * big for f in p[2]})[0]
        flips = len(turned)
        lo, hi = lib.bounds([v.co for v in ob.data.vertices])
        shrink = full_height - float(hi[2] - lo[2])
        gap = float(lib.Surface(ob.data).distances(surface.co).mean())
        score = (shrink > 0.015, flips, gap)
        print(f"LOD{level} try: head start {head_start}, flipped {flips}, shorter by {shrink * 1000:.0f} mm, "
              f"LOD0 off by {gap * 1000:.1f} mm")
        if best is None or score < best[0]:
            if best:
                bpy.data.objects.remove(best[1])
            best = (score, ob, head_start, turned)
        else:
            bpy.data.objects.remove(ob)
        if not flips and not score[0]:
            break
    _, ob, head_start, turned = best
    flips = len(turned)
    if flips:
        # Seen from outside a flipped face is already a hole (back faces are culled), so dropping it changes nothing.
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in turned], context="FACES")
        bm.to_mesh(ob.data)
        bm.free()
        print(f"WARNING: LOD{level} dropped {flips} flipped faces")
    ob.name = ob.data.name = name
    drop_twin_faces(ob.data)
    write_weights(ob, named_weights(ob), bone_names, limit)
    fallback = transfer_normals(ob.data, surface)
    print(f"LOD{level}: {lib.triangle_count(ob.data)} tris (parts dropped {len(parts) - len(kept)}, "
          f"normals from face {fallback}/{len(ob.data.loops)})")
    return ob, len(parts) - len(kept), (f"{flips} flipped faces dropped; " if flips else "") + ("Decimate alone" if head_start == 1000 else f"seams locked to {head_start} x target, then Decimate")


def build_lod(lod0, surface, level, target, limit, min_detail, bone_names, head_bones, name):
    if level >= FAR_FROM:
        return build_far_lod(lod0, surface, level, target, limit, min_detail, bone_names, head_bones, name)
    parts = lib.islands(lod0.data)
    biggest = max(p[0] for p in parts)
    main = [p for p in parts if p[0] >= 0.1 * biggest]
    small = [p for p in parts if p[0] < 0.1 * biggest]
    detail = [p for p in small if p[1] >= min_detail]
    dropped = len(small) - len(detail)
    total = lib.triangle_count(lod0.data)
    detail_ob, detail_tris, forced = None, 0, False
    if detail:
        n = sum(p[0] for p in detail)
        budget = max(1, int(min(n * target / total, 0.15 * target)))
        detail_ob = extract(lod0, [f for p in detail for f in p[2]], "detail")
        detail_tris, forced = decimate(detail_ob, budget, bone_names, head_bones)
    ob = extract(lod0, [f for p in main for f in p[2]], name)
    _, main_forced = decimate(ob, target - detail_tris, bone_names, head_bones)
    if detail_ob:
        activate(ob)
        detail_ob.select_set(True)
        bpy.ops.object.join()
    ob.name = ob.data.name = name
    drop_twin_faces(ob.data)
    write_weights(ob, named_weights(ob), bone_names, limit)
    if forced or main_forced:
        fallback = transfer_normals(ob.data, surface)  # Decimate moved vertices; look the normals up by position
    else:
        solid = max(lib.islands(ob.data), key=lambda p: p[0])[2]
        restore_volume(ob.data, surface, solid, 0.0)
        fallback = keep_vertex_normals(ob.data, surface, 0.0)
    ob.data.attributes.remove(ob.data.attributes["src_vertex"])
    print(f"LOD{level}: {lib.triangle_count(ob.data)} tris (detail {detail_tris}, parts dropped {dropped}, "
          f"normals from face {fallback}/{len(ob.data.loops)})")
    return ob, dropped, "seams locked, then Decimate" if forced or main_forced else "seams locked"


TEXTURE_WORDS = {"Base Color": "albedo|basecolor|color|diffuse", "Normal": "normal", "Roughness": "roughness",
                 "Metallic": "metallic|metalness", "AO": "ao|occlusion"}


def textures_by_name(material, index):
    """Files called <material>_<map>.<ext>, for models that carry no texture links. index: lower name -> path."""
    stem = re.escape(re.sub(r"\.\d+$", "", material).lower())
    out = {}
    for socket, words in TEXTURE_WORDS.items():
        hit = sorted(f for f in index if re.fullmatch(rf"{stem}(\.\d+)?_({words})\.(png|jpe?g|tga|tiff?)", f))
        if hit:
            out[socket] = index[hit[0]]
    return out


def material_report(body, texture_dir):
    index = {}
    if texture_dir:
        for root, _, files in os.walk(texture_dir):
            for f in files:
                index.setdefault(f.lower(), os.path.join(root, f))
    out, images = [], []
    for mat in body.data.materials:
        images.append({})
        entry = {"name": mat.name if mat else None, "textures": {}}
        for node in (mat.node_tree.nodes if mat and mat.node_tree else []):
            if node.type != "BSDF_PRINCIPLED":
                continue
            for socket in ("Base Color", "Alpha", "Normal", "Roughness", "Metallic", "Specular IOR Level"):
                image = find_image(node.inputs[socket])
                if not image:
                    continue
                base = os.path.basename(image.filepath.replace("\\", "/")) or image.name
                path = index.get(base.lower())
                size = None
                if path:
                    image = bpy.data.images.load(path, check_existing=True)
                    size = list(image.size)
                elif image.size[0]:
                    size = list(image.size)
                entry["textures"][socket] = {"file": base, "found": bool(path or image.packed_file), "size": size,
                                             "path": os.path.relpath(path).replace("\\", "/") if path else None}
                if size:
                    images[-1][socket] = image
        packed = next((s for s in entry["textures"] if "specularglossiness" in entry["textures"][s]["file"].lower()), None)
        if packed and packed in images[-1]:  # old glTF workflow: RGB specular colour, A glossiness
            image = images[-1][packed]
            for socket in ("Roughness", "Metallic", "Specular IOR Level"):
                if "specularglossiness" in entry["textures"].get(socket, {}).get("file", "").lower():
                    images[-1].pop(socket, None)
            images[-1]["Specular IOR Level"] = images[-1]["Gloss"] = image
        if mat and not entry["textures"]:
            for socket, path in textures_by_name(mat.name, index).items():
                image = bpy.data.images.load(path, check_existing=True)
                entry["textures"][socket] = {"file": os.path.basename(path), "found": True, "size": list(image.size),
                                             "path": os.path.relpath(path).replace("\\", "/"), "matchedByName": True}
                images[-1][socket] = image
        out.append(entry)
    return out, images


def gltf_factors(path, materials, images):
    """Scalars that a .gltf multiplies into its maps, per slot; also adds the occlusion map Blender leaves unlinked."""
    out = [{"metallic": 1.0, "roughness": 1.0, "specular": 1.0} for _ in materials]
    if not path.lower().endswith(".gltf"):
        return out
    with open(path, encoding="utf-8") as f:
        doc = json.load(f)
    named = {m.get("name"): m for m in doc.get("materials", [])}
    for slot, entry in enumerate(materials):
        mat = named.get(re.sub(r"\.\d{3}$", "", entry["name"] or "")) or named.get(entry["name"])
        if not mat:
            continue
        pbr = mat.get("pbrMetallicRoughness", {})
        extra = mat.get("extensions", {})
        out[slot] = {"metallic": pbr.get("metallicFactor", 1.0), "roughness": pbr.get("roughnessFactor", 1.0),
                     "specular": extra.get("KHR_materials_specular", {}).get("specularFactor", 1.0)}
        if "occlusionTexture" in mat:
            uri = doc["images"][doc["textures"][mat["occlusionTexture"]["index"]]["source"]].get("uri")
            file = uri and os.path.join(os.path.dirname(path), uri.replace("%20", " "))
            if file and os.path.isfile(file):
                images[slot]["AO"] = bpy.data.images.load(os.path.abspath(file), check_existing=True)
                entry["textures"]["AO"] = {"file": os.path.basename(file), "found": True,
                                           "size": list(images[slot]["AO"].size),
                                           "path": os.path.relpath(file).replace("\\", "/")}
        entry["factors"] = out[slot]
    return out


REGION_COLOURS = {"head": (1.0, 0.0, 0.0), "body": (0.0, 1.0, 0.0), "hairCards": (0.0, 0.0, 1.0)}
SPARE_COLOURS = [(1.0, 1.0, 0.0), (0.0, 1.0, 1.0), (1.0, 0.0, 1.0), (1.0, 0.5, 0.0), (0.5, 0.0, 1.0)]


def name_regions(body, images, roles):
    """Label each source material head, body or hairCards, largest first; the others keep their material name."""
    names = [g.name for g in body.vertex_groups]
    top = [names[max(g, key=lambda x: x[1])[0]] for g in lib.weights_of(body.data)]
    above = {roles["head"], roles.get("jaw"), roles.get("neck")}
    out, taken = [None] * len(body.data.materials), set()
    area = [sum(p.area for p in body.data.polygons if p.material_index == i) for i in range(len(out))]
    for slot in sorted(range(len(out)), key=lambda i: -area[i]):
        mat = body.data.materials[slot]
        verts = [v for p in body.data.polygons if p.material_index == slot for v in p.vertices]
        share = sum(top[v] in above for v in verts) / max(1, len(verts))
        cards = "Alpha" in images[slot] and area[slot] < 0.25 * sum(area)
        label = "hairCards" if cards else "head" if share > 0.5 else "body"
        if label in taken:
            label = re.sub(r"\.\d+$", "", mat.name)
        taken.add(label)
        out[slot] = label
    return out


def make_atlas(body, materials, images, regions, args, folder, factors):
    """Write the T_<name>_* maps, move LOD0 to the atlas UVs and tag faces with their UV island."""
    mesh = body.data
    slot = np.array([p.material_index for p in mesh.polygons])
    area = np.array([p.area for p in mesh.polygons])
    sizes = {}
    for m in np.unique(slot):
        first = images[m].get("Base Color") or next(iter(images[m].values()), None)
        sizes[int(m)] = tuple(first.size) if first else (64, 64)
    uv, cluster, shapes, density = atlas.build(corner_uvs(mesh), area, slot, sizes, args.atlas, args.padding,
                                               args.atlas_balance)
    baker = atlas.Baker(uv, cluster, shapes, slot, sizes, args.atlas)
    slots = [int(m) for m in np.unique(slot)]
    cache = {}

    def load(m, socket):
        image = images[m].get(socket)
        if image and image.name not in cache:
            cache[image.name] = atlas.read_image(image)
        return cache[image.name] if image else None

    def factor(m):
        mat = mesh.materials[m]
        node = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if mat.node_tree else None
        c = node.inputs["Base Color"].default_value if node else (0.5, 0.5, 0.5)
        return np.append(atlas._to_srgb(np.array(c[:3])), 1.0)

    maps, missing = [], []

    def emit(suffix, kind, source, default, channels, meaning):
        have = {m: v for m, v in source.items() if v is not None}
        if not have:
            return False
        if kind == "color":
            default = {m: atlas._to_linear(default[m]) * (1, 1, 1, 0) + (0, 0, 0, 1) for m in default}
        file = f"T_{args.name}_{suffix}.png"
        atlas.write_png(os.path.join(folder, file), baker.bake(source, default, kind)[..., :channels])
        maps.append({"file": file, "size": args.atlas, "channels": channels, "sRGB": kind == "color", "meaning": meaning,
                     "regionsWithoutSource": [regions[m] for m in slots if m not in have]})
        return True

    colour = {}
    for m in slots:
        base, alpha = load(m, "Base Color"), load(m, "Alpha")
        if base is not None:
            base = base.copy()
            base[..., 3] = alpha[..., 3] if alpha is not None else 1.0
        colour[m] = base
    cutout = [regions[m] for m in slots if images[m].get("Alpha")]
    emit("BC", "color", colour, {m: factor(m) for m in slots}, 4 if cutout else 3,
         "base colour; A = cutout" if cutout else "base colour")
    if not emit("N", "normal", {m: load(m, "Normal") for m in slots}, {m: (0.5, 0.5, 1, 1) for m in slots}, 3,
                "tangent-space normal, source convention kept"):
        missing.append("normal")
    if not emit("S", "data", {m: load(m, "Specular IOR Level") for m in slots}, {m: (0, 0, 0, 1) for m in slots}, 3,
                "specular colour as authored; not metallic, not smoothness"):
        missing.append("specular")
    # Project packing (07 section 5.1): R metallic, G ambient occlusion, A smoothness.
    packed, sources, rest = {}, {}, (0.0, 1.0, 0.0, 1.0 - args.default_roughness)
    # Loose hair is as dull as painted hair: with the default gloss it mirrors the sky and looks like grey paper.
    rest = {m: rest[:3] + (0.05,) if regions[m] == "hairCards" else rest for m in slots}
    for m in slots:
        found = {s: load(m, s) for s in ("Metallic", "AO", "Roughness", "Gloss", "Specular IOR Level") if images[m].get(s)}
        if found:
            pixels = np.empty_like(next(iter(found.values())))
            pixels[:] = rest[m]
            if "Metallic" in found:
                pixels[..., 0] = factors[m]["metallic"] * found["Metallic"][..., 2]  # grey map, or glTF packing (B metallic, G roughness)
            if "AO" in found:
                pixels[..., 1] = found["AO"][..., 0]
            if "Roughness" in found:
                pixels[..., 3] = 1.0 - factors[m]["roughness"] * found["Roughness"][..., 1]
            elif "Gloss" in found:
                pixels[..., 3] = found["Gloss"][..., 3]
            elif "Specular IOR Level" in found:
                pixels[..., 3] = found["Specular IOR Level"][..., :3] @ np.array([0.2126, 0.7152, 0.0722], np.float32)
            if factors[m]["specular"] < 1.0:  # URP has no dielectric specular scale, so dim the gloss instead
                pixels[..., 3] *= pixels[..., 0] + (1.0 - pixels[..., 0]) * factors[m]["specular"] ** 0.5
            packed[m] = pixels
        sources[regions[m]] = {
            "metallic": "source" if "Metallic" in found else "constant 0",
            "ambientOcclusion": "source" if "AO" in found else "constant 1",
            "smoothness": "source (1 - roughness)" if "Roughness" in found else
                          "source (glossiness)" if "Gloss" in found else
                          "derived: luminance of the specular map (06 section 7a)" if "Specular IOR Level" in found
                          else f"constant {rest[m][3]:.2f}"}
    emit("MOS", "data", packed, rest, 4, "R metallic, G ambient occlusion, B unused, A smoothness")
    if maps[-1]["file"].endswith("_MOS.png"):
        maps[-1]["channelOrigin"] = sources
    missing += [n for n in ("metallic", "ambientOcclusion", "smoothness")
                if not any(v[n].startswith("source") for v in sources.values())]

    # Region mask: flat colours up to half the padding, black elsewhere.
    spare = iter(SPARE_COLOURS)
    colours = {m: REGION_COLOURS.get(regions[m]) or next(spare) for m in slots}
    paint = np.array([colours[s["material"]] for s in shapes], np.float32)
    mask = np.where((baker.distance <= args.padding / 2)[..., None], paint[baker.nearest], 0.0)
    file = f"T_{args.name}_Mask.png"
    atlas.write_png(os.path.join(folder, file), mask)

    mesh.uv_layers[0].data.foreach_set("uv", uv.astype(np.float32).ravel())
    mesh.attributes.new("uv_cluster", "INT", "FACE").data.foreach_set("value", cluster.astype(np.int32))
    scale = {regions[m]: next(round(s["scale"], 3) for s in shapes if s["material"] == m) for m in slots}
    info = {"size": args.atlas, "paddingPixels": args.padding, "borderPixels": args.padding // 2,
            "gapsFilledWithNearestColour": True, "islands": len(shapes), "coverage": round(baker.used, 3),
            "maps": maps, "mapsNotInSource": missing,
            "mask": {"file": file, "colours": {regions[m]: [int(255 * c) for c in colours[m]] for m in slots},
                     "sourceMaterials": {regions[m]: materials[m]["name"] for m in slots}},
            "alpha": {"regions": cutout, "treatment": "kept as cutout in BC.A; opaque regions are 1" if cutout
                      else "source has no alpha", "suggestedCutoff": 0.4 if cutout else None},
            "scaleFromSource": scale,
            "texelsPerMetre": {regions[m]: round(density[m] * scale[regions[m]] * 1.0) for m in slots}}
    return baker, info


def merge_materials(objects, name):
    """One slot, one submesh. The per-region face counts must be read before this."""
    mat = bpy.data.materials.new(name)
    for ob in objects:
        ob.data.materials.clear()
        ob.data.materials.append(mat)
        ob.data.polygons.foreach_set("material_index", [0] * len(ob.data.polygons))
        ob.data.attributes.remove(ob.data.attributes["uv_cluster"])
        ob.data.update()


def find_image(socket, depth=0):
    if depth > 6:
        return None
    for link in socket.links:
        node = link.from_node
        if node.type == "TEX_IMAGE":
            return node.image
        for s in node.inputs:
            found = find_image(s, depth + 1)
            if found:
                return found
    return None


class _Reporter:
    @staticmethod
    def report(kind, message):
        print("FBX", kind, message)


def export_fbx(path, objects, animation=False):
    """Scene data is already Y up / facing +Z, so write it 1:1 and label the file Y up, metres.

    The stock operator would instead leave a -90 degree X rotation on every root node.
    """
    from io_scene_fbx import export_fbx_bin
    export_fbx_bin.save_single(
        _Reporter, bpy.context.scene, bpy.context.evaluated_depsgraph_get(), filepath=path,
        global_matrix=Matrix.Identity(4), axis_up="Y", axis_forward="-Z",
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        context_objects=objects, object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=True, use_mesh_edges=False,
        bake_anim=animation, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0, add_leaf_bones=False, path_mode="STRIP")


def main():
    global FAR_FROM
    args = parse_args()
    FAR_FROM = args.far_from
    if not re.fullmatch(r"[A-Za-z0-9_]+", args.name):
        raise SystemExit("name must be ASCII letters, digits or underscore")
    args.input, args.out = os.path.abspath(args.input), os.path.abspath(args.out)
    args.textures = args.textures and os.path.abspath(args.textures)
    targets = [int(x) for x in args.tris.split(",")]
    limits = [int(x) for x in args.influences.split(",")]
    min_detail = [float(x) for x in args.min_detail.split(",")]
    if not len(targets) == len(limits) == len(min_detail):
        raise SystemExit("--tris, --influences and --min-detail need the same number of values")

    lib.reset_scene()
    arm, body = gather(lib.import_model(args.input))
    if args.drop_materials:
        drop_materials(body, args.drop_materials.replace(",", "|"))
    source = {"file": os.path.relpath(args.input).replace("\\", "/"),
              "triangles": lib.triangle_count(body.data), "vertices": len(body.data.vertices),
              "bones": len(arm.data.bones),
              "maxInfluences": max(len(g) for g in lib.weights_of(body.data))}

    # Normalise: facing, height, feet on the ground.
    yaw = Matrix.Rotation(np.radians(args.yaw), 4, "Z")
    bake_transform(arm, body, yaw)
    lo, hi = lib.bounds([v.co for v in body.data.vertices])
    source["height"] = round(float(hi[2] - lo[2]), 4)
    scale = args.height / float(hi[2] - lo[2]) if args.height > 0 else 1.0
    resize = Matrix.Translation((0, 0, -float(lo[2]) * scale)) @ Matrix.Scale(scale, 4)
    bake_transform(arm, body, resize)

    roles = lib.detect_roles(arm, args.role)
    missing = [r for r in lib.REQUIRED_ROLES if r not in roles]
    if missing:
        raise SystemExit(f"Humanoid bones not recognised: {missing}. Use --role. Bones: {arm.data.bones.keys()}")
    foot, toe = (roles.get("left.foot"), roles.get("left.toes"))
    if foot and toe:
        d = arm.data.bones[toe].head_local - arm.data.bones[foot].head_local
        if -d.y < abs(d.x):
            raise SystemExit("The model does not face forward (-Y in Blender); pass --yaw")
    side = arm.data.bones[roles["left.upperArm"]].head_local.x
    if side <= 0:
        raise SystemExit("Left arm is on the wrong side; the model is mirrored or faces backwards (--yaw 180)")

    if args.cover:
        _covers.add_mask(body, roles["head"], args.cover, args.textures)
    if args.leaf_hat:
        _covers.add_leaf_hat(body, roles["head"], args.textures)
        args.height = round(float(max(v.co.z for v in body.data.vertices)), 4)  # body height plus the hat
    materials, images = material_report(body, args.textures)
    merged, removed = reduce_skeleton(arm, body, roles, args)
    if args.cover and "jaw" in roles:
        for groups in merged:
            if roles["jaw"] in groups:
                groups[roles["head"]] = groups.get(roles["head"], 0.0) + groups.pop(roles["jaw"])
    if args.socket:
        add_sockets(arm, roles, args.socket)
    bone_names = [b.name for b in arm.data.bones]
    repaired = write_weights(body, merged, bone_names, limits[0])
    degenerate = triangulate(body)
    welded = weld(body, arm, args.weld) if args.weld > 0 else (0, 0)
    source["facesAgainstShadingNormal"] = lib.faces_against_shading(lib.Surface(body.data))
    face_normals_outward(body.data)

    head_bones = [roles[r] for r in ("head", "jaw") if r in roles]
    folder = os.path.join(args.out, args.name)
    os.makedirs(folder, exist_ok=True)
    regions = name_regions(body, images, roles)
    factors = gltf_factors(args.input, materials, images)
    baker, atlas_info = make_atlas(body, materials, images, regions, args, folder, factors)

    base = f"MS_{args.name}"
    body.name = body.data.name = f"{base}_LOD0"
    if lib.triangle_count(body.data) > targets[0]:
        surface = lib.Surface(body.data)
        full = body
        body, _, first = build_lod(full, surface, 0, targets[0], limits[0], min_detail[0], bone_names, head_bones,
                               f"{base}_LOD0x")
        bpy.data.objects.remove(full)
        body.name = body.data.name = f"{base}_LOD0"
    else:
        first = "source mesh"
    surface = lib.Surface(body.data)
    lods, dropped, forced = [body], [0], [first]
    for i in range(1, len(targets)):
        if args.remesh_last and i == len(targets) - 1:
            ob, n, hard = build_remeshed_lod(body, surface, i, targets[i], limits[i], bone_names, f"{base}_LOD{i}")
        else:
            ob, n, hard = build_lod(body, surface, i, targets[i], limits[i], min_detail[i], bone_names, head_bones,
                                    f"{base}_LOD{i}")
        lods.append(ob)
        dropped.append(n)
        forced.append(hard)

    # Head: centre of everything the head bone (and jaw) owns on the main surface.
    parts = lib.islands(body.data)
    big = max(p[0] for p in parts)
    solid = {i for p in parts if p[0] >= 0.1 * big for f in p[2] for i in body.data.polygons[f].vertices}
    head_names = {roles["head"], roles.get("jaw")}
    head_points = [body.data.vertices[i].co for i, w in enumerate(named_weights(body))
                   if i in solid and max(w, key=w.get) in head_names]
    hlo, hhi = lib.bounds(head_points)
    centre = (hlo + hhi) / 2
    head_bone = arm.data.bones[roles["head"]].head_local
    offset = Vector((centre[0], centre[1], centre[2] - args.head_center))

    report = {
        "schema": 1, "name": args.name, "fbx": f"{base}.fbx", "blender": bpy.app.version_string,
        "source": source, "credit": args.credit or None,
        "budget": {"triangles": targets, "influences": limits, "bones": args.max_bones,
                   "materials": 1, "mirroredUv": args.mirrored_uv, "remeshedLast": args.remesh_last, "height": args.height, "headCenterHeight": args.head_center,
                   "headTolerance": 0.10, "origin": "07-rendering-plan.md 3.2/3.3, 03-architecture.md 3.10"},
        "scaleApplied": round(scale, 5),
        "skeleton": {"root": arm.name, "bones": len(bone_names), "names": bone_names,
                     "humanoidRoles": roles, "mergedInto": removed},
        "lods": [],
        "head": {
            "boneName": roles["head"], "boneHeight": round(head_bone.z, 4),
            "boneMinusTarget": round(head_bone.z - args.head_center, 4),
            "centerHeight": round(float(centre[2]), 4),
            "centerForward": round(-float(centre[1]), 4), "centerSide": round(float(centre[0]), 4),
            "restDistanceToHitCenter": round(offset.length, 4),
            "withinTolerance": bool(offset.length <= 0.10)},
        "material": f"M_{args.name}", "atlas": atlas_info, "sourceMaterials": materials,
        "unweightedVerticesRepaired": repaired,
        "weld": {"distance": args.weld, "verticesMerged": welded[0], "liningFacesDropped": welded[1]},
        "zeroAreaTrianglesInLod0": degenerate,
    }
    rest0 = [v.co.copy() for v in body.data.vertices]
    for i, ob in enumerate(lods):
        me = ob.data
        lo, hi = lib.bounds([v.co for v in me.vertices])
        per_mat = [0] * len(me.materials)
        for p in me.polygons:
            per_mat[p.material_index] += 1
        here = lib.Surface(me)
        report["lods"].append({
            "mesh": ob.name, "triangles": lib.triangle_count(me), "vertices": len(me.vertices),
            "gpuVertices": gpu_vertices(me), "trianglesPerRegion": dict(zip(regions, per_mat)),
            "texelsFromOtherIslands": round(baker.foreign_fraction(corner_uvs(me), face_ints(me, "uv_cluster")), 5),
            "maxInfluences": max(len(g) for g in lib.weights_of(me)),
            "bonesUsed": len({n for w in named_weights(ob) for n in w}),
            "loosePartsDropped": dropped[i], "reduction": forced[i],
            "sizeXYZ_unity": [round(float(x), 4) for x in (hi[0] - lo[0], hi[2] - lo[2], hi[1] - lo[1])],
            "distanceToLod0_mm": lib.distance_stats_mm(surface.distances([v.co for v in me.vertices])),
            "lod0DistanceToThis_mm": lib.distance_stats_mm(here.distances(rest0)),
        })
    report["boneRest"] = {b.name: [round(x, 6) for x in b.head_local] for b in arm.data.bones}

    # Z up, facing -Y  ->  Y up, facing +Z.
    turn = Matrix.Rotation(np.radians(-90), 4, "X")
    arm.data.transform(turn)
    for ob in lods:
        ob.parent = None
        ob.data.transform(turn)
        ob.matrix_world = Matrix.Identity(4)
        ob.modifiers.clear()
        ob.modifiers.new("Armature", "ARMATURE").object = arm
    merge_materials(lods, f"M_{args.name}")
    arm.data.update_tag()  # Armature.transform does not refresh the pose, and the exporter reads the pose
    bpy.context.view_layer.update()
    lag = lib.pose_vs_rest(arm)
    if lag > 1e-5:
        raise SystemExit(f"Pose and rest differ by {lag}; the FBX nodes would not match the bind pose")

    export_fbx(os.path.abspath(os.path.join(folder, f"{base}.fbx")), [arm] + lods)
    if args.clips:
        report["clips"] = clips.export_clips(arm, lods[0], args.input, resize @ yaw, turn, roles, folder, args.name,
                                             export_fbx)
    lib.save_report(os.path.join(folder, f"{base}.json"), report)
    print("BUILD OK", args.name, [l["triangles"] for l in report["lods"]], "bones", len(bone_names))


if __name__ == "__main__":
    main()
