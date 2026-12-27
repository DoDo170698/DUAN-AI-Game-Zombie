"""Builds the two pickups (medical kit, ammo box): 3 LODs, one 1K atlas each.
  tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/pickup_build.py -- bake
  python -I tools/blender/pickup_textures.py
  tools\\blender.cmd ... --python tools/blender/pickup_build.py -- finish     (export, read back, previews)
Blender axes: X right, -Y front, Z up, metres. The latches and handles come from Poly Haven medical_box (TPA-028)
and ammo_box (TPA-029); the bodies are rebuilt to pickup proportions. Every corner stores its position and normal in
the closed pose ("P0", "N0") plus a surface number and a seed ("ID"); the bake writes these to images and
pickup_textures.py paints from them, so all LODs share one atlas and look the same."""
import json, math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
PH = os.path.join(ROOT, ".tmp", "asset-staging", "downloads", "polyhaven")
WORK = os.path.join(ROOT, ".tmp", "asset-work", "pickup")
OUT = os.path.join(ROOT, ".tmp", "asset-staging", "processed", "pickups")
PREV = os.path.join(ROOT, ".tmp", "asset-staging", "processed", "previews", "pickups")
GREEN, STEEL, OLIVE, INNER, WOOD, BRASS, COPPER, MAG, TOPFAKE = range(1, 10)
BAKE = 2048
LIMIT = (2500, 800, 200)
T = Matrix.Translation


class Mesh:
    def __init__(self):
        self.v, self.f, self.m, self.s, self.x = [], [], [], [], []

    def add(self, v, f, mat, pose=None, seed=0.0):
        """v: closed-pose positions; pose: matrix from closed pose to final pose."""
        b = len(self.v)
        self.v += [Vector(p) for p in v]
        self.x += [(pose @ Vector(p)) if pose else Vector(p) for p in v]
        self.f += [tuple(b + i for i in q) for q in f]
        self.m += [mat] * len(f); self.s += [seed] * len(f)

    def stack(self, rings, seg, mats, c=(0, 0), bottom=None, top=None, pose=None):
        """Rounded rectangles (w, d, radius, z) joined from first to last; faces look away from the axis going up."""
        v, f, n = [], [], 4 * (seg + 1)
        for w, d, r, z in rings:
            for k, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
                for i in range(seg + 1):
                    a = math.pi / 2 * (k + i / max(seg, 1)) if seg else math.pi / 2 * (k + .5)
                    rr = r if seg else 0
                    v.append((c[0] + sx * (w / 2 - rr) + rr * math.cos(a), c[1] + sy * (d / 2 - rr) + rr * math.sin(a), z))
        for j in range(len(rings) - 1):
            self.add(v[j * n:(j + 2) * n], [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], mats if isinstance(mats, int) else mats[j], pose)
        if bottom:
            self.add(v[:n], [tuple(reversed(range(n)))], bottom, pose)
        if top:
            self.add(v[-n:], [tuple(range(n))], top, pose)

    def box(self, c, s, mat, seed=0.0, drop="", pose=None):
        v = [(c[0] + x * s[0] / 2, c[1] + y * s[1] / 2, c[2] + z * s[2] / 2) for z in (-1, 1) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        f = {"b": (3, 2, 1, 0), "t": (4, 5, 6, 7), "f": (0, 1, 5, 4), "r": (1, 2, 6, 5), "k": (2, 3, 7, 6), "l": (3, 0, 4, 7)}
        self.add(v, [q for k, q in f.items() if k not in drop], mat, pose, seed)

    def source(self, asset, names, m, mat, goal, pose=None, keep=None):
        v, f = part(asset, names, goal, keep)
        self.add([m @ p for p in v], f, mat, pose)

    def round(self, seg, pose, tip=True):
        """A cartridge standing at the origin, 60 mm tall."""
        ring = lambda r, z: [(r * math.cos(2 * math.pi * (i + .5) / seg), r * math.sin(2 * math.pi * (i + .5) / seg), z) for i in range(seg)]
        q = [(i, (i + 1) % seg, seg + (i + 1) % seg, seg + i) for i in range(seg)]
        if tip:
            self.add(ring(.0125, 0) + ring(.0118, .034), q, BRASS, pose)
            self.add(ring(.0118, .034) + ring(.0075, .041), q, BRASS, pose)
            self.add(ring(.0075, .041) + ring(.0055, .051), q, COPPER, pose)
            self.add(ring(.0055, .051) + [(0, 0, .060)], [(i, (i + 1) % seg, seg) for i in range(seg)], COPPER, pose)
        else:
            self.add(ring(.0125, 0) + ring(.0105, .038), q, BRASS, pose)
            self.add(ring(.0105, .038) + [(0, 0, .060)], [(i, (i + 1) % seg, seg) for i in range(seg)], COPPER, pose)

    def object(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.x, [], self.f); me.update()
        rest = bpy.data.meshes.new(name + "r"); rest.from_pydata(self.v, [], self.f); rest.update()
        P = me.attributes.new("P0", "FLOAT_VECTOR", "CORNER"); N = me.attributes.new("N0", "FLOAT_VECTOR", "CORNER"); I = me.attributes.new("ID", "FLOAT_VECTOR", "CORNER")
        for p, r, mat, seed in zip(me.polygons, rest.polygons, self.m, self.s):
            for l, vi in zip(p.loop_indices, p.vertices):
                P.data[l].vector = self.v[vi]; N.data[l].vector = r.normal; I.data[l].vector = (mat / 10, seed, 0)
        ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5)
        bmesh.ops.triangulate(bm, faces=bm.faces, ngon_method="BEAUTY")
        bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
        bm.to_mesh(me); bm.free()
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        me.set_sharp_from_angle(angle=math.radians(38))
        return ob


_cache = {}


def part(asset, names, goal, keep):
    key = (asset, names, goal, bool(keep))
    if key in _cache:
        return _cache[key]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(PH, asset, asset + "_2k.fbx"), use_anim=False)
    bpy.context.view_layer.update()
    new = [o for o in bpy.data.objects if o not in before]
    bm = bmesh.new()
    for o in new:
        if o.type == "MESH" and o.name.split(".")[0] in names:
            tmp = o.data.copy(); tmp.transform(o.matrix_world); bm.from_mesh(tmp)
    if keep:
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not keep(v.co)], context="VERTS")
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    me = bpy.data.meshes.new("p"); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("p", me); bpy.context.collection.objects.link(ob)
    if len(me.polygons) > goal:
        m = ob.modifiers.new("d", "DECIMATE"); m.ratio = goal / len(me.polygons)
        me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    r = [v.co.copy() for v in me.vertices], [tuple(p.vertices) for p in me.polygons]
    for o in new + [ob]:
        bpy.data.objects.remove(o)
    _cache[key] = r
    return r


# --- the two items --------------------------------------------------------------------------
def medkit(lod):
    m = Mesh(); seg = (4, 2, 0)[lod]
    if lod == 2:
        m.stack([(.370, .230, 0, 0), (.370, .230, 0, .150)], 0, GREEN)
        m.stack([(.380, .240, 0, .150), (.380, .240, 0, .192), (.364, .224, 0, .200)], 0, GREEN, top=GREEN)
        for s in (-1, 1):
            m.box((s * .137, -.118, .152), (.03, .012, .044), STEEL, drop="kb")
        return m, None, []
    body = [(.360, .220, .028, 0), (.370, .230, .032, .005), (.370, .230, .032, .144), (.364, .224, .030, .147), (.364, .224, .030, .151)]
    lid = [(.366, .226, .031, .1495), (.380, .240, .036, .1495), (.380, .240, .036, .156), (.375, .235, .034, .159), (.375, .235, .034, .187),
           (.371, .231, .033, .194), (.361, .221, .030, .1985), (.345, .205, .026, .1985), (.340, .200, .024, .200)]
    if lod:
        body, lid = body[1:3] + body[4:], [lid[1], lid[4], lid[6], lid[8]]
        body[0] = (.370, .230, .032, 0)
    m.stack(body, seg, GREEN)  # no bottom: it always lies on something
    m.stack(lid, seg, GREEN, top=GREEN)
    if lod == 0:
        latch = T((0, .1755 - .1190, .0865)) @ Matrix.Diagonal((.9, 1, 1, 1))
        m.source("medical_box", ("medical_box_latch",), latch, STEEL, 330)
        m.source("medical_box", ("medical_box_latch_rings",), latch, STEEL, 230)
        for s in (-1, 1):
            turn = Matrix.Rotation(math.pi / 2 * s, 4, "Z")
            m.source("medical_box", ("medical_box_handle",), T((s * .1845, 0, .100)) @ turn @ T((0, .1665, 0)) @ Matrix.Diagonal((.8, 1, .9, 1)), STEEL, 216)
        for s in (-1, 0, 1):
            m.box((s * .11, .119, .150), (.06, .006, .022), STEEL, drop="f")
    else:
        for s in (-1, 1):
            m.box((s * .137, -.119, .128), (.030, .008, .044), STEEL, drop="k")
            m.box((s * .137, -.1215, .152), (.024, .006, .012), STEEL, drop="k")
            for y in (-1, 1):
                m.box((s * .187, y * .062, .122), (.005, .005, .037), STEEL, drop="lrb"[0 if s > 0 else 1])
            m.box((s * .187, 0, .1045), (.005, .129, .005), STEEL, drop="l" if s > 0 else "r")
    return m, None, []


HINGE = Vector((0, .108, .236))
OPEN = T(HINGE) @ Matrix.Rotation(math.radians(-104), 4, "X") @ T(-HINGE)


def ammo(lod):
    m = Mesh(); seg = (3, 1, 0)[lod]
    # the low crate
    t, H = .014, .078
    if lod == 2:
        m.box((0, 0, H / 2), (.5, .26, H), WOOD, .1, drop="t")
        m.add([(-.25, -.13, H), (.25, -.13, H), (.25, .13, H), (-.25, .13, H)], [(0, 1, 2, 3)], WOOD, None, .4)
    else:
        rows = 2 if lod == 0 else 1
        h = H / rows
        for i in range(rows):
            z, g = h * (i + .5), .0015 * (rows - 1)
            for y in (-1, 1):
                m.box((0, y * (.13 - t / 2), z), (.5, t, h - g), WOOD, .1 + .2 * i + .05 * y)
            for x in (-1, 1):
                m.box((x * (.25 - t / 2), 0, z), (t, .26 - 2 * t, h - g), WOOD, .5 + .2 * i + .05 * x, drop="fk")
        m.box((0, 0, .008), (.5 - 2 * t, .26 - 2 * t, .012), WOOD, .77, drop="fklr")
        if lod == 0:
            for x in (-1, 1):
                for y in (-1, 1):
                    m.box((x * .19, y * .1325, H / 2), (.034, .005, H - .006), WOOD, .3 + .1 * x, drop="k" if y < 0 else "f")
    # the can
    z0, z1, w, d = .014, .236, .440, .208
    if lod == 2:
        m.stack([(w, d, 0, H), (w, d, 0, z1)], 0, OLIVE)
        m.add([(-w / 2, -d / 2, z1), (w / 2, -d / 2, z1), (w / 2, d / 2, z1), (-w / 2, d / 2, z1)], [(0, 1, 2, 3)], TOPFAKE)
    else:
        outer = [(w - .008, d - .008, .012, z0), (w, d, .014, z0 + .004), (w, d, .014, z1 - .018), (w + .006, d + .006, .017, z1 - .015), (w + .006, d + .006, .017, z1 - .003),
                 (w, d, .014, z1), (w - .008, d - .008, .011, z1), (w - .010, d - .010, .010, z1 - .003), (w - .010, d - .010, .010, .170)]
        if lod:
            outer = [(w, d, .014, .02), (w, d, .014, z1), (w - .010, d - .010, .010, z1), (w - .010, d - .010, .010, .170)]
        k = len(outer) - 1
        m.stack(outer, seg, [OLIVE] * (k - 1) + [INNER], top=INNER)
    # the lid: drawn closed, then swung open
    L0, L1 = z1 + .001, z1 + .015
    if lod == 2:
        m.box((0, 0, (L0 + L1) / 2), (.452, .220, .014), OLIVE, pose=OPEN)
    else:
        lid = [(w - .006, d - .006, .012, L0 + .008), (w + .006, d + .006, .018, L0), (w + .012, d + .012, .020, L0), (w + .012, d + .012, .020, L1 - .004), (w + .004, d + .004, .016, L1)]
        if lod:
            lid = [lid[0], lid[2], lid[4]]
        m.stack(lid, seg, OLIVE, bottom=OLIVE, top=OLIVE, pose=OPEN)
        for x in (-.13, .13):
            m.box((x, .111, z1 - .004), (.07, .008, .030), STEEL, drop="f")
    if lod == 0:
        up = T((0, 0, L1 - .158)) @ T((0, 0, .158)) @ Matrix.Diagonal((1.7, 1.7, 1.5, 1)) @ Matrix.Rotation(math.pi / 2, 4, "Z") @ T((0, .003, -.158))
        m.source("ammo_box", ("ammo_box_handle",), up, STEEL, 120, pose=OPEN)
        m.source("ammo_box", ("ammo_box_handle_ring_a", "ammo_box_handle_ring_b"), up, STEEL, 120, pose=OPEN)
        latch = T((w / 2 + .002, 0, .196)) @ Matrix.Diagonal((1.5, 1.7, 1.7, 1)) @ Matrix.Rotation(math.pi / 2, 4, "Z") @ T((0, .121, -.060))
        m.source("ammo_box", ("ammo_box_latch",), latch, STEEL, 170)
    # contents: magazines on the left, loose rounds on the right
    proto, copies = None, []
    if lod < 2:
        n = 4 if lod == 0 else 3
        for i in range(n):
            x = -.188 + i * .186 / n + .02
            m.box((x, 0, .1935), (.030, .165, .047), MAG, .1 * i, drop="b")
            if lod == 0:
                for s in (-1, 1):
                    m.box((x + s * .0125, 0, .2205), (.005, .165, .009), MAG, .1 * i, drop="b")
            copies.append(T((x, .040, .2235)) @ Matrix.Rotation(math.pi / 2, 4, "X") @ Matrix.Diagonal((.9, .9, 1.45, 1)))
        nx, ny = (6, 5) if lod == 0 else (5, 4)
        for i in range(nx):
            for j in range(ny):
                k = (i * 7 + j * 13) % 5
                s = 1 if lod == 0 else 1.15
                copies.append(T((.022 + .180 * (i + .5) / nx, -.085 + .170 * (j + .5) / ny, .184 + .0022 * k)) @ Matrix.Rotation(.05 * (k - 2), 4, "XYZ"[k % 2]) @ Matrix.Diagonal((s, s, 1, 1)))
        proto = Mesh(); proto.round(5 if lod == 0 else 4, None, lod == 0)
    return m, proto, copies


ITEMS = {"Medkit": medkit, "Ammo": ammo}
UVSCALE = (1.0, .42, .34)


# --- unwrap and bake ------------------------------------------------------------------------
def only(*obs):
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]


def unwrap(obs, scales):
    for o in obs:
        o.data.uv_layers.new(name="UVMap")
        only(o); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=1.0, island_margin=0, area_weight=.5, correct_aspect=False, scale_to_bounds=False)
        bpy.ops.object.mode_set(mode="OBJECT")
        # one texel density: UV area = surface area * scale^2
        me = o.data; uv = me.uv_layers[0].data
        A = sum(p.area for p in me.polygons)
        B = sum(abs((uv[l[1]].uv - uv[l[0]].uv).cross(uv[l[2]].uv - uv[l[0]].uv)) / 2 for l in (list(p.loop_indices) for p in me.polygons))
        k = math.sqrt(A / B) * scales[o.name]
        for q in uv:
            q.uv *= k
    only(*obs); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, rotate_method="CARDINAL", scale=True, margin_method="FRACTION", margin=.0045, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")


def bake(item):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.render.bake.margin = 0; sc.render.bake.use_clear = False
    sc.world = bpy.data.worlds.new("w")
    obs, scales, info = [], {}, {}
    for lod in range(3):
        main, proto, copies = ITEMS[item](lod)
        a = main.object(f"L{lod}"); obs.append(a); scales[a.name] = UVSCALE[lod]
        if proto:
            b = proto.object(f"R{lod}"); obs.append(b); scales[b.name] = (1.7, 1.3)[lod]
        info[lod] = [[list(r) for r in c] for c in copies]
    unwrap(obs, scales)
    mat = bpy.data.materials.new("b"); mat.use_nodes = True; nt = mat.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial"); em = nt.nodes.new("ShaderNodeEmission"); at = nt.nodes.new("ShaderNodeAttribute"); add = nt.nodes.new("ShaderNodeVectorMath")
    add.inputs[1].default_value = (1, 1, 1); tex = nt.nodes.new("ShaderNodeTexImage"); nt.nodes.active = tex
    nt.links.new(at.outputs["Vector"], add.inputs[0]); nt.links.new(add.outputs[0], em.inputs[0]); nt.links.new(em.outputs[0], out.inputs[0])
    for o in obs:
        o.data.materials.clear(); o.data.materials.append(mat)
    for name in ("P0", "N0", "ID", "AO"):
        im = bpy.data.images.new(name, BAKE, BAKE, float_buffer=True, alpha=False); im.colorspace_settings.name = "Non-Color"; im.generated_color = (0, 0, 0, 1); tex.image = im
        sc.cycles.samples = 24 if name == "AO" else 1; sc.world.light_settings.distance = .12
        at.attribute_name = name
        for o in obs:
            for q in obs:
                q.hide_render = q is not o
            only(o); bpy.ops.object.bake(type="AO" if name == "AO" else "EMIT", margin=0, use_clear=False)
        a = np.empty(BAKE * BAKE * 4, np.float32); im.pixels.foreach_get(a)
        np.save(os.path.join(WORK, f"{item}_{name}.npy"), a.reshape(BAKE, BAKE, 4)[::-1, :, :3 if name != "AO" else 1].astype(np.float16 if name == "AO" else np.float32))
    json.dump(info, open(os.path.join(WORK, item + ".json"), "w"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, item + ".blend"))
    print("BAKED", item, [(o.name, len(o.data.polygons)) for o in obs])


# --- export, read back, previews ------------------------------------------------------------
def finish(item):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, item + ".blend"))
    info = json.load(open(os.path.join(WORK, item + ".json")))
    mat = bpy.data.materials.new("M_Pickup_" + item); final = []
    for lod in range(3):
        o = bpy.data.objects[f"L{lod}"]; bm = bmesh.new(); bm.from_mesh(o.data)
        r = bpy.data.objects.get(f"R{lod}")
        for c in info[str(lod)]:
            t = r.data.copy(); t.transform(Matrix(c)); bm.from_mesh(t)
        name = f"MS_Pickup_{item}_LOD{lod}"
        me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
        for n in ("P0", "N0", "ID"):
            me.attributes.remove(me.attributes[n])
        me.materials.append(mat)
        q = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(q)
        only(q); w = q.modifiers.new("n", "WEIGHTED_NORMAL"); w.keep_sharp = True; w.weight = 60; bpy.ops.object.modifier_apply(modifier="n")
        final.append(q)
    os.makedirs(OUT, exist_ok=True); only(*final)
    path = os.path.join(OUT, f"MS_Pickup_{item}.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_UNITS",
                             mesh_smooth_type="OFF", use_mesh_modifiers=False, use_tspace=False, bake_anim=False, path_mode="STRIP", embed_textures=False)
    return verify(item, path)


def verify(item, path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    from io_scene_fbx import parse_fbx
    root = parse_fbx.parse(path)[0]
    gs = next(e for e in root.elems if e.id == b"GlobalSettings")
    unit = next(p.props[4] for q in gs.elems if q.id == b"Properties70" for p in q.elems if p.props[0] == b"UnitScaleFactor")
    bpy.ops.import_scene.fbx(filepath=path); bpy.context.view_layer.update()
    bad, res = [], {"unitScale": unit, "lods": []}
    if unit != 100:
        bad.append(f"unit {unit}")
    for lod in range(3):
        o = bpy.data.objects.get(f"MS_Pickup_{item}_LOD{lod}")
        if not o:
            bad.append(f"no LOD{lod}"); continue
        P = [o.matrix_world @ v.co for v in o.data.vertices]
        lo = [round(min(p[i] for p in P), 4) for i in range(3)]; hi = [round(max(p[i] for p in P), 4) for i in range(3)]
        n = sum(len(p.vertices) - 2 for p in o.data.polygons)
        uv = [q.uv for q in o.data.uv_layers[0].data]
        res["lods"].append({"triangles": n, "vertices": len(P), "min": lo, "max": hi})
        if n > LIMIT[lod]: bad.append(f"LOD{lod} {n} triangles")
        if abs(lo[2]) > .0011: bad.append(f"LOD{lod} bottom {lo[2]}")
        if abs(lo[0] + hi[0]) > .012: bad.append(f"LOD{lod} not centred in X")
        if min(min(u) for u in uv) < 0 or max(max(u) for u in uv) > 1: bad.append("UV outside 0..1")
        if [s.name.split(".")[0] for s in o.data.materials] != ["M_Pickup_" + item]: bad.append("material slots")
        if any(p.area < 1e-10 for p in o.data.polygons): bad.append(f"LOD{lod} empty faces")
    preview(item)
    return res, bad


def preview(item):
    os.makedirs(PREV, exist_ok=True)
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 24; sc.cycles.use_denoising = True
    sc.view_settings.view_transform = "AgX"
    m = bpy.data.materials.new("pv"); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    def tex(s, nc):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(OUT, f"T_Pickup_{item}_{s}.png"))
        if nc: t.image.colorspace_settings.name = "Non-Color"
        return t
    bc, no, mo = tex("BC", 0), tex("N", 1), tex("MOS", 1)
    sp = nt.nodes.new("ShaderNodeSeparateColor"); inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1; nm = nt.nodes.new("ShaderNodeNormalMap")
    mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs[0].default_value = 1
    L = nt.links.new
    L(mo.outputs[0], sp.inputs[0]); L(bc.outputs[0], mul.inputs[6]); L(sp.outputs[1], mul.inputs[7]); L(mul.outputs[2], b.inputs["Base Color"]); L(sp.outputs[0], b.inputs["Metallic"])
    L(mo.outputs[1], inv.inputs[1]); L(inv.outputs[0], b.inputs["Roughness"]); L(no.outputs[0], nm.inputs[1]); L(nm.outputs[0], b.inputs["Normal"])
    lods = [bpy.data.objects[f"MS_Pickup_{item}_LOD{i}"] for i in range(3)]
    for o in lods:
        o.data.materials[0] = m
    g = bpy.data.meshes.new("g"); g.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)]); go = bpy.data.objects.new("g", g); bpy.context.collection.objects.link(go)
    gm = bpy.data.materials.new("g"); gm.use_nodes = True; gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.07, .07, .072, 1); gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = .7; g.materials.append(gm)
    sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True; bg = sc.world.node_tree.nodes["Background"]
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); bpy.context.collection.objects.link(cam); sc.camera = cam
    ls = []
    def light(kind, p, e, size=.6, col=(1, 1, 1)):
        d = bpy.data.lights.new("l", kind); d.energy = e; d.color = col
        if kind == "AREA": d.size = size
        o = bpy.data.objects.new("l", d); bpy.context.collection.objects.link(o); o.location = p; ls.append(o)
        o.rotation_euler = (Vector((0, 0, .1)) - o.location).to_track_quat("-Z", "Y").to_euler(); return o
    def shot(name, p, look, fov, w, h):
        cam.location = p; cam.rotation_euler = (Vector(look) - Vector(p)).to_track_quat("-Z", "Y").to_euler(); cam.data.sensor_fit = "VERTICAL"; cam.data.angle = math.radians(fov)
        r = sc.render; r.use_border = r.use_crop_to_border = w == 1920  # the far view only needs its middle
        r.border_min_x, r.border_max_x, r.border_min_y, r.border_max_y = 760 / 1920, 1160 / 1920, 315 / 1080, 565 / 1080
        sc.render.resolution_x, sc.render.resolution_y = w, h; sc.render.filepath = os.path.join(WORK, f"pv_{item}_{name}.png"); bpy.ops.render.render(write_still=True)
    bg.inputs[0].default_value = (.5, .55, .6, 1); bg.inputs[1].default_value = .35
    light("AREA", (-1, -1.4, 1.5), 32); light("AREA", (1.4, .3, 1), 12, col=(.8, .9, 1))
    for i, o in enumerate(lods):
        for q in lods: q.hide_render = q is not o
        shot(f"near{i}", (.55, -.95, .75), (0, 0, .15), 32, 720, 560)
    for q in lods: q.hide_render = q is not lods[0]
    shot("back", (-.6, .95, .7), (0, 0, .15), 32, 720, 560); shot("top", (0, -.35, 1.15), (0, 0, .1), 32, 720, 560)
    for l in ls: bpy.data.objects.remove(l)
    # 10 m away at night: moonlight and a hand torch at the camera; 60 degree view at 1080p, no post effects
    bg.inputs[0].default_value = (.35, .5, .8, 1); bg.inputs[1].default_value = .012
    for q in lods: q.hide_render = q is not lods[1]
    s = light("SPOT", (.2, -10, 1.5), 900); s.data.spot_size = math.radians(40); s.data.spot_blend = .6
    shot("far_torch", (0, -10, 1.65), (0, 0, .6), 60, 1920, 1080)
    s.data.energy = 0; bg.inputs[1].default_value = .06
    shot("far_moon", (0, -10, 1.65), (0, 0, .6), 60, 1920, 1080)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    names = a[1:] or list(ITEMS)
    if a[0] == "bake":
        for n in names:
            bake(n)
    else:
        ok, rep = True, {}
        for n in names:
            r, bad = finish(n); rep[n] = r; ok &= not bad
            print("CHECK", n, "DAT" if not bad else "LOI " + "; ".join(bad), json.dumps(r))
        p = os.path.join(OUT, "pickups.json"); old = json.load(open(p)) if os.path.exists(p) else {}
        old.update(rep); json.dump(old, open(p, "w"), indent=1)
        if not ok:
            raise SystemExit(1)
