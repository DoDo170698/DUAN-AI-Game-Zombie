"""Shared helpers for the zombie LOD pipeline (runs inside Blender's Python only)."""
import json
import math
import os
import re
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc


def script_args():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_model(path):
    """Import FBX or glTF without animation. Returns the new objects."""
    ext = os.path.splitext(path)[1].lower()
    before = set(bpy.data.objects)
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path, use_anim=False, ignore_leaf_bones=False)
    elif ext in (".glb", ".gltf"):
        # merge_vertices: glTF splits vertices at UV seams, which would tear under decimation.
        bpy.ops.import_scene.gltf(filepath=path, merge_vertices=True, bone_heuristic="TEMPERANCE")
    else:
        raise SystemExit(f"Unsupported input format: {ext}")
    for ob in bpy.data.objects:
        ob.animation_data_clear()
    for action in list(bpy.data.actions):
        bpy.data.actions.remove(action)
    return [o for o in bpy.data.objects if o not in before]


def triangle_count(mesh):
    return sum(len(p.vertices) - 2 for p in mesh.polygons)


def weights_of(mesh):
    """Per-vertex list of (group index, weight), positive weights only."""
    return [[(g.group, g.weight) for g in v.groups if g.weight > 0.0] for v in mesh.vertices]


# --- humanoid roles -------------------------------------------------------------------------

REQUIRED_ROLES = ["hips", "spine", "head"] + [
    f"{s}.{r}" for s in ("left", "right")
    for r in ("upperArm", "lowerArm", "hand", "upperLeg", "lowerLeg", "foot")]

# Tested in order against the bone name with prefix, side and separators removed.
_ROLE_PATTERNS = [
    ("jaw", r"m?jaw"), ("head", r"head"), ("neck", r"neck\d*"),
    ("hips", r"pelvis|hips?"), ("spine", r"spine\d*|chest|upperchest|torso"),
    ("lowerArm", r"forearm|lowerarm|elbow"), ("upperArm", r"upperarm|uparm|arm"),
    ("shoulder", r"clavicle|shoulder|collar(bone)?"), ("hand", r"hand|wrist"),
    ("upperLeg", r"thigh|upperleg|upleg"), ("lowerLeg", r"calf|shin|lowerleg|leg|knee"),
    ("foot", r"foot|ankle"), ("toes", r"toes?(0|01|base)?"),
]
_SIDED = {"lowerArm", "upperArm", "shoulder", "hand", "upperLeg", "lowerLeg", "foot", "toes"}


def _split_side(name):
    n = re.sub(r"^(bip\d+|mixamorig\d*|def|org|cc_base)[\s:_\-.]+", "", name, flags=re.I)
    if re.search(r"\.x$", n):  # Auto-Rig Pro export: root.x, spine_01.x, arm_stretch.l
        n = "hips" if n == "root.x" else n[:-2]
    n = n.replace("_stretch", "")
    n = re.sub(r"_\d+$", "", n)  # Sketchfab appends _012 to node names
    side = None
    m = re.search(r"left|right", n, re.I)
    if m:
        side = m.group(0).lower()
        n = n[:m.start()] + n[m.end():]
    else:
        m = re.search(r"(?:^|[\s_.\-])([LlRr])(?=$|[\s_.\-])", n)
        if m:
            side = "left" if m.group(1).lower() == "l" else "right"
            n = n[:m.start()] + n[m.end():]
    return re.sub(r"[\s_.\-:]", "", n).lower(), side


def detect_roles(armature, overrides=()):
    """Map humanoid roles to bone names; the bone closest to the root wins."""
    roles = {}
    ordered = sorted(armature.data.bones, key=lambda b: (len(b.parent_recursive), b.name))
    for bone in ordered:
        core, side = _split_side(bone.name)
        for role, pattern in _ROLE_PATTERNS:
            if not re.fullmatch(pattern, core):
                continue
            if role in _SIDED:
                if side:
                    roles.setdefault(f"{side}.{role}", bone.name)
            elif role == "spine":
                for r in ("spine", "chest", "upperChest"):
                    if r not in roles:
                        roles[r] = bone.name
                        break
            else:
                roles.setdefault(role, bone.name)
            break
    for item in overrides:
        role, _, bone = item.partition("=")
        if bone not in armature.data.bones:
            raise SystemExit(f"--role {item}: no bone named '{bone}'")
        roles[role] = bone
    return roles


# --- geometry -------------------------------------------------------------------------------

class Surface:
    """Triangle soup with nearest-point queries, optionally with corner normals."""

    def __init__(self, mesh, coords=None):
        mesh.calc_loop_triangles()
        self.co = coords if coords is not None else [v.co.copy() for v in mesh.vertices]
        self.tris = [tuple(t.vertices) for t in mesh.loop_triangles]
        self.loops = [tuple(t.loops) for t in mesh.loop_triangles]
        self.material = [t.material_index for t in mesh.loop_triangles]
        self.corner_normals = [Vector(n.vector) for n in mesh.corner_normals]
        self.bvh = BVHTree.FromPolygons(self.co, self.tris, all_triangles=True)

    def distances(self, points):
        return np.array([self.bvh.find_nearest(p)[3] for p in points])

    def facing_dot(self, point, normal, material=None, slack=0.01):
        """Best alignment between `normal` and the surface around `point`, with its triangle."""
        near = self.bvh.find_nearest(point)[3]
        best = (-2.0, None, None)
        for loc, n, index, dist in self.bvh.find_nearest_range(point, near + slack):
            if material is not None and self.material[index] != material:
                continue
            # Prefer aligned triangles, then close ones.
            score = n.dot(normal) - 0.5 * (dist - near) / slack
            if score > best[0]:
                best = (score, index, loc)
        return best

    def normal_at(self, index, point):
        w = poly_3d_calc([self.co[i] for i in self.tris[index]], point)
        n = Vector()
        for k, loop in enumerate(self.loops[index]):
            n += self.corner_normals[loop] * w[k]
        return n.normalized()


def islands(mesh):
    """Connected parts as (triangle count, bounding diagonal, face indices)."""
    parent = list(range(len(mesh.vertices)))

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for e in mesh.edges:
        a, b = find(e.vertices[0]), find(e.vertices[1])
        if a != b:
            parent[max(a, b)] = min(a, b)
    parts = {}
    for p in mesh.polygons:
        parts.setdefault(find(p.vertices[0]), []).append(p.index)
    out = []
    for faces in parts.values():
        lo, hi = bounds([mesh.vertices[i].co for f in faces for i in mesh.polygons[f].vertices])
        out.append((len(faces), float(np.linalg.norm(hi - lo)), faces))
    return out


def flipped_faces(reference, co, tris, loose):
    """(faces turned away from every LOD0 triangle near them, zero-area count). tris[i] belongs to face i.

    Hair cards are thin and get straightened by up to 2 cm at the last LOD, so loose parts search wider.
    """
    flipped, empty = [], 0
    for f, t in enumerate(tris):
        a, b, c = (co[k] for k in t)
        n = (b - a).cross(c - a)
        if n.length < 2e-10:
            empty += 1
            continue
        n.normalize()
        centre = (a + b + c) / 3
        reach = reference.bvh.find_nearest(centre)[3] + (0.02 if f in loose else 0.01)
        if max(x[1].dot(n) for x in reference.bvh.find_nearest_range(centre, reach)) < 0.0:
            flipped.append(f)
    return flipped, empty


def faces_against_shading(surface, turn=None):
    """Triangles whose winding opposes their shading normal (artists do this on hair card backs)."""
    count = 0
    for tri, loops in zip(surface.tris, surface.loops):
        a, b, c = (surface.co[k] for k in tri)
        n = (b - a).cross(c - a)
        if n.length < 2e-10:
            continue
        shade = sum((surface.corner_normals[k] for k in loops), Vector())
        count += (turn @ shade if turn else shade).dot(n.normalized()) < 0.0
    return int(count)


def posed_coords(ob):
    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
    me = ev.to_mesh()
    co = [ob.matrix_world @ v.co for v in me.vertices]
    ev.to_mesh_clear()
    return co


def bounds(points):
    a = np.array([tuple(p) for p in points])
    return a.min(axis=0), a.max(axis=0)


def distance_stats_mm(d):
    return {"mean": round(float(d.mean()) * 1000, 2),
            "p95": round(float(np.percentile(d, 95)) * 1000, 2),
            "max": round(float(d.max()) * 1000, 2)}


# --- test pose ------------------------------------------------------------------------------

def _rotate_world(armature, bone, axis, degrees):
    pb = armature.pose.bones[bone]
    world = armature.matrix_world @ pb.matrix
    pivot = world.to_translation()
    turn = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(degrees), 4, axis) @ Matrix.Translation(-pivot)
    pb.matrix = armature.matrix_world.inverted() @ turn @ world
    bpy.context.view_layer.update()


def apply_test_pose(armature, roles):
    """Shambling reach: bends spine, shoulders, elbows, hips and knees. Z up, facing -Y."""
    for role, axis, deg in (
            ("hips", "X", 6), ("spine", "X", 14), ("neck", "X", -6), ("head", "Y", 14), ("jaw", "X", 16),
            ("left.upperArm", "X", -62), ("right.upperArm", "X", -38),
            ("left.lowerArm", "X", -22), ("right.lowerArm", "X", -48),
            ("left.upperLeg", "X", -34), ("left.lowerLeg", "X", 38),
            ("right.upperLeg", "X", 12), ("right.lowerLeg", "X", 26)):
        if role in roles:
            _rotate_world(armature, roles[role], axis, deg)


def pose_vs_rest(armature):
    """Largest matrix element difference between each posed bone and its rest matrix."""
    return max(abs(a - b) for pb in armature.pose.bones
               for ra, rb in zip(pb.matrix, pb.bone.matrix_local) for a, b in zip(ra, rb))


def load_report(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def save_report(path, data):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
        f.write("\n")
