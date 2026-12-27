"""Paints Weapon_Smg and Weapon_Machete from the bakes of weapons2_build.py: python -I tools/blender/weapons2_textures.py [Smg|Machete]
Everything is noise and distance along the surface: no photo, no lettering, no maker's mark. BC sRGB, N OpenGL, MOS = metal, AO, 0, smoothness."""
import os, sys
import cv2
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from env_textures import mix, noise, normal, rgb, step
from pickup_textures import Item

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
WORK = os.path.join(ROOT, ".tmp", "asset-work", "weapons2")
PIPE, DARK, WOOD, TAPE, CLOTH, BLADE, WELD, WIRE, RED, BRASS, BORE = range(1, 12)


class Gun(Item):
    def __init__(self, name):
        g = lambda k: np.load(os.path.join(WORK, f"{name}_{k}.npy")).astype(np.float32)
        raw = g("ID"); self.on = raw[..., 0] > .5; self.name = name
        self.id = np.where(self.on, np.round((raw[..., 0] - 1) * 20), 0).astype(int); self.seed = raw[..., 1] - 1
        self.P, self.N = g("P0") - 1, g("N0") - 1; self.ao = np.clip(g("AO")[..., 0], 0, 1)
        self.wear = np.clip((1 - g("EDGE")[..., 0]) * 5, 0, 1) * self.on      # 1 on sharp outer and inner edges
        s = self.id.shape
        self.bc = np.full((*s, 3), .1, np.float32); self.h = np.zeros(s, np.float32); self.sm = np.full(s, .4, np.float32); self.me = np.zeros(s, np.float32)
        self.x, self.y, self.z = (self.P[..., i] for i in range(3))
        n = np.abs(self.N); self.ax = n.argmax(2)
        self.u = np.where(self.ax == 2, self.x, self.z); self.v = np.where(self.ax == 1, self.x, self.y)      # u runs along the weapon

    def noise(self, seed, px, **k):
        t = noise(1024, seed, **k); o = self.ax * 337 + self.seed * 900
        return cv2.remap(t, np.mod(self.u * px + o, 1023).astype(np.float32), np.mod(self.v * px + o, 1023).astype(np.float32), cv2.INTER_LINEAR)

    def is_(self, *ids):
        return np.isin(self.id, ids).astype(np.float32)

    def save(self):
        out = os.path.join(WORK, "Weapon_" + self.name); os.makedirs(out, exist_ok=True); on = self.on
        fill = lambda a: self.dilate(a, on); h = fill(self.h)
        maps = {"BC": self.bc, "MOS": np.dstack([self.me, .2 + .8 * np.where(on, self.ao, 1), np.zeros_like(self.me), self.sm]), "N": normal(h, 1.0)}
        # No relief across the borders of the islands.
        rim = cv2.erode(on.astype(np.uint8), np.ones((5, 5), np.uint8)) == 0; maps["N"][rim] = (.5, .5, 1)
        for k, a in maps.items():
            Image.fromarray((np.clip(fill(a), 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(out, f"T_Weapon_{self.name}_{k}.png"), compress_level=6)
        lin = np.where(self.bc <= .04045, self.bc / 12.92, ((np.clip(self.bc, 0, 1) + .055) / 1.055) ** 2.4).mean(2); names = "- PIPE DARK WOOD TAPE CLOTH BLADE WELD WIRE RED BRASS BORE".split()
        for i in np.unique(self.id[on]):
            q = on & (self.id == i); print("TEX  %-6s linear %.2f metal %.2f rough %.2f" % (names[i], np.median(lin[q]), np.median(self.me[q]), 1 - np.median(self.sm[q])))
        print("TEX", self.name, "coverage %.2f" % on.mean(), "surfaces", np.unique(self.id).tolist())


def common(t):
    big, mid, fine, hair = t.noise(1, 1500, beta=2.2), t.noise(2, 4200, beta=1.8), t.noise(3, 9000, beta=1.0), t.noise(4, 5200, beta=1.4, stretch=(26, 1))
    grime = np.clip(1.25 - 1.25 * t.ao, 0, 1) * (.55 + .45 * mid)
    edge = t.wear * (t.ao > .55)

    m = t.is_(DARK)                                            # rough blackening over steel, gone where hands and tools rub
    t.set(m, mix(rgb("5a5c60"), rgb("6d6d6b"), .6 * mid + .4 * fine), .38 + .16 * fine, .4, .5 * fine)
    t.set(m * step(.62, .78, .6 * big + .4 * mid) * .7, mix(rgb("6b3d22"), rgb("8f5229"), fine), .18, .1, .8 * fine)
    t.set(m * edge * step(.25, .45, mid) * .9, rgb("c4c5c2"), .58, .9, -.4)

    m = t.is_(PIPE)                                            # zinc pipe: dull, streaked, rust from below
    t.set(m, mix(rgb("7b7f80"), rgb("a9adac"), .45 * hair + .55 * mid), .40 + .16 * hair, .6, .35 * hair)
    t.set(m * step(.56, .74, .55 * big + .45 * mid) * .85, mix(rgb("6a3c22"), rgb("995a2c"), fine), .16, .08, 1.0 * fine)
    t.set(m * edge * step(.3, .5, fine) * .85, rgb("d2d5d3"), .62, .9, -.3)

    t.set(m * step(.48, .72, .5 * mid + .5 * t.noise(8, 2300, beta=2.0)) * .4, rgb("4a453e"), .28, .3)      # old oil and road dirt

    m = t.is_(WELD)                                            # ripples across the seam, straw and blue round it
    rip = .5 + .5 * np.sin(t.z * 5200 + 5 * mid)
    t.set(m, mix(rgb("4e4a48"), rgb("7f7b76"), rip), .42, .8, 2.2 * rip); t.set(m * step(.55, .7, big) * .7, rgb("5c351d"), .15, .1)

    m = t.is_(WOOD)
    grain = t.noise(5, 3000, beta=1.5, stretch=(16, 1), low=2); ring = .5 + .5 * np.sin((t.y * 620 + 5 * t.noise(6, 900, beta=2.4)) * 2)
    t.set(m, mix(rgb("4e3426"), rgb("8a6242"), np.clip(.55 * grain + .3 * ring + .15 * fine, 0, 1)), .34 + .14 * grain, 0, 1.6 * grain)
    t.set(m * step(.45, .8, big) * .6, rgb("35251a"), .42)                  # sweat
    t.set(m * edge * .5, rgb("a8855e"), .3); t.set(m * step(.80, .9, hair) * .6, rgb("20140c"), .2, 0, -1.6)

    m = t.is_(TAPE)
    t.set(m, mix(rgb("3a3c3f"), rgb("55575a"), mid), .5 - .2 * fine, 0, 1.1 * mid); t.set(m * step(.5, .9, big) * .5, rgb("6a604f"), .15)

    m = t.is_(CLOTH)
    wx, wy = np.sin(t.u * 7000), np.sin((t.v + t.x * .5) * 7000); weave = .5 + .25 * (wx + wy)
    t.set(m, mix(rgb("83765e"), rgb("b8a983"), .5 * weave + .5 * mid), .1, 0, 1.6 * weave + 2.2 * big)
    t.set(m * step(.35, .75, .6 * big + .4 * mid) * .5, rgb("5b4c39"), .12); t.set(m * step(.68, .82, mid) * .3, rgb("4a3a2b"), .16)

    t.set(t.is_(RED), mix(rgb("7f221a"), rgb("b2362a"), mid), .42, 0, .5 * fine)
    t.set(t.is_(WIRE), rgb("74787a"), .5, .9); t.set(t.is_(BORE), rgb("0b0b0c"), .25, .4)
    m = t.is_(BRASS); t.set(m, mix(rgb("9c7430"), rgb("c79d4c"), fine), .62, .95); t.set(m * step(.55, .8, mid) * .6, rgb("5a4422"), .35, .7)
    return big, mid, fine, hair, grime, edge


def finish(t, grime, amount=.5):
    t.set(np.clip(grime * amount, 0, 1) * (1 - .6 * t.is_(BORE)), rgb("2b251e"), .16, .05)
    t.save()


def smg():
    t = Gun("Smg"); big, mid, fine, hair, grime, edge = common(t); up = .078
    pipe = t.is_(PIPE)
    # Heat colours on the drilled sleeve and beside the welds.
    r = np.hypot(t.x, t.y - up); sleeve = pipe * (t.z > .213) * (t.z < .31) * (r < .02)
    k = step(.23, .31, t.z) * (.6 + .4 * mid)
    t.set(sleeve * k * .75, mix(rgb("5d4a35"), rgb("3a3f58"), step(.35, .75, mid)), .42, .8)
    for z in (.1945,):
        d = np.abs(t.z - z); t.set(pipe * (r > .017) * step(.013, .004, d) * .7, rgb("4e4256"), .45, .8); t.set(pipe * (r > .017) * step(.018, .013, d) * step(.008, .013, d) * .6, rgb("7b6236"), .5, .85)
    # The bolt is the one clean thing on it.
    m = t.is_(BLADE); t.set(m, mix(rgb("8f9394"), rgb("b9bcbc"), hair), .66 + .1 * hair, .97, .25 * hair); t.set(m * step(.6, .8, mid) * .5, rgb("2d2924"), .5, .4)
    # A count scratched into the pipe on the left, four strokes and one across: made by hand, no letters.
    left = pipe * (t.x > 0) * (r > .0185)
    for i in range(9):
        zc = -.052 + i * .0042 + (.004 if i > 4 else 0); lean = .06 * ((i * 7) % 5 - 2)
        d = np.abs(t.z - zc - lean * (t.y - up)); mark = left * step(.0007, .0003, d) * step(.0085, .0075, np.abs(t.y - up - .001))
        t.set(mark, rgb("c0c2bf"), .6, .95, -2.5)
    # A dab of pale paint on the tip of the front post, on the side the shooter sees: without it the post is lost at night.
    grime = grime * (1 - (t.z > .29) * (np.abs(t.x) < .0025) * (t.y > .1095))
    t.set(t.is_(DARK) * (t.z > .29) * (np.abs(t.x) < .0025) * (t.N[..., 2] < .3) * step(.1100, .1106, t.y + .0005 * mid), rgb("e6e0c6"), .3, 0)
    finish(t, grime, .4)


def machete():
    t = Gun("Machete"); big, mid, fine, hair, grime, edge = common(t)
    m = t.is_(BLADE); z = t.z
    line = np.array([(.072, .0165, -.0140), (.10, .0180, -.0215), (.14, .0195, -.0255), (.19, .0210, -.0285), (.24, .0220, -.0325), (.29, .0225, -.0385), (.34, .0220, -.0450), (.38, .0205, -.0490), (.41, .0175, -.0495), (.435, .0120, -.0460), (.455, .0040, -.0385), (.47, -.007, -.029), (.48, -.0165, -.0215)])
    spine, lip = np.interp(z, line[:, 0], line[:, 1]), np.interp(z, line[:, 0], line[:, 2]); up = t.y - lip          # height above the edge
    high = np.clip(up / (spine - lip), 0, 1)                                                              # 0 at the edge, 1 at the spine
    # Bare steel: grinding marks along the blade, shallow hammer dents under them.
    dents = t.noise(11, 700, beta=1.2, low=6)
    draw = noise(1024, 31, beta=.7, stretch=(60, 1)); g = cv2.remap(draw, np.mod(z * 2600, 1023).astype(np.float32), np.mod(t.y * 9000 + t.seed * 300, 1023).astype(np.float32), cv2.INTER_LINEAR)
    t.set(m, mix(rgb("9a9d9f"), rgb("cbcdcd"), np.clip(.5 + 1.3 * (.65 * g + .35 * mid - .5), 0, 1)), .45 + .17 * g, .88, 1.1 * dents + .8 * g)
    t.set(m * step(.55, .8, .5 * big + .5 * mid) * .35, rgb("8f9191"), .46, .88)                            # dull handling marks
    # Rust in patches, only by the ferrule and along the spine.
    place = np.maximum(step(.17, .085, z), .95 * step(.66, .97, high))
    patch = t.noise(12, 2600, beta=1.9); rust = m * step(.60, .72, .62 * patch + .38 * place + .1 * (fine - .5)) * (place > .02)
    t.set(rust * .85, mix(rgb("55301b"), rgb("96562b"), .5 * fine + .5 * mid), .2, .12, 1.0 * fine)
    # The ground bevel, then the honed edge as one bright line.
    bevel = m * step(.0125 + .002 * (mid - .5), .0105, up)
    t.set(bevel, mix(rgb("c6c9c9"), rgb("dddfde"), g), .54 + .10 * g, .95, .5 * g)
    t.set(m * np.exp(-((up - .0118) / .0005) ** 2) * .8, rgb("6c6f70"), .42, .9)                            # where bevel meets flat
    hone = m * step(.0052, .0040, up); t.set(hone, mix(rgb("e4e6e5"), rgb("f2f3f1"), g), .5, .5)          # less metal: the line must catch light from any side
    t.set(m * edge * (up > .012) * .7, rgb("d4d6d5"), .6, .95)
    # A few dried, faded spots of blood.
    spots = np.zeros_like(z); splash = t.noise(16, 5200, beta=1.7)
    for sx, sz, sy, sr in ((1, .335, -.012, .0100), (1, .362, -.024, .0050), (1, .300, -.004, .0035), (1, .255, -.012, .0028), (-1, .392, -.016, .0085), (-1, .350, -.006, .0040), (-1, .285, -.018, .0030)):
        d = np.hypot((z - sz) * .6, t.y - sy) / sr + 2.0 * (splash - .5) + .5 * (fine - .5); spots = np.maximum(spots, step(1.05, .7, d) * (np.sign(t.x) == sx))
    t.set(m * spots * (.35 + .5 * mid), rgb("561c18"), .3, .3, .2)
    flat = (m > 0) & t.on; print("BLADE rust %.1f%% blood %.1f%%" % (100 * (rust[flat] > .4).mean(), 100 * (spots[flat] > .4).mean()))
    finish(t, grime * (1 - .7 * m), .5)


if __name__ == "__main__":
    for name in sys.argv[1:] or ("Smg", "Machete"):
        {"Smg": smg, "Machete": machete}[name]()
