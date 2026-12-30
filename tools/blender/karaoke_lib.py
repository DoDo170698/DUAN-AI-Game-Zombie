"""Shared by the builders of the karaoke house (karaoke_house.py, karaoke_props.py). Runs inside Blender only.

Blender space as in env_lib: X right, -Y front, Z up, metres. A wall is drawn in a frame of its own: x to the right as somebody
in the room sees it, y away from him into the wall, z up, y = 0 on the face of the wall.
"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import env_lib as L  # noqa: E402

# The tree of a worker has no .tmp of its own; its files live in the project that holds it.
GOC = L.ROOT if os.path.isdir(os.path.join(L.ROOT, ".tmp", "asset-staging")) else os.path.abspath(os.path.join(L.ROOT, "..", "..", ".."))
L.ROOT, L.EXTRACTED = GOC, os.path.join(GOC, ".tmp", "asset-staging", "extracted")
import stage_lib as S  # noqa: E402
from env_lib import V, at, rot  # noqa: E402
import karaoke_materials as M  # noqa: E402
import karaoke_plan as K  # noqa: E402
from karaoke_plan import cloud, heart, rounded  # noqa: E402,F401

WORK = os.path.join(GOC, ".tmp", "asset-work", "stage", "karaoke")
S.OUT, S.SHEET, S.PIECES = WORK, M.SHEET, {}
S.read_swatches(); L.HOME.update(json.load(open(os.path.join(GOC, ".tmp", "env-work", "home.json"), encoding="utf-8")))
S.ATLAS = json.load(open(os.path.join(WORK, "tex", "rects.json")))
piece, face, front, uv_rect, turned, carton = S.piece, S.face, S.front, S.uv_rect, S.turned, S.carton
L.TILE.update({n: r for n, (_, _, r, _) in M.SURFACES.items()}); L.TILE.update({n: 1 for n in M.GLOWS}); L.TILE[M.GLASS] = 1
FONTS = os.path.join(GOC, ".tmp", "asset-staging", "downloads", "googlefonts")
FACE = {"bungee": "bungee/Bungee-Regular.ttf", "anton": "anton/Anton-Regular.ttf", "pacifico": "pacifico/Pacifico-Regular.ttf", "lobster": "lobster/Lobster-Regular.ttf", "bold": "bevietnampro/BeVietnamPro-Bold.ttf"}
GLOW, CUT = M.SHEET + "Glow", M.SHEET + "Cut"


def lerp(a, b, t):
    return a + (b - a) * t


# "%name": a plain or printed rectangle of the sheet, stretched over whatever is drawn with it.
_swatch = L.Piece._to_material


def _from_sheet(self, uvs, groups, mat):
    if mat[0] != "%":
        return _swatch(self, uvs, groups, mat)
    q = uv_rect(mat[1:]); us, vs = [u for f in uvs for u, _ in f], [v for f in uvs for _, v in f]
    u0, v0, su, sv = min(us), min(vs), 1 / max(max(us) - min(us), 1e-5), 1 / max(max(vs) - min(vs), 1e-5)
    return printed(mat[1:]), [[(lerp(q[0][0], q[1][0], (u - u0) * su), lerp(q[0][1], q[3][1], (v - v0) * sv)) for u, v in f] for f in uvs]


L.Piece._to_material = _from_sheet


def printed(rect):
    """Pictures called g_ give light, those called c_ are cut out."""
    return GLOW if rect.startswith("g_") else CUT if rect.startswith("c_") else M.SHEET


# --- walls ------------------------------------------------------------------------------------------------

TURN = {"S": 0, "N": 180, "E": 90, "W": -90}


def half(name):
    """Half the clear size of a room."""
    _, x0, x1, z0, z1 = K.room(name)
    return (x1 - x0) / 2 - K.WALL / 2, (z1 - z0) / 2 - K.WALL / 2


def wall(name, side):
    """Frame of one wall, half its clear length, and its openings [(u0, u1, top)] in that frame."""
    _, x0, x1, z0, z1 = K.room(name)
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    hx, hz = half(name)
    u = {"N": lambda t: t - cx, "S": lambda t: cx - t, "E": lambda t: cz - t, "W": lambda t: t - cz}[side]
    holes = [(min(u(a), u(b)), max(u(a), u(b)), top) for a, b, top in K.openings(name)[side]]
    return rot(0, 0, TURN[side]) @ at(0, hz if side in "SN" else hx, 0), hx if side in "SN" else hz, sorted(holes)


def spot(name, x, z, h=0.0, yaw=0.0):
    """Frame at a place of the stage, seen from the middle of the room; yaw as in Unity."""
    _, x0, x1, z0, z1 = K.room(name)
    return at(-(x - (x0 + x1) / 2), -(z - (z0 + z1) / 2), h, rot(0, 0, -yaw))


def spans(u0, u1, holes, z0=0.0, z1=9.0, margin=0.0):
    """Stretches of a wall without an opening between the heights z0 and z1."""
    out, at_ = [], u0
    for a, b, top in sorted(holes):
        if top <= z0 + 1e-4:
            continue
        if a - margin > at_ + 0.02:
            out.append((at_, a - margin))
        at_ = max(at_, b + margin)
    if u1 > at_ + 0.02:
        out.append((at_, u1))
    return out


def skin(P, hw, holes, z0, z1, mat, proud=0.0, reveal=None, depth=K.WALL / 2):
    """A flat stretch of wall with its openings; the reveals reach to the middle of the wall, where those of the neighbour begin."""
    cut = [(a, b, z0, min(top, z1)) for a, b, top in holes if top > z0 + 1e-4]
    P.rects(-hw, hw, z0, z1, -proud, mat, cut)
    y0, y1 = -proud, depth
    for a, b, lo, hi in cut:
        m = reveal or mat
        P.quad([(a, y0, lo), (a, y1, lo), (a, y1, hi), (a, y0, hi)], m); P.quad([(b, y1, lo), (b, y0, lo), (b, y0, hi), (b, y1, hi)], m)
        if hi < z1 - 1e-4:
            P.quad([(a, y0, hi), (a, y1, hi), (b, y1, hi), (b, y0, hi)], m)
    if proud > 0.004:                                              # ledges: without them one looks past the edge into the wall
        for z, up in ((z0, False), (z1, True)):
            for a, b in spans(-hw, hw, holes, z) if 0.02 < z < 2.9 else ():
                q = [(a, -proud, z), (b, -proud, z), (b, 0.0, z), (a, 0.0, z)]; P.quad(q if up else q[::-1], mat)


def cushion(P, x0, x1, z0, z1, mat, proud=0.05, bevel=0.03, y=0.0, shift=(0.0, 0.0)):
    """One padded panel: a front with four slopes; the picture runs on over the slopes."""
    t = L.TILE[mat]; b = min(bevel, (x1 - x0) * 0.4, (z1 - z0) * 0.4)
    o = [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)]; i = [(x0 + b, y - proud, z0 + b), (x1 - b, y - proud, z0 + b), (x1 - b, y - proud, z1 - b), (x0 + b, y - proud, z1 - b)]
    uv = lambda p: (p[0] / t + 0.5 + shift[0], p[2] / t + shift[1])
    faces = [[4, 5, 6, 7]] if P.lod == 2 else [[4, 5, 6, 7], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]]
    v = o + i
    P._emit(v, faces, [[uv(v[k]) for k in f] for f in faces], mat)


def wide(holes, margin):
    """Openings with room for what frames them: a casing, or a hand of bare brick round a hole somebody broke."""
    return [(a - m, b + m, top) for a, b, top in holes for m in (margin if top > 2.2 else max(margin, 0.28),)]


def panels(P, hw, holes, z0, z1, mat, width=0.6, rows=1, gap=None, proud=0.05, bevel=0.03, margin=0.06, skip=None, y=0.0):
    """Padded panels on a grid that runs through the whole wall; openings cut it. skip(u, z): leaves one out (torn off).
    They touch, or one would look through the seams; only where the room draws a ground for the torn ones they stand apart."""
    gap = (0.0 if skip is None else 0.006) if gap is None else gap
    n = max(1, round(2 * hw / width)); lines = [-hw + 2 * hw * i / n for i in range(1, n)]; h = (z1 - z0) / rows; big = wide(holes, margin)
    def row(a, b, lo, hi):
        cut = [a] + [q for q in lines if a + 0.14 < q < b - 0.14] + [b]
        for c, d in zip(cut, cut[1:]):
            if not (skip and skip((c + d) / 2, (lo + hi) / 2)):
                cushion(P, c + gap / 2, d - gap / 2, lo + gap / 2, hi - gap / 2, mat, proud, bevel, y)
    for j in range(rows):
        lo, hi = z0 + j * h, z0 + (j + 1) * h
        for a, b in spans(-hw, hw, big, lo, hi):
            row(a, b, lo, hi)
        for a, b, top in big:                                      # what is left of the row above an opening
            t = top + min(margin, 0.08)
            if lo < t < hi - 0.08:
                row(max(a, -hw), min(b, hw), t, hi)


def moulding(P, hw, holes, z, h, proud, mat, margin=0.0, round_=0.0, y=0.0):
    """A strip along the wall: skirting, rail, cornice."""
    for a, b in spans(-hw, hw, wide(holes, margin), z, z + h):
        P.box(((a + b) / 2, y - proud / 2, z + h / 2), (b - a, proud, h), mat, round_ or 0.004, drop=("+y",))


def strip(P, hw, holes, z, h, y, mat, margin=0.0):
    """A thin band of light on a wall."""
    for a, b in spans(-hw, hw, wide(holes, margin), z, z + h):
        P.quad([(a, -y, z), (b, -y, z), (b, -y, z + h), (a, -y, z + h)], mat, [(0, 0), (1, 0), (1, 1), (0, 1)])


def floor(P, name, mat, sides=("S", "N", "E", "W"), sill="KrLacquerBlack", border=None, wide=0.25):
    hx, hz = half(name)
    if border:
        ring(P, hx, hz, wide, 0.0, border, up=True); hx, hz = hx - wide, hz - wide
    P.quad([(-hx, -hz, 0), (hx, -hz, 0), (hx, hz, 0), (-hx, hz, 0)], mat)
    for side in sides:
        m, hw, holes = wall(name, side)
        with P.placed(m):
            for a, b, _ in holes:
                P.quad([(a, 0, 0), (b, 0, 0), (b, K.WALL / 2, 0), (a, K.WALL / 2, 0)], sill)


def ring(P, hx, hz, w, z, mat, up=False):
    """A flat frame along the walls, four mitred strips."""
    o, i = [(-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz)], [(-hx + w, -hz + w), (hx - w, -hz + w), (hx - w, hz - w), (-hx + w, hz - w)]
    for k in range(4):
        n = (k + 1) % 4
        q = [(*o[k], z), (*o[n], z), (*i[n], z), (*i[k], z)]
        P.quad(q if up else q[::-1], mat)


# --- ceilings ----------------------------------------------------------------------------------------------

def tray(P, hx, hz, shape, mat, inside, zb=2.80, zt=3.02, slot=0.13, lip=0.08, n=48, wash=0.09, zw=2.98, middle=(0.0, 0.0), hide=()):
    """Lowered ceiling with a recess of any outline: a border, a lip that hides the lamps, the recess above; `wash` leaves a gap along the
    walls through which light falls on them. Everything looks down. Sides in `hide` (x0, x1, y0, y1) stay open: fallen boards."""
    n = P.seg(n, 12)
    bx, bz = hx - wash, hz - wash
    cx, cy = middle
    ang = sorted({round(2 * math.pi * i / n - math.pi, 6) for i in range(n)} | {round(math.atan2(y - cy, x - cx), 6) for x in (-bx, bx) for y in (-bz, bz)})
    def edge(a):
        c, s = math.cos(a), math.sin(a)
        tx = ((bx if c > 0 else -bx) - cx) / c if abs(c) > 1e-9 else 1e9
        ty = ((bz if s > 0 else -bz) - cy) / s if abs(s) > 1e-9 else 1e9
        t = min(tx, ty); return cx + c * t, cy + s * t
    outer, inner = [edge(a) for a in ang], [(cx + math.cos(a) * shape(a), cy + math.sin(a) * shape(a)) for a in ang]
    wide = [(cx + math.cos(a) * (shape(a) + slot), cy + math.sin(a) * (shape(a) + slot)) for a in ang]
    back = [(cx + math.cos(a) * (shape(a) + 0.03), cy + math.sin(a) * (shape(a) + 0.03)) for a in ang]
    m = len(ang)
    for i in range(m):
        k = (i + 1) % m
        gone = any(x0 < (outer[i][0] + inner[k][0]) / 2 < x1 and y0 < (outer[i][1] + inner[k][1]) / 2 < y1 for x0, x1, y0, y1 in hide)
        if not gone:
            P.quad([(*outer[k], zb), (*outer[i], zb), (*inner[i], zb), (*inner[k], zb)], mat)
        P.quad([(*inner[k], zb), (*inner[i], zb), (*inner[i], zb + lip), (*inner[k], zb + lip)], mat)
        P.quad([(*inner[k], zb + lip), (*inner[i], zb + lip), (*back[i], zb + lip), (*back[k], zb + lip)], mat)
        P.quad([(*back[k], zb + lip), (*back[i], zb + lip), (*back[i], zb + 0.01), (*back[k], zb + 0.01)], mat)
        P.quad([(*wide[k], zb + 0.01), (*wide[i], zb + 0.01), (*wide[i], zt), (*wide[k], zt)], inside)
        P.quad([(*back[k], zb + 0.01), (*back[i], zb + 0.01), (*wide[i], zb + 0.01), (*wide[k], zb + 0.01)], inside)
    verts = [(*p, zt) for p in wide] + [(cx, cy, zt)]
    name, uv = P._project(verts, [[(i + 1) % m, i, m] for i in range(m)], inside)
    P._emit(verts, [[(i + 1) % m, i, m] for i in range(m)], uv, name)
    if wash:
        ring(P, hx, hz, wash + 0.02, zw, inside)
        for (x0, y0), (x1, y1) in (((-bx, -bz), (bx, -bz)), ((bx, -bz), (bx, bz)), ((bx, bz), (-bx, bz)), ((-bx, bz), (-bx, -bz))):
            P.quad([(x0, y0, zb), (x1, y1, zb), (x1, y1, zw), (x0, y0, zw)], mat)
    return inner


def flat_ceiling(P, hx, hz, z, mat):
    P.quad([(-hx, hz, z), (hx, hz, z), (hx, -hz, z), (-hx, -hz, z)], mat)


def downlight(P, x, y, z, mat="KrNeonWarm", r=0.045):
    """A lamp in the ceiling: a rim and a disc of light."""
    P.lathe([(r + 0.018, -0.006), (r + 0.016, -0.010), (r, -0.010), (r, 0.0)], "KrChrome", (x, y, z), 12, caps=(False, False))
    n = P.seg(12, 6); pts = [(x + math.cos(-2 * math.pi * i / n) * r, y + math.sin(-2 * math.pi * i / n) * r, z - 0.002) for i in range(n)]
    P._emit(pts, [list(range(n))], [[(0.5, 0.5)] * n], mat)


# --- letters and lines of light ---------------------------------------------------------------------------------

_font, _shape, _lines = {}, {}, {}


def _text(s, face_, size, res, spacing=1.0, extrude=0.0, bevel=0.0, bevel_res=0):
    c = bpy.data.curves.new("t", "FONT"); c.body = s; c.size = size; c.resolution_u = res; c.space_character = spacing; c.align_x, c.align_y = "CENTER", "CENTER"
    if face_ not in _font:
        _font[face_] = bpy.data.fonts.load(os.path.join(FONTS, FACE[face_]))
    c.font = _font[face_]; c.extrude, c.bevel_depth, c.bevel_resolution = extrude, bevel, bevel_res
    o = bpy.data.objects.new("t", c); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.update()
    return o


def solid_text(P, s, face_, size, mat, extrude=0.02, bevel=0.0, m=None, res=3, bevel_res=0, spacing=1.0, side=None):
    """Raised letters standing on y = 0 with their front at -Y."""
    res = (res, max(1, res - 1), 1)[P.lod]
    key = (s, face_, size, extrude, bevel, res, bevel_res, spacing)
    if key not in _shape:
        o = _text(s, face_, size, res, spacing, extrude / 2, bevel, bevel_res if P.lod == 0 else 0)
        me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        up = Matrix.Rotation(math.radians(90), 4, "X") @ Matrix.Translation((0, 0, extrude / 2 + bevel))
        _shape[key] = ([up @ v.co for v in me.vertices], [list(p.vertices) for p in me.polygons], [p.normal.z for p in me.polygons])
        bpy.data.objects.remove(o)
    v, f, nz = _shape[key]
    for want, target in ((True, mat), (False, side or mat)):
        sel = [q for q, n in zip(f, nz) if (n > 0.9) == want and n > -0.9]           # nobody sees the backs
        if sel:
            name, uv = P._project(v, sel, target); P._emit(v, sel, uv, name, m)


def _bezier(sp, res):
    pts = []
    n = len(sp.bezier_points)
    for i in range(n if sp.use_cyclic_u else n - 1):
        a, b = sp.bezier_points[i], sp.bezier_points[(i + 1) % n]
        p0, p1, p2, p3 = a.co, a.handle_right, b.handle_left, b.co
        straight = (p1 - p0).length < 1e-6 and (p3 - p2).length < 1e-6 or abs(((p1 - p0).cross(p3 - p0)).z) + abs(((p2 - p0).cross(p3 - p0)).z) < 1e-7
        for k in range(1 if straight else res):
            t = k / res; pts.append(p0 * (1 - t) ** 3 + p1 * 3 * t * (1 - t) ** 2 + p2 * 3 * t * t * (1 - t) + p3 * t ** 3)
    return [Vector((p.x, p.y, 0)) for p in pts]


def text_lines(s, face_, size, res=4, spacing=1.0):
    """The outlines of a text as closed lines in x and z."""
    key = (s, face_, size, res, spacing)
    if key not in _lines:
        o = _text(s, face_, size, res, spacing)
        bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.object.convert(target="CURVE"); o = bpy.context.view_layer.objects.active
        out = []
        for sp in o.data.splines:
            line = _bezier(sp, res) if sp.type == "BEZIER" else [Vector((q.co.x, q.co.y, 0)) for q in sp.points]
            clean = [p for i, p in enumerate(line) if (p - line[i - 1]).length > size * 0.004]
            if len(clean) > 2:
                out.append([V(p.x, 0, p.y) for p in clean])
        _lines[key] = out; bpy.data.objects.remove(o)
    return _lines[key]


def neon_text(P, s, face_, size, mat, r=0.012, y=-0.03, res=4, spacing=1.0, m=None, inset=0.0):
    """A sign bent from glass tube along the outline of its letters."""
    for line in text_lines(s, face_, size, (res, 2, 1)[P.lod], spacing):
        tube_line(P, [p + V(0, y, 0) for p in line], r, mat, True, m)


def tube_line(P, pts, r, mat, closed=False, m=None, seg=5):
    pts = [Vector(p) for p in pts]
    if m is not None:
        with P.placed(m):
            P.tube(pts, r, mat, seg=seg, closed=closed, keep=True, caps=not closed)
    else:
        P.tube(pts, r, mat, seg=seg, closed=closed, keep=True, caps=not closed)


def text_size(s, face_, size, spacing=1.0):
    pts = [p for line in text_lines(s, face_, size, 2, spacing) for p in line]
    return max(p.x for p in pts) - min(p.x for p in pts), max(p.z for p in pts) - min(p.z for p in pts)


def arc(cx, cz, r, a0, a1, n=10, y=0.0):
    return [V(cx + r * math.cos(math.radians(lerp(a0, a1, i / n))), y, cz + r * math.sin(math.radians(lerp(a0, a1, i / n)))) for i in range(n + 1)]


# --- printed things ------------------------------------------------------------------------------------------------

def sheet(P, rect, w, h, m=None, mat=None, part=(0, 0, 1, 1), y=0.0):
    """A flat print, middle at the origin, front at -Y."""
    q = [(-w / 2, y, -h / 2), (w / 2, y, -h / 2), (w / 2, y, h / 2), (-w / 2, y, h / 2)]
    P._emit(q, [[0, 1, 2, 3]], [uv_rect(rect, part)], mat or printed(rect), m)


def limp(P, rect, w, h, mat=None, m=None, nu=6, nv=6, sag=0.02, curl=0.03, seed=1, both=True, part=(0, 0, 1, 1)):
    """A print that hangs: paper with a curled corner, cloth with folds."""
    rng = __import__("random").Random(seed); a, b, c = rng.uniform(0, 6), rng.uniform(0, 6), rng.choice((-1, 1))
    nu, nv = max(1, P.seg(nu, 1)), max(1, P.seg(nv, 1)); q = uv_rect(rect, part)
    def pt(u, v):
        y = -sag * (0.5 + 0.5 * math.sin(u * 9 + a) * math.sin(v * 5 + b)) * (1 - v) - curl * max(0, (u if c > 0 else 1 - u) - 0.55) ** 2 * (1 - v) ** 2 * 6
        return V((u - 0.5) * w, y, (v - 0.5) * h)
    verts = [pt(i / nu, j / nv) for j in range(nv + 1) for i in range(nu + 1)]; k = nu + 1
    faces = [[j * k + i, j * k + i + 1, (j + 1) * k + i + 1, (j + 1) * k + i] for j in range(nv) for i in range(nu)]
    U = lambda i, j: (lerp(q[0][0], q[1][0], i / nu), lerp(q[0][1], q[3][1], j / nv))
    uv = [[U(i, j), U(i + 1, j), U(i + 1, j + 1), U(i, j + 1)] for j in range(nv) for i in range(nu)]
    mat = mat or printed(rect)
    P._emit(verts, faces, uv, mat, m)
    if both and mat != CUT:
        P._emit([v + V(0, 0.001, 0) for v in verts], [f[::-1] for f in faces], [u[::-1] for u in uv], mat, m)


def screen_uv(cell, e=0.002):
    """One of the six pictures, 1 to 6: two across, three down, 1024 x 576 of 2048."""
    c, r = (cell - 1) % 2, (cell - 1) // 2; h = 576 / 2048
    return [(c * 0.5 + e, 1 - (r + 1) * h + e), ((c + 1) * 0.5 - e, 1 - (r + 1) * h + e), ((c + 1) * 0.5 - e, 1 - r * h - e), (c * 0.5 + e, 1 - r * h - e)]


def picture(P, cell, w, h, m=None, y=0.0):
    P._emit([(-w / 2, y, -h / 2), (w / 2, y, -h / 2), (w / 2, y, h / 2), (-w / 2, y, h / 2)], [[0, 1, 2, 3]], [screen_uv(cell)], M.SCREENS, m)


def disc(P, x, y, z, r, rect, up=True, mat=None, seg=14, r2=None):
    """A round print lying flat."""
    n = P.seg(seg, 6); q = uv_rect(rect); u0, v0, u1, v1 = q[0][0], q[0][1], q[2][0], q[2][1]
    ang = [2 * math.pi * i / n * (1 if up else -1) for i in range(n)]
    P._emit([(x + math.cos(a) * r, y + math.sin(a) * (r2 or r), z) for a in ang], [list(range(n))], [[(lerp(u0, u1, 0.5 + 0.49 * math.cos(a)), lerp(v0, v1, 0.5 + 0.49 * math.sin(a))) for a in ang]], mat or printed(rect))


def cable(P, pts, r=0.004, mat="@cable", sag=0.0, n=8, seg=4):
    """A wire through some points, sagging between them."""
    out = []
    for a, b in zip(pts, pts[1:]):
        a, b = Vector(a), Vector(b)
        out += [a.lerp(b, i / n) - V(0, 0, 4 * sag * (i / n) * (1 - i / n)) for i in range(n)]
    P.tube(out + [Vector(pts[-1])], r, mat, seg=seg, keep=True)
