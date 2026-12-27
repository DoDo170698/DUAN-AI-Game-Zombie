"""Paints the 2K atlases of the special zombies: python -I tools/blender/special_textures.py Helmet|Speaker|Mannequin
Starts from the zombie textures already in the game (BC, N, MOS, ID) squeezed into the left 3/4, repaints clothes by position
and draws the parts in the right 1/4. BC sRGB with cutout alpha, N OpenGL, MOS = metal, AO, 0, smoothness, ID as the zombie shader
reads it, E = emission colour (sRGB). No logos, no real text."""
import os, sys
import cv2
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from env_textures import mix, noise, normal, rgb, step, text
from pickup_textures import Item, art, box, cross, ROOT  # noqa: F401

WORK = os.path.join(ROOT, ".tmp", "asset-work", "special", "_bake")
OUT = os.path.join(ROOT, ".tmp", "asset-work", "special")
ZOMBIE = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Characters", "Zombies")
text_ = lambda q, b, s: text(q, b, s, "bold", 255, fit=1)
S = 2048; W = S * 3 // 4
BODY = 1
PAINT, PEEL, TRIM, FOAM, VISOR, STRAP, METAL, HOOD, REFLECT = range(2, 11)
CAB, CORNER, LED, CONE, SURROUND, CAP, TUBE, WHEEL, WEB, CABLE, GRILLE, MIC, PANEL, DARK, DEADLED, SCREEN = range(2, 18)


class Special(Item):
    def __init__(self, name, body):
        g = lambda k: np.load(os.path.join(WORK, f"{name}_{k}.npy")).astype(np.float32)
        raw = g("ID"); self.id = np.round(raw[..., 0] * 20).astype(int); self.on = self.id > 0; self.seed = raw[..., 1]
        self.P, self.N = g("P0"), g("N0"); self.ao = g("AO")[..., 0]; self.name = name
        x, y, z = (self.P[..., i] for i in range(3)); self.x, self.y, self.z = x, y, z
        n = np.abs(self.N); self.ax = n.argmax(2); sg = np.sign(np.take_along_axis(self.N, self.ax[..., None], 2)[..., 0]); self.sg = sg
        self.u = np.where(self.ax == 0, y * sg, np.where(self.ax == 1, -x * sg, x)); self.v = np.where(self.ax == 2, y * sg, z)
        d = os.path.join(ZOMBIE, body)
        def tex(k):
            im = Image.open(os.path.join(d, f"T_{body}_{k}.png")); a = np.zeros((S, S, len(im.getbands())), np.float32)
            a[:, :W] = np.asarray(im.resize((W, S), Image.LANCZOS), np.float32) / 255; return a
        bc = tex("BC"); mos = tex("MOS"); self.idm = tex("ID"); self.n0 = tex("N")[..., :3]; self.n0[:, W:] = (.5, .5, 1)
        self.body = np.zeros((S, S), bool); self.body[:, :W] = True
        self.bc = bc[..., :3]; self.alpha = bc[..., 3].copy(); self.alpha[:, W:] = 1
        self.me, self.aoo, self.sm = mos[..., 0], mos[..., 1], mos[..., 3]; self.h = np.zeros((S, S), np.float32); self.e = np.zeros((S, S, 3), np.float32)
        self.crack = None; self.flat = np.zeros((S, S), np.float32)                     # how much of the source normal map to remove
        lum = self.bc @ np.array([.3, .59, .11], np.float32); self.lum = lum
        self.detail = np.clip(lum / np.maximum(cv2.GaussianBlur(lum, (0, 0), 22), .03), .45, 1.7)
        self.cloth = (self.idm[..., 1] > .5) & self.body; self.skin = (self.idm[..., 0] > .5) & self.body
        # islands of the body layout, to tell garments apart
        num, self.isl = cv2.connectedComponents((self.on & self.body).astype(np.uint8), connectivity=4)
        self.info = {}
        for i in range(1, num):
            s = self.isl == i; c = int(s.sum())
            if c > 300:
                self.info[i] = dict(n=c, x=float(np.abs(x[s]).mean()), zmin=float(z[s].min()), zmax=float(z[s].max()), y=float(y[s].mean()), cloth=float(self.cloth[s].mean()), skin=float(self.skin[s].mean()), col=self.bc[s].mean(0))

    def pick(self, f):
        """Islands for which f(info) holds, grown over the padding around them."""
        m = np.isin(self.isl, [i for i, v in self.info.items() if f(v)]).astype(np.uint8); rest = ((self.isl > 0) & (m == 0)).astype(np.uint8)
        near = cv2.distanceTransform(1 - m, cv2.DIST_L2, 5) < np.minimum(24, cv2.distanceTransform(1 - rest, cv2.DIST_L2, 5) + .5) if rest.any() else m > 0
        return (near & self.body).astype(np.float32)

    def pad(self):
        """Positions carried into the padding so painted patterns do not stop at the island border."""
        for k in ("P", "N"):
            setattr(self, k, self.dilate(getattr(self, k), self.on))
        x, y, z = (self.P[..., i] for i in range(3)); self.x, self.y, self.z = x, y, z
        n = np.abs(self.N); self.ax = n.argmax(2); sg = np.sign(np.take_along_axis(self.N, self.ax[..., None], 2)[..., 0]); self.sg = sg
        self.u = np.where(self.ax == 0, y * sg, np.where(self.ax == 1, -x * sg, x)); self.v = np.where(self.ax == 2, y * sg, z)

    def noise(self, seed, px, **k):
        t = noise(1024, seed, **k); o = self.ax * 337
        return cv2.remap(t, ((self.u * px + o) % 1023).astype(np.float32), ((self.v * px + o) % 1023).astype(np.float32), cv2.INTER_LINEAR)

    def noise3(self, seed, cell):
        """Solid noise, `cell` metres per feature: blotches run over edges and seams without a break."""
        n = 64; rng = np.random.default_rng(seed); f = np.fft.fftn(rng.standard_normal((n, n, n)))
        k = np.fft.fftfreq(n) * n; r = np.sqrt(k[:, None, None] ** 2 + k[None, :, None] ** 2 + k[None, None, :] ** 2); r[0, 0, 0] = 1
        amp = r ** -2.1; amp[r < 3] = 0; v = np.fft.ifftn(f * amp).real.astype(np.float32); a, b = np.percentile(v, [.5, 99.5]); v = np.clip((v - a) / (b - a), 0, 1)
        q = np.stack([self.x, self.y, self.z]) / cell * (n / 64) * 12.0; i = np.floor(q).astype(int); t = q - i; t = t * t * (3 - 2 * t); out = 0
        for c in range(8):
            o = [(c >> d) & 1 for d in range(3)]; w = 1
            for d in range(3): w = w * (t[d] if o[d] else 1 - t[d])
            out = out + w * v[tuple((i[d] + o[d]) % n for d in range(3))]
        return out.astype(np.float32)

    def joints(self):
        import json
        j = json.load(open(os.path.join(WORK, self.name + "_joints.json"))); return j["sh"], j["el"], j["wr"]

    def parts_id(self):
        """Parts take little blood and no per-zombie tint."""
        q = ~self.body; self.idm[q] = 0; self.idm[..., 2][q] = .25 + .3 * self.noise(77, 700)[q]

    def save(self):
        folder = os.path.join(OUT, f"Special_{self.name}"); os.makedirs(folder, exist_ok=True)
        parts = self.on & ~self.body; q = ~self.body
        def fill(a):
            a = a.copy(); b = a[:, W:]; a[:, W:] = self.dilate(b, parts[:, W:]); return a
        nn = normal(np.where(self.body, self.h, fill(self.h)), 1.0) * 2 - 1; base = self.n0 * 2 - 1; base[..., :2] *= (1 - self.flat)[..., None]
        v = np.dstack([base[..., 0] + nn[..., 0], base[..., 1] + nn[..., 1], base[..., 2] * nn[..., 2]]); v[:, W - 2:W + 2] = (0, 0, 1); v /= np.linalg.norm(v, axis=2, keepdims=True)
        ao = np.where(parts, .2 + .8 * self.ao, self.aoo)
        maps = {"BC": np.dstack([fill(self.bc), self.alpha]), "N": v * .5 + .5, "MOS": np.dstack([fill(self.me), fill(ao), np.zeros((S, S), np.float32), fill(self.sm)]), "ID": self.idm[..., :3]}
        if self.crack is not None: maps["ID"] = np.dstack([maps["ID"], fill(self.crack)])
        if self.e.any(): maps["E"] = fill(self.e)
        for k, a in maps.items():
            Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(folder, f"T_Special_{self.name}_{k}.png"), compress_level=5)
        print("TEX", self.name, list(maps), "parts coverage %.2f" % parts[:, W:].mean())


def helmet():
    t = Special("Helmet", "Male_Adult_05"); t.pad(); t.parts_id()
    for i, v in t.info.items(): print(i, {k: (round(float(x), 2) if np.ndim(x) == 0 else np.round(x, 2).tolist()) for k, x in v.items()})
    grime = t.noise3(3, .22); fine = t.noise(4, 3000, beta=1.2); wear = t.noise(5, 1600, beta=1.6); mud = t.noise3(6, .30)
    # the sun jacket: sleeves and vest in one light cloth with small dots, reflective bands
    sleeve = t.pick(lambda v: v["cloth"] > .5 and v["x"] > .28 and v["zmin"] > .8); vest = t.pick(lambda v: v["cloth"] > .5 and v["zmin"] > .74 and v["x"] <= .28 and v["col"][0] > v["col"][1] * 1.08)
    tee = t.pick(lambda v: v["cloth"] > .5 and v["zmin"] > .74 and v["x"] <= .28 and v["col"][0] <= v["col"][1] * 1.08)
    j = np.maximum(sleeve, vest)
    det = t.detail[..., None] ** 1.1
    a, b = t.u * 1000 / 26, t.v * 1000 / 26; b2 = b + .5 * (np.floor(a) % 2)
    dot = step(.17, .12, np.hypot(a % 1 - .5, b2 % 1 - .5))
    jc = mix(rgb("6f9cc4"), rgb("88b2d4"), grime) ; jc = mix(jc, rgb("e6edf0"), dot * .8) * det
    t.set(j, jc, .22)
    # darker yoke and cuffs with a white piping, as on the cheap jackets sold at every market
    yoke = np.maximum(vest * step(1.372, 1.378, t.z), sleeve * step(.500, .505, np.abs(t.x))); t.set(yoke, mix(rgb("2f5f92"), rgb("3f72a6"), grime) * det, .22)
    t.set(np.maximum(vest * step(.007, .005, np.abs(t.z - 1.372)), sleeve * step(.006, .004, np.abs(np.abs(t.x) - .497))), rgb("eef1ee"), .25)
    t.set(tee, rgb("c9c5ba") * det, .2)
    t.set(j * step(.62, .82, mud) * .75, rgb("4a3a28"), .1); t.set(j * step(1.02, .84, t.z) * step(.35, .7, grime) * .6, rgb("41331f"), .1)
    t.idm[..., 1] = np.where(j > .5, .35, t.idm[..., 1])
    # helmet
    p = (t.id == PAINT).astype(np.float32); lime = mix(rgb("c9e01c"), rgb("dcee3a"), fine)
    t.set(p, lime, .78, 0, .1 * fine); t.set((t.id == PEEL) * 1.0, rgb("23262a"), .55)
    # a plain swoosh on each side, white with a dark edge
    c = t.z - (1.655 + 2.6 * (t.y + .02) ** 2 + .28 * (t.y + .02)); wide = .020 * step(-.16, -.02, t.y) + .004
    sw = p * (np.abs(t.x) > .055) * (t.y < .13); t.set(sw * step(wide + .006, wide + .004, np.abs(c)), rgb("1d2023"), .7); t.set(sw * step(wide, wide - .002, np.abs(c)), rgb("f3f5ee"), .75)
    sc = np.clip(t.noise(8, 1300, beta=.9, stretch=(9, 1)) * 1.0 - .70, 0, 1) / .3; sc2 = np.clip(t.noise(9, 1300, beta=.9, stretch=(1, 9)) - .74, 0, 1) / .26
    side = step(.35, .75, t.noise3(10, .30)); scr = p * np.clip(sc + sc2, 0, 1) * (.35 + .65 * side)
    t.set(scr * .85, rgb("e9ecd0"), .25, 0, -.8); t.set(p * side * step(.72, .80, wear), rgb("2b2c2a"), .2, 0, -1.2)
    t.set((p + (t.id == PEEL)) * step(.58, .80, mud) * .85, rgb("55422c") * (.8 + .4 * fine[..., None]), .08, 0, .8); t.set(p * step(1.70, 1.60, t.z) * step(.4, .7, grime) * .5, rgb("55422c"), .1)
    bl = p * step(.70, .78, t.noise3(12, .20)) * (t.y < .02); t.set(bl * .9, rgb("3a0806"), .55)
    t.set((t.id == TRIM) * 1.0, rgb("17181a") * (.8 + .5 * fine[..., None]), .4); t.set((t.id == FOAM) * 1.0, rgb("2a2422") * (.7 + .6 * fine[..., None]), .05)
    v = (t.id == VISOR).astype(np.float32); t.set(v, mix(rgb("0c1216"), rgb("1b2a30"), grime), .92)
    # cracks spread from two hits
    for k, (hx, hz) in enumerate(((-.030, 1.655), (-.072, 1.612))):
        rng = np.random.default_rng(40 + k); dx, dz = t.x - hx, t.z - hz; r = np.hypot(dx, dz); ray = np.zeros_like(r)
        for a in np.cumsum(rng.uniform(.35, .85, 11)):
            along, off = dx * np.cos(a) + dz * np.sin(a), -dx * np.sin(a) + dz * np.cos(a); off = off + .0016 * np.sin(along * 170 + a * 9) * np.minimum(1, along / .02)
            ray = np.maximum(ray, (along > 0) * step(.0011, .0004, np.abs(off)) * step(rng.uniform(.05, .11), .01, along))
        t.set(v * np.maximum(ray, step(.006, .004, r)), rgb("a9bcc2"), .4, 0, -.25)
    t.set(v * step(.70, .86, mud) * .5, rgb("4d3d2a"), .1)
    t.set((t.id == STRAP) * 1.0, rgb("2a2b2e") * (.8 + .5 * fine[..., None]), .15); t.set((t.id == METAL) * 1.0, mix(rgb("7b7f80"), rgb("a8abaa"), fine), .6, .8)
    hd = (t.id == HOOD).astype(np.float32); t.set(hd, mix(rgb("6592ba"), rgb("80aacd"), grime) * (.75 + .4 * t.noise(15, 260, beta=2.4, stretch=(1, 3)))[..., None], .2, 0, 2.2 * t.noise(15, 260, beta=2.4, stretch=(1, 3)))
    t.set(hd * step(.6, .8, mud) * .7, rgb("4a3a28"), .1)
    t.save()


def flower_cloth(t, m, ground, blooms, leaf, cell=150, seed=1):
    """Large printed flowers in the plane of the cut cloth (the body's own layout), so no seam runs through a sleeve."""
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32); xx = xx / .75; rng = np.random.default_rng(seed); col = np.broadcast_to(ground, (S, S, 3)).astype(np.float32).copy()
    for layer in range(3):
        a, b = xx / cell + layer * .37, yy / cell + layer * .61; ia, ib = np.floor(a).astype(int) % 32, np.floor(b).astype(int) % 32
        r = lambda: rng.random((32, 32)).astype(np.float32)[ib, ia]
        ox, oy, tw, sz, pick = r(), r(), r(), r(), r(); dx, dy = a % 1 - (.38 + .24 * ox), b % 1 - (.38 + .24 * oy); d = np.hypot(dx, dy); f = np.arctan2(dy, dx) + tw * 6.28
        if layer == 0:
            lf = np.abs(np.cos(f * 1.5)) ** 3 * .40; k = step(lf, lf - .02, d); vein = step(.03, .01, np.abs(np.sin(f * 1.5)) * d); col = mix(col, mix(leaf, leaf * 1.5, vein), k)
        else:
            R0 = (.22 + .13 * sz) * (.62 + .38 * np.abs(np.cos(f * 2.5)) ** .55); k = step(R0, R0 - .018, d); c = np.asarray(blooms, np.float32)[(pick * len(blooms)).astype(int)]
            shade = .62 + .55 * np.clip(d / np.maximum(R0, .01), 0, 1); vein = .85 + .15 * step(.0, .25, np.abs(np.cos(f * 12.5)))
            col = mix(col, np.clip(c * (shade * vein)[..., None], 0, 1), k); col = mix(col, rgb("f6d24a"), step(.055, .04, d))
    return col


def speaker():
    t = Special("Speaker", "Male_Adult_01"); t.pad(); t.parts_id()
    grime, fine, wear, mud = t.noise3(23, .22), t.noise(24, 3000, beta=1.2), t.noise(25, 1600, beta=1.6), t.noise3(26, .30)
    # flowered shirt: the woven stripes are closed over first, folds and stains stay
    shirt = t.pick(lambda v: v["cloth"] > .5 and v["zmin"] > .80)
    l = cv2.morphologyEx(t.lum, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (19, 23))); l = cv2.GaussianBlur(l, (0, 0), 3); det = np.clip((l / .55) ** .9, .35, 1.25)[..., None]
    cloth = flower_cloth(t, shirt, rgb("16202c"), [rgb("e8452f"), rgb("f28c28"), rgb("f3ead8"), rgb("e83f74")], rgb("2c6b4a"), seed=3)
    t.set(shirt, cloth * det, .30); t.set(shirt * step(.66, .84, mud) * .7, rgb("3b2c1e"), .1); t.idm[..., 1] = np.where(shirt > .5, .3, t.idm[..., 1]); t.flat = shirt * .35
    I = lambda *k: np.isin(t.id, k).astype(np.float32) * ~t.body
    sc = np.clip(t.noise(28, 1300, beta=.9, stretch=(9, 1)) - .74, 0, 1) / .26 + np.clip(t.noise(29, 1300, beta=.9, stretch=(1, 9)) - .76, 0, 1) / .24
    c = np.array([0, .315, 1.265]); e = np.sort(np.stack([.25 - np.abs(t.x), .145 - np.abs(t.y - c[1]), .365 - np.abs(t.z - c[2])]), 0)[1]
    cab = I(CAB, PANEL); t.set(cab, mix(rgb("a51f1c"), rgb("bd2a22"), grime) * (.9 + .15 * fine[..., None]), .5, 0, .35 * fine)
    outer = cab * (t.N[..., 1] > .7); t.set(outer, rgb("191a1d") * (.8 + .4 * fine[..., None]), .3, 0, .5 * fine)
    t.set(cab * np.clip(sc, 0, 1) * .6, rgb("d9b9a8"), .3, 0, -.5); t.set(cab * step(.014, .004, e) * step(.45, .62, wear), rgb("6d5138"), .15, 0, -1)
    # controls on the lid: a tilted plate, two rows of knobs, a dark display; nothing readable
    pl = I(PANEL) * (np.abs(t.x) < .19) * (np.abs(t.y - .315) < .10); t.set(pl, rgb("23262b"), .45); kx = (t.x + .18) / .045; ky = (t.y - .235) / .045
    kn = pl * step(.36, .30, np.hypot(kx % 1 - .5, ky % 1 - .5)) * (ky > 0) * (ky < 2); t.set(kn, rgb("b9bcc0"), .6, .6, 1.5)
    t.set(pl * (np.abs(t.x + .08) < .07) * (np.abs(t.y - .375) < .022), rgb("0a1420"), .9); disp = I(SCREEN); t.set(disp, rgb("0a1420"), .9)
    bars = disp * ((t.x * 95 % 1) > .3) * ((t.y - .361) < .028 * (.3 + .7 * np.abs(np.sin(np.floor(t.x * 95) * 2.3)))); t.e = mix(t.e, rgb("2ee6c8"), bars)
    t.set(I(CORNER), mix(rgb("8d9092"), rgb("c0c2c1"), fine), .6, .9); t.set(I(CORNER) * step(.6, .8, wear) * .7, rgb("5b3a22"), .15, .1)
    t.set(I(TUBE), mix(rgb("9a9d9f"), rgb("c9cbcb"), fine), .72, .95); t.set(I(DARK), rgb("0f1011"), .2); t.set(I(WHEEL), rgb("26272a") * (.7 + .6 * fine[..., None]), .25)
    # yellow woven cones in black rubber
    weave = .82 + .25 * ((np.floor(t.x * 330) + np.floor(t.z * 330)) % 2); cone = I(CONE); t.set(cone, mix(rgb("e0a91c"), rgb("f3c437"), fine) * weave[..., None], .42, 0, .5 * weave)
    t.set(cone * step(.55, .8, grime) * .55, rgb("5a4322"), .15); t.set(I(SURROUND), rgb("1b1b1d") * (.8 + .5 * fine[..., None]), .5); t.set(I(CAP), rgb("d9dde0") * (.85 + .2 * fine[..., None]), .7, .7)
    web = I(WEB); t.set(web, rgb("2d3036") * (.75 + .35 * ((t.noise(31, 3000, beta=.8, stretch=(1, 6)))))[..., None], .15); t.set(I(CABLE), rgb("141416"), .45)
    t.set(I(MIC), rgb("222428") * (.9 + .3 * fine[..., None]), .5, .3); t.set(I(GRILLE), mix(rgb("6f7375"), rgb("cfd2d3"), ((np.floor(t.x * 520) + np.floor(t.z * 520)) % 2)), .6, .9)
    t.set(cab * step(.68, .84, mud) * .7, rgb("4a3826"), .1); t.set(cab * step(1.06, .90, t.z) * step(.3, .7, grime) * .7, rgb("43331f"), .1)
    bl = cab * (t.N[..., 1] < -.5) * step(.62, .72, t.noise3(33, .25)); t.set(bl * .85, rgb("35070a"), .55)
    # lights: colour blocks along each strip, one ring colour per speaker
    pal = np.stack([rgb(k) for k in ("ff2d6f", "18d8ff", "ffd21f", "46ff5a", "b04bff")]); led = I(LED); run = np.floor((t.z + t.x * .9) / .052).astype(int) % 5; block = pal[run]
    ring = np.hypot(t.x, t.z - 1.115); big = led * (t.y > .455) * (ring < .20); r2 = np.hypot(t.x, t.z - 1.46); small = led * (t.y > .455) * (r2 < .145)
    ang = lambda dz: (np.floor((np.arctan2(dz, t.x) / 6.2832 + .5) * 10).astype(int)) % 5
    block = mix(block, pal[ang(t.z - 1.115)], (big > 0).astype(np.float32)); block = mix(block, pal[(ang(t.z - 1.46) + 2) % 5], (small > 0).astype(np.float32))
    seam = step(.10, .04, np.abs(((t.z + t.x * .9) / .052) % 1 - .5) - .42) * 0 + 1
    t.set(led, .25 + .75 * block, .6); t.e = mix(t.e, block * seam[..., None], led); t.e = np.where((cone > 0)[..., None], rgb("ff9a1f") * .10 * step(1.2, .3, ring / .175)[..., None], t.e)
    d = I(DEADLED); t.set(d, rgb("6f7478") * (.6 + .5 * fine[..., None]), .4); t.set(d * step(.5, .6, wear), rgb("16171a"), .2); spark = d * (t.noise3(35, .06) > .80); t.e = mix(t.e, block * .5, spark)
    t.save()


def mannequin():
    t = Special("Mannequin", "Female_Adult_01"); t.pad(); t.parts_id(); SKULL, JOINT, SCARF, TAG, STRING = range(2, 7)
    grime, fine, wear, mud = t.noise3(43, .24), t.noise(44, 3000, beta=1.2), t.noise(45, 1500, beta=1.6), t.noise3(46, .32)
    I = lambda *k: np.isin(t.id, k).astype(np.float32) * ~t.body
    P = np.stack([np.abs(t.x), t.y, t.z], -1); sh, el, wr = (np.array(v, np.float32) for v in t.joints())
    al = lambda a, b: ((P - a) @ ((b - a) / np.linalg.norm(b - a)), np.linalg.norm(b - a)); ta, la = al(sh, el); tf, lf = al(el, wr)
    armz = (P[..., 0] > .17) & (t.z > .80) & (ta > .046); cloth = t.cloth & t.body
    shorts = t.body * cloth * (t.z < 1.02) * (t.z > .7435) * ~armz; shirt = t.pick(lambda v: v["cloth"] > .5 and v["zmax"] > 1.05 and v["zmin"] > .70) * ~armz
    garment = np.clip(shorts + shirt, 0, 1); body = t.body * (1 - garment)
    # plastic: one flat colour, glossy, scuffed at the edges of the parts
    pl = np.clip(body + I(SKULL), 0, 1); base = mix(rgb("dcb596"), rgb("e6c4a6"), grime); t.set(pl, base * (.97 + .05 * fine[..., None]), .80, 0, .04 * fine); t.flat = body * 1.0
    t.aoo = np.where(body > 0, np.maximum(t.aoo, .82), t.aoo); t.alpha = np.where(body > .5, 1, t.alpha)
    # joints: dark grooves right around the limb
    legs = t.body & (t.z < .74) & (P[..., 0] < .26) & (t.y < .3) & ~armz; g = np.zeros_like(t.z)
    for z in (.497, .690, .112): g = np.maximum(g, legs * step(.0032, .0018, np.abs(t.z - z)))
    for d in (.056,): g = np.maximum(g, (t.body & (P[..., 0] > .15) & (t.z > 1.1)) * step(.0032, .0018, np.abs(ta - d)))
    for d in (.0, lf - .012): g = np.maximum(g, (t.body & (P[..., 0] > .30) & (t.z > .85)) * step(.0032, .0018, np.abs(tf - d)))
    g = np.maximum(g, pl * (np.abs(t.x) < .075) * (t.z > 1.40) * step(.0036, .002, np.abs(t.z - 1.497))); t.set(g, rgb("33231b"), .2, 0, -2.5)
    near = np.zeros_like(t.z)
    for z in (.497, .690, .112): near = np.maximum(near, legs * step(.022, .003, np.abs(t.z - z)))
    t.set(near * .35, rgb("7d5b45"), .4); sc = np.clip(t.noise(48, 1300, beta=.9, stretch=(9, 1)) - .78, 0, 1) / .22 + np.clip(t.noise(49, 1300, beta=.9, stretch=(1, 9)) - .80, 0, 1) / .2
    t.set(pl * np.clip(sc, 0, 1) * .5, rgb("8a6d58"), .35); t.set(pl * step(.60, .85, mud) * .55, rgb("6b5542"), .3); t.set(pl * step(.16, .02, t.z) * .5, rgb("4f3e30"), .25)
    # the outfit: matching blouse and shorts in cheap printed cotton
    l = cv2.GaussianBlur(t.lum, (0, 0), 1.2); m0 = float(np.median(l[garment > .5])); det = np.clip((l / m0) ** .8, .5, 1.3); jn = shorts * (1 - shirt); det = np.where(jn > .5, np.clip((l / np.median(l[jn > .5])) ** .35, .7, 1.2), det)[..., None]
    print_ = flower_cloth(t, garment, rgb("3f9f97"), [rgb("f4efe2"), rgb("ffd9e0"), rgb("f6d58a")], rgb("2b7a70"), cell=74, seed=9); t.set(garment, print_ * det, .28); t.idm[..., 1] = np.where(t.body, garment * .3, t.idm[..., 1]); t.idm[..., 0] = np.where(t.body, 0, t.idm[..., 0]); t.idm[..., 2] = np.where(pl > .5, .05 + .3 * t.idm[..., 2], t.idm[..., 2])
    t.set(garment * step(.60, .85, mud) * .5, rgb("5b4a38"), .1); t.set(shorts * step(.012, .008, t.z - .745), rgb("2b7a70"), .25)
    t.set(I(JOINT), mix(rgb("85898b"), rgb("b4b7b6"), fine), .7, .9); t.set(I(STRING), rgb("e8e2d0"), .1)
    # shop cloth: gold medallions on magenta brocade, fringed at the ends
    s = I(SCARF); a, b = t.x / .062, t.z / .062; b2 = b + .5 * (np.floor(a) % 2); dx, dy = a % 1 - .5, b2 % 1 - .5; d = np.hypot(dx, dy); f = np.arctan2(dy, dx)
    med = np.maximum(step(.030, .015, np.abs(d - .34)), step(.03, 0, d - .22 * np.abs(np.cos(4 * f)) ** .5)); t.set(s, mix(rgb("a3154f"), rgb("c01f62"), grime) * (.8 + .35 * t.noise(51, 900, beta=2, stretch=(1, 5)))[..., None], .62, 0, .4 * fine)
    t.set(s * med, mix(rgb("d9a531"), rgb("f3cf6a"), fine), .7, .45, .8); t.set(s * step(.62, .86, mud) * .4, rgb("4a2c2c"), .15)
    # price tag: a number, no name
    tg = I(TAG); cx, cz = (float(np.median(v[tg > 0])) for v in (t.x, t.z)); card = art((.05, .07), lambda q, c: (text_(q, box(c, -.021, -.012, .021, .012), "120K"), q.rectangle(box(c, -.021, .0145, .021, .017), fill=255), q.rectangle(box(c, -.021, -.020, .021, -.0175), fill=255)))
    t.set(tg, rgb("f7f3e4"), .3); t.set(tg * (np.abs(t.N[..., 1]) > .6) * card((t.x - cx) * -np.sign(t.N[..., 1]), t.z - cz), rgb("c8201f"), .3)
    # cracks. Two families: the long ones that are always there, and the net in ID.a that the game opens (1 opens first)
    def net(cell, seed, wob):
        r = np.random.default_rng(seed); q = np.stack([t.x, t.y, t.z], -1) / cell + wob * np.stack([t.noise3(seed + k, .10) for k in (1, 2, 3)], -1); i0 = np.floor(q).astype(int); pts = r.random((32, 32, 32, 3)).astype(np.float32); f1 = np.full(t.z.shape, 9., np.float32); f2 = f1.copy(); cid = np.zeros(t.z.shape, np.float32); val = r.random((32, 32, 32)).astype(np.float32)
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    n = i0 + (dx, dy, dz); k = tuple((n % 32)[..., c] for c in range(3)); d = np.linalg.norm(n + pts[k] - q, axis=-1).astype(np.float32); new = d < f1; f2 = np.where(new, f1, np.minimum(f2, d)); cid = np.where(new, val[k], cid); f1 = np.where(new, d, f1)
        return (f2 - f1) * cell, cid
    e1, c1 = net(.085, 5, .55); e2, _ = net(.034, 6, .5); spread = t.noise3(57, .30); always = pl * step(.0030, .0012, e1) * step(.60, .68, spread); face = I(SKULL) * step(.030, .024, np.hypot(t.x + .034, (t.z - 1.700) * .8) + .012 * (t.noise3(59, .05) - .5)) * (t.y < -.02)
    hole = np.maximum(face, pl * (c1 > .965) * step(.001, .003, e1)); rim = pl * step(.0065, .0025, e1) * step(.58, .66, spread)
    flesh = mix(rgb("4a0a0c"), rgb("8f1d1a"), t.noise(61, 1500, beta=1.8)); t.set(rim * .5, rgb("a97f66"), .4); t.set(np.maximum(always, hole), mix(rgb("1d0f0c"), rgb("431516"), t.noise(61, 1500, beta=1.8)), .35, 0, -2.0)
    order = pl * np.maximum(step(.0036, .0010, e1) * (.45 + .55 * spread), step(.0024, .0008, e2) * (.20 + .45 * spread)); order = np.maximum(order, pl * (c1 > .80) * step(.0, .002, e1) * (.12 + .25 * (c1 - .8) / .2)); order = np.maximum(order, np.maximum(always, hole))
    t.crack = np.clip(order, 0, 1); t.save()
    # what the game should show with the cracks 80 % open, for the preview only
    folder = os.path.join(OUT, "Special_Mannequin"); op = step(.17, .23, np.where(t.on & ~t.body, t.crack, t.crack)); op = np.where(t.body, op, op)
    bc = np.asarray(Image.open(os.path.join(folder, "T_Special_Mannequin_BC.png")), np.float32) / 255; bc[..., :3] = mix(bc[..., :3], flesh, op); Image.fromarray((np.clip(bc, 0, 1) * 255).astype(np.uint8)).save(os.path.join(WORK, "T_Mannequin_cracked_BC.png"))
    for k in ("N", "MOS"): Image.open(os.path.join(folder, f"T_Special_Mannequin_{k}.png")).save(os.path.join(WORK, f"T_Mannequin_cracked_{k}.png"))


if __name__ == "__main__":
    {"Helmet": helmet, "Speaker": speaker, "Mannequin": mannequin}[sys.argv[1]]()
