"""Repaints the seven special zombies with the skin, the worn cloth and the blood of zombie_paint.py, each in a way of its own.

    python -X utf8 -I tools/zombie_mesh.py Male_Adult_01 Male_Adult_05 Female_Adult_05 Special_Mannequin      (once: the meshes)
    python -X utf8 -I tools/zombie_special.py Helmet [Speaker ...] --out <folder> [--fast]

Starts from the maps of 0.6.2 (tools/blender/special_*textures.py painted them, on top of the ordinary bodies of that time) and hands them on under
the same names. They have to lie in .tmp/v07/zombie/goc-062/<Name>/, or wherever GZ_062 says: BC, N, MOS and ID of Special_*, BC and MOS of
the four bodies, all from git (tag v0.6.2, Assets/GameZombie/Art/Characters/Zombies). With them the special one's own things can be told
apart. Their atlas is that of an ordinary body squeezed into the left three quarters; the right quarter, the gear, stays as it is, and so do
lamps (E) and the channels R, G and A of the ID. What the special one wears itself keeps its cut and its colours and is worn, dirtied and bled
on like the rest. The dummy has an atlas of its own. Same input, same seed, same result.
"""
import importlib.util
import os
os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
spec = importlib.util.spec_from_file_location("zombie_paint", HERE / "zombie_paint.py")
zp = importlib.util.module_from_spec(spec)
spec.loader.exec_module(zp)
F, S, W, LUMA, rgb, step, band, mix, tint, blur, clip = zp.F, zp.S, zp.S * 3 // 4, zp.LUMA, zp.rgb, zp.step, zp.band, zp.mix, zp.tint, zp.blur, zp.clip


PLAIN = Path(os.environ.get("GZ_062") or zp.ROOT / ".tmp/v07/zombie/goc-062")


def source(name, kind):
    """A map as it was in 0.6.2."""
    return Image.open(PLAIN / name / f"T_{name}_{kind}.png")


def wide(a):
    """The left three quarters of a special atlas as the atlas of the body it wears."""
    return cv2.resize(a[:, :W], (S, S), interpolation=cv2.INTER_CUBIC)


def narrow(a):
    return cv2.resize(a, (W, S), interpolation=cv2.INTER_AREA)


class Guest:
    """What zombie_paint.paint_body asks a special zombie for."""
    seed, locks, use, fresh = 100, np.array((.105, .088, .078), F), {}, 1.0

    def __init__(self, short):
        self.short, self.name = short, "Special_" + short

    def raw(self, k):
        """One of its maps as it was."""
        return np.asarray(source(self.name, k))

    def meet(self, c):
        self.c = c
        before = np.asarray(source(self.body, "BC").resize((W, S), Image.LANCZOS))
        bc = self.raw("BC")
        changed = wide((np.abs(bc[:, :W, :3].astype(np.int16) - before[..., :3]).max(2) > 14).astype(np.uint8) * 255) > 127
        self.same_alpha = np.abs(bc[:, :W, 3].astype(np.int16) - before[..., 3]) < 24
        cloth = c.cloth > .5
        self.bare = (wide(self.raw("ID")[..., 0]) > 127) & cloth               # clothes of the body that are gone: skin now
        own = np.zeros((S, S), bool)
        for l in np.unique(c.lab[cloth & c.inside]):
            m = (c.lab == l) & cloth
            if changed[m & c.inside].mean() > .35:
                own |= m
        self.own = own & ~self.bare
        self.picture = wide(bc[..., :3])
        c.skin = np.where(self.bare, F(1), c.skin)
        c.cloth = np.where(self.bare, F(0), c.cloth)
        self.grey = c.clean @ LUMA
        self.grey = np.where(self.bare, (self.picture @ LUMA) / F(255), self.grey).astype(F) if self.bare.any() else self.grey
        old = np.asarray(source(self.body, "MOS").resize((W, S), Image.LANCZOS))[..., 1].astype(F)
        mos = self.raw("MOS")
        self.shade_ = zp.pack(np.clip((wide(mos[..., 1].astype(F)) + 12) / (cv2.resize(old, (S, S), interpolation=cv2.INTER_LINEAR) + 12), .4, 1), np.uint8)
        print(f"  {self.name}: clothes of its own {self.own[c.inside].mean():.0%}, bare {self.bare[c.inside].mean():.0%} of the atlas", flush=True)
        self.prepare(c)

    def prepare(self, c):
        pass

    def plan(self, plans, bite):
        return dict(plans["A"])

    def dress(self, col):
        for a in range(0, S, 256):
            np.copyto(col[a:a + 256], self.picture[a:a + 256] / F(255), where=self.own[a:a + 256, :, None])

    def flesh(self, flesh):
        pass

    def last(self, res):
        pass

    @property
    def normal(self):
        n, mine, own = self.c.nrm, self.own | self.bare, wide(self.raw("N"))
        for q in zp.strips():
            np.copyto(n[q], own[q].astype(F) / F(127.5) - 1, where=mine[q][..., None])
        return n

    @property
    def metal(self):
        return wide(self.raw("MOS")[..., 0]).astype(F) / 255 * self.own

    def shine(self, smooth, ao):
        return np.where(self.own, wide(self.raw("MOS")[..., 3]).astype(F) / 255, smooth).astype(F), ao * zp.unpack(self.shade_)

    def leave(self, maps):
        """Back into the left three quarters."""
        out = {}
        for k, a in maps.items():
            raw = self.raw(k).copy()
            a = narrow(a)
            if k == "ID":
                raw[:, :W, 2] = a[..., 2]
            elif k == "BC":
                raw[:, :W, :3] = a[..., :3]
                raw[:, :W, 3] = np.where(self.same_alpha, a[..., 3], raw[:, :W, 3])
            else:
                raw[:, :W] = a
            if k in ("BC", "N"):                                               # every second step will do: no block compression keeps the last bit
                v = raw[:, :W, :3 if k == "BC" else 2]
                v[...] = np.minimum((v.astype(np.uint16) + 1) // 2 * 2, 255)
            out[k] = raw
        return out


class Helmet(Guest):
    """The rider in a sun jacket. Under the visor he has just eaten: from the mouth down the jacket, both hands."""
    body, seed = "Male_Adult_05", 510
    face = dict(tear=(24, -6, 18, 10, -30), gash=(-34, -34, 18, 5, 70), sore=((-38, -58, 6), (34, -52, 6)), stubble=.8, brow=1.1)
    tones = (rgb("#A19A80"), rgb("#7E8370"), rgb("#6C4650"))
    use = dict(worn=.55, dirt=.85, dust=.5, sweat=.6)

    def plan(self, plans, bite):
        return dict(plans["A"], mouth=30, hands={"L": 1.0, "R": .7}, chest=(1.0, .075))


class Speaker(Guest):
    """Sang until the ears burst: blood out of both ears and the corners of the mouth, the flowered shirt almost clean."""
    body, seed = "Male_Adult_01", 520
    face = dict(tear=(-26, -3, 13, 8, 24), gash=(26, -84, 13, 4, -20), sore=((-38, -44, 6), (39, 6, 5)), stubble=.4, brow=1.0)
    tones = (rgb("#98988A"), rgb("#76827A"), rgb("#62465A"))
    use = dict(worn=.7, dirt=.8)

    def plan(self, plans, bite):
        ears = tuple(((sx * .074, .075, .045), 15, (.05, .20), (.0010, .0030)) for sx in (-1, 1))
        return dict(plans["A"], mouth=9, face=.62, chest=None, hands={}, open=("tear",), springs=ears, rot=.5)


class Cable(Guest):
    """Burnt by the current: charred arms, branching burns, ash. Nothing fresh on him, only what the heat baked on."""
    body, seed = "Male_Adult_01", 530
    face = dict(tear=(25, -2, 17, 10, -18), gash=(-20, -86, 16, 5, 8), sore=((-36, -48, 9), (30, -66, 8), (-30, 12, 7)), stubble=0, brow=.5)
    tones = (rgb("#A09784"), rgb("#827A6C"), rgb("#5F4540"))
    fresh = 0.0

    def plan(self, plans, bite):
        return dict(plans["C"], face=.35, arms=(), rot=.35)

    def prepare(self, c):
        pic = self.picture.astype(F)
        pic /= 255
        g = pic @ LUMA
        body = (c.skin > .5) & ~c.mouth & ~c.eyeball
        front = c.head & (np.abs(c.z - c.lips[2] - .05) < .085) & (c.facing(1) < .2)
        blue = step(.05, .14, pic[..., 2] - pic[..., 0]) * body                # the live burns: they lie exactly under the lamps of the E map
        near = clip(blur(cv2.dilate(blue, np.ones((13, 13), np.uint8)), 3) * 1.3)
        burnt = step(.24, .11, g) * body * ~front
        scald = step(1.45, 1.9, pic[..., 0] / np.maximum(pic[..., 1], .02)) * step(.05, .12, g) * body * ~front
        self.mark = np.maximum(near, np.maximum(burnt * .96, scald * .8)) * body
        self.char = burnt * step(.16, .08, blur(g, 3))
        print(f"  burnt {burnt[c.inside].mean():.1%}, live {blue[c.inside].mean():.1%}", flush=True)

    def flesh(self, flesh):
        for q in zp.strips(zp.window(self.mark)):
            mix(flesh[q], self.picture[q].astype(F) / 255, self.mark[q])

    def shine(self, smooth, ao):
        smooth, ao = super().shine(smooth, ao)
        return smooth + (F(.20) - smooth) * self.char, ao


class Guard(Guest):
    """The old watchman: grey hair, deep furrows, hit on the head. It ran over the eye, along the nose and onto the light blue shirt."""
    body, seed = "Male_Adult_05", 540
    face = dict(tear=(33, 4, 10, 6, 30), gash=(-19, -92, 19, 7, -14), sore=((36, -46, 5), (-40, -20, 5)), stubble=.85, brow=1.0, old=1.7,
                beard=rgb("#8D8A83"), browed=rgb("#7E7B75"))
    tones = (rgb("#A59C8C"), rgb("#8A8880"), rgb("#6B4E5C"))
    locks = np.array((.235, .230, .222), F)
    fresh, use = .7, dict(worn=.8, dirt=.9, sweat=.9)

    def plan(self, plans, bite):
        head = (((-.021, .0, .098), 16, (.05, .17), (.0011, .0032)), ((-.012, .0, .088), 8, (.12, .26), (.0012, .0030)))
        return dict(plans["B"], fresh=.7, mouth=2, neck=0, arms=(), face=.10, hands={"R": .5}, open=("gash",), springs=head, chest=(1.0, .075), rot=.2)


class Showman(Guest):
    """The singer of the lottery show: powder on a dead face, the paint of the eyes has run, red all round the mouth and on the white shirt."""
    body, seed = "Male_Adult_05", 550
    face = dict(tear=(-23, -9, 21, 9, 38), gash=(37, -52, 12, 5, 80), sore=((34, -6, 5),), stubble=.35, brow=1.35)
    tones = (rgb("#B9AFA0"), rgb("#9C968C"), rgb("#7A5866"))
    use = dict(worn=.45, dirt=.6, dust=.4, sweat=.3, yarn=.3)

    def plan(self, plans, bite):
        return dict(plans["A"], mouth=34, face=1.0, hands={"R": .8}, chest=(1.0, .075), rot=.2)

    def prepare(self, c):
        k = c.scale
        r = np.random.default_rng(self.seed)
        starts, rim = [], np.zeros((S, S), F)
        for ux, uy in c.info["eyes"]:
            e = np.sqrt(((zp.XX - ux) / (31 * k)) ** 2 + ((zp.YY - uy) / (15 * k)) ** 2)
            rim = np.maximum(rim, band(e, .86, 1.32, .16))
            starts += [c.p[int(uy + r.uniform(11, 17) * k), int(ux + r.uniform(-24, 24) * k)] for _ in range(8)]
        q, rad = c.run(np.array(starts), self.seed + 1, (.02, .085), (.0009, .0022), .5)
        run = c.stamp(q, rad)
        face = c.lab == c.lab[c.info["mouth"][1], c.info["mouth"][0]]
        self.kohl = zp.pack(clip(.82 * rim + .78 * step(.05, .75, run)) * face, np.uint8)

    def last(self, res):
        mix(res, rgb("#141115"), zp.unpack(self.kohl))


class Porter(Guest):
    """The street seller under the pole: old, dried blood on the chin and one sleeve, mud up to the knees, hollow cheeks."""
    body, seed = "Female_Adult_05", 560
    face = dict(tear=(-19, 5, 15, 8, -22), gash=(30, -40, 17, 5, -64), sore=((-34, -50, 7), (26, -86, 5)), stubble=0, brow=.8, old=1.35)
    tones = (rgb("#A69D7E"), rgb("#87836A"), rgb("#6A4A48"))
    fresh, use = .15, dict(worn=.8, dirt=1.0, sweat=.8)

    def plan(self, plans, bite):
        return dict(plans["C"], fresh=.15, mouth=16, face=.75, arms=("armL",), hands={"L": .45}, open=(), rot=.7)


class Shell(zp.Canvas):
    """The mannequin shares no picture with a body: its own mesh in its own atlas, a pixel to a millimetre."""
    edge = .0011

    def __init__(self, name, seed):
        d = np.load(zp.zo.OUT / "src" / f"{name}.npz")
        nor, free = zp.shape(d["pos"], d["tri"])
        img, lab = zp.zo.raster(d["tri"], d["uv"], np.c_[d["pos"], nor, free], zp.zo.islands(d["tri"], d["uv"]))
        self.inside = lab >= 0
        near = ndimage.distance_transform_edt(~self.inside, return_distances=False, return_indices=True)
        img, self.lab = img[near[0], near[1]], lab[near[0], near[1]].astype(np.int16)
        self.p = img[..., :3].copy()
        self.n = zp.norm(img[..., 3:6].copy())
        self.open = clip(img[..., 6])
        self.x, self.y, self.z = (self.p[..., i] for i in range(3))
        self.pick = np.flatnonzero(self.inside.ravel()).astype(np.int32)
        self.tree = cKDTree(self.pts, leafsize=32, balanced_tree=False)
        self.vol = zp.zo.Space(seed)


def mannequin(out):
    """The dummy from the dress shop: old fibreglass, chipped and scratched, rain streaks and dust, and what is inside has seeped out of the cracks."""
    name, seed = "Special_Mannequin", 570
    c = Shell(name, seed)
    raw = {k: np.asarray(source(name, k)) for k in ("BC", "N", "MOS", "ID")}
    res = raw["BC"][..., :3].astype(F) / 255
    metal, smooth = raw["MOS"][..., 0].astype(F) / 255, raw["MOS"][..., 3].astype(F) / 255
    r, g, b = res[..., 0], res[..., 1], res[..., 2]
    cloth = (raw["ID"][..., 1] > 20) | ((r - g > .30) & (b - g > .08))         # blouse, shorts and the scarf round the head
    cracked = (res @ LUMA < .16) & ~cloth & (metal < .3)
    plastic = (~cloth & (metal < .3) & ~cracked & (g < .86)).astype(F)
    c.cloth = cloth.astype(F)
    wide_, mid, small, fine = c.cloud(.22), c.cloud(.06), c.cloud(.02), c.cloud(.012, 2)
    print(f"  plastic {plastic[c.inside].mean():.0%}, cloth {cloth[c.inside].mean():.0%}, cracks {cracked[c.inside].mean():.1%}", flush=True)
    # the shell: yellowed, sun on the shoulders, a lighter patch where something was stuck on
    tint(res, (.90, .885, .80), plastic * (.65 + .35 * wide_))
    mix(res, rgb("#B9AE94"), plastic * .40 * step(.55, .9, wide_) * step(.2, .8, c.facing(2) + .4))
    rng = np.random.default_rng(seed)
    # rain and dust ran down it in the yard behind the shop
    top = c.pts[(c.pts[:, 2] > .3)]
    q, rad = c.run(top[rng.choice(len(top), 260)], seed + 2, (.06, .34), (.0012, .0042), .12, .0016, .8)
    dirty = c.stamp(q, rad)
    tint(res, (.60, .53, .43), .55 * step(.1, .9, dirty) * (.4 + .6 * mid))
    del q, rad, top
    hidden = clip(1.25 - c.open * 1.25)
    tint(res, (.42, .35, .27), clip(.9 * hidden * (.5 + .8 * mid) + .55 * step(.55, .85, .6 * mid + .4 * small) * step(.35, .75, wide_)))
    mix(res, rgb("#7B6C55"), .55 * step(.25, .02, c.z + .10 * (mid - .5)))
    # paint chipped off down to the grey filler, scratches from being dragged
    flake = .60 * small + .32 * mid + .08 * fine + .10 * step(.6, .9, wide_)
    chip = step(.40, .62, blur(step(.79, .83, flake) * plastic, 1.6)) * plastic        # blurred first: a lone dot is a point of the noise's grid
    rim = clip(2.2 * blur(chip, 1.4)) * (1 - chip) * plastic
    mix(res, rgb("#77706A") * (.8 + .4 * fine)[..., None], .92 * chip)
    mix(res, rgb("#E3D6BE"), .45 * rim)
    u = np.where(np.abs(c.facing(0)) > .7, c.y, c.x)
    down = step(.72, .86, zp.look(zp.sheet(seed + 5, 150, 4), .60, u + .25 * c.z, c.z)) * step(.50, .75, mid)
    over = step(.72, .86, zp.look(zp.sheet(seed + 6, 4, 150), .60, u, c.z + .2 * u)) * step(.50, .25, mid)
    scratch = np.maximum(down, over) * plastic * step(.40, .70, small)
    del down, over
    mix(res, rgb("#EADFC9"), .40 * scratch)
    h = -1.8 * chip - .9 * scratch + .25 * (fine - .5) * plastic
    # clothes out in the weather for weeks
    pale = clip((res @ LUMA)[..., None] * 1.12 + .06) * np.array((1, .985, .94), F)
    mix(res, pale, cloth * (.30 + .30 * step(.3, .9, c.facing(2))))
    tint(res, (.52, .46, .37), cloth * .80 * clip(step(.42, .9, .5 * wide_ + .3 * mid + .2 * small) + .7 * hidden))
    # it seeps out of the cracks, and the hands have been at work
    leak = np.flatnonzero((cracked & c.inside).ravel()[c.pick] & (c.pts[:, 2] > .25))
    q, rad = c.run(c.pts[rng.choice(leak, 90)], seed + 7, (.03, .20), (.0009, .0030), .35)
    blood = c.stamp(q, rad)
    wrist = step(.47, .56, np.abs(c.x) + .07 * (mid - .5)) * (c.z > .75)
    blood = np.maximum(blood, wrist * step(.34, .62, .55 * small + .45 * mid) * (.35 + .65 * step(.3, .8, small)))
    fall = c.around(c.p[c.at(0, -.13, 1.22)[::-1]], .20, 190, seed + 8, (0, -1, .1))
    blood = np.maximum(blood, c.stamp(fall, rng.pareto(2.0, len(fall)).clip(0, 7) * .0010 + .0008))
    q, rad = c.run(fall[rng.choice(len(fall), 14)], seed + 9, (.05, .24), (.0010, .0032), .3, .0016, .9)
    blood = np.maximum(blood, c.stamp(q, rad))
    blood = np.where(cloth, step(.10, .72, blur(blood, 2.4)) * .85, blood)
    thin, core = step(.02, .34, blood), step(.42, .92, blood)
    juice = res * np.array((.52, .22, .17), F) + rgb("#5E1D12") * F(.22)
    mix(juice, rgb("#4E0F0B"), core)
    mix(juice, rgb("#3C110C") * (.6 + .8 * (res @ LUMA))[..., None], cloth.astype(F))
    mix(res, juice, thin * .92)
    smooth -= plastic * (.30 * step(.35, .8, mid) + .25 * hidden + .20 * dirty)
    smooth = np.where(chip > .5, F(.18), smooth)
    smooth += (F(.72) - F(.35) * cloth - smooth) * (.35 * step(.05, .35, blood) + .60 * core)
    sx, sy = c.slope(h)
    n = raw["N"].astype(F) / F(127.5) - 1
    n[..., 0] += sx; n[..., 1] += sy
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-4)
    byte = lambda a: (clip(a) * 255 + .5).astype(np.uint8)
    mos = raw["MOS"].copy()
    mos[..., 3] = byte(clip(smooth, .05, .95))
    tag = (~cloth & (metal < .3) & (g >= .86))                                 # the price tag and its string stay readable
    res[tag] = raw["BC"][tag][:, :3] / F(255) * F(.86)
    zp.save(Path(out) / name, name, {"BC": np.dstack((byte(res), raw["BC"][..., 3])), "N": byte(n * .5 + .5), "MOS": mos, "ID": raw["ID"].copy()})
    print("  saved, at most", zp.memory()[1], "MB", flush=True)


ALL = {k.__name__: k for k in (Helmet, Speaker, Cable, Guard, Showman, Porter)}


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    a = sys.argv[1:]
    i = a.index("--out")
    out, a = a[i + 1], a[:i] + a[i + 2:]
    for name in [n for n in a if not n.startswith("--")] or [*ALL, "Mannequin"]:
        if name == "Mannequin":
            mannequin(out)
            continue
        guest = ALL[name](name)
        print(name, flush=True)
        zp.paint_body(guest.body, out, "A", guest)


if __name__ == "__main__":
    main()
