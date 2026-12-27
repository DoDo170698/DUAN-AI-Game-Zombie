"""Shared by the stage prop builders (stage_k01.py ...): pieces that use the grocery atlas, their LODs, checks and files.

Blender space as in env_lib: X right, -Y front, Z up, metres. An item of goods stands with its front at y = 0 of its own
frame and reaches back to +Y.
"""
import json, math, os, sys, zlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
import env_lib as L
from env_lib import V, at, rot
from _props import read_swatches, finish, export

OUT = os.path.join(L.ROOT, ".tmp", "asset-work", "stage", "k01")
ATLAS = json.load(open(os.path.join(OUT, "rects.json")))
SHEET = "K01"            # texture set and material of the printed parts
PIECES = {}


def use(folder, sheet):
    """Switches to another set: its folder below .tmp/asset-work/stage and its atlas."""
    global OUT, ATLAS, SHEET
    OUT, SHEET = os.path.join(L.ROOT, ".tmp", "asset-work", "stage", folder), sheet
    ATLAS = json.load(open(os.path.join(OUT, "rects.json")))


def uv_rect(name, part=(0, 0, 1, 1), e=1.5):
    """part: x0, y0, x1, y1 of the rectangle, y up."""
    x, y, w, h = ATLAS["rects"][name]
    s = ATLAS["size"]
    x0, x1, y0, y1 = x + e, x + w - e, y + h - e, y + e
    u = lambda t: (x0 + (x1 - x0) * t) / s
    v = lambda t: 1 - (y0 + (y1 - y0) * t) / s
    return [(u(part[0]), v(part[1])), (u(part[2]), v(part[1])), (u(part[2]), v(part[3])), (u(part[0]), v(part[3]))]


def face(P, pts, rect, part=(0, 0, 1, 1), mat=None):
    P.quad(pts, mat or SHEET, uv_rect(rect, part))


def front(P, rect, x0, x1, z0, z1, y, part=(0, 0, 1, 1), mat=None):
    face(P, [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], rect, part, mat)


def carton(P, rect, w, h, d, top=None, back=False, mat=None, base=False):
    """Printed box: the front is the picture, the sides and the top are strips cut from its edges."""
    a = w / 2
    front(P, rect, -a, a, 0, h, 0, mat=mat)
    if P.lod < 2:
        face(P, [(a, 0, 0), (a, d, 0), (a, d, h), (a, 0, h)], top or rect, (0.93, 0, 0.99, 1)); face(P, [(-a, d, 0), (-a, 0, 0), (-a, 0, h), (-a, d, h)], top or rect, (0.01, 0, 0.07, 1))
    face(P, [(-a, 0, h), (a, 0, h), (a, d, h), (-a, d, h)], top or rect, (0, 0.93, 1, 0.99) if not top else (0.05, 0.05, 0.95, 0.95))
    if base:
        face(P, [(-a, d, 0), (a, d, 0), (a, 0, 0), (-a, 0, 0)], top or rect, (0, 0.01, 1, 0.07) if not top else (0.05, 0.05, 0.95, 0.95))
    if back:
        front_back(P, rect, a, h, d)


def front_back(P, rect, a, h, d):
    face(P, [(a, d, 0), (-a, d, 0), (-a, d, h), (a, d, h)], rect)


def bag(P, rect, w, h, d, e=0.14):
    """Plastic bag or packet: the picture bulges forward and folds round the edges."""
    a = w / 2
    if P.lod == 2:
        front(P, rect, -a, a, 0, h, d * 0.3); return
    ix, iz = a * (1 - e), h * e / 2
    o = [(-a, d, 0), (a, d, 0), (a, d, h), (-a, d, h)]; i = [(-ix, 0, iz), (ix, 0, iz), (ix, 0, h - iz), (-ix, 0, h - iz)]
    g, k = e / 2, e / 2
    O, I = [(0, 0), (1, 0), (1, 1), (0, 1)], [(g, k), (1 - g, k), (1 - g, 1 - k), (g, 1 - k)]
    r = uv_rect(rect)
    U = lambda p: (r[0][0] + (r[1][0] - r[0][0]) * p[0], r[0][1] + (r[3][1] - r[0][1]) * p[1])
    P._emit(o + i, [[4, 5, 6, 7], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]],
            [[U(p) for p in I]] + [[U(O[x]), U(O[y]), U(I[y]), U(I[x])] for x, y in ((0, 1), (1, 2), (2, 3), (3, 0))], SHEET)


def turned(P, bands, seg=6, full=False, y=None):
    """Bottles and cans. bands: (r0, z0, r1, z1, rect, label?) from bottom to top. Only the front half unless full."""
    seg = (seg, max(3, seg - 2), 1)[P.lod]
    r = max(max(b[0], b[2]) for b in bands)
    y = r if y is None else y
    if P.lod == 2 and not full:
        for r0, z0, r1, z1, rect, label in bands:
            P.quad([(-r0, y - r0 * .6, z0), (r0, y - r0 * .6, z0), (r1, y - r1 * .6, z1), (-r1, y - r1 * .6, z1)], SHEET, uv_rect(rect, (0, 0, 1, 1) if label else (.2, .2, .8, .8)))
        return
    n = seg if not full else max(4, seg * 2)
    span = math.pi * (2 if full else 1.1)
    for r0, z0, r1, z1, rect, label in bands:
        p = lambda k, rad, z: (-rad * math.cos(k / n * span - (span - math.pi) / 2), y - rad * math.sin(k / n * span - (span - math.pi) / 2), z)
        q = uv_rect(rect)
        verts, faces, uvs = [], [], []
        for k in range(n + 1):
            verts += [p(k, r0, z0), p(k, r1, z1)]
        for k in range(n):
            t0, t1 = k / n, (k + 1) / n
            if label and full:
                t0, t1 = (2 * t0) % 1.0, (2 * t0) % 1.0 + 2 / n
            elif not label:
                t0, t1 = 0.2 + 0.6 * t0, 0.2 + 0.6 * t1
            U = lambda t: q[0][0] + (q[1][0] - q[0][0]) * min(t, 1)
            v0, v1 = (q[0][1], q[3][1])
            faces.append([2 * k, 2 * k + 2, 2 * k + 3, 2 * k + 1]); uvs.append([(U(t0), v0), (U(t1), v0), (U(t1), v1), (U(t0), v1)])
        P._emit(verts, faces, uvs, SHEET)
    r1, z1, rect = bands[-1][2], bands[-1][3], bands[-1][4]
    if r1 > 0.008:
        n2 = 6
        pts = [(math.cos(2 * math.pi * k / n2) * r1, y + math.sin(2 * math.pi * k / n2) * r1, z1) for k in range(n2)]
        q = uv_rect("foil" if rect.startswith(("can", "milk", "sardine")) else rect, (.3, .3, .7, .7) )
        P._emit(pts, [list(range(n2))], [[q[k % 4] for k in range(n2)]], SHEET)


def bottle(P, label, body, cap, h, r, z=(0.18, 0.62), full=False, seg=5):
    """z: the label's lower and upper edge as parts of the height."""
    s = h * 0.7
    turned(P, [(r * 0.94, 0, r, h * z[0], body, False), (r * 1.01, h * z[0], r * 1.01, h * z[1], label, True), (r, h * z[1], r * 0.42, h * 0.84, body, False), (r * 0.42, h * 0.84, r * 0.4, h * 0.9, body, False),
               (r * 0.5, h * 0.9, r * 0.48, h, cap, False)], seg, full)


def tin(P, label, h, r, full=False, seg=6):
    turned(P, [(r, 0, r, h, label, True)], seg, full)


def goods(P, kind, full=False, base=False):
    """One facing. Returns nothing; sizes are in SIZE."""
    w, h, d, how, *a = KINDS[kind]
    if how == "bag":
        bag(P, a[0], w * 0.96, h, d)
    elif how == "box":
        carton(P, a[0], w * 0.97, h, d, a[1] if len(a) > 1 else None, back=full, base=base)
    elif how == "tin":
        tin(P, a[0], h, w * 0.48, full)
    elif how == "bottle":
        bottle(P, a[0], a[1], a[2], h, w * 0.47, a[3] if len(a) > 3 else (0.18, 0.62), full)


# kind: width, height, depth of one facing, builder, atlas names
KINDS = {
    "noodle_a": (0.165, 0.115, 0.055, "bag", "noodle_a"), "noodle_b": (0.165, 0.115, 0.055, "bag", "noodle_b"), "noodle_c": (0.165, 0.115, 0.055, "bag", "noodle_c"), "noodle_d": (0.165, 0.115, 0.055, "bag", "noodle_d"),
    "carton_a": (0.4, 0.26, 0.28, "box", "carton_a", "kraft"), "carton_c": (0.4, 0.26, 0.28, "box", "carton_c", "kraft"),
    "fish_a": (0.075, 0.27, 0.075, "bottle", "fishsauce_a", "sauce", "cap_red"), "fish_b": (0.085, 0.3, 0.085, "bottle", "fishsauce_b", "amber", "cap_yellow"), "soy": (0.075, 0.25, 0.075, "bottle", "soy", "sauce", "cap_yellow"),
    "oil": (0.09, 0.29, 0.09, "bottle", "oil", "oilgold", "cap_red", (0.15, 0.6)), "cola": (0.07, 0.23, 0.07, "bottle", "cola", "cola_b", "cap_red", (0.3, 0.6)), "orange": (0.07, 0.23, 0.07, "bottle", "orange", "orange_b", "cap_yellow", (0.3, 0.6)),
    "tea": (0.07, 0.23, 0.07, "bottle", "tea", "amber", "cap_green", (0.3, 0.6)), "water": (0.07, 0.23, 0.07, "bottle", "water", "clearblue", "cap_blue", (0.35, 0.62)), "energy": (0.066, 0.19, 0.066, "bottle", "energy", "amber", "gold_top", (0.2, 0.62)),
    "can_soda": (0.068, 0.12, 0.068, "tin", "can_soda"), "can_beer": (0.068, 0.12, 0.068, "tin", "can_beer"), "can_coffee": (0.06, 0.105, 0.06, "tin", "can_coffee"),
    "milk_a": (0.08, 0.085, 0.08, "tin", "milk_a"), "milk_b": (0.08, 0.085, 0.08, "tin", "milk_b"), "sardine": (0.09, 0.06, 0.09, "tin", "sardine"),
    "powder_a": (0.2, 0.26, 0.09, "bag", "powder_a"), "powder_b": (0.17, 0.22, 0.08, "bag", "powder_b"), "sugar": (0.14, 0.19, 0.07, "bag", "sugar"), "salt": (0.12, 0.17, 0.06, "bag", "salt"), "msg": (0.12, 0.17, 0.05, "bag", "msg"),
    "coffee": (0.13, 0.19, 0.07, "bag", "coffee"), "rice_bag": (0.27, 0.38, 0.14, "bag", "rice_bag"), "snack_a": (0.17, 0.22, 0.07, "bag", "snack_a"), "snack_b": (0.17, 0.22, 0.07, "bag", "snack_b"), "snack_c": (0.17, 0.22, 0.07, "bag", "snack_c"),
    "snack_d": (0.17, 0.22, 0.07, "bag", "snack_d"), "biscuit_a": (0.24, 0.14, 0.1, "box", "biscuit_a"), "biscuit_b": (0.22, 0.13, 0.1, "box", "biscuit_b"), "coil": (0.14, 0.12, 0.05, "box", "coil"), "toothpaste": (0.2, 0.055, 0.045, "box", "toothpaste"),
    "soap": (0.1, 0.06, 0.05, "box", "soap"), "tea_box": (0.11, 0.135, 0.07, "box", "tea_box"), "tissue": (0.34, 0.24, 0.2, "bag", "tissue"),
    "shampoo_a": (0.075, 0.2, 0.06, "bottle", "shampoo_a", "amber", "cap_white", (0.1, 0.68)), "shampoo_b": (0.075, 0.2, 0.06, "bottle", "shampoo_b", "cap_red", "cap_white", (0.1, 0.68)), "dish": (0.085, 0.23, 0.07, "bottle", "dish", "oilgold", "cap_green", (0.1, 0.64)),
}
STACKS = {"noodle": 3, "milk": 2, "sardine": 3, "can": 2, "soap": 3, "toothpaste": 3, "coil": 2, "tea": 1, "carton": 1, "biscuit": 2}


def fill(P, plan, x0, x1, y, z, room, gaps=0.2, both=False, lying=True):
    """A shelf row from x0 to x1, plan: [(kind, part of the length)], kind None is a stretch that was cleared out.
    y: front line, room: clear height. The rng makes the same choices at every LOD. Everything rests on the board or on
    the item below it."""
    rng, x = P.rng, x0
    total = sum(p for _, p in plan)
    for kind, part in plan:
        end = x + (x1 - x0) * part / total
        if kind is None:
            x = end; continue
        w, h, d, how, *_ = KINDS[kind]
        n = max(1, int((end - x) / (w * 1.02) + 0.3))
        step = (end - x) / n
        high = min(int(room / h), next((v for k, v in STACKS.items() if kind.startswith(k) and kind != "tea"), 1))
        soft = how in ("bag", "box")
        for i in range(n):
            r = [rng.random() for _ in range(8)]
            cx, yaw = x + step * (i + 0.5) + (r[0] - 0.5) * 0.012, (r[1] - 0.5) * 6
            if r[7] < 0.22:
                yaw = math.copysign(3 + 5 * r[6], r[1] - 0.5)
            back = r[2] * 0.035
            if r[3] < gaps:
                if r[4] < 0.7:
                    continue                                   # taken
                back += 0.12 + 0.06 * r[5]                     # only the one behind is left
            if soft and h > 0.1 and h < step * 1.9 and r[4] > 0.93:      # knocked over, on its side
                with P.placed(at(cx - h / 2, y + back + 0.02, z + w * 0.48, rot(0, 0, 0) @ rot(0, 90, 0))):
                    goods(P, kind, both, True)
                continue
            count = high if r[5] < 0.65 else max(1, high - 1 - int(r[6] * 2))
            for k in range(count):
                lean = 4 + 8 * r[6] if how == "bag" and h > 0.15 else 0
                with P.placed(at(cx + (r[(k + 1) % 8] - 0.5) * 0.012, y + back, z + k * h, rot(-lean, 0, yaw + (r[(k + 3) % 8] - 0.5) * 6))):
                    goods(P, kind, both)
            top = z + count * h * (0.985 if how == "bag" else 1.0)
            if lying and soft and count == 1 and room - h > d + 0.015 and h < 0.24 and r[6] < 0.25 and P.lod < 2 and not both:
                with P.placed(at(cx, y + back + 0.01, top + d, rot(-90, 0, 0) @ rot(0, (r[0] - 0.5) * 24, 0))):
                    goods(P, kind, both, True)                 # one lying on top, picture up
            elif how == "bottle" and r[6] < 0.4 and P.lod == 0 and not both:
                with P.placed(at(cx + 0.01, y + back + d + 0.02, z)):
                    goods(P, kind)
        x = end


# --- building ------------------------------------------------------------------------------------

def piece(name, **meta):
    """parts: the builder gives {suffix: fn(P)}. Every part is a separate file MS_Env_K01_<name><suffix>.fbx."""
    def deco(fn):
        PIECES[name] = (fn, meta); return fn
    return deco


def lightmap_uv(ob, margin=0.012):
    me = ob.data
    me.uv_layers.active = me.uv_layers.new(name="Lightmap")
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=margin, area_weight=0.0, correct_aspect=False, scale_to_bounds=False)
    # The projection may leave islands on top of each other; packing them again by their outline does not.
    bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(shape_method="CONCAVE", rotate=True, margin_method="FRACTION", margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")
    me.uv_layers.active = me.uv_layers[0]; me.uv_layers[0].active_render = True


def unity(p):
    return [round(-p[0], 4), round(p[2], 4), round(-p[1], 4)]


def build_part(name, fn, lods=3, lightmap=False, offset=(0, 0, 0)):
    full, obs, tris, slots = "MS_Env_" + name, [], [], []
    seed = zlib.crc32(name.encode())
    for lod in range(lods):
        P = L.Piece(name, lod, seed)
        for s in slots:
            P.mat(s)
        fn(P)
        ob = P.to_object("%s_LOD%d" % (full, lod))
        n = len(ob.data.polygons)
        if lod and n > tris[-1] * 0.8:
            bpy.data.objects.remove(ob); continue
        if not lod:
            slots, cols = list(P.mats), P.colliders
        obs.append(ob); tris.append(n)
        if n < 200:
            break
    for i, ob in enumerate(obs):
        ob.name = ob.data.name = full + ("_LOD%d" % i if len(obs) > 1 else "")
        finish(ob)
        if lightmap:
            lightmap_uv(ob)
    export(os.path.join(OUT, full + ".fbx"), *obs)
    v = [x.co for x in obs[0].data.vertices]
    lo, hi = [min(p[i] for p in v) for i in range(3)], [max(p[i] for p in v) for i in range(3)]
    a, b = unity(lo), unity(hi)
    e = dict(file=full + ".fbx", triangles=tris, materials=["M_Env_" + s for s in slots], boundsMin=[min(x, y) for x, y in zip(a, b)], boundsMax=[max(x, y) for x, y in zip(a, b)], lightmapUV=lightmap, localPosition=unity(offset))
    if cols:
        e["colliders"] = [dict(center=unity(c), size=[round(s[0], 3), round(s[2], 3), round(s[1], 3)]) for c, s in cols]
    for o in obs[1:]:
        o.hide_render = True; o.hide_set(True)
    return e


def build_all(wanted, path):
    read_swatches()
    L.HOME.update(json.load(open(os.path.join(L.ROOT, ".tmp", "env-work", "home.json"), encoding="utf-8")))
    old = json.load(open(path, encoding="utf-8"))["pieces"] if os.path.exists(path) else {}
    done = {}
    for name, (fn, meta) in PIECES.items():
        if wanted and not any(w.lower() in name.lower() for w in wanted):
            if name in old:
                done[name] = old[name]
            continue
        parts = {}
        for suffix, spec in fn().items():
            f, opt = spec if isinstance(spec, tuple) else (spec, {})
            parts[suffix or "main"] = build_part(name + suffix, f, **opt)
        done[name] = dict(meta, parts=parts)
        print("PIECE", name, {k: p["triangles"] for k, p in parts.items()}, flush=True)
        for o in list(bpy.data.objects):
            bpy.data.objects.remove(o)
    json.dump(dict(axes="Unity: Y up, front +Z, metres", pieces=done), open(path, "w", encoding="utf-8", newline="\n"), ensure_ascii=False, indent=1)
