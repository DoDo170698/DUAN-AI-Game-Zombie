"""Paints everything loot_build.py modelled: python -I tools/blender/loot_textures.py [item...]
Noise and distance along the surface, and a few signs drawn here: no photo, no lettering, no maker's mark. BC sRGB, N OpenGL,
MOS = metal, AO, 0, smoothness. The tin gets three sheets, one for each kind of round."""
import math, os, sys
import numpy as np
from PIL import Image
import cv2
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from env_textures import mix, normal, rgb, step
from pickup_textures import art
from weapons2_textures import CLOTH, DARK, Gun, WOOD, WORK, common

GLASS, PAPER, NYLON, CAN, OLIVE, GOLD, BRAID = range(12, 19)
THINGS = ("Molotov", "Firecracker", "Vest", "Drink", "Silencer", "AmmoTin")


class Loot(Gun):
    def state(self):
        return [a.copy() for a in (self.bc, self.h, self.sm, self.me)]

    def back(self, state):
        self.bc, self.h, self.sm, self.me = (a.copy() for a in state)

    def save(self, kind=""):
        name = ("Gear_" if self.name in THINGS else "Weapon_") + self.name
        out = os.path.join(WORK, name); os.makedirs(out, exist_ok=True); on = self.on
        fill = lambda a: self.dilate(a, on); h = fill(self.h)
        maps = {"BC": self.bc, "MOS": np.dstack([self.me, .2 + .8 * np.where(on, self.ao, 1), np.zeros_like(self.me), self.sm]), "N": normal(h, 1.0)}
        rim = cv2.erode(on.astype(np.uint8), np.ones((5, 5), np.uint8)) == 0; maps["N"][rim] = (.5, .5, 1)
        for k, a in maps.items():
            Image.fromarray((np.clip(fill(a), 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(out, f"T_{name}{kind}_{k}.png"), compress_level=6)
        print("TEX", name + kind, "coverage %.2f" % on.mean(), "surfaces", np.unique(self.id).tolist())


def paint(t, base=("4a5138", "5d6547"), dirt=.4):
    """What every item has in common, and the surfaces the two older guns do not have."""
    big, mid, fine, hair, grime, edge = common(t)
    t.h = t.h * (1 - .7 * t.is_(DARK))                          # machined steel, not the rough blacking of the submachine gun
    m = t.is_(OLIVE)                                            # army paint: dull, chipped to primer and steel at the edges
    t.set(m, mix(rgb(base[0]), rgb(base[1]), .6 * mid + .4 * big), .30 + .08 * fine, .02, .5 * fine)
    chip = m * step(.42, .62, edge * .9 + .35 * (mid - .5) + .25 * (fine - .5))
    t.set(chip, mix(rgb("6f6b62"), rgb("a8a69f"), fine), .5, .85, -1.0); t.set(m * step(.70, .84, .5 * mid + .5 * fine) * .8, rgb("6b4128"), .18, .1, .7 * fine)
    t.set(m * step(.55, .8, hair) * .25, rgb("7d8465"), .36)
    m = t.is_(BRAID); t.set(m, mix(rgb("5f5546"), rgb("8d8068"), .5 + .5 * np.sin((t.u + t.v) * 4200)), .15, 0, 1.4 * np.sin((t.u + t.v) * 4200))
    m = t.is_(GOLD); t.set(m, mix(rgb("a97a22"), rgb("e2b954"), fine), .55 + .2 * mid, .8, .8 * fine)
    m = t.is_(PAPER)                                            # tissue paper rolled by hand
    wrinkle = t.noise(21, 5200, beta=1.5, stretch=(5, 1))
    t.set(m, mix(rgb("8e1417"), rgb("c9262a"), .55 * mid + .45 * wrinkle), .22 + .12 * wrinkle, 0, 1.6 * wrinkle); t.set(m * step(.62, .85, big) * .4, rgb("d9595a"), .15)
    return big, mid, fine, hair, np.clip(grime * dirt, 0, 1), edge


def close(t, grime):
    t.set(grime, rgb("2b251e"), .16, .05)


def launcher(t):
    p = paint(t, dirt=.4); m = t.is_(WOOD)
    # Walnut, oiled by hands: a step darker and redder than the chair leg of the submachine gun.
    t.bc = mix(t.bc, t.bc * np.array([.80, .66, .56], np.float32), m); t.sm = t.sm + .10 * m
    metal = step(.3, .7, t.me); t.bc = mix(t.bc, t.bc * np.array([.42, .43, .47], np.float32), metal)        # parkerised, not bare
    close(t, p[4]); t.save()


def crossbow(t):
    big, mid, fine, hair, grime, edge = paint(t, dirt=.4); m = t.is_(DARK) * (t.z > .20) * (np.abs(t.x) > .03)
    t.set(m * step(.45, .7, .6 * big + .4 * mid) * .7, mix(rgb("6b3d22"), rgb("8f5229"), fine), .18, .1, .8 * fine)        # springs rust
    metal = step(.3, .7, t.me); t.bc = mix(t.bc, t.bc * .62, metal); m = t.is_(WOOD); t.bc = mix(t.bc, t.bc * np.array([.84, .78, .72], np.float32), m)
    close(t, grime); t.save()


def revolver(t):
    big, mid, fine, hair, grime, edge = paint(t, dirt=.35); m = t.is_(DARK)
    # Blued steel instead of rough blacking; the edges are worn bright.
    t.set(m, mix(rgb("303338"), rgb("474b52"), .5 * mid + .5 * hair), .56 + .10 * hair, .72, .15 * fine)
    t.set(m * step(.35, .6, edge * .9 + .3 * (mid - .5)), rgb("b4b5b3"), .64, .92); t.set(m * step(.72, .86, .5 * big + .5 * fine) * .5, rgb("5b3a26"), .22, .3)
    m = t.is_(WOOD); t.bc = mix(t.bc, t.bc * np.array([.60, .50, .46], np.float32), m); t.sm = t.sm + .14 * m
    # Checkered cheeks.
    along = t.y * 1.0 + t.z * .36; check = np.maximum(np.abs(np.sin((along + t.z * .9) * 1750)), np.abs(np.sin((along - t.z * .9) * 1750)))
    t.set(m * step(-.004, -.010, t.y) * step(-.050, -.044, t.y) * step(.92, .99, check) * .7, rgb("1c0f09"), .3, 0, -2.0)
    close(t, grime); t.save()


def lmg_kit(t):
    p = paint(t, ("2c2d2a", "3b3c38"), .4); close(t, p[4]); t.save()


def molotov(t):
    big, mid, fine, hair, grime, edge = paint(t, dirt=.35); m = t.is_(GLASS); y = t.y; around = np.arctan2(t.z, t.x)
    full = step(.151, .148, y + .0015 * np.sin(around * 2))
    t.set(m, mix(mix(rgb("6b3a12"), rgb("8a521c"), mid), mix(rgb("2a1206"), rgb("3f1d0a"), mid), full), .93 - .06 * fine, 0, 0)
    t.set(m * np.exp(-((y - .1495) / .0011) ** 2) * .8, rgb("a5672a"), .93)                                                # surface of the petrol
    t.set(m * step(.0065, .0035, y) * .6, rgb("120803"), .7); t.set(m * step(.60, .8, .7 * big + .3 * mid) * .35, rgb("7b6a55"), .5)
    # What is left of a paper label.
    torn = step(.044 + .004 * (mid - .5), .046 + .004 * (mid - .5), y) * step(.104 + .012 * (big - .5) + .006 * np.sin(around * 5), .101 + .012 * (big - .5) + .006 * np.sin(around * 5), y) * step(1.75 + .3 * (mid - .5), 1.68 + .3 * (mid - .5), np.abs(around)); label = m * torn
    t.set(label, mix(rgb("b9ab8c"), rgb("d8ccb0"), .5 * mid + .5 * fine), .12, 0, 1.2); t.set(label * np.maximum(step(.0520, .0512, np.abs(y - .0750) + .030), 0) * 0, rgb("7f221a"), .2)
    t.set(label * step(.0262, .0256, np.abs(y - .0735)) * step(.0236, .0242, np.abs(y - .0735)) * .8, rgb("8a2a1f"), .15)
    t.set(label * step(.50, .75, .5 * big + .5 * fine) * .55, rgb("77634a"), .15)
    m = t.is_(CLOTH); t.set(m, mix(rgb("a79f8d"), rgb("cfc8b6"), .6 * mid + .4 * fine), .12, 0, 1.2 * mid); t.set(m * step(.236, .246, y + .006 * (mid - .5)) * .9, rgb("241d17"), .1)
    t.set(m * step(.205, .185, y + .02 * (big - .5)) * .55, rgb("6d5a38"), .45); close(t, grime * (1 - m)); t.save()


def firecracker(t):
    p = paint(t, dirt=.3); close(t, p[4]); t.save()


def vest(t):
    big, mid, fine, hair, grime, edge = paint(t, dirt=.45); m = t.is_(NYLON)
    a, b = np.sin(t.u * 5200), np.sin(t.v * 5200); weave = .5 + .25 * (a * np.sign(b) + b * np.sign(a)); tone = .5 + .5 * np.sin(t.seed * 37)
    t.set(m, mix(mix(rgb("2f3229"), rgb("43473a"), .55 * weave + .45 * mid), rgb("3a3a31"), .35 * tone), .16 + .06 * weave, 0, 1.5 * weave + 1.4 * big)
    t.set(m * step(.55, .85, .6 * big + .4 * mid) * .45, rgb("5e5a47"), .1); t.set(m * edge * step(.35, .6, mid) * .5, rgb("7a7762"), .1)
    t.set(t.is_(DARK), rgb("1d1e1f"), .45, 0); close(t, grime); t.save()


def drink(t):
    big, mid, fine, hair, grime, edge = paint(t, dirt=.3); m = t.is_(CAN); lying = t.seed > .35
    e, f, at = np.array([.62, 0, .785]), np.cross([.62, 0, .785], [0, 1, 0]), np.array([.010, .0262, -.052])
    d = t.P - at; along = np.where(lying, d @ e, t.y); turn = np.where(lying, np.arctan2(d @ f, d[..., 1]), np.arctan2(t.z, t.x + .026) - 1.1)
    turn = np.mod(turn + math.pi, 2 * math.pi) - math.pi; u = turn * .0262; v = along - .066
    t.set(m, mix(rgb("c28f1f"), rgb("e9bd45"), .5 * hair + .5 * step(-.05, .06, v)), .66 + .06 * fine, .72, .1 * fine)
    wave = .012 * np.sin(u * 95 + 1.0)
    t.set(m * step(.0135, .0125, np.abs(v + .034 - wave)), rgb("a3161a"), .62, .35); t.set(m * step(.0010, .0004, np.abs(np.abs(v + .034 - wave) - .0152)), rgb("f0e6cc"), .5, .1)
    # A bolt of lightning in a red disc, on two sides.
    bolt = art((.05, .06), lambda q, c: q.polygon([c(*p) for p in ((.004, .017), (-.0085, -.001), (-.001, -.001), (-.004, -.017), (.0085, .0035), (.001, .0035))], fill=255))
    for side in (0, math.pi):
        x = (np.mod(turn - side + math.pi, 2 * math.pi) - math.pi) * .0262; r = np.hypot(x, v - .014)
        t.set(m * step(.0208, .0200, r), rgb("a3161a"), .62, .35); t.set(m * step(.0009, .0004, np.abs(r - .0218)), rgb("f0e6cc"), .5, .1); t.set(m * bolt(x, v - .014), rgb("f4d676"), .6, .5)
    t.set(m * step(.66, .8, .6 * mid + .4 * fine) * .3, rgb("6e5a2e"), .3, .3); close(t, grime); t.save()


def silencer(t):
    p = paint(t, dirt=.4); close(t, p[4]); t.save()


SIGNS = {
    # Drawn in metres round the middle of the side of the tin: a flame, a burst, an arrow through a plate.
    "Fire": lambda q, c: (q.polygon([c(*p) for p in ((0, .034), (.006, .020), (.014, .012), (.0175, .001), (.0165, -.012), (.010, -.022), (0, -.026), (-.010, -.022), (-.0165, -.012), (-.0170, -.001), (-.012, .008), (-.0085, .0035), (-.0050, .016))], fill=255),
                          q.polygon([c(*p) for p in ((.001, .006), (.0065, -.004), (.0070, -.013), (.0005, -.0195), (-.0065, -.0135), (-.0060, -.005))], fill=0)),
    "Blast": lambda q, c: (q.polygon([c((.031 if k % 2 == 0 else .0145) * math.sin(k * math.pi / 8), (.031 if k % 2 == 0 else .0145) * math.cos(k * math.pi / 8)) for k in range(16)], fill=255),
                           q.ellipse((*c(-.0062, .0062), *c(.0062, -.0062)), fill=0)),
    "Pierce": lambda q, c: (q.polygon([c(*p) for p in ((-.036, .0040), (.012, .0040), (.012, .0125), (.036, 0), (.012, -.0125), (.012, -.0040), (-.036, -.0040))], fill=255),
                            q.rectangle((*c(-.0075, .0270), *c(-.0015, .0075)), fill=255), q.rectangle((*c(-.0075, -.0075), *c(-.0015, -.0270)), fill=255)),
}


def ammo_tin(t):
    big, mid, fine, hair, grime, edge = paint(t, dirt=.45); plain = t.state(); m = t.is_(OLIVE); side = m * (np.abs(t.N[..., 0]) > .6); lid = m * (t.N[..., 1] > .7) * (t.y > .13)
    for kind, (paint_, ink) in {"Fire": (("b03a16", "d0531f"), "f2e7cf"), "Blast": (("c08a17", "e0ad2f"), "1d1b18"), "Pierce": (("2c5f86", "3f7ea9"), "f0ece0")}.items():
        t.back(plain); worn = 1 - .9 * step(.40, .62, edge * .9 + .35 * (mid - .5) + .30 * (fine - .5)) - .55 * step(.74, .86, .5 * hair + .5 * fine)
        band = m * step(.0225, .0232, t.y) * step(.1040, .1033, t.y)
        t.set(band * np.clip(worn, 0, 1), mix(rgb(paint_[0]), rgb(paint_[1]), .6 * mid + .4 * big), .36 + .08 * fine, 0, .4 * fine)
        t.set(lid * step(.068, .067, np.abs(t.z)) * step(.034, .033, np.abs(t.x)) * np.clip(worn, 0, 1), mix(rgb(paint_[0]), rgb(paint_[1]), mid), .36, 0)
        sign = art((.10, .09), SIGNS[kind])
        s = sign(np.where(t.x > 0, -t.z, t.z), t.y - .0635) * side + sign(-t.z, t.x) * lid
        t.set(s * np.clip(worn, 0, 1), rgb(ink), .34, 0, .3); close(t, grime); t.save(kind)


if __name__ == "__main__":
    makers = {"Launcher": launcher, "Crossbow": crossbow, "Revolver": revolver, "LmgKit": lmg_kit, "Molotov": molotov, "Firecracker": firecracker, "Vest": vest, "Drink": drink, "Silencer": silencer, "AmmoTin": ammo_tin}
    for name in sys.argv[1:] or makers:
        makers[name](Loot(name))
