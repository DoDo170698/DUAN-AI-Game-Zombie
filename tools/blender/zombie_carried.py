"""What ordinary zombies carried when they died: a school bag, a striped market sack, a shoulder bag, a cook's apron.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/zombie_carried.py -- build [--shape]
    python -X utf8 -I tools/art/survivor_paint.py Carried
    tools\\blender.cmd ... --python tools/blender/zombie_carried.py -- pack [--out <.../Characters/Zombies/Headwear>]
    tools\\blender.cmd ... --python tools/blender/zombie_carried.py -- look picture.png [--clay]

Every thing is laid on each of the four bodies by the same steps, so its faces and UVs are the same on all of them: one atlas,
baked on the first body. At most three bones per vertex: ZombieRenderer keeps the second place for the number of the body.
Same parts as the survivors' gear (_gearlib.py, survivor_gear.py); a file per body and thing, two levels, like the hats.
"""
import argparse
import hashlib
import math
import os
import re
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _gearlib as g  # noqa: E402
import survivor_gear as sg  # noqa: E402
from _gearlib import unit  # noqa: E402

BODIES = ("Male_Adult_01", "Male_Adult_05", "Female_Adult_01", "Female_Adult_05")
ZOMBIES = os.path.join(g.ROOT, "Assets", "GameZombie", "Art", "Characters", "Zombies")
WORK = os.path.join(g.WORK, "Carried")
OUT = os.path.join(g.ROOT, ".tmp", "v07", "people", "out", "Assets", "GameZombie", "Art", "Characters", "Zombies", "Headwear")
FAR = .34                       # share of the triangles that is left on the second level


class Kit(sg.Kit):
    """Four things that are never worn together. Pieces remember which one they belong to."""
    thing = 0

    def add(self, name, low, weights, **more):
        import bmesh
        bm = bmesh.new()                            # the same diagonal on every body
        bm.from_mesh(low.data)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3], quad_method="FIXED", ngon_method="BEAUTY")
        bm.to_mesh(low.data)
        bm.free()
        super().add(name, low, weights, **more)
        self.pieces[-1]["group"] = self.thing
        return low


def straps(kit, attach, low_at, width=.036, mid="strap"):
    """One flat band a side: from the bag over the shoulder, under the arm and back to its lower corner."""
    b = kit.body
    reach = .57 * b.bone("L UpperArm")[0]
    for s in (1, -1):
        top = b.top(s * (reach - .012), .01)
        z = top[2]
        start, low = np.array(attach(s)), np.array(low_at(s))
        pts = [start, b.back(s * (reach - .028), min(z - .055, start[2] + .05)) + np.array([0, .008, .008]), top,
               b.front(s * (reach + .002), z - .06), b.front(s * (reach + .016), z - .15), b.front(s * (reach + .030), z - .23),
               b.side(s, -.010, z - .30) + np.array([s * .004, 0, 0]), b.side(s, .055, z * .4 + low[2] * .6 - .12) + np.array([s * .006, 0, 0]), low]
        o = g.ribbon(b, "strap", pts, width, .003, gap=.005, n=22, across=3, mid=mid, free=[(0, .06), (.94, 1)], rounds=10, round_edge=.12)
        kit.add(f"{mid}{s}", o, kit.strap(o, [(0, .06, .12), (.95, 1, .10)], 22))


def backpack(kit):
    b = kit.body
    sh = b.top(.10, .03)[2]
    p = g.load_source(os.path.join(sg.SKETCHFAB, "backpack-school", "gltf"), "scene.gltf", {"Backpack.002": ("nylon", sg.tex("backpack-school", "Backpack.002"))},
                      drop=r"Object_(13|19|21)")
    g.normalise(p, 0, height=.41)
    low = g.low_from(p, 620, voxel=.007)
    move = sg.seat(kit, p, sh - .43, lean=-9)               # hangs low and crooked
    g.set_coords(low.data, np.array([move(c) for c in g.coords(low.data)]))
    co = g.coords(low.data)
    kit.add("pack", low, kit.spine(co), high=p, unwrap=62)
    lo, hi = co.min(0), co.max(0)
    straps(kit, lambda s: (s * .062, lo[1] + .035, hi[2] - .045), lambda s: (s * (hi[0] - .035), lo[1] + .035, lo[2] + .055))


def sack(kit):
    b = kit.body
    sh = b.top(.09, .03)[2]
    o = sg.striped_sack(.36, .21, .40, 18, 12)
    sg.seat(kit, o, sh - .44, lean=-5, sink=.022)
    c = g.coords(o.data)
    kit.add("sack", o, kit.spine(c), unwrap=62)
    lo, hi = c.min(0), c.max(0)
    skin = sg.surface_of([o])
    for s in (1, -1):
        x = sg.loop_band(skin, (lo + hi) / 2 + np.array([s * .088, 0, 0]), (1, 0, 0), .030, .0022, n=16, name="handle")
        kit.add("handle", x, kit.spine(g.coords(x.data)))
    straps(kit, lambda s: (s * .060, lo[1] + .03, hi[2] - .05), lambda s: (s * (hi[0] - .05), lo[1] + .03, lo[2] + .05), mid="webbing")


def shoulder_bag(kit):
    b = kit.body
    p = g.load_source(os.path.join(sg.SKETCHFAB, "messenger-bag", "gltf"), "scene.gltf", {"156_inch_messenger": ("leather", sg.tex("messenger-bag", "156_inch_messenger"))})
    g.drop_islands(p, lambda lo, hi, c: (lo[0] < .02 and hi[0] > .98) or (hi[2] < .025) or ((hi[0] < .056 or lo[0] > .915) and hi[2] < .67))
    g.normalise(p, 180, width=.32)
    low = g.low_from(p, 460, voxel=.007)
    tall = g.coords(low.data)[:, 2].max()
    a = math.radians(-44)                                   # from the middle of the back towards the right hip
    out = np.array([math.sin(a), math.cos(a), 0])
    z = b.bone("Pelvis")[2] + .08
    hit = max((b.outer((0, .0, h), out) for h in (z - .02, z - .10, z - .18)), key=lambda q: q @ out)
    right = np.array([-out[1], out[0], 0])
    at = np.array([0, 0, z - tall * .86]) + out * (hit @ out)
    for o in (p, low):
        sg.hang(o, at, out + np.array([0, 0, .06]), (0, 0, 1), sink=.006)
    w = kit.fixed(b.outer((0, 0, z), out)) * .4 + b.bones_to(Pelvis=1) * .6
    kit.add("bag", low, w, high=p, unwrap=62)
    co = g.coords(low.data)
    rel = (co - at) @ right
    ends = [co[(np.abs(rel - s * np.abs(rel).max() * .97) < .03) & (co[:, 2] > at[2] + tall * .5)].mean(0) for s in (1, -1)]
    ends.sort(key=lambda q: -q[1])                          # the end on the back first
    sh = b.top(.098, .015)
    zs = sh[2]
    e0, e1 = ends[0] + np.array([0, .004, .01]), ends[1] + np.array([0, 0, .01])
    pts = [e0] + sg.pulled(b, e0, sh) + [sh, b.front(.082, zs - .09), b.front(.030, zs - .23), b.front(-.045, zs - .37), b.side(-1, -.045, zs - .50), e1]
    o = g.ribbon(b, "sling", pts, .036, .003, gap=.0055, n=38, across=3, mid="canvas", free=[(0, .02), (.98, 1)], rounds=12, round_edge=.12)
    kit.add("sling", o, kit.strap(o, [(0, .015, .14), (.985, 1, .14)], 38, to=lambda c: np.repeat(w[None], len(c), 0)))


def apron(kit):
    """A bib to the breastbone, a skirt to the middle of the thighs; it hangs straight down from wherever the body sticks out most."""
    b = kit.body
    neck, waist = b.bone("Neck")[2], b.bone("Pelvis")[2] + .13
    top, end = neck - .17, waist - .47
    U, V = 11, 15
    P = np.zeros((V, U, 3))
    zs = np.r_[np.linspace(top, waist, 5), np.linspace(waist, end, V - 4)[1:]]
    r = None
    for i, z in enumerate(zs):
        k = np.clip((top - z) / (top - waist), 0, 1)
        wide = math.radians(42 + 36 * k ** 1.5) if z >= waist - 1e-6 else math.radians(78 + 8 * (waist - z) / .47)
        a = np.linspace(-wide, wide, U)
        d = np.stack([np.sin(a), -np.cos(a), np.zeros(U)], 1)
        now = np.array([np.linalg.norm(q[:2]) if (q := b.outer((0, 0, z), x)) is not None else np.nan for x in d])
        now = np.where(np.isnan(now), np.nanmedian(now) if not np.isnan(now).all() else r - .02, now) + .007
        for _ in range(2):
            now[1:-1] = np.maximum(now[1:-1], (now[:-2] + now[2:]) / 2)
        r = now if r is None else np.maximum(now, r - (.030 if z >= waist else .006))
        ripple = .010 * max(0, (waist - z) / .47) * np.cos(a * 6 + .6)
        P[i] = d * (r + ripple)[:, None] + [0, 0, z]
    P[-1, :, 2] += .010 * np.sin(np.linspace(0, 7, U))
    st = g.grid_st(V, U, np.linspace(-.27, .27, U), zs[0] - zs)
    o = g.make("apron", P.reshape(-1, 3), g.grid_faces(V, U), "cotton", st, uv=st)
    g.check_facing(o, lambda c: unit(np.array([c[0], c[1], 0])))
    m = o.modifiers.new("thick", "SOLIDIFY")
    m.thickness, m.offset, m.use_rim = .004, -1, True
    g.apply(o, m)
    c = g.coords(o.data)
    w = kit.worn(c)
    hips = np.clip((waist + .02 - c[:, 2]) / .10, 0, 1)[:, None]
    w = w * (1 - .55 * hips) + b.bones_to(Pelvis=1)[None] * .55 * hips
    side = c[:, 0] / np.maximum(np.abs(c[:, 0]).max(), 1e-6)
    left, right = (b.bones.index(f"Bip01 {s} Thigh") for s in "LR")
    both, t = w[:, left] + w[:, right], np.clip(side * 1.6 * .5 + .5, 0, 1)         # between the legs it follows both
    w[:, left], w[:, right] = both * t, both * (1 - t)
    kit.add("apron", o, w, unwrap=66)
    # neck band, and the ties around the back
    corner = [P[0, 0], P[0, -1]]
    nk = b.top(.066, .02)
    band_ = [corner[1] + np.array([0, 0, -.004]), b.front(.075, neck - .09), nk, b.back(.045, neck - .015), b.back(-.045, neck - .015), nk * np.array([-1, 1, 1]), b.front(-.075, neck - .09), corner[0] + np.array([0, 0, -.004])]
    o = g.ribbon(b, "neckband", band_, .022, .002, gap=.006, n=20, across=3, mid="canvas", rounds=8, round_edge=.1)
    kit.add("neckband", o, kit.strap(o, [], 20))
    i = 4                                                   # the row at the waist
    around = [b.outer((0, .01, waist), (math.sin(t), -math.cos(t), 0)) for t in np.radians((100, 130, 160, 180, 200, 230, 260))]
    back = [P[i, -1]] + [q for q in around if q is not None] + [P[i, 0]]
    o = g.ribbon(b, "ties", back, .020, .002, gap=.006, n=18, across=3, mid="canvas", rounds=8, round_edge=.1)
    kit.add("ties", o, kit.strap(o, [], 18))


THINGS = {"Backpack": backpack, "Sack": sack, "SlingBag": shoulder_bag, "Apron": apron}


def body_of(name):
    return g.Body(name, path=os.path.join(ZOMBIES, name, f"MS_{name}.fbx"))


def build(shape):
    first = None
    for name in BODIES:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        g.IMAGES.clear()
        body = body_of(name)
        for o in body.lods:
            o.hide_render = True
        kit = Kit(body)
        for i, make in enumerate(THINGS.values()):
            kit.thing = i
            make(kit)
        if first is None:
            sg.finish(kit, WORK, 1024, shape)
            first = dict(np.load(os.path.join(WORK, "low.npz")))
            low = first
        else:
            for line in sg.check(kit):
                print("CHECK FAILED", name, line, flush=True)
            co, no, tri, w, base = [], [], [], [], 0
            for p in kit.pieces:
                me = p["low"].data
                c, t = g.coords(me), g.triangles(me)
                lt = np.empty(len(me.loop_triangles) * 3, np.int32)
                me.loop_triangles.foreach_get("loops", lt)
                n = np.empty(len(me.loops) * 3)
                me.corner_normals.foreach_get("vector", n)
                co.append(c), tri.append(t + base), no.append(n.reshape(-1, 3)[lt].reshape(-1, 3, 3)), w.append(p["w"])
                base += len(c)
            tri = np.vstack(tri)
            same = tri.shape == first["tri"].shape and [p["name"] for p in kit.pieces] == [str(x) for x in first["names"]]
            print("SAME FACES", name, same and float((tri == first["tri"]).all(1).mean()), flush=True)
            if not same or (tri != first["tri"]).any():
                raise ValueError(name + ": other faces than on " + BODIES[0])
            low = dict(first, co=np.vstack(co), no=np.concatenate(no), w=np.vstack(w), bones=np.array(body.bones))
        np.savez_compressed(os.path.join(WORK, name + ".npz"), thing=np.array([p["group"] for p in kit.pieces]), **low)
        print("CARRIED", name, "triangles", {t: int(np.isin(low["piece"], [i for i, p in enumerate(kit.pieces) if p["group"] == k]).sum()) for k, t in enumerate(THINGS)}, flush=True)


def three_bones(w):
    k = np.argsort(-w, 1)[:, 3:]
    w = w.copy()
    np.put_along_axis(w, k, 0, 1)
    return w / w.sum(1, keepdims=True)


def pack(out):
    import survivor_pack as sp
    import zombie_lod_build as z
    os.makedirs(out, exist_ok=True)
    for name in BODIES:
        for k, thing in enumerate(THINGS):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            body = body_of(name)
            arm = body.armature
            back = np.array(arm.matrix_world.inverted())
            low = dict(np.load(os.path.join(WORK, name + ".npz")))
            mine = np.isin(low["piece"], np.flatnonzero(low["thing"] == k))
            used, idx = np.unique(low["tri"][mine], return_inverse=True)
            near = dict(co=low["co"][used], tri=idx.reshape(-1, 3), uv=low["uv"][mine], no=low["no"][mine], w=low["w"][used])
            levels = [near, sp.far_lod(near, int(len(near["tri"]) * FAR))]
            material = bpy.data.materials.new("M_Zombie_Carried")
            made = []
            for i, q in enumerate(levels):
                title = f"MS_Headwear_{thing}_{name}_LOD{i}"
                me = bpy.data.meshes.new(title)
                me.from_pydata((q["co"] @ back[:3, :3].T + back[:3, 3]).tolist(), [], q["tri"].tolist())
                me.uv_layers.new(name="UVMap").data.foreach_set("uv", q["uv"].astype(np.float32).ravel())
                me.materials.append(material)
                me.shade_smooth()
                me.update()
                me.normals_split_custom_set((q["no"] @ back[:3, :3].T).reshape(-1, 3).tolist())
                o = bpy.data.objects.new(title, me)
                bpy.context.collection.objects.link(o)
                w = three_bones(q["w"])
                for j, bone in enumerate(body.bones):
                    on = np.flatnonzero(w[:, j] > 1e-3)
                    if len(on):
                        group = o.vertex_groups.new(name=bone)
                        for v in on:
                            group.add((int(v),), float(w[v, j]), "REPLACE")
                made.append(o)
            for o in body.lods:
                bpy.data.objects.remove(o)
            arm.matrix_world = Matrix.Identity(4)
            for o in made:
                o.modifiers.new("Armature", "ARMATURE").object = arm
            bpy.context.view_layer.update()
            path = os.path.abspath(os.path.join(out, f"MS_Headwear_{thing}_{name}.fbx"))
            z.export_fbx(path, [arm] + made)
            meta(path, f"MS_Headwear_Mask_{name}.fbx.meta")
            print("PACK OK", os.path.basename(path), [len(q["tri"]) for q in levels], flush=True)


def meta(path, like):
    """Import settings of a hat, an own GUID that is the same every time."""
    rel = "Art/Characters/Zombies/Headwear/" + os.path.basename(path)
    if os.path.exists(os.path.join(g.ROOT, "Assets", "GameZombie", *rel.split("/")) + ".meta"):
        return
    with open(os.path.join(ZOMBIES, "Headwear", like), encoding="utf-8") as f:
        text = f.read()
    with open(path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(re.sub(r"(?m)^guid: .*$", "guid: " + hashlib.md5(("GameZombie/run/" + rel).encode()).hexdigest(), text))


def look(picture, clay, out):
    """Four bodies with one thing each, from behind and in front."""
    import zombie_headwear_look as old
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (.30, .32, .35, 1)
    s.world = world
    for angle, power in (((58, 0, -35), 2.6), ((65, 0, 70), 1.0)):
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        sun.data.energy, sun.rotation_euler = power, [math.radians(a) for a in angle]
        s.collection.objects.link(sun)
    wear = None if clay else old.material(out, "T_Zombie_Carried")
    for row, spin in enumerate((25, 155, 205)):
        for i, name in enumerate(BODIES):
            low = dict(np.load(os.path.join(WORK, name + ".npz")))
            mine = np.isin(low["piece"], np.flatnonzero(low["thing"] == i))
            me = bpy.data.meshes.new("x")
            me.from_pydata(low["co"].tolist(), [], low["tri"][mine].tolist())
            me.uv_layers.new(name="UVMap").data.foreach_set("uv", low["uv"][mine].astype(np.float32).ravel())
            me.shade_smooth()
            if wear:
                me.materials.append(wear)
            before = set(bpy.data.objects)
            body = body_of(name)
            skin = bpy.data.materials.get("skin " + name)
            if skin is None and not clay:
                skin = old.material(os.path.join(ZOMBIES, name), f"T_{name}", True)
                skin.name = "skin " + name
            b = body.me.copy()
            b.materials.clear()
            if skin:
                b.materials.append(skin)
            for o in [o for o in bpy.data.objects if o not in before]:
                bpy.data.objects.remove(o)
            for data in (me, b):
                o = bpy.data.objects.new("x", data)
                s.collection.objects.link(o)
                o.matrix_world = Matrix.Translation((i * 1.25 + row * 5.1, 0, 0)) @ Matrix.Rotation(math.radians(180 + spin), 4, "Z")
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    s.collection.objects.link(cam)
    s.camera, cam.data.type, cam.data.ortho_scale = cam, "ORTHO", 15.3
    cam.matrix_world = Matrix.Translation((1.875 + 5.1, -8, .95)) @ Matrix.Rotation(math.radians(90), 4, "X")
    s.render.resolution_x, s.render.resolution_y = 3600, 507
    s.render.engine = "BLENDER_WORKBENCH"           # a check picture needs no more of the graphics card
    if not clay:
        q = s.display.shading
        q.color_type, q.light, q.show_cavity, q.show_shadows = "TEXTURE", "STUDIO", True, True
        for m in bpy.data.materials:
            for n in m.node_tree.nodes if m.use_nodes else ():
                if n.type == "TEX_IMAGE" and n.image and "_BC" in n.image.name:
                    m.node_tree.nodes.active = n
    s.view_settings.view_transform = "Standard"
    s.render.filepath = picture
    bpy.ops.render.render(write_still=True)
    print("LOOK", picture)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("what", choices=("build", "pack", "look"))
    p.add_argument("picture", nargs="?")
    p.add_argument("--shape", action="store_true")
    p.add_argument("--clay", action="store_true")
    p.add_argument("--out", default=OUT)
    a = p.parse_args(sys.argv[sys.argv.index("--") + 1:])
    os.makedirs(WORK, exist_ok=True)
    if a.what == "build":
        build(a.shape)
    elif a.what == "pack":
        pack(a.out)
    else:
        look(a.picture, a.clay, a.out)


if __name__ == "__main__":
    main()
