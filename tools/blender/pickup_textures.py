"""Paints the pickup atlases from the position bakes: python -I tools/blender/pickup_textures.py
Paint, rust and wood detail comes from letter-free areas of Poly Haven medical_box, ammo_box and wooden_crate_01 (CC0).
All lettering is drawn here (Be Vietnam Pro / Barlow Condensed, OFL). BC sRGB, N OpenGL, MOS = metal, AO, 0, smoothness."""
import os, sys
import cv2
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from env_textures import mix, noise, normal, rgb, step, text

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
PH = os.path.join(ROOT, ".tmp", "asset-staging", "downloads", "polyhaven")
WORK = os.path.join(ROOT, ".tmp", "asset-work", "pickup")
OUT = os.path.join(ROOT, ".tmp", "asset-staging", "processed", "pickups")
GREEN, STEEL, OLIVE, INNER, WOOD, BRASS, COPPER, MAG, TOPFAKE = range(1, 10)


def patch(asset, box):
    a = np.asarray(Image.open(os.path.join(PH, asset, "textures", asset + "_diff_2k.jpg")).convert("RGB").crop(box), np.float32) / 255
    return a


def sample(img, u, v):
    """Bilinear, mirrored at the borders; u and v in pixels."""
    return cv2.remap(img.astype(np.float32), u.astype(np.float32), v.astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101)


def art(size_m, draw, px=4000):
    """A drawing in metres, returned as a mask sampler with the origin at its centre."""
    w, h = (int(s * px) for s in size_m)
    im = Image.new("L", (w, h), 0); draw(ImageDraw.Draw(im), lambda x, y: (w / 2 + x * px, h / 2 - y * px))
    a = np.asarray(im, np.float32) / 255
    return lambda x, y: cv2.remap(a, (w / 2 + x * px).astype(np.float32), (h / 2 - y * px).astype(np.float32), cv2.INTER_AREA, borderMode=cv2.BORDER_CONSTANT)


def box(c, x0, y0, x1, y1):
    a, b = c(x0, y1), c(x1, y0)
    return (*a, *b)


def cross(d, c, x, y, s):
    t = s * .33
    d.rectangle(box(c, x - s / 2, y - t / 2, x + s / 2, y + t / 2), fill=255); d.rectangle(box(c, x - t / 2, y - s / 2, x + t / 2, y + s / 2), fill=255)


def frame(d, c, w, h, r, t, px=4000):
    d.rounded_rectangle(box(c, -w / 2, -h / 2, w / 2, h / 2), radius=r * px, outline=255, width=int(t * px))


class Item:
    def __init__(self, name):
        g = lambda k: np.load(os.path.join(WORK, f"{name}_{k}.npy")).astype(np.float32)
        raw = g("ID"); self.on = raw[..., 0] > .5
        self.id = np.where(self.on, np.round((raw[..., 0] - 1) * 10), 0).astype(int); self.seed = raw[..., 1] - 1
        self.P = g("P0") - 1; self.N = g("N0") - 1; self.ao = g("AO")[..., 0]
        self.name = name; s = self.id.shape
        self.bc = np.full((*s, 3), .2, np.float32); self.h = np.zeros(s, np.float32); self.sm = np.full(s, .4, np.float32); self.me = np.zeros(s, np.float32)
        x, y, z = (self.P[..., i] for i in range(3)); self.x, self.y, self.z = x, y, z
        n = np.abs(self.N); self.ax = n.argmax(2); sg = np.sign(np.take_along_axis(self.N, self.ax[..., None], 2)[..., 0])
        self.top, self.under = (self.ax == 2) & (sg > 0), (self.ax == 2) & (sg < 0)
        self.front, self.back = (self.ax == 1) & (sg < 0), (self.ax == 1) & (sg > 0)
        self.end = self.ax == 0; self.sg = sg
        # box projection as seen from outside, metres
        self.u = np.where(self.ax == 0, y * sg, np.where(self.ax == 1, -x * sg, x)); self.v = np.where(self.ax == 2, y * sg, z)

    def noise(self, seed, px, **k):
        t = noise(1024, seed, **k); o = self.ax * 337
        return cv2.remap(t, ((self.u * px + o) % 1023).astype(np.float32), ((self.v * px + o) % 1023).astype(np.float32), cv2.INTER_LINEAR)

    def set(self, m, bc, sm, me=0.0, h=None):
        t = np.clip(np.asarray(m, np.float32), 0, 1)
        self.bc = mix(self.bc, bc, t); self.sm = self.sm * (1 - t) + sm * t; self.me = self.me * (1 - t) + me * t
        if h is not None:
            self.h += h * t

    def edge(self, lo, hi):
        """Distance to the nearest box edge: the second smallest distance to a side."""
        d = np.stack([np.minimum(np.abs(p - a), np.abs(p - b)) for p, a, b in zip((self.x, self.y, self.z), lo, hi)])
        return np.sort(d, 0)[1]

    def steel(self, sel):
        n = self.noise(21, 2600, beta=1.6); g = self.noise(22, 900, beta=2.2)
        self.set(sel, mix(rgb("6f7373"), rgb("a9adab"), n), .42 + .2 * n, .9)
        self.set(sel * step(.72, .9, g) * .7, rgb("5b3a22"), .15, .1)

    def save(self):
        on = self.on
        ao = np.where(on, self.ao, 1)
        fill = lambda a: self.dilate(a, on)
        N = normal(fill(self.h), 1.0)
        maps = {"BC": self.bc, "MOS": np.dstack([self.me, .25 + .75 * ao, np.zeros_like(ao), self.sm]), "N": N}
        os.makedirs(OUT, exist_ok=True)
        for k, a in maps.items():
            a = fill(np.clip(a, 0, 1)); a = cv2.resize(a, (1024, 1024), interpolation=cv2.INTER_AREA)
            if k == "N":
                v = a * 2 - 1; a = v / np.linalg.norm(v, axis=2, keepdims=True) * .5 + .5
            Image.fromarray((a * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, f"T_Pickup_{self.name}_{k}.png"), compress_level=6)
        print("TEX", self.name, "coverage %.2f" % on.mean(), "surfaces", np.unique(self.id).tolist())

    @staticmethod
    def dilate(a, on):
        _, lab = cv2.distanceTransformWithLabels((~on).astype(np.uint8), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
        ys, xs = np.nonzero(on); idx = np.zeros(lab.max() + 1, np.int64); idx[lab[ys, xs]] = ys * on.shape[1] + xs
        return a.reshape(on.size, -1)[idx[lab]].reshape(a.shape)


def medkit():
    t = Item("Medkit"); g = (t.id == GREEN).astype(np.float32)
    src = patch("medical_box", (40, 300, 880, 830)); l = src @ np.array([.3, .59, .11], np.float32)
    scr = np.clip((l - np.median(l)) / .35, 0, 1)
    s = sample(scr, t.u * 1500 + 420, t.v * 1500 + 265)
    grime = t.noise(3, 1500, beta=2.2); fine = t.noise(4, 3000, beta=1.2); wear = t.noise(5, 2300, beta=1.5)
    paint = mix(rgb("0f6b38"), rgb("188a49"), .35 * grime + .65 * fine)
    t.set(g, paint, .52 + .10 * fine, 0.0, .25 * fine)
    white = rgb("eef0e8")
    front = art((.38, .2), lambda d, c: (cross(d, c, 0, -.027, .108), text(d, box(c, -.105, .0612, .105, .0872), "CỨU THƯƠNG", "bold", 255, fit=.98)))
    top = art((.38, .24), lambda d, c: (cross(d, c, 0, .026, .118), text(d, box(c, -.140, -.086, .140, -.043), "CỨU THƯƠNG", "bold", 255, fit=.98), frame(d, c, .340, .200, .024, .0045)))
    end = art((.24, .2), lambda d, c: cross(d, c, 0, -.052, .070))
    back = art((.38, .2), lambda d, c: cross(d, c, 0, -.027, .108))
    m = np.where(t.front, front(t.u, t.v - .1), 0) + np.where(t.back, back(t.u, t.v - .1), 0) + np.where(t.end, end(t.u, t.v - .1), 0) + np.where(t.top & (t.z > .19), top(t.u, t.v), 0)
    m = m * g * (1 - .8 * step(.86, .97, wear)) * (1 - .5 * s)
    t.set(m, white * (.9 + .1 * fine[..., None]), .45, 0.0, .5)
    lip = g * ((t.z > .1492) & (t.z < .1575) & ~t.under & ~t.top)
    t.set(lip * .9, white * .93, .45)
    # scratches to primer, chips to bare metal on the edges, dirt low down
    t.set(g * s * .55, rgb("b9c0b8"), .4, .2, -.6)
    e = np.minimum(t.edge((-.185, -.115, 0), (.185, .115, .15)), t.edge((-.1875, -.1175, .155), (.1875, .1175, .2)))
    chip = g * step(0, 1, (.0105 - e) / .006) * step(.55, .68, wear)
    t.set(chip, rgb("8d9290"), .5, .85, -1.6)
    t.set(g * step(.05, 0, t.z) * step(.35, .8, grime) * .55, rgb("3a3022"), .15)
    t.set(g * t.under * (t.z < .02), rgb("2f3a30"), .2)
    t.steel((t.id == STEEL).astype(np.float32))
    t.save()


def ammo():
    t = Item("Ammo"); y = rgb("f2c12e")
    ol = np.isin(t.id, (OLIVE, INNER)).astype(np.float32)
    src = patch("ammo_box", (470, 940, 960, 1440)); l = src @ np.array([.3, .59, .11], np.float32)
    rusty = np.clip((src[..., 0] - src[..., 1]) / .16, 0, 1)
    grime = t.noise(13, 1400, beta=2.2); fine = t.noise(14, 3000, beta=1.2); wear = t.noise(15, 2300, beta=1.5)
    uu, vv = t.u * 1300 + 260 + 190 * t.ax, t.v * 1300 + 330
    r = sample(rusty, uu, vv); det = sample(l / cv2.GaussianBlur(l, (0, 0), 25), uu, vv)
    paint = mix(rgb("4b4a2b"), rgb("66613b"), .5 * grime + .5 * fine) * np.clip(det, .7, 1.3)[..., None]
    t.set(ol, paint, .34 + .1 * fine, 0.0, .25 * fine)
    t.set((t.id == INNER) * 1.0, paint * .45, .25)
    lid = t.z > .2368
    def label(d, c):
        text(d, box(c, -.190, -.046, .030, .050), "ĐẠN", "bold", 255, fit=1)
        text(d, box(c, .055, .008, .185, .048), "LÔ 07-214", "cond", 255, fit=1); text(d, box(c, .055, -.040, .185, .000), "90 VIÊN", "cond", 255, fit=1)
    side = art((.44, .16), label)
    inside = art((.44, .21), lambda d, c: (text(d, box(c, -.155, -.064, .155, .071), "ĐẠN", "bold", 255, fit=1), d.rectangle(box(c, -.2, -.088, .2, -.074), fill=255)))
    outside = art((.44, .21), lambda d, c: text(d, box(c, -.19, -.092, .19, -.042), "ĐẠN  LÔ 07-214", "cond", 255, fit=1))
    ends = art((.21, .16), lambda d, c: text(d, box(c, -.07, -.052, .07, .002), "ĐẠN", "bold", 255, fit=1))
    m = np.where((t.front | t.back) & ~lid, side(t.u, t.v - .148), 0) + np.where(t.end & ~lid, ends(t.u, t.v - .148), 0)
    # the lid opens towards the back, so its inside is read with y pointing down in the closed pose
    m = m + np.where(t.under & lid, inside(t.x, -t.y), 0) + np.where(t.top & lid & (t.z > .248), outside(-t.x, -t.y), 0)
    t.set(m * ol * (t.id == OLIVE) * (1 - .8 * step(.80, .95, wear)), y, .4, 0.0, .5)
    e = np.minimum(t.edge((-.22, -.104, .014), (.22, .104, .236)), t.edge((-.226, -.11, .237), (.226, .11, .251)))
    edge = step(0, 1, (.012 - e) / .008)
    t.set(ol * (t.id == OLIVE) * np.clip(.55 * step(.45, .9, r) * step(.4, .7, grime) + edge * step(.5, .62, wear), 0, 1) * (1 - .75 * m), mix(rgb("5a2f18"), rgb("80451f"), fine), .12, .05, -1.2)
    t.set(ol * (t.id == OLIVE) * edge * step(.66, .74, wear), rgb("8a8a80"), .45, .8, -.5)
    # wood: planks with the grain along their length
    w = (t.id == WOOD).astype(np.float32)
    tex = patch("wooden_crate_01", (208, 700, 362, 1270))
    along, across = np.where(t.ax == 0, t.y, t.x), np.where(t.ax == 2, t.y, t.z)
    wood = sample(tex, across * 1150 + t.seed * 900, along * 1100 + 285 + t.seed * 400); wl = wood @ np.array([.3, .59, .11], np.float32)
    wood = mix(wl[..., None], wood, .72) * mix(np.array([.95, .95, .95], np.float32), np.array([1.15, 1.1, 1.0], np.float32), t.seed % 1)
    t.set(w, wood, .22 + .25 * wl, 0.0, 6 * wl)
    seam = w * (t.ax != 2) * step(.0022, .0008, np.abs(t.z - .039)); t.set(seam, wood * .25, .1, 0, -2)
    we = t.edge((-.25, -.13, 0), (.25, .13, .078)); t.set(w * step(.006, .001, we) * step(.4, .7, wear) * .6, wood * 1.45, .2)
    t.set(w * step(.03, 0, t.z) * grime * .6, rgb("241a11"), .12)
    t.set(w * t.top * (t.z < .02), wood * .4, .12)
    # rounds: the prototype stands at the origin
    b = (t.id == BRASS).astype(np.float32); t.set(b, mix(rgb("c2923a"), rgb("e3bd63"), fine), .68, .9)
    t.set(b * step(.010, 0, t.z), rgb("6b4a1a"), .5, .9)
    t.set((t.id == COPPER) * 1.0, mix(rgb("a85c34"), rgb("c67a4a"), fine), .66, .9)
    mg = (t.id == MAG).astype(np.float32); t.set(mg, mix(rgb("26282a"), rgb("3b3e40"), fine), .5, .6)
    t.set(mg * step(.0035, .001, t.edge((-9, -.0825, .17), (9, .0825, .217))), rgb("7e8182"), .55, .8)
    t.steel((t.id == STEEL).astype(np.float32))
    # far LOD: the open top is one flat face with rounds and magazines painted on
    f = (t.id == TOPFAKE).astype(np.float32); t.set(f, rgb("1c2014"), .2)
    cx, cy = (t.x - .022) / .030, (t.y + .085) / .034; rd = np.hypot((cx % 1) - .5, (cy % 1) - .5); inr = f * (cx > 0) * (cx < 6) * (cy > 0) * (cy < 5)
    t.set(inr * step(.46, .40, rd), rgb("cf9f48"), .6, .8); t.set(inr * step(.26, .20, rd), rgb("b96b40"), .6, .8)
    mx = (t.x + .188) / .0465; inm = f * (mx > 0) * (mx < 4) * (np.abs(t.y) < .082); mm = np.abs((mx % 1) - .43)
    t.set(inm * step(.34, .31, mm), rgb("3b3e40"), .5, .6); t.set(inm * step(.2, .16, mm) * (np.abs(t.y) < .045), rgb("cf9f48"), .6, .8)
    t.save()


if __name__ == "__main__":
    medkit() if "Medkit" in sys.argv or len(sys.argv) < 2 else None
    ammo() if "Ammo" in sys.argv or len(sys.argv) < 2 else None
