"""Iron sights a player can aim with. The notches of the source models are 1.5 to 2 mm wide, two pixels on a 1080p screen,
and the shotgun has none. Plain numpy, no Blender: weapon_build.py applies it before the parts are welded.

All numbers are metres in the space of the gun: Y up, barrel along +Z, origin at the grip. Shapes are symmetric in X.
"""
import numpy as np

# The shotgun's model has no rear sight to copy from. weapon_polish.py paints these into the only free corner of its sheet:
# the face of the rear sight, dark steel for its other sides, bare steel for the edges, white paint. Middle in UV and UV
# units per metre.
SHEET = 4096
FACE, WHITE = (3880 / SHEET, 1 - 3932 / SHEET, 2.0), (4008 / SHEET, 1 - 3982 / SHEET, 2.0)
DARK, BARE = (3978 / SHEET, 1 - 3882 / SHEET, .3), (4038 / SHEET, 1 - 3882 / SHEET, .3)
# Rear leaf of the shotgun: half width, half notch, lowest point, bottom of the notch, top, cut-off corner.
LEAF = dict(half=.0068, notch=.0037, base=.0765, bottom=.0812, top=.0900, corner=.0014)
FACE_MIDDLE = .0790  # the height that lies in the middle of FACE

# Middle of the top edge of the rear notch, and the tip of the front post. Aiming puts both on the middle of the screen.
SOCKETS = {
    "Rifle": {"Socket_Sight": (0.0, .1398, .2019), "Socket_Front": (0.0, .1318, .5850)},
    # Eight millimetres above the receiver: stock and trigger hand then fall out of the picture of an aimed gun.
    "Shotgun": {"Socket_Sight": (0.0, LEAF["top"], .1050), "Socket_Front": (.0001, .0850, .7710)},
    "Pistol": {"Socket_Sight": (0.0, .07353, .0039), "Socket_Front": (.00056, .07269, .1738)},
    "Lmg": {"Socket_Sight": (0.0, .1398, .2019), "Socket_Front": (0.0, .1318, .7050)},
    "Sawed": {"Socket_Sight": (0.0, LEAF["top"], .1050), "Socket_Front": (.0001, .0850, .5600)},
    # The middle of the tube at both ends: whoever aims looks through it.
    "Sniper": {"Socket_Sight": (.0005, .0890, .1141), "Socket_Front": (.0005, .0890, .2217)},
    "Carbine": {"Socket_Sight": (0.0, .1773, .0250), "Socket_Front": (0.0, .1774, .4317)},
    "Axe": {"Socket_Sight": (0.0, .0300, .1000), "Socket_Front": (0.0, .0300, .3000)},
}
LMG_LONGER, LMG_FROM = .12, .545  # everything from the front sight on moves ahead; the bare barrel behind it stretches


def _within(p, x, y, z):
    ax = np.abs(p[..., 0])
    return (ax >= x[0]) & (ax <= x[1]) & (p[..., 1] >= y[0]) & (p[..., 1] <= y[1]) & (p[..., 2] >= z[0]) & (p[..., 2] <= z[1])


def _widen(x, table):
    """Moves |x| along a table of (from, to) pairs and keeps the side."""
    a = np.array(table)
    return np.sign(x) * np.interp(np.abs(x), a[:, 0], a[:, 1])


def _flat_normals(tri):
    n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    return np.repeat(n[:, None], 3, 1)


def _block(outline, z0, z1, patch):
    """A prism along Z. outline: convex, in order. patch: middle of a plain steel area of the sheet and UV units per metre."""
    o = np.array(outline, float)
    a, b = o[1] - o[0], o[2] - o[1]
    if a[0] * b[1] - a[1] * b[0] < 0:
        o = o[::-1]
    n = len(o)
    tris = []
    for z, flip in ((z0, True), (z1, False)):
        for i in range(1, n - 1):
            t = [(*o[0], z), (*o[i], z), (*o[i + 1], z)]
            tris.append(t[::-1] if flip else t)
    for i in range(n):
        a, b = o[i], o[(i + 1) % n]
        tris += [[(*a, z0), (*b, z0), (*b, z1)], [(*a, z0), (*b, z1), (*a, z1)]]
    p = np.array(tris)
    nrm = _flat_normals(p)
    # Every face is laid flat on the patch along its main axis.
    drop = np.abs(nrm[:, 0]).argmax(1)
    uv = np.empty(p.shape[:2] + (2,))
    for axis, (u, v) in enumerate(((2, 1), (0, 2), (0, 1))):
        m = drop == axis
        uv[m] = (p[m][..., (u, v)] - p[m][..., (u, v)].mean((0, 1)) if m.any() else 0) * patch[2] + patch[:2]
    return p, nrm, uv


def _inset(outline, by):
    """The outline moved inwards by some metres. Corners may point in or out; the points run anticlockwise."""
    o = np.array(outline, float)
    way = np.roll(o, -1, 0) - o
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    normal = np.stack([-way[:, 1], way[:, 0]], 1)
    before, normal_before = np.roll(way, 1, 0), np.roll(normal, 1, 0)
    turn = before[:, 0] * way[:, 1] - before[:, 1] * way[:, 0]
    a, b = o + normal_before * by, o + normal * by
    t = ((b - a)[:, 0] * way[:, 1] - (b - a)[:, 1] * way[:, 0]) / turn
    return a + before * t[:, None]


def _bevelled(outline, caps, start, end, bevel, along, face=None):
    """A prism whose edges at both ends are cut off, so that they catch light. outline: anticlockwise in (x, y) for along = 2
    and in (z, y) for along = 0; caps: convex pieces of it as lists of points. face: patch for the side that looks at the player."""
    o, i = np.array(outline, float), _inset(outline, bevel)
    rings = [(i, start), (o, start + bevel), (o, end - bevel), (i, end)]

    def at(q, e):
        return (q[0], q[1], e) if along == 2 else (e, q[1], q[0])
    tris = []
    for (r0, e0), (r1, e1) in zip(rings, rings[1:]):
        for k in range(len(o)):
            n = (k + 1) % len(o)
            a, b, c, d = at(r0[k], e0), at(r0[n], e0), at(r1[n], e1), at(r1[k], e1)
            tris += [[a, b, c], [a, c, d]]
    band = np.zeros(2 * len(rings[1:]) * len(o) + 2 * sum(len(piece) - 2 for piece in caps), int)
    band[:len(tris)] = np.repeat([1, 0, 1], 2 * len(o))  # 1 = a cut edge
    for piece in caps:
        for k in range(1, len(piece) - 1):
            tris.append([at(i[piece[j]], start) for j in (0, k + 1, k)])
            tris.append([at(i[piece[j]], end) for j in (0, k, k + 1)])
    p = np.array(tris)
    middle = p.mean((0, 1))
    if np.einsum("ij,ij->i", p[:, 0] - middle, np.cross(p[:, 1] - middle, p[:, 2] - middle)).sum() < 0:
        p = p[:, ::-1]
    nrm = _flat_normals(p)
    drop = np.abs(nrm[:, 0]).argmax(1)
    uv = np.empty(p.shape[:2] + (2,))
    for axis, (u, v) in enumerate(((2, 1), (0, 2), (0, 1))):
        for edge, patch in enumerate((DARK, BARE)):
            m = (drop == axis) & (band == edge)
            if m.any():
                uv[m] = (p[m][..., (u, v)] - p[m][..., (u, v)].mean((0, 1))) * patch[2] + patch[:2]
    if face:
        m = nrm[:, 0, 2] < -.9
        uv[m] = (p[m][..., :2] - (0, FACE_MIDDLE)) * face[2] + face[:2]
    return p, nrm, uv


def rear_sight(z0, z1):
    """A leaf with a square notch on a base that slopes up to it."""
    h, n, b, m, t, c = (LEAF[k] for k in ("half", "notch", "base", "bottom", "top", "corner"))
    leaf = [(-h, b), (h, b), (h, t - c), (h - c, t), (n, t), (n, m), (-n, m), (-n, t), (-h + c, t), (-h, t - c)]
    base = [(z0 - .0085, .0690), (z1 + .0215, .0690), (z1 + .0215, .0722), (z1 + .0035, .0790), (z0 - .0020, .0790), (z0 - .0085, .0725)]
    return [_bevelled(leaf, [(0, 1, 5, 6), (1, 2, 3, 4, 5), (0, 6, 7, 8, 9)], z0, z1, .0006, 2, FACE),
            _bevelled(base, [(0, 1, 2, 3, 4, 5)], -.0082, .0082, .0007, 0)]


def front_sight(tip, z):
    """A ramp whose back edge leans towards the sky, with a white bead at its tip. It ends behind the ring of the muzzle, which
    weapon_build.py measures."""
    ramp = [(z - .0310, .0690), (z + .0060, .0690), (z + .0060, tip - .0085), (z + .0030, tip), (z - .0005, tip), (z - .0090, tip - .0085)]
    blocks = [_bevelled(ramp, [(0, 1, 2, 5), (5, 2, 3, 4)], -.0021, .0021, .0005, 0)]
    sides, r, y = 12, .0021, tip - .0023
    rings = [(r, z + .001), (r, z - .0060), (r * .72, z - .0070), (0, z - .0073)]
    around = [(np.cos(a), np.sin(a)) for a in np.arange(sides) * 2 * np.pi / sides]
    tris = []
    for (r0, e0), (r1, e1) in zip(rings, rings[1:]):
        for k in range(sides):
            (x0, y0), (x1, y1) = around[k], around[(k + 1) % sides]
            a, b, c, d = (x0 * r0, y + y0 * r0, e0), (x1 * r0, y + y1 * r0, e0), (x1 * r1, y + y1 * r1, e1), (x0 * r1, y + y0 * r1, e1)
            tris.append([a, c, b])
            if r1 > 0:
                tris[-1] = [a, d, c]
                tris.append([a, c, b])
    p = np.array(tris)
    out = p.mean(1) - (0, y, z)
    n = _flat_normals(p)
    flip = np.einsum("ij,ij->i", n[:, 0], out) < 0
    p[flip] = p[flip][:, ::-1]
    # Round like a drop of paint.
    n = p - np.array([0, y, z - .0052])
    n[..., 2] = np.minimum(n[..., 2], 0)
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
    uv = (p[..., :2] - (0, y)) * WHITE[2] + WHITE[:2]
    return blocks + [(p, n, uv)]


def _patch(p, uv):
    """Where a face lies on the sheet, for new faces of the same steel."""
    def size(a):
        return np.abs((a[:, 1, 0] - a[:, 0, 0]) * (a[:, 2, 1] - a[:, 0, 1]) - (a[:, 2, 0] - a[:, 0, 0]) * (a[:, 1, 1] - a[:, 0, 1])).sum()
    return (*uv.mean((0, 1)), np.sqrt(size(uv) / size(p)))


def _join(p, n, uv, blocks):
    return tuple(np.concatenate([a] + [b[k] for b in blocks]) for k, a in enumerate((p, n, uv)))


def notched_plate(half, base, bottom, top, notch, z0, z1, patch, chamfer=.0008):
    """A plate across the barrel with a square notch: two ears and what joins them."""
    ear = [(notch, base), (half, base), (half * .94, top - chamfer), (half * .94 - chamfer, top), (notch, top)]
    return [_block(ear, z0, z1, patch), _block([(-x, y) for x, y in ear], z0, z1, patch),
            _block([(-notch, base), (notch, base), (notch, bottom), (-notch, bottom)], z0, z1, patch)]


def edit(weapon, part, p, n, uv, patch=None):
    """p, n: (triangles, 3, 3), uv: (triangles, 3, 2). Returns them with the sights reworked, and for every triangle the old
    one whose material it has."""
    p, n = p.copy(), n.copy()
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    origin = np.arange(len(p))
    if weapon in ("Rifle", "Lmg") and part == "Body":
        # A new rear plate with two thin ears: the notch is 8.8 mm wide and 8 mm deep instead of 1.5 by 1.5.
        old = _within(p, (0, .0094), (.129, .1366), (.2018, .2057)).all(1) & ~_within(p, (0, .0051), (.129, .1327), (.2054, .2057)).all(1)
        face = old & (n[..., 2].mean(1) < -.9)
        patch, steel = _patch(p[face], uv[face]), np.flatnonzero(face)[0]
        p, n, uv, origin = p[~old], n[~old], uv[~old], origin[~old]
        extra = notched_plate(.0072, .1285, .1316, .1398, .0044, .2019, .2054, patch)
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        # The slider with its two buttons and the leaf under it stay below the notch and inside the width of the plate.
        slider = _within(p, (0, .0150), (.1245, .1360), (.2075, .2228)) & ~_within(p, (0, .00515), (.1295, .1327), (.20, .28))
        leaf = _within(p, (0, .00515), (.1295, .1327), (.20, .28))
        y[slider] = np.where(y[slider] > .1290, .1290 + (y[slider] - .1290) * .36, y[slider])
        x[slider] *= .55
        y[leaf] = .1290 + (y[leaf] - .1290) * .45
        post = _within(p, (0, .00100), (.1265, .1320), (.5830, .5880))
        x[post] *= 1.6
        y[post & (y > .1314)] = .1318
        p, n, uv = _join(p, n, uv, extra)
        origin = np.append(origin, np.full(len(p) - len(origin), steel))
        if weapon == "Lmg":
            p[..., 2] = np.where(p[..., 2] > LMG_FROM, p[..., 2] + LMG_LONGER, p[..., 2])
    elif weapon == "Sawed" and part == "Body":
        steel = np.flatnonzero(_within(p, (0, .02), (.06, .0705), (.30, .60)).any(1))[0]
        p, n, uv = _join(p, n, uv, rear_sight(.1050, .1086) + front_sight(SOCKETS[weapon]["Socket_Front"][1], .5600))
        origin = np.append(origin, np.full(len(p) - len(origin), steel))
    elif weapon == "Shotgun" and part == "Body":
        # The small blade of the model stays where it is, inside the new ramp.
        blade = _within(p, (0, .00145), (.0700, .0720), (.7650, .7765))
        p, n, uv = _join(p, n, uv, rear_sight(.1050, .1086) + front_sight(SOCKETS[weapon]["Socket_Front"][1], .7710))
        origin = np.append(origin, np.full(len(p) - len(origin), np.flatnonzero(blade.any(1))[0]))
    elif weapon == "Carbine" and part == "Body":
        # The hole of the rear sight: 10 mm instead of 6.4, for the same reason as the notches.
        ring = _within(p, (0, .0062), (.1500, .1835), (.0230, .0268))
        across, up = x[ring], y[ring] - SOCKETS[weapon]["Socket_Sight"][1]
        r = np.hypot(across, up)
        grow = np.interp(r, (0, .0032, .0046, .0056, .0200), (0, .0050, .0060, .0068, .0212)) / np.maximum(r, 1e-6)
        x[ring], y[ring] = across * grow, SOCKETS[weapon]["Socket_Sight"][1] + up * grow
    elif weapon == "Pistol" and part == "Slide":
        plate = _within(p, (0, .0049), (.0700, .0736), (.0038, .0079))
        y[plate & (np.abs(x) < .0007)] -= .0007
        x[plate] = _widen(x[plate], ((0, 0), (.0005, .0020), (.0010, .0021), (.0033, .0038), (.0048, .0052)))
    return p, n, uv, origin


# --- submachine gun ---------------------------------------------------------------------------------
# Its sights stood 14 mm above the screwed end cap, so with the sights up the cap filled the picture below the target.
SMG_LIFT, SMG_AXIS = .013, .078


def lift_smg(p, lift=SMG_LIFT):
    """p: vertices of the body (x, y up, z along the barrel). Rear plate, front post and its ears grow by lift, their feet
    stay on the pipe; the rear plate also gets narrower towards the top, and the web between its two halves steps back,
    because faces in one plane flicker. No vertex is added, so the texture still fits."""
    p = np.array(p, float); x, y, z = p.T; up = y - SMG_AXIS
    plate = (abs(z + .058) < .0018) & (abs(x) < .0095) & (up > .0225)
    web = plate & np.any([abs(up - h) < .0001 for h in (.02325, .02365, .03135, .03175)], axis=0)
    grow = np.where(plate & (up > .028), lift, 0.)
    front = (abs(z - .297) < .0075) & (abs(x) < .0095)
    grow = np.where(front, lift * np.clip((up - .025) / .009, 0, 1), grow)
    y = y + grow; narrow = .80 - .26 * np.clip((y - SMG_AXIS - .0235) / (.013 + lift), 0, 1)
    x = np.where(plate & (abs(x) > .0016), np.sign(x) * (.0016 + (abs(x) - .0016) * narrow), x)
    x, z = np.where(web, x * .9, x), np.where(web, -.058 + (z + .058) * .5, z)
    return np.stack([x, y, z], 1)
