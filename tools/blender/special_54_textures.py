"""Paints Câu Điện, Gánh and the Gánh's baskets: python -I tools/blender/special_54_textures.py Cable|Porter|Props
E of the Cable: live wire ends and the branching burns; ID alpha 1 = ends, .5 = burns and meter, 0 = rest. No lettering, no marks."""
import math, os, random, sys
import cv2
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import special_textures as ST  # noqa: E402
from special_textures import Special, S, W, mix, noise, rgb, step  # noqa: E402
from special_boss_textures import Loose  # noqa: E402


def lightning(w, h, px, starts, seed, reach, wrap=0.0, often=.42, thick=.0042):
    """Branching burn (a Lichtenberg figure) on a flat sheet of w x h metres. starts: (x, y, direction in degrees).
    Returns every branch, a soft halo and the thick first branches alone."""
    im, big = (np.zeros((int(h * px), int(w * px)), np.uint8) for _ in range(2)); rng = random.Random(seed)
    def grow(x, y, a, left, thick, depth):
        while left > 0:
            L = rng.uniform(.006, .015); a += rng.gauss(0, 24); x2, y2 = x + L * math.cos(math.radians(a)), y + L * math.sin(math.radians(a))
            for o in ((0, wrap, -wrap) if wrap else (0,)):
                q = (int((x + o) * px), int(y * px)), (int((x2 + o) * px), int(y2 * px)); cv2.line(im, *q, 255, max(1, int(round(thick * px))), cv2.LINE_AA)
                if depth < 2: cv2.line(big, *q, 255, max(1, int(round(thick * px * .62))), cv2.LINE_AA)
            x, y = x2, y2; left -= L; thick *= .975
            if depth < 4 and rng.random() < often: grow(x, y, a + rng.choice((-1, 1)) * rng.uniform(25, 60), left * rng.uniform(.30, .65), thick * .60, depth + 1)
    for x, y, a in starts: grow(x, y, a, reach, thick, 0)
    c, m = im.astype(np.float32) / 255, big.astype(np.float32) / 255; g = cv2.GaussianBlur(c, (0, 0), .008 * px); return c, np.clip(g / max(g.max(), 1e-3) * 1.5, 0, 1), m


def look(img, x, y, px): return cv2.remap(img, (x * px).astype(np.float32), (y * px).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)


def hide(t, body, box, px=1725):
    """A patch of the body's own skin, box-mapped over areas that were cloth. box: x0, y0, x1, y1 as shares of the source atlas."""
    im = np.asarray(Image.open(os.path.join(ST.ZOMBIE, body, f"T_{body}_BC.png")).convert("RGB"), np.float32) / 255; h, w = im.shape[:2]; q = im[int(box[1] * h):int(box[3] * h), int(box[0] * w):int(box[2] * w)]
    q = np.concatenate([q, q[:, ::-1]], 1); q = np.concatenate([q, q[::-1]], 0); o = t.ax * 211; k = px * w / 2048
    return cv2.remap(q, ((t.u * k + o) % (q.shape[1] - 1)).astype(np.float32), ((t.v * k + o) % (q.shape[0] - 1)).astype(np.float32), cv2.INTER_LINEAR)


def pale(t, tone, low, share=.82):
    """Face and neck in one dead, pale tone: only the eye sockets, the lips and the blood stay dark, so the face reads in a dark alley."""
    r, g = t.bc[..., 0], t.bc[..., 1]; l = cv2.GaussianBlur(t.lum, (0, 0), 2 * S / 2048); red = step(1.35, 1.75, r / np.maximum(g, .02)) * step(.08, .16, r); sel = (t.skin > .5) * t.body * step(low - .02, low + .02, t.z) * step(.075, .19, l) * (1 - cv2.GaussianBlur(red, (0, 0), 1.5 * S / 2048))
    d = np.clip(t.lum / np.maximum(cv2.GaussianBlur(t.lum, (0, 0), 14 * S / 2048), .03), .72, 1.25); t.bc = mix(t.bc, np.clip(tone * d[..., None], 0, 1), sel * share); t.lum = t.bc @ np.array([.3, .59, .11], np.float32)


def scorch(t, sel, f, at, under=None, wide=.10):
    """Cloth burnt from the inside out: brown stain, black crust, a hole with whatever lies under it. f: rough field, holes above `at`."""
    t.set(sel * step(at - wide, at - wide * .35, f) * .75, rgb("6b451f"), .12); t.set(sel * step(at - wide * .45, at - .012, f) * .96, rgb("120d0a"), .10, 0, .9)
    if under is not None: hole = sel * step(at, at + .006, f); t.set(hole, under, .32, 0, -1.6); return hole


def cable():
    t = Special("Cable", "Male_Adult_01"); t.pad(); t.parts_id(); WIRE, COPPER, TIP, ROD, HOOK, HAIR, METER, GLASS, TAPE = range(2, 11)
    I = lambda *k: np.isin(t.id, k).astype(np.float32) * ~t.body; pick = t.pick
    grime, mud, rip, burn = t.noise3(101, .22), t.noise3(102, .30), t.noise3(103, .13), t.noise3(104, .17); fine, wear = t.noise(105, 3000, beta=1.2), t.noise(106, 1500, beta=1.6); ax = np.abs(t.x); rough = t.noise(110, 900, beta=1.5) - .5
    shirt = pick(lambda v: v["cloth"] > .5 and v["zmin"] > .80 and v["x"] < .18); sleeve = pick(lambda v: v["cloth"] > .5 and v["zmin"] > 1.1 and v["x"] >= .18); shorts = pick(lambda v: v["cloth"] > .5 and .3 < v["zmin"] < .6); shoes = pick(lambda v: v["cloth"] > .5 and v["zmax"] < .2)
    # the vest: what is left of the shirt between the arm holes and the neck line
    front = t.y < .012; cut = np.interp(t.z, [1.20, 1.27, 1.34, 1.41, 1.60], [.30, .180, .146, .128, .122]); neck = np.where(front, 1.325 + 1.9 * np.maximum(ax - .028, 0) ** 1.05, 1.405 + 1.3 * np.maximum(ax - .035, 0)); edge_ = np.minimum(cut - ax, (neck - t.z) * .6)
    vest = shirt * step(-.0008, .0008, edge_); bare = np.clip(shirt - vest + sleeve, 0, 1); flesh = hide(t, "Male_Adult_01", (.392, .170, .755, .360))
    t.set(bare, flesh * (.80 + .36 * grime)[..., None], .36, 0, .15 * fine); dead = rgb("a8a28a") * (.82 + .26 * grime)[..., None]; t.set(bare * step(1.33, 1.43, t.z) * .72, dead * .96, .36); t.flat = np.maximum(t.flat, bare * .9); t.aoo = np.where(bare > .5, np.maximum(t.aoo, .75), t.aoo)
    # collar bones, breast and shoulder muscles, ribs, softly
    form = np.exp(-((t.z - 1.300 - .12 * np.maximum(ax - .05, 0)) / .012) ** 2) * step(.02, .05, ax) * step(.17, .12, ax) * front + np.exp(-((t.z - 1.452 + .10 * ax) / .008) ** 2) * step(.02, .05, ax) * step(.16, .11, ax) * front; t.set(bare * form * .34, rgb("2f2a23"), .3)
    skin = np.clip((t.skin > .5) * t.body + bare, 0, 1); rib = .5 + .5 * np.sin(np.where(t.ax == 0, t.y, t.x) * 2100); fold = t.noise(108, 420, beta=2.4, stretch=(1, 3)); seat = np.clip(cv2.GaussianBlur(t.lum, (0, 0), 14) / np.maximum(cv2.GaussianBlur(t.lum, (0, 0), 70), .03), .80, 1.15)
    # ribbed cotton that has not been white for years: sweat, soot, rust from the meter
    t.set(vest, mix(rgb("a39c88"), rgb("c9c2ae"), grime) * (.74 + .42 * fold)[..., None] * seat[..., None] * (.90 + .14 * rib)[..., None], .14, 0, .32 * rib + 1.8 * fold)
    t.set(vest * step(.05, .0, edge_ + .05 * rough) * .60, rgb("8f7c4c"), .16); t.set(vest * step(.10, .02, np.abs(ax - .02) + .4 * np.abs(t.z - 1.30)) * step(.4, .7, mud) * .5, rgb("86754a"), .16)
    t.set(vest * step(.030, .002, edge_ + .030 * rough) * .72, rgb("4a3a24"), .12); t.set(vest * step(.012, .010, edge_) * .78, rgb("2e251a"), .16, 0, 1.0); t.set(bare * step(-.010, -.001, edge_) * .55, rgb("2a211a"), .25); t.set(vest * step(.40, .75, mud + .25 * rough) * .62, rgb("4d3d29"), .1); t.set(vest * step(1.10, .94, t.z + .10 * rough) * .55, rgb("3c3124"), .1); t.set(vest * step(.60, .90, .5 * grime + .5 * wear) * .5, rgb("2a2723"), .1)
    drip = vest * front * step(.055, .03, ax + .03 * rough) * step(1.24, 1.40, t.z + .16 * rough) * step(.42, .55, t.noise(111, 700, beta=1.4, stretch=(1, 6))); t.set(drip * .85, rgb("3a0a08"), .45)
    f = burn + .16 * rough + .05 * (fine - .5) + .22 * step(1.02, .93, t.z); hole = scorch(t, vest, f, .665, flesh * .42); t.set(hole * step(.60, .70, rip), rgb("4a0f0b"), .5)
    # faded football shorts, hems burnt off
    sd = np.clip(cv2.GaussianBlur(t.lum, (0, 0), 2) / np.maximum(cv2.GaussianBlur(t.lum, (0, 0), 60), .03), .66, 1.25)[..., None]
    t.set(shorts, mix(rgb("1d2636"), rgb("35445e"), .6 * grime + .4 * wear) * sd * (.88 + .2 * fine)[..., None], .22, 0, .3 * fine); t.set(shorts * step(.006, .004, np.abs(np.abs(t.y) - .013)) * (np.abs(t.N[..., 0]) > .6), rgb("8d8a7e") * (.7 + .5 * grime)[..., None], .2)
    t.set(shorts * step(.36, .75, mud + .2 * rough) * .7, rgb("43362a"), .08); f = burn * .8 + .22 * rough + .34 * step(.60, .50, t.z) + .04 * (fine - .5); scorch(t, shorts, f, .69, rgb("0b0908"), .16)
    det = np.clip(t.detail, .75, 1.2)[..., None]; t.set(shoes, rgb("4b4a45") * det * (.7 + .5 * grime)[..., None], .2); t.set(shoes * step(.030, .024, t.z), rgb("1a1816") * (.8 + .5 * fine)[..., None], .4); t.set(shoes * step(.40, .75, mud + .2 * rough) * .8, rgb("33291b"), .06)
    t.idm[..., 0] = np.where(bare > .5, 1, t.idm[..., 0]); t.idm[..., 1] = np.where(bare > .5, 0, np.where(vest + shorts + shoes > .5, .15, t.idm[..., 1]))
    # burnt black from the hands up, soot on face and chest
    sh, el, wr = (np.array(v, np.float32) for v in t.joints()); P = np.stack([ax, t.y, t.z], -1); d1, d2 = (el - sh) / np.linalg.norm(el - sh), (wr - el) / np.linalg.norm(wr - el); L1, L2 = np.linalg.norm(el - sh), np.linalg.norm(wr - el); a1, a2 = (P - sh) @ d1, (P - el) @ d2
    arm = skin * (ax > .17) * (t.z > .85) * (a1 > 0); along = np.where(a2 > 0, L1 + a2, a1); f = along + .22 * (burn - .5) + .06 * rough; t.set(arm * step(.20, .42, f) * .55, rgb("54301f"), .25); char = arm * step(.33, .56, f); t.set(char * .94, mix(rgb("0f0c0a"), rgb("2b1d16"), wear), .24, 0, .9 * wear)
    t.set(char * step(.66, .72, wear + .1 * rough), rgb("6a1a12"), .55, 0, -.9)                                                                         # raw flesh in the cracks of the crust
    legs = skin * (t.z < .5); t.set(legs * step(.46, .74, mud) * .7, rgb("3f3224"), .1); head = skin * (t.z > 1.46); face = head * (t.y < .0); pale(t, dead, 1.41, .72); t.set(head * step(1.705, 1.765, t.z + .05 * rough + .04 * (burn - .5)) * .75, rgb("1a1410"), .15); t.set(head * step(.56, .74, burn + .12 * rough) * .45, rgb("2b2019"), .15)
    chest = bare * (ax < .19); t.set(chest * step(.50, .70, burn + .1 * rough) * .65, rgb("1e1612"), .2)
    ring = np.maximum(skin, vest) * step(.122, .088, np.hypot(t.x, t.y - .012) + .02 * rough) * step(1.355, 1.385, t.z) * step(1.512, 1.478, t.z + .02 * rough); t.set(ring * .90, rgb("1b1410"), .16)                 # scorched by the hot coil: it also hides where the neck runs into the chest
    # the burn itself: along both arms (angle round the arm across, length along), over chest, back, one cheek and the shins
    px = 1100; circ = .27; flat_ = step(.55, .75, np.abs(t.N[..., 1])); maps = []
    def lay(sel, seed, starts, reach, w, h, X, Y, live, **k): c, g, m = lightning(w, h, px, starts, seed, reach, **k); maps.append((look(c, X, Y, px) * sel, look(g, X, Y, px) * sel, look(m, X, Y, px) * sel * live))
    for side, seed in ((1, 5), (-1, 6)):
        q = np.where((a2 > 0)[..., None], P - el - a2[..., None] * d2, P - sh - a1[..., None] * d1); e1 = np.cross(d1, [0, 0, 1]); e1 /= np.linalg.norm(e1); e2 = np.cross(d1, e1); th = (np.arctan2(q @ e2, q @ e1) / (2 * np.pi) + .5) * circ
        lay(arm * (np.sign(t.x) == side), seed, [(circ * k, .70, -90 + j) for k, j in ((.20, -6), (.72, 5))], .66, circ, .80, th, .02 + along, .30 + .70 * step(.12, .48, along), wrap=circ, often=.27, thick=.0036)
    torso = np.clip(chest + skin * (t.z > 1.36) * (t.z < 1.60) * (ax < .2), 0, 1) * flat_; back = t.N[..., 1] > 0
    lay(torso * ~back, 7, [(.03, .17, 25), (.37, .16, 155)], .26, .40, .45, t.x + .20, 1.62 - t.z, .55, often=.34); lay(torso * back, 8, [(.03, .16, 30), (.37, .16, 150)], .34, .40, .45, t.x + .20, 1.62 - t.z, .55, often=.34)
    lay(face * (np.abs(t.N[..., 0]) < .92), 12, [(.172, .325, -100)], .27, .22, .36, t.x + .11, 1.80 - t.z, .75, often=.36, thick=.0034)
    for s in (1, -1): lx, ly = t.x - s * .118, t.y - .035; lay(legs * (np.sign(t.x) == s) * (t.z > .09), 10 + s, [(.10, .40, -90), (.24, .02, 85)], .30, .34, .42, (np.arctan2(lx, -ly) / (2 * np.pi) + .5) * .34, .49 - t.z, .45, wrap=.34, often=.30, thick=.0034)
    keep = (t.alpha > .5) * 1.0; core, halo, main = (np.clip(sum(m[i] for m in maps), 0, 1) * keep for i in range(3))
    t.set(halo * .55, rgb("74332a"), .3); t.set(np.clip(core * 1.2, 0, 1), rgb("260c08"), .35, 0, -1.2); t.set(main * .85, rgb("9fd4ee"), .5); t.e = np.clip(rgb("58c8ff") * (main * .95)[..., None] + rgb("1b62d8") * (core * .22 + halo * main.clip(0, 1) * .3 + halo * .10)[..., None], 0, 1)
    eye = pick(lambda v: v["zmin"] > 1.62 and v["zmax"] - v["zmin"] < .045 and v["col"][0] > .35); t.e = np.maximum(t.e, rgb("9adfff") * (eye * step(.45, .75, t.lum) * .55)[..., None]); print("eyes", float(eye.sum()))
    hair = t.body * (t.cloth < .5) * (t.skin < .5) * (t.z > 1.5) * (t.lum < .2); t.sm = np.where(hair > .5, np.minimum(t.sm, .14), t.sm)
    # parts
    k = np.floor(((t.seed * 3) % 3)).astype(int); col = np.stack([rgb("17181a"), rgb("97211b"), rgb("c4951f")])[k]; w = I(WIRE); t.set(w, col * (.66 + .42 * grime + .18 * fine)[..., None], .50, 0, .2 * fine); t.set(w * step(.42, .80, mud) * .6, rgb("332a1f"), .15); f = burn + .14 * rough; melt = w * step(.60, .66, f); t.set(melt, rgb("0c0a09"), .25, 0, -.6); t.set(melt * step(.76, .78, f), rgb("b4683a"), .6, .9)
    t.set(I(COPPER), mix(rgb("a85a2a"), rgb("ee9a58"), fine), .72, .95); t.set(I(COPPER) * step(.62, .8, wear) * .6, rgb("3a2216"), .3, .3); warm = I(TIP) * (t.seed < .5); tip = I(TIP) * (t.seed >= .5); t.set(warm, mix(rgb("c87a48"), rgb("f6c79a"), fine), .7, .9); t.e = mix(t.e, rgb("58c8ff") * .55, warm); t.set(tip, rgb("f2fbff"), .6); t.e = mix(t.e, rgb("d9f7ff"), tip)
    r = I(ROD); g = t.noise(109, 900, beta=1.2, stretch=(1, 9)); t.set(r, mix(rgb("7a6334"), rgb("b2985a"), g) * (.7 + .4 * grime)[..., None], .35, 0, .5 * g); t.set(r * step(.012, .008, np.abs((t.z / .19) % 1 - .5) * .19), rgb("4d3b1c"), .3, 0, .8); t.set(r * step(1.66, 1.86, t.z + .1 * rough) * .92, rgb("14100c"), .15)
    t.set(I(HOOK), mix(rgb("9c5426"), rgb("e39a58"), fine), .65, .95); t.set(I(HOOK) * step(.55, .8, wear) * .6, rgb("2f6b58"), .2, .1); t.e = np.maximum(t.e, rgb("58c8ff") * (I(HOOK) * step(.66, .74, wear + .2 * rough) * .5)[..., None]); t.set(I(TAPE), rgb("1a1b1d") * (.8 + .5 * fine)[..., None], .5)
    h = I(HAIR); t.set(h, rgb("16110f") * (.7 + .9 * fine)[..., None], .22); t.set(h * step(.60, .80, wear) * .6, rgb("4a3222"), .15)
    m = I(METER); t.set(m, mix(rgb("5d615c"), rgb("7f837b"), grime) * (.82 + .28 * fine)[..., None], .4); t.set(m * step(.45, .80, mud + .25 * rough) * .7, rgb("4a3420"), .12); t.set(m * step(.58, .64, burn + .2 * rough) * .95, rgb("14110f"), .15)
    lab = m * (np.abs(t.seed - .5) < .05); t.set(lab, rgb("b9b5a2") * (.7 + .3 * grime)[..., None], .3); bars = lab * (np.sin(t.x * 2600) > .1) * (np.abs(t.z - np.median(t.z[lab > 0]) if (lab > 0).any() else 0) < .006); t.set(bars, rgb("1b1b1b"), .3)
    gl = I(GLASS)
    if (gl > 0).any():
        cx, cz = float(np.median(t.x[gl > 0])), float(np.median(t.z[gl > 0])); X, Z = t.x - cx, t.z - cz; rr = np.hypot(X, Z); t.set(gl, mix(rgb("59645e"), rgb("a3ada2"), step(.050, .012, rr)) * (.7 + .3 * grime)[..., None], .92); t.set(gl * (np.abs(X) < .032) * (np.abs(Z - .013) < .010), rgb("0b0d0e"), .8)
        for q in range(5): t.set(gl * (np.abs(X + .025 - q * .0125) < .0042) * (np.abs(Z - .013) < .0072) * (np.abs(np.abs(X + .025 - q * .0125) - .0028) < .0011 + .002 * (np.abs(np.abs(Z - .013) - .0060) < .0012)), rgb("f0e8d2") if q < 4 else rgb("e8412c"), .7)
        disc = gl * (np.abs(Z + .016) < .0042) * (np.abs(X) < .034); t.set(disc, rgb("c9cdcb"), .7, .6); t.set(disc * (np.abs(X - .012) < .006), rgb("c4201c"), .5); t.e = np.maximum(t.e, rgb("58c8ff") * (gl * step(.036, .050, rr) * .42)[..., None])
        rng = np.random.default_rng(4)
        for a in np.cumsum(rng.uniform(.8, 1.7, 5)): t.set(.6 * gl * (X * np.cos(a) + Z * np.sin(a) > 0) * step(.0007, .0002, np.abs(-(X - .012) * np.sin(a) + (Z + .012) * np.cos(a) + .002 * np.sin(rr * 300))), rgb("dfe8e4"), .4)
    t.crack = np.where(tip > .5, 1.0, np.where((t.e.max(2) > .12) | (gl > .5), .5, 0)).astype(np.float32); t.save(); print("vest", vest.sum(), "bare", bare.sum(), "main", (main > .3).sum())


def plaid(a, b, cell=.030):
    """Black and white checked cloth of the Mekong delta."""
    p, q = (np.floor(v / cell) % 2 for v in (a, b)); return .5 * p + .5 * q


def print_(t, sel, cell, k):
    """Small faded flowers of a cheap printed cloth: scattered, turned, some washed out."""
    u, v = np.where(t.ax == 0, t.y, t.x) / cell + k, t.z / cell + k * 1.7; v = v + .5 * (np.floor(u) % 2); iu, iv = np.floor(u), np.floor(v); h = lambda a, b, c: np.abs(np.sin(iu * a + iv * b + c) * 43758.5) % 1
    dx, dy = u % 1 - .5 - .34 * (h(12.9, 78.2, 1) - .5), v % 1 - .5 - .34 * (h(39.3, 11.1, 2) - .5); r = np.hypot(dx, dy); an = np.arctan2(dy, dx) + 6.28 * h(7.1, 3.3, 3); size = .13 + .06 * h(5.7, 9.1, 4); on = sel * (h(17.3, 23.9, 5) < .80) * (.35 + .65 * h(3.9, 31.7, 6))
    leaf = step(.030, .015, np.abs(np.sin(an + .6)) * r) * step(size * 1.75, size * 1.55, r) * (np.cos(an + .6) > 0); t.set(on * leaf * .55, rgb("56654a"), .22); t.set(on * step(0, .025, size * (.50 + .50 * np.abs(np.cos(2.5 * an)) ** .55) - r) * .55, rgb("cdb39c"), .22); t.set(on * step(.05, .03, r) * .8, rgb("a9812f"), .22)


def porter():
    t = Special("Porter", "Female_Adult_05"); t.pad(); t.parts_id(); HAT, HATIN, STRAP, SCARF, FLAP, BUTTON, CLOG, THONG = range(2, 10); I = lambda *k: np.isin(t.id, k).astype(np.float32) * ~t.body; pick = t.pick
    grime, mud, rip = t.noise3(121, .22), t.noise3(122, .30), t.noise3(123, .15); fine, wear = t.noise(124, 3000, beta=1.2), t.noise(125, 1500, beta=1.6); ax = np.abs(t.x); rough = t.noise(129, 900, beta=1.5) - .5
    pants = pick(lambda v: v["cloth"] > .5 and v["zmin"] < .2 and v["zmax"] > .8); shoes = pick(lambda v: v["cloth"] > .5 and v["zmax"] < .2); blouse = pick(lambda v: v["cloth"] > .5 and v["zmin"] > .85)
    sm_ = cv2.GaussianBlur(t.lum, (0, 0), 7); det = np.clip((sm_ / np.maximum(cv2.GaussianBlur(t.lum, (0, 0), 70), .03)) ** .8, .66, 1.2)[..., None]; fold = t.noise(126, 380, beta=2.5, stretch=(1, 3)); weave = .5 + .25 * np.sin(np.where(t.ax == 0, t.y, t.x) * 6200) + .25 * np.sin(t.z * 6200)
    # the southern "áo bà ba": plum cotton with a small print, washed thin, worn for a week too long
    cloth = mix(rgb("3f2630"), rgb("6b424e"), grime) * (.70 + .46 * fold)[..., None] * (.93 + .10 * weave)[..., None]; bl = blouse; f = I(FLAP); out_ = f * (t.seed < .4)
    t.set(bl, cloth * det, .20, 0, 1.4 * fold + .15 * weave); t.flat = np.maximum(t.flat, bl * .45); t.set(f, cloth, .20, 0, 1.6 * fold + .15 * weave); both = np.clip(bl + out_, 0, 1); front = t.y < 0; print_(t, both, .048, 0); print_(t, both, .036, 5.3); t.set(f * (t.seed > .4), rgb("2a1521"), .12)
    t.set(both * front * step(.0024, .0012, np.abs(t.x - .020)) * (t.z < 1.43), rgb("25111b"), .15, 0, -1.4)                                          # the front edge
    px, pz = np.abs(ax - .092), t.z - .905; pocket = np.maximum((np.abs(px - .052) < .0018) * (np.abs(pz) < .058), (np.abs(np.abs(pz) - .058) < .0018) * (px < .053)); t.set(out_ * front * pocket, rgb("25111b"), .15, 0, -1.0); t.set(out_ * front * (px < .052) * step(.012, .010, np.abs(pz - .050)) * .4, rgb("25111b"), .15, 0, .5)   # two low pockets
    hem = np.maximum(out_ * step(.813, .808, t.z), bl * step(.556, .560, ax)); t.set(hem * .55, rgb("2f1825"), .15, 0, .8)
    ls = cv2.GaussianBlur(t.lum, (0, 0), 3); pd = np.clip((ls / np.maximum(cv2.GaussianBlur(t.lum, (0, 0), 60), .03)) ** .7, .6, 1.4)[..., None]; t.set(pants, mix(rgb("0c0c0e"), rgb("1d1c1f"), .5 * fold + .5 * wear) * pd, .30, 0, 1.6 * fold); t.flat = np.maximum(t.flat, pants * .6)
    t.set(pants * step(.56, .10, t.z + .20 * rough) * step(.24, .62, mud + .2 * rough) * .88, rgb("4c3d2a"), .06); t.set(pants * step(.20, .07, t.z + .10 * rough) * .7, rgb("5a4931"), .05)
    # street dirt: hem and cuffs first, sweat where the pole lies and down the back, old blood in front
    t.set(both * step(.34, .74, mud + .22 * rough) * .50, rgb("332619"), .08); t.set(out_ * step(.90, .80, t.z + .10 * rough) * .7, rgb("463722"), .06); t.set(bl * step(.40, .56, ax + .10 * rough) * step(.30, .70, mud) * .7, rgb("463722"), .08)
    sweat = bl * np.maximum(step(.085, .02, np.abs(t.x + .122) + .10 * rough) * step(1.34, 1.40, t.z), (t.y > .05) * step(.10, .02, ax + .12 * rough) * (t.z > 1.12)); t.set(sweat * .50, rgb("23111b"), .42)
    drip = bl * front * step(.085, .04, ax + .05 * rough) * step(1.20, 1.38, t.z + .22 * rough) * step(.38, .52, t.noise(130, 700, beta=1.4, stretch=(1, 6))); t.set(drip * .9, rgb("2c0607"), .5); t.set(both * step(.650, .675, rip + .10 * rough) * (t.z > .95) * .9, rgb("30070a"), .5); t.set(both * step(.60, .655, rip + .10 * rough) * (t.z > .95) * .5, rgb("2a0f14"), .3)
    # the blood of the source texture covers half the face and is as glossy as lacquer: nose, cheeks and forehead go back to skin, the mouth and chin stay bloody
    dead = rgb("9d9780") * (.80 + .30 * grime)[..., None]; wet = (t.skin > .5) * t.body * (t.z > 1.55) * step(.50, .60, cv2.GaussianBlur(t.sm, (0, 0), 1.2 * S / 2048)); wet = cv2.dilate(wet.astype(np.float32), np.ones((3, 3), np.uint8)); low = ((t.skin > .5) * t.body * (t.y < -.015) * step(1.12, .78, (np.abs(t.x + .005) / .027) ** 2 + ((t.z - 1.597) / .027) ** 2 + 1.7 * rough + .35 * (fine - .5)) * step(1.630, 1.621, t.z + .022 * rough)).astype(np.float32); n_, lab_, st_, _ = cv2.connectedComponentsWithStats((low > .5).astype(np.uint8), connectivity=8); low = low * (cv2.dilate((lab_ == 1 + int(np.argmax(st_[1:, 4]))).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0) if n_ > 1 else low; up = np.clip(wet - low, 0, 1)
    pale(t, dead, 1.44, .70); ok = ((t.skin > .5) * t.body * (t.z > 1.52) * (cv2.dilate(wet.astype(np.float32), np.ones((9, 9), np.uint8)) < .1) * (t.lum > .22)).astype(np.float32); sg = 30 * S / 2048                             # the tone comes from the skin around the patch, so no edge shows
    fill = cv2.GaussianBlur((t.bc * ok[..., None]).astype(np.float32), (0, 0), sg) / np.maximum(cv2.GaussianBlur(ok, (0, 0), sg), 1e-4)[..., None]; up = cv2.GaussianBlur(np.clip(cv2.dilate(up.astype(np.float32), np.ones((3, 3), np.uint8)) - low, 0, 1).astype(np.float32), (0, 0), 1.6 * S / 2048); t.set(np.clip(up * 1.1, 0, 1) * .96, fill * (.98 + .12 * fine + .10 * wear)[..., None], .36); t.set(low * .93, mix(rgb("22080a"), rgb("561611"), .5 * wear + .5 * fine), .42)
    sock = step(1.55, .45, ((ax - .034) / .0225) ** 2 + ((t.z - 1.668) / .0165) ** 2) * (t.y < -.02); t.set(np.clip(cv2.GaussianBlur(up.astype(np.float32), (0, 0), 2.5 * S / 2048) * 6, 0, 1) * sock * .97, rgb("1f1519"), .30)
    for x0, z1, w in ((-.0125, 1.566, .0030), (.0035, 1.534, .0042), (.0150, 1.578, .0026)):                                                         # it runs down the chin, never along the cheeks: no clown's grin
        run = (t.skin > .5) * t.body * (t.y < -.015) * step(w, w * .45, np.abs(t.x - x0 - .0022 * np.sin(t.z * 210 + x0 * 900) - .010 * rough)) * step(z1 - .003, z1 + .012, t.z + .030 * rough) * step(1.616, 1.606, t.z); t.set(run * .88, rgb("4a0f0b"), .50)
    # bare feet in wooden clogs
    skin = (t.skin > .5) & (t.z > .9) & (t.z < 1.1); tone = np.median(t.bc[skin], 0); t.set(shoes, tone * (.58 + .4 * grime)[..., None], .3); t.flat = np.maximum(t.flat, shoes * .8); toes = shoes * (t.y < -.095) * (np.abs(((ax - .145) * 66 + .5) % 1 - .5) < .11); t.set(toes, rgb("1d1510"), .1, 0, -1.8); t.set(shoes * step(.30, .70, mud + .2 * rough) * .75, rgb("44351f"), .07)
    t.idm[..., 0] = np.where(shoes > .5, 1, t.idm[..., 0]); t.idm[..., 1] = np.where(shoes > .5, 0, np.where(bl + pants > .5, .12, t.idm[..., 1])); hand = (t.skin > .5) * t.body * (t.z < 1.2) * (t.z > .85); t.set(hand * step(.35, .72, mud + .2 * rough) * .7, rgb("3f301f"), .12)
    w = I(CLOG); g = t.noise(131, 900, beta=1.2, stretch=(9, 1)); t.set(w, mix(rgb("553a24"), rgb("8c6a42"), g) * (.75 + .35 * grime)[..., None], .35, 0, .8 * g); t.set(w * step(.012, .004, t.z) * .7, rgb("2c1f14"), .1); t.set(w * step(.40, .75, mud + .2 * rough) * .7, rgb("3f301f"), .07); t.set(I(THONG), rgb("7a1714") * (.75 + .4 * fine)[..., None], .6); t.set(I(THONG) * step(.5, .8, mud) * .6, rgb("3f301f"), .1)
    # palm leaves sewn on hoops
    hat = I(HAT, HATIN); hx, hy = t.x - 0, t.y - float(np.median(t.y[hat > 0])); an = np.arctan2(hx, -hy); rr = np.hypot(hx, hy); leaf = np.abs((an / (2 * np.pi) * 34) % 1 - .5) * 2; tn = (np.sin(np.floor(an / (2 * np.pi) * 34) * 7.7) * .5 + .5)
    t.set(hat, mix(rgb("9a804a"), rgb("cdb478"), .55 * grime + .45 * tn) * (.90 + .16 * fine)[..., None], .28, 0, .5 * fine); t.set(hat * step(.86, .97, leaf) * .7, rgb("5f4826"), .2, 0, -1.0); hoop = step(.0018, .0008, np.abs((rr / .0148) % 1 - .5) * .0148); t.set(hat * hoop * .55, rgb("6f562a"), .25, 0, .5)
    t.set(hat * step(.42, .78, mud + .25 * rough) * .7, rgb("463a24"), .1); t.set(hat * step(.215, .236, rr + .02 * rough) * .6, rgb("3f2d15"), .2); t.set(I(HATIN) * .45, rgb("4a3a20"), .1); f = rip + .16 * rough; b_ = I(HAT) * (t.y < .10); t.set(b_ * step(.655, .69, f) * .92, rgb("3a0808"), .4); t.set(b_ * step(.60, .66, f) * .4, rgb("4a1a10"), .3)
    t.set(I(STRAP), mix(rgb("8d8173"), rgb("b5a898"), fine), .15, 0, .5 * fine); t.set(I(STRAP) * step(.4, .75, mud) * .6, rgb("463722"), .1)
    # checked scarf of the delta
    sc = I(SCARF); q = plaid(np.arctan2(t.x, -(t.y - .045)) * .11, np.where(t.z > 1.40, np.hypot(t.x, t.y - .045) + t.z, t.z), .021); tail = sc * (t.seed > .3); q = np.where(tail > .5, plaid(t.x + .3, t.z, .017), q); t.set(sc, mix(rgb("b9b2a0"), rgb("17161a"), q) * (.66 + .42 * grime)[..., None] * (.92 + .14 * fine)[..., None], .12, 0, .7 * fine); t.set(sc * step(.40, .78, mud + .2 * rough) * .6, rgb("463722"), .1); t.set(sc * step(.62, .67, rip + .14 * rough) * .92, rgb("30070a"), .4)
    hair = t.body * (t.cloth < .5) * (t.skin < .5) * (t.z > 1.5) * (t.lum < .2); t.sm = np.where(hair > .5, np.minimum(t.sm, .16), t.sm)
    t.set(I(BUTTON), rgb("b9a48f"), .5); t.save()


def props():
    t = Loose("Props"); BAMBOO, NODE, LASH, WEAVE, INSIDE, HOOP, ROPE, LEAF, STALK, CABB, TOMATO, GOURD, BANANA, EGGP, STOOL, CORN, HUSK = range(1, 18); I = lambda *k: np.isin(t.id, k).astype(np.float32); s = t.seed
    grime, mud, rot = t.noise3(141, .30), t.noise3(142, .42), t.noise3(143, .10); fine, wear = t.noise(144, 2400, beta=1.2), t.noise(145, 1200, beta=1.6); an, rr = np.arctan2(t.x, -t.y), np.hypot(t.x, t.y)
    b = I(BAMBOO); g = noise(1024, 146, beta=1.1, stretch=(1, 30)); g = cv2.remap(g, ((t.x + t.z) * 9000 % 1023).astype(np.float32), (t.y * 700 % 1023).astype(np.float32), cv2.INTER_LINEAR); t.set(b, mix(rgb("8a6a34"), rgb("c9a45c"), g) * (.78 + .35 * grime)[..., None], .50, 0, .7 * g); t.set(b * step(.32, .06, np.abs(t.y)) * .6, rgb("6b431f"), .72); t.set(b * step(.60, .85, mud) * .5, rgb("3f301c"), .15); t.set(I(NODE), rgb("7d5c2a") * (.8 + .4 * fine)[..., None], .4)
    la = I(LASH); t.set(la, mix(rgb("6f675a"), rgb("978b78"), grime) * (.7 + .5 * t.noise(147, 2600, beta=1, stretch=(1, 5)))[..., None], .12, 0, .8 * fine); t.set(la * (np.abs((t.y / .021) % 1 - .5) < .14) * .7, rgb("6b1f1c"), .1); t.set(la * step(.4, .8, mud) * .7, rgb("3b2a1b"), .1)
    # flat strips of bamboo, over one and under one
    U, Vv = an * .235, t.z; flat = (np.abs(t.N[..., 2]) > .8); U = np.where(flat, t.x, U); Vv = np.where(flat, t.y, Vv); c = .0155; iu, iv = np.floor(U / c), np.floor(Vv / c); fu, fv = np.abs(U / c % 1 - .5) * 2, np.abs(Vv / c % 1 - .5) * 2; over = (iu + iv) % 2; bulge = np.where(over > .5, 1 - fu ** 4 * .8 - .35 * fv ** 2, 1 - fv ** 4 * .8 - .35 * fu ** 2); gap = np.where(over > .5, step(.86, .98, fu), step(.86, .98, fv)); tone = np.where(over > .5, np.sin(iu * 5.3), np.sin(iv * 3.9)) * .5 + .5
    w = I(WEAVE, INSIDE); t.set(w, mix(rgb("8d6a38"), rgb("c79e5a"), .6 * tone + .4 * grime) * (.62 + .42 * bulge)[..., None], .30, 0, 2.6 * bulge); t.set(w * gap * .85, rgb("2c1d0d"), .1, 0, -1.0); t.set(I(INSIDE) * .5, rgb("38260f"), .1); t.set(w * step(.55, .85, mud) * .55, rgb("463620"), .1); t.set(I(WEAVE) * step(-.79, -.85, t.z) * .5, rgb("40331f"), .08)
    h = I(HOOP); t.set(h, mix(rgb("80602e"), rgb("bd9550"), t.noise(148, 900, beta=1.4)) * (.8 + .3 * fine)[..., None], .4); t.set(h * step(.0045, .003, np.abs((an * .27 / .030) % 1 - .5) * .030), rgb("4a3216"), .3, 0, 1.0); tw = .5 + .5 * np.sin((t.z + rr + t.x) * 700); t.set(I(ROPE), mix(rgb("6b4c22"), rgb("b38d4c"), tw), .25, 0, .9 * tw)
    # vegetables, two days old
    lf = I(LEAF); lc = mix(rgb("2f6a22"), rgb("67a03a"), .5 * s + .5 * fine); lc = mix(lc, rgb("a8a03c"), step(.70, .95, s)); t.set(lf, lc * (.75 + .4 * grime)[..., None], .42, 0, .3 * fine); t.set(lf * step(.60, .75, wear) * .7, rgb("6d5a24"), .2); t.set(I(STALK), mix(rgb("7fae58"), rgb("b7cf8a"), fine), .45)
    k = I(CABB); vein = np.abs(np.sin(an * 5 + 3 * grime + rr * 20)); t.set(k, mix(rgb("6f9c48"), rgb("c4d69a"), .55 * vein + .45 * grime), .45, 0, 1.6 * vein); t.set(k * step(.10, .02, vein), rgb("dfe8c4"), .45, 0, .8); t.set(k * step(.60, .72, rot) * .8, rgb("5a4a22"), .3)
    m = I(TOMATO); t.set(m, mix(rgb("a81a10"), rgb("de3a1c"), grime), .82); t.set(m * step(.62, .72, rot) * .8, rgb("3c0d08"), .4)
    gd = I(GOURD); t.set(gd, mix(rgb("6f9e4a"), rgb("bcd283"), .6 * t.noise(149, 1600, beta=1.4) + .4 * grime), .62); t.set(gd * step(.60, .75, rot) * .7, rgb("5b4d22"), .3)
    ba = I(BANANA); t.set(ba, mix(rgb("d2a51e"), rgb("f0cf48"), grime), .45); t.set(ba * step(.50, .64, .5 * rot + .5 * wear) * .85, rgb("3b2410"), .35); t.set(ba * (s > .955), rgb("4b3a18"), .2)
    eg = I(EGGP); t.set(eg, mix(rgb("2c1238"), rgb("5a2468"), grime), .88); t.set(eg * step(.58, .7, rot) * .6, rgb("241208"), .4)
    co = I(CORN); a, bb = an * 3.2, (t.z + t.x + t.y) * 150; ker = np.abs(np.sin(a * 3)) * np.abs(np.sin(bb)); t.set(co, mix(rgb("a87914"), rgb("f0c945"), ker), .6, 0, 1.6 * ker); t.set(I(HUSK), mix(rgb("76903a"), rgb("b9c47a"), fine), .3)
    st = I(STOOL); t.set(st, mix(rgb("a3130f"), rgb("cc241c"), grime) * (.9 + .15 * fine)[..., None], .55); sc = np.clip(t.noise(150, 1300, beta=.9, stretch=(9, 1)) - .74, 0, 1) / .26; t.set(st * sc * .6, rgb("e59a8c"), .35, 0, -.4); t.set(st * step(.58, .85, mud) * .6, rgb("4a3826"), .1)
    folder = os.path.join(ST.OUT, "Special_Porter"); os.makedirs(folder, exist_ok=True); t.store("Special_Porter", "Special_Porter_Props"); os.remove(os.path.join(folder, "T_Special_Porter_Props_E.png"))


if __name__ == "__main__":
    globals()[sys.argv[1].lower()]()
