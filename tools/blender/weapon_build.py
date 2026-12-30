"""One gun from a downloaded model: moving parts as separate objects, LODs, one material, sockets, lettering removed.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/weapon_build.py -- <Rifle|Shotgun|Pistol|Carbine|Sniper|Lmg|Sawed|Axe> [--out <folder>]

Lmg needs the bakes of its drum and bipod first: loot_build.py bake LmgKit, loot_textures.py LmgKit.
Output: <out>/<Name>/MS_<Name>.fbx, .json, T_<Name>_{BC,N,MOS}.png, and <out>/../previews/<Name>_{parts,close}.png.
FBX space: metres, Y up, barrel along +Z, origin in the middle of the pistol grip. Objects are <Part>_LOD<n>, each with
its own pivot, plus empties Socket_*. The build re-imports its own file and fails if anything moved.
"""
import argparse
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _atlas as atlas  # noqa: E402
import _lodlib as lib  # noqa: E402
import _sights as sights  # noqa: E402
from _seasoned import seasoned  # noqa: E402
from survivor_prep import smooth  # noqa: E402
from zombie_lod_build import drop_twin_faces  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
STAGING = os.path.join(ROOT, ".tmp", "asset-staging")
CC_BY = "licensed under CC-BY-4.0 (http://creativecommons.org/licenses/by/4.0/)"


def inside(lo, hi):
    """Part = loose pieces of the source that lie completely in a box (source units)."""
    return lambda ob, box_lo, box_hi, bones: all(a >= b for a, b in zip(box_lo, lo)) and all(
        a <= b for a, b in zip(box_hi, hi))


def named(word):
    return lambda ob, lo, hi, bones: word in ob


def on_bone(word):
    return lambda ob, lo, hi, bones: word in bones


# Positions are in the units and axes of the imported source; `forward` is the barrel direction there. The sockets of the
# sights, Socket_Sight and Socket_Front, come from _sights.py.
WEAPONS = {
    "Rifle": {
        "name": "Weapon_Rifle", "file": "extracted/sketchfab/akm/scene.gltf", "forward": (0, 1, 0), "scale": 1.0,
        "credit": "This work is based on \"AKM\" (https://sketchfab.com/3d-models/akm-fe8b79ae8a8142fb9ba706912c6b9df8) "
                  "by Armored Wave (https://sketchfab.com/armoredwave) " + CC_BY,
        "objects": ["AKM_"], "grip": (0.0, -0.002, -0.005),
        "parts": [("Magazine", named("mag30rds"), (0.0, 0.150, 0.060)),
                  ("Trigger", inside((-.006, .040, .012), (.006, .078, .062)), (0.0, 0.052, 0.058)),
                  ("Bolt", inside((-.030, .100, .083), (.060, .236, .1165)), (0.0, 0.165, 0.100))],
        "sockets": {"Socket_Eject": ((0.022, 0.165, 0.102), (1, 0, .35)), "Socket_Grip_L": ((0.0, 0.300, 0.060), (0, 1, 0))},
        "travel": {"Bolt": [0, 0, -0.10], "Trigger": "rotate about local X, about 15 degrees"},
        "tiles": {"M_AKM_body": (0, 0), "M_AKM_furniture": (1, 0), "Material.012": (0, 1)}, "grid": 2,
        "maps": {"folder": "extracted/sketchfab/akm/textures", "normal": "{m}_normal.png", "color": "{m}_baseColor.png",
                 "rough": "{m}_metallicRoughness.png", "occlusion": False},
        # Lettering, (left, top, right, bottom) as fractions; the whole normal area under it becomes flat.
        "flat_normal": {"M_AKM_body": [(.292, .282, .332, .322), (.868, .240, .918, .348), (.774, .458, .794, .560),
                                       (.090, .612, .110, .704)]},
        "seasoned": {"M_AKM_furniture": "wood", "Material.012": "bakelite"},
        "tris": (25000, 8000, 3000, 1500)},
    "Shotgun": {
        "name": "Weapon_Shotgun", "file": "extracted/sketchfab/shotgun-model31/scene.gltf", "forward": (0, -1, 0),
        "scale": 0.135, "objects": ["Object_7"], "grip": (-0.024, 1.62, -0.62),
        "credit": "This work is based on \"Shotgun Remington Model 31 in 3 types (Rigged)\" (https://sketchfab.com/3d-models/"
                  "shotgun-remington-model-31-in-3-types-rigged-d95413fcdc9844aa9a09c413dfa4b293) by Black vizual "
                  "(https://sketchfab.com/Black_vizual) " + CC_BY,
        "parts": [("Shell", on_bone("cartridge"), (-0.0225, -0.45, -0.89)),
                  ("Lifter", on_bone("shotgun_02"), (-0.024, 0.45, -0.44)),
                  ("Pump", on_bone("shotgun_03"), (-0.024, -1.7, -0.40)),
                  ("Trigger", inside((-.06, .75, -.68), (.02, 1.08, -.44)), (-0.024, 0.92, -0.47))],
        "sockets": {"Socket_Eject": ((-0.14, -0.05, -0.19), (-1, 0, .35)), "Socket_Grip_L": ((-0.024, -1.7, -0.45), (0, -1, 0)),
                    "Socket_Load": ((-0.024, 0.15, -0.50), (0, -1, 0))},
        "travel": {"Pump": [0, 0, -0.10], "Trigger": "rotate about local X, about 12 degrees"},
        "tiles": {"remington_02_mat": (0, 0)}, "grid": 1,
        "maps": {"folder": "extracted/sketchfab/shotgun-model31/textures", "normal": "{m}_normal.png",
                 "color": "{m}_baseColor.jpeg", "rough": "{m}_metallicRoughness.png", "occlusion": True},
        # (how, left, top, right, bottom) in source pixels, see clean(); ring = (centre x, centre y, inner, outer radius).
        "clean": {"remington_02_mat": [("around", 2245, 2792, 2836, 2856), ("top", 3240, 3486, 3271, 3526),
                                       ("down", 170, 1008, 408, 1366), ("down", 0, 1745, 228, 2100),
                                       ("ring", 483, 2180, 40, 102)]},
        "tris": (25000, 5000, 2500, 1300)},
    "Pistol": {
        "name": "Weapon_Pistol", "file": "downloads/polyhaven/service_pistol/service_pistol_2k.fbx", "forward": (1, 0, 0),
        "scale": 1.0, "objects": ["pistol_a", "slide_a", "trigger_a", "hammer_a", "magazine_loaded"],
        "grip": (-0.012, 0.0, 0.005), "move": {"magazine_loaded": (0.0948, 0, 0)},
        "credit": "service_pistol by Mateusz Sadek, Poly Haven (https://polyhaven.com/a/service_pistol), CC0 1.0",
        "parts": [("Magazine", named("magazine"), (0.005, 0.0, 0.050)), ("Slide", named("slide"), (0.030, 0.0, 0.062)),
                  ("Trigger", named("trigger"), (0.050, 0.0, 0.040)), ("Hammer", named("hammer"), (-0.027, 0.0, 0.052))],
        "sockets": {"Socket_Eject": ((0.052, -0.014, 0.072), (0, -1, .5)),
                    "Socket_Grip_L": ((0.0, 0.012, -0.005), (1, 0, 0))},
        "travel": {"Slide": [0, 0, -0.035], "Hammer": "rotate about local X, about 40 degrees",
                   "Trigger": "rotate about local X, about 12 degrees"},
        "tiles": {"service_pistol": (0, 0)}, "grid": 1,
        "maps": {"folder": "downloads/polyhaven/service_pistol/textures", "color": "service_pistol_diff_2k.jpg",
                 "normal": "service_pistol_nor_gl_2k.exr", "roughOnly": "service_pistol_rough_2k.exr",
                 "metalOnly": "service_pistol_metal_2k.exr", "occlusion": False},
        "clean": {"service_pistol": [("around", 87, 850, 189, 890), ("across", 1316, 2006, 1474, 2031),
                                     ("across", 702, 716, 716, 734), ("across", 1572, 1183, 1644, 1288),
                                     ("top", 283, 1938, 314, 1996), ("even", 1076, 1149, 1145, 1197)]},
        "tris": (25000, 6000, 3000, 1500), "weight": {"Magazine": .12}},
    "Carbine": {
        # The gun of an animated pair of arms: everything is measured in the space of its main piece, in centimetres.
        "name": "Weapon_Carbine", "file": "extracted/sketchfab/m4-fps-animations/scene.gltf", "frame": "Main_M4_D_0", "forward": (0, -1, 0), "scale": .01,
        "credit": "This work is based on \"M4 - FPS Animations\" by BarcodeGames (Sketchfab), " + CC_BY,
        "objects": ["Main_M4", "Mag1_M4", "Bolt_M4", "BoltCatch_M4", "Trigger_M4", "Safety_M4"], "grip": (-5.68, -3.0, 135.5),
        "parts": [("Magazine", named("Mag1"), (-5.68, -18.0, 141.0)), ("Bolt", named("Bolt_M4"), (-5.68, -16.0, 147.5)),
                  ("Trigger", named("Trigger"), (-5.55, -10.6, 141.0))],
        "sockets": {"Socket_Eject": ((-8.0, -16.0, 147.5), (-1, 0, .35)), "Socket_Grip_L": ((-5.68, -33.0, 143.6), (0, -1, 0))},
        "travel": {"Bolt": [0, 0, -.06], "Trigger": "rotate about local X, about 14 degrees"},
        "tiles": {"M4_D": (0, 0)}, "grid": 1,
        "maps": {"folder": "extracted/sketchfab/m4-fps-animations/textures", "color": "M4_D_diffuse.png", "normal": "M4_D_normal.png",
                 "blacked": True, "occlusion": False},
        "tris": (25000, 5000, 2500, 1300)},
    "Sniper": {
        "name": "Weapon_Sniper", "file": "downloads/polyhaven/bolt_action_rifle_7_62/bolt_action_rifle_7_62_2k.fbx", "forward": (1, 0, 0), "scale": 1.0,
        "credit": "bolt_action_rifle_7_62 by Mateusz Sadek, Poly Haven (https://polyhaven.com/a/bolt_action_rifle_7_62), CC0 1.0",
        "objects": ["bolt_action"], "without": ["bullet"], "grip": (-.375, 0.0, -.003),
        "parts": [("Bolt", named("62_bolt_"), (-.23, 0.0, .051)), ("Trigger", named("trigger"), (-.289, 0.0, .009)),
                  ("Magazine", inside((-.2425, -.0107, -.0425), (-.1595, .0107, .0120)), (-.2008, 0.0, .0108))],
        "sockets": {"Socket_Eject": ((-.205, -.014, .056), (0, -1, .5)), "Socket_Grip_L": ((-.045, 0.0, .008), (1, 0, 0))},
        "travel": {"Bolt": [0, 0, -.075], "Trigger": "rotate about local X, about 12 degrees"},
        "tiles": {"bolt_action_rifle_7_62": (0, 0), "bolt_action_rifle_7_62_accesories": (1, 0), "bolt_action_rifle_7_62_accesories_glass": (1, 0)}, "grid": (2, 1),
        "maps": {"folder": "downloads/polyhaven/bolt_action_rifle_7_62/textures", "color": "bolt_action_rifle_7_62_diff_2k.jpg", "occlusion": False,
                 "normal": "bolt_action_rifle_7_62_nor_gl_2k.exr", "roughOnly": "bolt_action_rifle_7_62_rough_2k.exr", "metalOnly": "bolt_action_rifle_7_62_metal_2k.exr",
                 "of": {"bolt_action_rifle_7_62_accesories": {
                     "color": "bolt_action_rifle_7_62_accesories_diff_2k.png", "normal": "bolt_action_rifle_7_62_accesories_nor_gl_2k.png",
                     "roughOnly": "bolt_action_rifle_7_62_accesories_rough_2k.png", "metalOnly": "bolt_action_rifle_7_62_accesories_metal_2k.png"}}},
        "clean": {"bolt_action_rifle_7_62": [("around", 1636, 1372, 1722, 1482), ("around", 1712, 1378, 1842, 1524), ("around", 1716, 1726, 1756, 1762),
                                             ("around", 120, 1552, 284, 1650), ("around", 398, 1334, 544, 1372), ("around", 490, 1456, 540, 1512),
                                             ("around", 1688, 716, 1802, 778), ("around", 238, 1128, 292, 1184), ("around", 1914, 1806, 1970, 1874)],
                  "bolt_action_rifle_7_62_accesories": [("around", 1876, 1536, 1932, 1602), ("around", 1948, 1816, 2036, 1914), ("around", 1384, 376, 1528, 418)]},
        "tris": (25000, 8000, 3000, 1500), "weight": {"Trigger": .5}},
    "Axe": {
        "name": "Weapon_Axe", "file": "downloads/polyhaven/hatchet/hatchet_2k.fbx", "forward": (0, 0, 1), "up": (0, 1, 0), "scale": 1.6,
        "credit": "hatchet by James Ray Cock and Ulan Cabanilla, Poly Haven (https://polyhaven.com/a/hatchet), CC0 1.0",
        "objects": ["hatchet"], "grip": (0.0, 0.0, -.004), "parts": [],
        "sockets": {"Socket_Edge": ((0.0, -.077, .170), (0, -1, 0)), "Socket_Tip": ((0.0, -.045, .2269), (0, 0, 1)), "Socket_TrailA": ((0.0, -.070, .120), (0, -1, 0)),
                    "Socket_TrailB": ((0.0, -.070, .222), (0, -1, 0)), "Socket_Grip_R": ((0.0, 0.0, -.004), (0, 0, 1)), "Socket_Eject": ((0.0, -.077, .170), (0, -1, 0))},
        "travel": {}, "tiles": {"hatchet": (0, 0)}, "grid": 1,
        "maps": {"folder": "downloads/polyhaven/hatchet/textures", "color": "hatchet_diff_2k.jpg", "normal": "hatchet_nor_gl_2k.exr",
                 "roughOnly": "hatchet_rough_2k.exr", "metalOnly": "hatchet_metal_2k.exr", "occlusion": False},
        "clean": {"hatchet": [("around", 992, 1938, 1052, 2008)]},
        "tris": (25000, 3000, 1200, 500)},
}
# The same pump gun in its worn paint, with barrel and stock sawn off. The third model of the pack has no shell and no bones, so
# this one takes the second and wears the sheet of the third; both are laid out alike.
WEAPONS["Sawed"] = {**WEAPONS["Shotgun"], "name": "Weapon_Sawed", "maps": {**WEAPONS["Shotgun"]["maps"], "of": {"remington_02_mat": {
    "normal": "remington_03_mat_normal.png", "color": "remington_03_mat_baseColor.jpeg", "rough": "remington_03_mat_metallicRoughness.png"}}},
    "cut": [(-.052, 1, (.322, .375, 2.2, "remington_02_mat")), (.578, -1, (.859, .238, 2.2, "remington_02_mat"))],
    "bore": (.0082, .5784, (.195, .850, "remington_02_mat")), "tris": (25000, 4500, 2300, 1200)}
# The rifle as a machine gun: longer barrel, drum and bipod (loot_build.py, LmgKit), dark furniture.
WEAPONS["Lmg"] = {**WEAPONS["Rifle"], "name": "Weapon_Lmg", "parts": [("-", named("mag30rds"), (0, 0, 0))] + WEAPONS["Rifle"]["parts"][1:], "kit": "LmgKit",
    "tiles": {**WEAPONS["Rifle"]["tiles"], "LmgKit": (1, 1)}, "stain": {"M_AKM_furniture": (.36, .40, .42)}, "seasoned": {}, "tris": (30000, 9000, 3400, 1700)}


def game_matrix(spec):
    """Source axes -> right-handed Y up, +Z forward (Unity mirrors X on import), metres, origin at the grip."""
    f, up = Vector(spec["forward"]), Vector(spec.get("up", (0, 0, 1)))
    turn = Matrix((up.cross(f), up, f)).to_4x4()
    return turn @ Matrix.Scale(spec["scale"], 4) @ Matrix.Translation(-Vector(spec["grip"]))


def collect(spec):
    """Every wanted source triangle as arrays, tagged with part and material."""
    found = lib.import_model(os.path.join(STAGING, spec["file"]))
    tris = {"co": [], "n": [], "uv": [], "mat": [], "part": []}
    frame = bpy.data.objects[spec["frame"]].matrix_world.inverted() if "frame" in spec else Matrix()
    for ob in [o for o in bpy.data.objects if o.type == "MESH" and any(k in o.name for k in spec["objects"]) and not any(k in o.name for k in spec.get("without", ()))]:
        me = ob.data
        shift = next((Vector(v) for k, v in spec.get("move", {}).items() if k in ob.name), Vector())
        world, turn = Matrix.Translation(shift) @ frame @ ob.matrix_world, (frame @ ob.matrix_world).to_3x3().inverted().transposed()
        co = [world @ v.co for v in me.vertices]
        names = [g.name for g in ob.vertex_groups]
        owner = {}
        for _, _, faces in lib.islands(me):
            vs = {v for f in faces for v in me.polygons[f].vertices}
            lo, hi = lib.bounds([co[v] for v in vs])
            bones = {names[g.group] for v in vs for g in me.vertices[v].groups if g.weight > .5} if names else set()
            part = next((n for n, test, _ in spec["parts"] if test(ob.name, lo, hi, " ".join(sorted(bones)))), "Body")
            owner.update((f, part) for f in faces)
        me.calc_loop_triangles()
        uv, normals = me.uv_layers[0].data, me.corner_normals
        for t in me.loop_triangles:
            if owner[t.polygon_index] == "-":  # left out
                continue
            tris["co"].append([co[v] for v in t.vertices])
            tris["n"].append([(turn @ normals[l].vector).normalized() for l in t.loops])
            tris["uv"].append([tuple(uv[l].uv) for l in t.loops])
            tris["mat"].append(me.materials[t.material_index].name.split("|")[-1])
            tris["part"].append(owner[t.polygon_index])
    if not tris["co"]:
        raise SystemExit("No source geometry selected")
    return tris


def to_game_space(weapon, tris, to_game):
    """The source triangles in the space of the gun, with sights a player can aim with (_sights.py)."""
    turn = to_game.to_3x3().normalized()
    out = {k: [] for k in tris}
    for part in dict.fromkeys(tris["part"]):
        picked = [i for i, x in enumerate(tris["part"]) if x == part]
        p = np.array([[to_game @ c for c in tris["co"][i]] for i in picked])
        n = np.array([[turn @ c for c in tris["n"][i]] for i in picked])
        p, n, uv, origin = sights.edit(weapon, part, p, n, np.array([tris["uv"][i] for i in picked]))
        out["co"] += [[Vector(c) for c in t] for t in p]
        out["n"] += [[Vector(c) for c in t] for t in n]
        out["uv"] += [[tuple(c) for c in t] for t in uv]
        out["mat"] += [tris["mat"][picked[i]] for i in origin]
        out["part"] += [part] * len(p)
    return out


def add(tris, corners, normal, uvs, mat, part="Body"):
    tris["co"].append([Vector(c) for c in corners])
    tris["n"].append([Vector(normal)] * 3)
    tris["uv"].append([tuple(u) for u in uvs])
    tris["mat"].append(mat)
    tris["part"].append(part)


def cut(tris, at, keep, cap):
    """Takes away what lies on one side of the plane z = at and closes the hole with flat faces. keep: 1 for what lies in
    front of the plane, -1 for what lies behind it. cap: middle of a plain piece of a sheet, UV units per metre, its material."""
    out, rim = {k: [] for k in tris}, []
    for i, co in enumerate(tris["co"]):
        d = [keep * (c.z - at) for c in co]
        if max(d) <= 0:
            continue
        corners = [(co[k], Vector(tris["n"][i][k]), Vector(tris["uv"][i][k])) for k in range(3)]
        poly, edge = corners, []
        if min(d) < 0:
            poly = []
            for k in range(3):
                a, b, da, db = corners[k], corners[(k + 1) % 3], d[k], d[(k + 1) % 3]
                if da >= 0:
                    poly.append(a)
                if da * db < 0:
                    poly.append(tuple(x.lerp(y, da / (da - db)) for x, y in zip(a, b)))
                    edge.append(poly[-1][0])
        for k in range(1, len(poly) - 1):
            three = (poly[0], poly[k], poly[k + 1])
            out["co"].append([c.copy() for c, _, _ in three])
            out["n"].append([n.normalized() for _, n, _ in three])
            out["uv"].append([tuple(u) for _, _, u in three])
            out["mat"].append(tris["mat"][i])
            out["part"].append(tris["part"][i])
        if len(edge) == 2:
            rim.append(edge)
    # Every closed line of the cut gets its own fan.
    key, loop = (lambda c: (round(c.x, 5), round(c.y, 5))), {}

    def root(a):
        while loop.setdefault(a, a) != a:
            a = loop[a]
        return a
    for a, b in rim:
        loop[root(key(a))] = root(key(b))
    lines = {}
    for a, b in rim:
        lines.setdefault(root(key(a)), []).append((a, b))
    u, v, scale, mat = cap
    for line in lines.values():
        middle = sum((a + b for a, b in line), Vector()) / (2 * len(line))
        if max((a - middle).length for a, _ in line) < .002:
            continue
        for a, b in line:
            three = [middle, a, b]
            if (a - middle).cross(b - middle).z * -keep < 0:
                three = [middle, b, a]
            add(out, three, (0, 0, -keep), [((c.x - middle.x) * scale + u, (c.y - middle.y) * scale + v) for c in three], mat)
    return out


def add_bore(tris, radius, z, patch):
    """A dark disc in the middle of the sawn barrel."""
    ends = [c for t in tris["co"] for c in t if abs(c.z - (z - .0004)) < .0002]
    top = max(c.y for c in ends)
    ends = [c for c in ends if c.y > top - .021]
    x, y = (min(c.x for c in ends) + max(c.x for c in ends)) / 2, (min(c.y for c in ends) + top) / 2
    ring = [Vector((x + radius * math.cos(a), y + radius * math.sin(a), z)) for a in np.arange(20) * 2 * math.pi / 20]
    for k in range(20):
        add(tris, (Vector((x, y, z)), ring[k], ring[(k + 1) % 20]), (0, 0, 1), [patch[:2]] * 3, patch[2])


def add_kit(tris, item):
    """Parts modelled in this project (loot_build.py): already in the space of the gun, with a sheet of their own."""
    path = os.path.join(ROOT, ".tmp", "asset-work", "weapons2", item + ".blend")
    with bpy.data.libraries.load(path) as (source, target):
        target.objects = [n for n in source.objects if n.endswith("_LOD0")]
    for ob in target.objects:
        me, part = ob.data, ob.name.split("_LOD")[0]
        me.calc_loop_triangles()
        uv, normals = me.uv_layers[0].data, me.corner_normals
        for t in me.loop_triangles:
            tris["co"].append([me.vertices[v].co + ob.location for v in t.vertices])
            tris["n"].append([normals[l].vector.copy() for l in t.loops])
            tris["uv"].append([tuple(uv[l].uv) for l in t.loops])
            tris["mat"].append(item)
            tris["part"].append(part)
        bpy.data.objects.remove(ob)


def grid(spec):
    g = spec["grid"]
    return g if isinstance(g, tuple) else (g, g)


def build_part(name, tris, picked, to_game, pivot, spec):
    """LOD0 mesh of one part, in its own pivot space, coincident vertices merged, source normals kept."""
    index, co, faces, normals, uvs, seen = {}, [], [], [], [], set()
    turn = to_game.to_3x3().normalized()
    for t in picked:
        ids = []
        for p in tris["co"][t]:
            q = to_game @ p - pivot
            key = tuple(round(x, 5) for x in q)
            if key not in index:
                index[key] = len(co)
                co.append(q)
            ids.append(index[key])
        if len(set(ids)) < 3 or frozenset(ids) in seen:  # importers drop the second of two faces on the same corners
            continue
        seen.add(frozenset(ids))
        faces.append(ids)
        normals += [turn @ n for n in tris["n"][t]]
        x, y = spec["tiles"][tris["mat"][t]]
        uvs += [((u + x) / grid(spec)[0], (v + y) / grid(spec)[1]) for u, v in tris["uv"][t]]
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(c) for c in co], [], faces)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", [x for c in uvs for x in c])
    me.shade_smooth()
    me.normals_split_custom_set(normals)
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob


def reduce(ob, target, name):
    """Decimate a copy; small loose pieces (rivets, screws) go first, then edges. Hard edges are found again by angle."""
    new = ob.copy()
    new.data = ob.data.copy()
    new.name = new.data.name = name
    bpy.context.collection.objects.link(new)
    bpy.ops.object.select_all(action="DESELECT")
    new.select_set(True)
    bpy.context.view_layer.objects.active = new
    now = lib.triangle_count(new.data)
    if now > target:
        ratio = target / now
        limit = .008 if ratio > .3 else .016 if ratio > .1 else .03
        parts = lib.islands(new.data)
        gone = {f for p in parts if p[1] < limit and p[0] < .5 * now for f in p[2]}
        bm = bmesh.new()
        bm.from_mesh(new.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in gone], context="FACES")
        bm.to_mesh(new.data)
        bm.free()
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
        for _ in range(8):
            now = lib.triangle_count(new.data)
            if now <= target:
                break
            mod = new.modifiers.new("dec", "DECIMATE")
            mod.ratio, mod.use_collapse_triangulate = max(0.0, (target - .5) / now), True
            bpy.ops.object.modifier_apply(modifier=mod.name)
        drop_twin_faces(new.data)
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    return new


def load(path):
    image = bpy.data.images.load(path)
    image.colorspace_settings.name = "Non-Color"
    pixels = atlas.read_image(image)[..., :3].astype(np.float32).copy()
    bpy.data.images.remove(image)
    return pixels


def fit(a, size):
    if a.shape[0] < size:
        k = size // a.shape[0]
        a = a.repeat(k, axis=0).repeat(k, axis=1)
    while a.shape[0] > size:
        a = (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4
    return a


def clean(a, light, how, *box):
    """Remove lettering from a map (rows bottom-up). Only the rim of the box is used, never another area of the sheet.

    around = blend of the four rims; down / across = straight from rim to rim (keeps grooves that run that way);
    top = upper rim only; ring = a flat ring on a round face; even = level out stains, almost no detail left (not normals).
    `light` marks pixels of a neighbouring island, which stay as they are.
    """
    a, light = a[::-1], light[::-1]
    rng = np.random.default_rng(7)

    def grain(rim, shape):
        rest = rim - smooth(rim, 3)
        size = 1.4826 * np.median(np.abs(rest - np.median(rest, axis=(0, 1))), axis=(0, 1))
        return (rng.standard_normal(shape[:2])[..., None] * size).astype(np.float32)

    if how == "ring":
        cx, cy, inner, outer = box
        y, x = np.mgrid[cy - outer - 12:cy + outer + 13, cx - outer - 12:cx + outer + 13]
        r = np.hypot(x - cx, y - cy)
        part = a[y, x]
        rim = part[(r > outer) & (r < outer + 6)]
        w = np.clip(np.minimum(r - inner, outer - r) / 3, 0, 1)[..., None]
        a[y, x] = part * (1 - w) + np.median(rim, axis=0) * w
        return
    x0, y0, x1, y1 = box
    old = a[y0:y1, x0:x1].copy()
    h, w = old.shape[:2]
    if how == "even":
        low = smooth(old, 40)
        a[y0:y1, x0:x1] = np.clip((old - low) * .12 + np.percentile(low, 85, axis=(0, 1)), 0, 1)
        return
    k = 4
    top, bottom = a[max(y0 - k, 0):y0, x0:x1], a[y1:y1 + k, x0:x1]
    left, right = a[y0:y1, max(x0 - k, 0):x0], a[y0:y1, x1:x1 + k]
    v, u = np.linspace(0, 1, h)[:, None, None], np.linspace(0, 1, w)[None, :, None]
    if how == "top":
        new = np.repeat(np.median(top, axis=(0, 1))[None, None], h, 0).repeat(w, 1) + grain(top, old.shape)
    elif how == "down":
        own = np.flatnonzero(~(light[max(y0 - k, 0):y0, x0:x1].any(axis=0) | light[y1:y1 + k, x0:x1].any(axis=0)))
        own = own[own < own[0] + np.argmax(np.append(np.diff(own) > 1, True)) + 1]
        col = np.minimum(np.arange(w), own[-1] - 3)  # columns past the edge of the island repeat its last good one
        new = top.mean(axis=0)[col][None] * (1 - v) + bottom.mean(axis=0)[col][None] * v
    elif how == "across":
        new = left.mean(axis=1)[:, None] * (1 - u) + right.mean(axis=1)[:, None] * u + grain(left, old.shape)
    else:
        def soft(line):  # a scratch that touches the rim must not become a streak
            return smooth(line, 60)
        rows = soft(np.median(top, axis=0)[None]) * (1 - v) + soft(np.median(bottom, axis=0)[None]) * v
        cols = soft(np.median(left, axis=1)[:, None]) * (1 - u) + soft(np.median(right, axis=1)[:, None]) * u
        near_v, near_u = np.minimum(v, 1 - v) + 1e-3, np.minimum(u, 1 - u) + 1e-3
        new = (rows / near_v + cols / near_u) / (1 / near_v + 1 / near_u) + grain(top, old.shape)
    keep = light[y0:y1, x0:x1, None] if how == "down" else False
    a[y0:y1, x0:x1] = np.where(keep, old, np.clip(new, 0, 1))


def blacked(color):
    """Metal and roughness for a source that has only a dark picture: worn edges are its lighter places."""
    tone = color.mean(2)
    low, high = np.percentile(tone, (55, 99.5))
    worn = np.clip((tone - low) / max(high - low, 1e-3), 0, 1)
    grain = np.random.default_rng(3).standard_normal(tone.shape).astype(np.float32)
    return .56 - .22 * worn + .02 * smooth(grain[..., None], 2)[..., 0], .22 + .62 * worn


def textures(spec, folder, name):
    base = os.path.join(STAGING, spec["maps"]["folder"])
    sizes = {}
    sheets = {}
    for m, (x, y) in spec["tiles"].items():
        if any(m != other and place == (x, y) and other in sheets for other, place in spec["tiles"].items()):
            continue  # shares the sheet of another one
        maps = {**spec["maps"], **spec["maps"].get("of", {}).get(m, {})}
        if m == spec.get("kit"):
            made = os.path.join(ROOT, ".tmp", "asset-work", "weapons2", "Weapon_" + m, "T_Weapon_" + m + "_%s.png")
            image = bpy.data.images.load(made % "MOS")
            image.colorspace_settings.name, image.alpha_mode = "Non-Color", "CHANNEL_PACKED"
            packed = atlas.read_image(image).astype(np.float32)
            sheets[m] = (load(made % "BC"), load(made % "N"), np.dstack([packed[..., 0], packed[..., 1], packed[..., 3]]))
            sizes[m] = packed.shape[0]
            continue
        color = load(os.path.join(base, maps["color"].format(m=m)))
        normal = load(os.path.join(base, maps["normal"].format(m=m)))
        if m in spec.get("seasoned", {}):
            color = seasoned(color, spec["seasoned"][m])
        if m in spec.get("stain", {}):
            grey = color.mean(2, keepdims=True)
            color = np.clip((color * .45 + grey * .55) * spec["stain"][m] * 2, 0, 1)
        if maps.get("blacked"):
            rough, metal = blacked(color)
            color = np.clip(color * 1.7 + .018, 0, 1)
        elif "rough" in maps:
            packed = load(os.path.join(base, maps["rough"].format(m=m)))
            occlusion, rough, metal = (packed[..., k] for k in range(3))
        else:
            rough, metal = (load(os.path.join(base, maps[k]))[..., 0] for k in ("roughOnly", "metalOnly"))
        if not maps["occlusion"]:
            occlusion = np.ones_like(rough)
        mos = np.dstack([metal, occlusion, 1 - rough])
        light = color.min(axis=2) > .36
        for how, *box in spec.get("clean", {}).get(m, []):
            for a in (color, normal, mos):
                if how != "even" or a is not normal:
                    clean(a, light, how, *box)
        for box in spec.get("flat_normal", {}).get(m, []):
            h, w = normal.shape[:2]
            normal[int(h * (1 - box[3])):int(h * (1 - box[1])), int(w * box[0]):int(w * box[2])] = (.5, .5, 1)
        sizes[m] = color.shape[0]
        sheets[m] = (color, normal, mos)
    tile = max(sizes.values())
    wide, high = (tile * k for k in grid(spec))
    out = [np.zeros((high, wide, 3), np.float32) for _ in range(3)]
    out[1][:] = (.5, .5, 1)
    for m, (x, y) in spec["tiles"].items():
        if m not in sheets:
            continue
        for k in range(3):
            out[k][y * tile:(y + 1) * tile, x * tile:(x + 1) * tile] = fit(sheets[m][k], tile)
    n = out[1] * 2 - 1
    out[1] = n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6) * .5 + .5
    files = []
    for suffix, pixels in (("BC", out[0]), ("N", out[1]), ("MOS", np.dstack([out[2][..., 0], out[2][..., 1],
                                                                              np.zeros_like(out[2][..., 0]), out[2][..., 2]]))):
        file = f"T_{name}_{suffix}.png"
        atlas.write_png(os.path.join(folder, file), pixels)
        files.append(file)
    return {"size": [wide, high], "maps": files, "sourceSizes": sizes, "mosChannels": "R metallic, G AO, B empty, A smoothness",
            "normal": "OpenGL (+Y)", "aoInSource": spec["maps"]["occlusion"]}


def check(path, report):
    """Re-import the FBX and compare it with what was meant to be written."""
    lib.reset_scene()
    lib.import_model(path)
    bad = []
    to_blender = Matrix.Rotation(math.radians(90), 4, "X")
    meshes = {o.name: o for o in bpy.data.objects if o.type == "MESH"}
    want = {m["mesh"]: (p, m) for p in report["parts"] for m in p["lods"]}
    if set(meshes) != set(want):
        bad.append(f"objects differ: {sorted(set(meshes) ^ set(want))}")
    for name, (part, lod) in want.items():
        ob = meshes.get(name)
        if not ob:
            continue
        if lib.triangle_count(ob.data) != lod["triangles"]:
            bad.append(f"{name}: {lib.triangle_count(ob.data)} triangles, report says {lod['triangles']}")
        if [m.name for m in ob.data.materials] != [report["material"]] or len(ob.data.uv_layers) != 1:
            bad.append(f"{name}: materials or UV sets")
        if (ob.matrix_world.translation - to_blender @ Vector(part["pivot"])).length > 1e-4:
            bad.append(f"{name}: pivot moved")
        lo, hi = lib.bounds([ob.matrix_world @ v.co for v in ob.data.vertices])
        want_lo, want_hi = lib.bounds([to_blender @ Vector(c) for c in lod["box"]])
        if np.abs(np.array(lo) - want_lo).max() > 1e-3 or np.abs(np.array(hi) - want_hi).max() > 1e-3:
            bad.append(f"{name}: size or place changed")
        uv = np.array([tuple(u.uv) for u in ob.data.uv_layers[0].data])
        if uv.min() < -1e-4 or uv.max() > 1 + 1e-4:
            bad.append(f"{name}: UV outside 0-1 ({uv.min():.3f}..{uv.max():.3f})")
    for name, socket in report["sockets"].items():
        ob = bpy.data.objects.get(name)
        if not ob or (ob.matrix_world.translation - to_blender @ Vector(socket["position"])).length > 1e-4:
            bad.append(f"{name}: missing or moved")
        elif (ob.matrix_world.to_3x3().normalized() @ Vector((0, 0, 1)) - to_blender.to_3x3() @ Vector(socket["forward"])).length > 1e-3:
            bad.append(f"{name}: direction changed")
    for i, total in enumerate(report["triangles"]):
        if total > report["budget"][i]:
            bad.append(f"LOD{i} over budget")
    return bad


def preview(report, folder, out):
    """Rendered from the exported files: both sides, the four LODs, the parts pulled apart."""
    scene = bpy.context.scene
    name = report["name"]
    mat = bpy.data.materials[report["material"]]
    mat.use_nodes = True
    tree = mat.node_tree
    shader = next(n for n in tree.nodes if n.type == "BSDF_PRINCIPLED")

    def picture(suffix, srgb):
        node = tree.nodes.new("ShaderNodeTexImage")
        node.image = bpy.data.images.load(os.path.join(folder, f"T_{name}_{suffix}.png"))
        node.image.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
        return node
    tree.links.new(picture("BC", True).outputs[0], shader.inputs["Base Color"])
    bump = tree.nodes.new("ShaderNodeNormalMap")
    tree.links.new(picture("N", False).outputs[0], bump.inputs["Color"])
    tree.links.new(bump.outputs[0], shader.inputs["Normal"])
    mos, split, flip = picture("MOS", False), tree.nodes.new("ShaderNodeSeparateColor"), tree.nodes.new("ShaderNodeInvert")
    tree.links.new(mos.outputs[0], split.inputs[0])
    tree.links.new(split.outputs[0], shader.inputs["Metallic"])
    tree.links.new(mos.outputs[1], flip.inputs["Color"])
    tree.links.new(flip.outputs[0], shader.inputs["Roughness"])

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    corners = [o.matrix_world @ v.co for o in meshes if o.name.endswith("LOD0") for v in o.data.vertices]
    lo, hi = (Vector(x) for x in lib.bounds(corners))
    length, height = hi.y - lo.y, hi.z - lo.z
    row = max(height * 1.25, length * .28)
    shown = []

    def show(ob, move):
        copy = ob.copy()
        scene.collection.objects.link(copy)
        copy.matrix_world = Matrix.Translation(move) @ ob.matrix_world
        shown.append(copy)
    for o in meshes:
        part, level = o.name.rsplit("_LOD", 1)
        level = int(level)
        show(o, Vector((0, (level % 2) * length * 1.12, -(level // 2) * row)))
        if level == 0:
            k = [p["name"] for p in report["parts"]].index(part)
            show(o, Vector((0, 0, -2 * row - (0 if part == "Body" else row * .75))) + Vector((0, (k - 1) * .16 * length if k else 0, 0)))
            other = o.copy()
            scene.collection.objects.link(other)
            other.matrix_world = Matrix.Translation(Vector((0, length * 1.12 + 2 * (hi.y + lo.y) / 2, -2 * row))) @ Matrix.Rotation(math.pi, 4, "Z") @ o.matrix_world
            shown.append(other)
        o.hide_render = True
    for key, socket in report["sockets"].items():
        bpy.ops.mesh.primitive_uv_sphere_add(radius=length * .008, location=Matrix.Rotation(math.radians(90), 4, "X") @ Vector(socket["position"]) + Vector((0, 0, -2 * row)))
        ball = bpy.context.active_object
        glow = bpy.data.materials.new("ball")
        glow.use_nodes = True
        n = next(x for x in glow.node_tree.nodes if x.type == "BSDF_PRINCIPLED")
        n.inputs["Emission Color"].default_value, n.inputs["Emission Strength"].default_value = (1, .1, 0, 1), 3
        ball.data.materials.append(glow)
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (.30, .32, .35, 1)
    scene.world = world
    for angle, power in (((50, 0, -60), 4), ((60, 0, -140), 2)):
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        sun.data.energy, sun.rotation_euler = power, [math.radians(a) for a in angle]
        scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.type, cam.data.clip_end = "ORTHO", 100
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.view_settings.view_transform = "Standard"
    os.makedirs(out, exist_ok=True)
    # The FBX importer turns +Z into -Y; the muzzle points to the left when seen from -X.
    middle = (lo + hi) / 2
    wide, tall = length * 2.24, row * 4.0
    scene.render.resolution_x, scene.render.resolution_y = 1800, int(1800 * tall / wide)
    cam.data.ortho_scale = max(wide, tall)
    cam.rotation_euler = (math.pi / 2, 0, math.pi / 2)
    cam.location = (10, middle.y + length * .56, middle.z - row * 1.45)
    scene.render.filepath = os.path.join(out, f"{name}_parts.png")
    bpy.ops.render.render(write_still=True)
    scene.render.resolution_y = int(1800 * max(height, length * .3) / length * 1.05)
    cam.data.ortho_scale = length * 1.05
    cam.location = (10, middle.y, middle.z)
    scene.render.filepath = os.path.join(out, f"{name}_close.png")
    bpy.ops.render.render(write_still=True)


def main():
    p = argparse.ArgumentParser(prog="weapon_build")
    p.add_argument("weapon", choices=list(WEAPONS))
    p.add_argument("--out", default=os.path.join(ROOT, ".tmp", "asset-work", "blender", "stage", "weapons"))
    args = p.parse_args(lib.script_args())
    spec = WEAPONS[args.weapon]
    name, folder = spec["name"], os.path.join(os.path.abspath(args.out), spec["name"])
    os.makedirs(folder, exist_ok=True)

    lib.reset_scene()
    tris = collect(spec)
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob)
    to_game = game_matrix(spec)
    names = ["Body"] + [n for n, _, _ in spec["parts"] if n != "-"] + (["Magazine"] if "kit" in spec else [])
    pivots = {n: to_game @ Vector(at) for n, _, at in spec["parts"]}
    pivots["Body"] = Vector()
    material = bpy.data.materials.new(f"M_{name}")
    source_total = len(tris["co"])
    tris = to_game_space(args.weapon, tris, to_game)
    for at, keep, cap in spec.get("cut", ()):
        tris = cut(tris, at, keep, cap)
    if "bore" in spec:
        add_bore(tris, *spec["bore"])
    if "kit" in spec:
        add_kit(tris, spec["kit"])
        pivots["Magazine"] = Vector((0, .05, .158))
    parts, everything = [], []
    weight = spec.get("weight", {})
    weighted = sum(weight.get(x, 1.0) for x in tris["part"])
    for part in names:
        picked = [i for i, x in enumerate(tris["part"]) if x == part]
        if not picked:
            raise SystemExit(f"Part {part} is empty")
        lod0 = build_part(f"{part}_LOD0", tris, picked, Matrix.Identity(4), pivots[part], spec)
        levels = [lod0]
        for i, budget in enumerate(spec["tris"][1:], 1):
            share = lib.triangle_count(lod0.data) * min(1.0, weight.get(part, 1.0) * budget * .985 / weighted)
            levels.append(reduce(lod0, max(12, int(share)), f"{part}_LOD{i}"))
        entry = {"name": part, "pivot": [round(x, 5) for x in pivots[part]], "lods": []}
        for ob in levels:
            ob.location = pivots[part]
            ob.data.materials.append(material)
            box_lo, box_hi = lib.bounds([v.co + pivots[part] for v in ob.data.vertices])
            entry["lods"].append({"mesh": ob.name, "triangles": lib.triangle_count(ob.data),
                                  "box": [[round(float(x), 5) for x in box_lo], [round(float(x), 5) for x in box_hi]]})
            everything.append(ob)
        parts.append(entry)

    # Muzzle: middle of the foremost ring of the body.
    body = everything[0]
    front = max(v.co.z for v in body.data.vertices)
    ring = [v.co for v in body.data.vertices if v.co.z > front - .004]
    ring_lo, ring_hi = lib.bounds(ring)
    sockets = {"Socket_Muzzle": {"position": [round(float((a + b) / 2), 5) for a, b in zip(ring_lo[:2], ring_hi[:2])] + [round(front, 5)],
                                 "forward": [0, 0, 1]}}
    turn = to_game.to_3x3().normalized()
    for key, (at, direction) in spec["sockets"].items():
        d = (turn @ Vector(direction)).normalized()
        sockets[key] = {"position": [round(x, 5) for x in to_game @ Vector(at)], "forward": [round(x, 5) for x in d]}
    for key, at in sights.SOCKETS[args.weapon].items():
        sockets[key] = {"position": list(at), "forward": [0, 0, 1]}
    for key, socket in sockets.items():
        ob = bpy.data.objects.new(key, None)
        bpy.context.collection.objects.link(ob)
        z = Vector(socket["forward"]).normalized()
        x = Vector((0, 1, 0)).cross(z).normalized()
        ob.matrix_world = Matrix.Translation(Vector(socket["position"])) @ Matrix((x, z.cross(x), z)).transposed().to_4x4()
        everything.append(ob)
    bpy.context.view_layer.update()

    report = {"schema": 1, "name": name, "fbx": f"MS_{name}.fbx", "credit": spec["credit"], "source": spec["file"],
              "sourceTriangles": source_total, "budget": list(spec["tris"]), "material": f"M_{name}",
              "space": "metres, Y up, +Z along the barrel, origin at the grip; written right-handed, Unity mirrors X",
              "triangles": [sum(p["lods"][i]["triangles"] for p in parts) for i in range(len(spec["tris"]))],
              "parts": parts, "sockets": sockets, "partTravel": spec["travel"],
              "textures": textures(spec, folder, name),
              "letteringRemoved": {**spec.get("clean", {}), **spec.get("flat_normal", {})}, "unityImportChecked": False}
    fbx = os.path.join(folder, report["fbx"])
    export_with_empties(fbx, everything)
    bad = check(fbx, report)
    report["verify"] = {"ok": not bad, "failures": bad}
    lib.save_report(os.path.join(folder, f"MS_{name}.json"), report)
    preview(report, folder, os.path.join(os.path.dirname(os.path.abspath(args.out)), "previews"))
    print("VERIFY", "OK" if not bad else "FAILED", name, report["triangles"], {p["name"]: p["lods"][0]["triangles"] for p in parts}, bad)
    if bad:
        raise SystemExit(1)


def export_with_empties(path, objects):
    from io_scene_fbx import export_fbx_bin
    from zombie_lod_build import _Reporter
    export_fbx_bin.save_single(
        _Reporter, bpy.context.scene, bpy.context.evaluated_depsgraph_get(), filepath=path,
        global_matrix=Matrix.Identity(4), axis_up="Y", axis_forward="-Z", apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS", context_objects=objects, object_types={"EMPTY", "MESH"},
        use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=True, use_mesh_edges=False, bake_anim=False,
        path_mode="STRIP")


if __name__ == "__main__":
    main()
