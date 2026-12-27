"""Paints the atlases of Bầu Sô, his cart and Ông Gác: python -I tools/blender/special_boss_textures.py Showman|Guard|Cart
Emission uses four colours in blocks (pink, cyan, yellow, green), so the shader can blink them by colour. No logos, no names."""
import os, sys
import cv2
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import special_textures as ST  # noqa: E402
from special_textures import Special, S, W, art, box, mix, noise, rgb, step, text_  # noqa: E402

PAL = np.stack([rgb(k) for k in ("ff2d6f", "18d8ff", "ffd21f", "46ff5a")])


def sequins(size, seed, atlas=True):
    """Overlapping round spangles in the plane of the cloth: brightness of each, its rim, and which ones are gone."""
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32); xx = xx / .75 if atlas else xx; a, b = xx / size, yy / (size * .8); a = a + .5 * (np.floor(b) % 2); ia, ib = np.floor(a).astype(int) % 512, np.floor(b).astype(int) % 512
    r = np.random.default_rng(seed).random((2, 512, 512)).astype(np.float32); d = np.hypot(a % 1 - .5, b % 1 - .35); return r[0][ib, ia], step(.62, .40, d), r[1][ib, ia]


def bulbs(t, sel, glow=1.0):
    k = np.floor(t.seed * 4 + .01).astype(int) % 4; c = PAL[k]; t.set(sel, .35 + .65 * c, .8); t.e = mix(t.e, c * glow, sel); t.crack = np.where(sel > .5, np.where(k % 2 == 0, .5, 1.0), 0 if t.crack is None else t.crack).astype(np.float32)          # ID alpha: 0 steady, .5 and 1 the two blinking groups


def showman():
    t = Special("Showman", "Male_Adult_05"); t.pad(); t.parts_id(); GLASS, FRAME, PLASTIC, FOAM, SATIN, BULB, GOLD, FRINGE, TAIL, WEB, CABLE, HAT, BAND, METAL = range(2, 16)
    I = lambda *k: np.isin(t.id, k).astype(np.float32) * ~t.body
    grime, fine, wear, mud, rip = t.noise3(63, .22), t.noise(64, 3000, beta=1.2), t.noise(65, 1500, beta=1.6), t.noise3(66, .30), t.noise3(67, .14)
    pick = t.pick; warm = lambda v: v["col"][0] > v["col"][1] * 1.08
    sleeve = pick(lambda v: v["cloth"] > .5 and v["x"] > .28 and v["zmin"] > .8); vest = pick(lambda v: v["cloth"] > .5 and v["zmin"] > .74 and v["x"] <= .28 and warm(v)); shirt = pick(lambda v: v["cloth"] > .5 and v["zmin"] > .74 and v["x"] <= .28 and not warm(v)); pants = pick(lambda v: v["cloth"] > .5 and v["zmin"] < .3 and v["zmax"] > .6); shoes = pick(lambda v: v["cloth"] > .5 and v["zmax"] < .3)
    coat = np.maximum(sleeve, vest); det = np.clip(t.detail, .55, 1.45)[..., None]
    bright, disc, gone = sequins(8.5, 5); bald = np.maximum(step(.60, .66, rip), (gone > .93) * 1.0) * coat
    base = mix(rgb("8f0f2e"), rgb("c4183f"), bright); base = mix(base, rgb("ff9fb0"), step(.86, .97, bright) * .85); t.set(coat, base * (.45 + .6 * disc)[..., None] * det, .55 + .35 * bright * disc, .5 * disc, .9 * disc + .8 * bright)
    t.set(bald, rgb("2a0f16") * det, .12, 0, -.6); t.set(coat * step(.65, .69, rip) , rgb("120a0c"), .1)
    cuff = sleeve * (np.abs(t.x) > .535); t.set(cuff, mix(rgb("b58a2a"), rgb("e9c258"), bright) * (.5 + .55 * disc)[..., None] * det, .7, .5, .8 * disc)
    frill = shirt * (.5 + .5 * np.sin(t.x * 520 + 2 * np.sin(t.z * 60))); t.set(shirt, rgb("d8d0bc") * (.72 + .28 * frill[..., None]) * det, .25, 0, 1.2 * frill); t.set(shirt * step(.50, .64, t.noise3(68, .16)) * .9, rgb("4a0a0b"), .5)
    t.set(pants, rgb("191a1f") * det, .25); stripe = pants * step(.016, .013, np.abs(t.y - .0)) * (np.abs(t.x) > .12) * (np.abs(t.N[..., 0]) > .6); t.set(stripe, rgb("b48a2e"), .55, .2); t.set(shoes, rgb("16130f") * det, .7)
    white = shoes * (t.z > .02) * (t.y < -.02) * (t.y > -.13); t.set(white, rgb("cfc8b6"), .55)
    for m in (coat, shirt, pants): t.set(m * step(.62, .84, mud) * .55, rgb("3b2a1c"), .1)
    t.idm[..., 1] = np.where(coat + shirt + pants + shoes > .5, .12, t.idm[..., 1]); skin = t.skin * 1.0; face = skin * step(1.50, 1.56, t.z); t.set(skin * (.30 - .20 * face), rgb("6a5470"), .4); t.bc = np.clip(t.bc * (1 + .22 * face[..., None]), 0, 1); t.sm = np.where(t.body & (t.cloth < .5) & (t.skin < .5) & (t.z > 1.55), .05, t.sm)
    # parts
    g = I(GLASS); t.set(g, mix(rgb("07090c"), rgb("141b26"), grime), .95); ex, ez = t.x - .040, t.z - float(np.median(t.z[g > 0])); r = np.hypot(ex, ez); ang = np.arctan2(ez, ex); ray = step(.0010, .0003, np.abs(((ang / 6.2832 * 9 + .3 * np.sin(ang * 2)) % 1) - .5) * r * 6.28 / 9) * step(.045, .01, r); t.set(g * ray, rgb("9fb2bc"), .4, 0, -.2)
    fr0 = I(FRAME); t.set(fr0, rgb("dcaa3c") * (.85 + .3 * fine[..., None]), .8, .75); t.e = mix(t.e, rgb("ffcf6a") * .42, fr0); t.set(I(PLASTIC), rgb("17181b") * (.8 + .5 * fine[..., None]), .5); t.set(I(FOAM), rgb("1d1d1f") * (.6 + .8 * fine[..., None]), .05, 0, 1.2 * fine)
    b2, d2, g2 = sequins(4.6, 9, False); sat = I(SATIN); t.set(sat, mix(rgb("c08f27"), rgb("f0cb62"), b2) * (.5 + .55 * d2)[..., None], .75, .5, .9 * d2); t.set(sat * step(.62, .67, rip), rgb("3a2a10"), .15)
    gold = I(GOLD); t.set(gold, mix(rgb("b5841f"), rgb("e6bb4c"), b2) * (.55 + .5 * d2)[..., None], .7, .6, .8 * d2); fr = I(FRINGE); strand = .5 + .5 * np.sin(t.y * 1500); t.set(fr, mix(rgb("6b4a10"), rgb("e2b546"), strand), .6, .5, 1.5 * strand)
    tail = I(TAIL); t.set(tail, mix(rgb("8f0f2e"), rgb("c4183f"), b2) * (.4 + .6 * d2)[..., None], .55, .4, .9 * d2); t.set(tail * (t.seed > .4), mix(rgb("3a2410"), rgb("6d4a1c"), grime), .5); t.set(tail * step(.55, .62, rip), rgb("1d0a10"), .1); t.set(tail * step(.72, .45, t.z) * step(.3, .7, grime) * .7, rgb("2e2116"), .1)
    t.set(I(WEB), rgb("4a3524") * (.7 + .5 * t.noise(71, 2600, beta=1, stretch=(1, 5)))[..., None], .3, 0, .6 * fine); t.set(I(CABLE), rgb("101113"), .5); t.set(I(METAL), mix(rgb("7d8182"), rgb("b3b6b5"), fine), .6, .9); t.set(I(METAL) * step(.55, .75, wear) * .7, rgb("5b3218"), .15, .1)
    h = I(HAT); t.set(h, rgb("1b1a20") * (.75 + .6 * t.noise(72, 1800, beta=1.6))[..., None], .35, 0, .5 * fine); t.set(h * step(.62, .85, mud) * .5, rgb("5a4a3a"), .1); t.set(h * step(.70, .73, rip), rgb("0a0a0b"), .05); t.set(I(BAND), mix(rgb("a3153a"), rgb("e0305c"), b2) * (.5 + .55 * d2)[..., None], .75, .5, .9 * d2)
    bulbs(t, I(BULB)); t.save()


class Loose(Special):
    """An atlas of its own, no body: the whole square belongs to the parts."""

    def __init__(self, name):
        g = lambda k: np.load(os.path.join(ST.WORK, f"{name}_{k}.npy")).astype(np.float32)
        raw = g("ID"); self.id = np.round(raw[..., 0] * 20).astype(int); self.on = self.id > 0; self.seed = raw[..., 1]; self.P, self.N = g("P0"), g("N0"); self.ao = g("AO")[..., 0]; self.name = name; self.pad()
        s = (S, S); self.body = np.zeros(s, bool); self.bc = np.full((*s, 3), .2, np.float32); self.h = np.zeros(s, np.float32); self.sm = np.full(s, .4, np.float32); self.me = np.zeros(s, np.float32); self.e = np.zeros((*s, 3), np.float32); self.crack = None

    def store(self, folder, stem):
        on = self.on; fill = lambda a: self.dilate(a, on); z = np.zeros((S, S), np.float32); idm = np.dstack([z, z, .15 + .2 * self.noise(77, 700)] + ([] if self.crack is None else [fill(self.crack)]))
        maps = {"BC": np.dstack([fill(self.bc), z + 1]), "N": ST.normal(fill(self.h), 1.0), "MOS": np.dstack([fill(self.me), fill(np.where(on, .2 + .8 * self.ao, 1)), z, fill(self.sm)]), "ID": idm, "E": fill(self.e)}
        for k, a in maps.items(): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(ST.OUT, folder, f"T_{stem}_{k}.png"), compress_level=5)
        print("TEX", stem, list(maps), "coverage %.2f" % on.mean())


def cart():
    t = Loose("Cart"); (WOOD, PIPE, CAB, FACE, RING, LEDR, CONE, SURR, CAP, HORN, BULB, DEAD, SUN, TRIMG, TIRE, SPOKE, CABLE, GEN, INNER, SPLINT, YFOAM, WEB, SKIRT, BACK) = range(1, 25)
    I = lambda *k: np.isin(t.id, k).astype(np.float32)
    grime, mud, rust, chips = t.noise3(1, .7), t.noise3(2, .9), t.noise3(3, .5), t.noise3(4, .28); fine, wear = t.noise(5, 900, beta=1.2), t.noise(6, 420, beta=1.7)
    grain = lambda seed, st: t.noise(seed, 420, beta=1.1, stretch=st)
    g = grain(7, (9, 1)); wood = I(WOOD); t.set(wood, mix(rgb("4a3a29"), rgb("8a7052"), g) * (.75 + .5 * t.seed)[..., None], .22, 0, 1.0 * g); t.set(wood * step(.60, .75, mud) * .6, rgb("2c2219"), .15)
    def paint(sel, colour, sm=.45, amount=0.0):
        """Old enamel paint over steel or board, chipped to a rusty edge."""
        c = rgb(colour); t.set(sel, c * (.72 + .4 * grime + .12 * fine)[..., None], sm); e = step(.66 - amount, .70 - amount, chips * .75 + wear * .25); t.set(sel * e, mix(rgb("4a2412"), rgb("8a4a22"), fine), .15, .2, -.7); t.set(sel * step(.60, .85, mud) * .45, rgb("3a2d20"), .12)
    paint(I(PIPE), "2f7f8c", .5, .03)
    cab = I(CAB); paint(cab, "7a1420", .4); ed = np.zeros_like(cab)
    for w, d, h, z0, cy in ((1.56, .84, .95, .665, -.14), (1.24, .74, .78, 1.620, -.12), (.98, .64, .62, 2.405, -.10)):
        inz = (t.z > z0 - .004) * (t.z < z0 + h + .004); ds = np.sort(np.stack([np.abs(np.abs(t.x) - w / 2), np.abs(np.abs(t.y - cy) - d / 2), np.minimum(np.abs(t.z - z0), np.abs(t.z - z0 - h))]), 0)[1]; ed = np.maximum(ed, inz * step(.050 + .05 * chips, .002, ds))
        # a cream diamond on each side, hand painted
        side = inz * (t.ax == 0); q = np.abs(t.y - cy) / (d * .36) + np.abs(t.z - z0 - h / 2) / (h * .36); t.set(cab * side * step(1.0, .98, q), rgb("d9c69a") * (.7 + .4 * grime)[..., None], .35); t.set(cab * side * step(.80, .78, q), rgb("1f6d7a") * (.7 + .4 * grime)[..., None], .35)
        for k in range(1): t.set(cab * inz * (t.ax == 1) * step(.012, .010, np.abs(np.abs(t.x) - w * .36)), rgb("d9c69a") * .8, .3)
    t.set(cab * step(.45, .9, ed + .35 * (fine - .5)) * .85, rgb("6d553c") * (.7 + .5 * fine)[..., None], .15, 0, -.6)
    face = I(FACE); t.set(face, rgb("17161b") * (.8 + .7 * fine)[..., None], .25, 0, .5 * fine); a, b = (t.x * 16) % 1, (t.z * 16) % 1; t.set(face * step(.17, .13, np.hypot(a - .5, b - .5)), rgb("c79a2f"), .5, .4)
    burnt = face * (np.abs(t.seed - .5) < .05); t.set(burnt * step(.30, .60, grime + .15), rgb("070605"), .08); t.set(burnt * step(.66, .72, chips), rgb("7a6145"), .12, 0, -.6)
    t.set(I(RING), mix(rgb("8d9090"), rgb("c6c9c8"), fine), .7, .9); t.set(I(RING) * step(.6, .8, rust) * .8, rgb("5b2f17"), .15, .1)
    k = np.floor(t.seed * 4 + .01).astype(int); led = I(LEDR) * (t.seed < .8); c = PAL[np.clip(k, 0, 3)]; t.set(I(LEDR), rgb("2a2a2e"), .7); t.set(led, .3 + .7 * c, .7); t.e = mix(t.e, c, led)
    cone = I(CONE); t.set(cone, mix(rgb("d99a12"), rgb("f2bf2a"), grime), .35); t.set(cone * step(.62, .85, mud) * .6, rgb("5a3c14"), .1); t.set(cone * (t.seed > .4) * step(.35, .65, chips) * .7, rgb("3a2510"), .1)
    # a dim glow in the cones, in the colour of the light ring of that speaker
    sp = np.where(t.z < 1.62, 0, np.where(t.z < 2.40, 1, 2)); t.e = mix(t.e, PAL[sp] * .10, cone * (t.seed < .4))
    t.set(I(SURR), rgb("141416") * (.8 + .5 * fine)[..., None], .4); t.set(I(CAP), rgb("1b1b1f"), .65); paint(I(HORN), "b9b4a4", .45, .02); t.set(I(HORN) * (t.seed > .8), rgb("1a1a1c"), .3)
    bulbs(t, I(BULB)); t.set(I(DEAD), rgb("3b3a36") * (.6 + .6 * fine)[..., None], .75)
    # sunburst of red and cream rays round the centre of the arch
    sun = I(SUN); an = np.arctan2(t.z - 2.86, t.x); r = np.hypot(t.z - 2.86, t.x); ray = (np.floor(an / np.pi * 15) % 2) * (t.seed < .3); low = t.seed > .3; red, cream = rgb("b3172c"), rgb("e4d3a4")
    base = mix(cream, red, ray); base = np.where(low[..., None], mix(rgb("1d4f78"), rgb("256694"), grime), base); t.set(sun, base * (.62 + .5 * grime)[..., None], .45); gap = np.abs((an / np.pi * 15) % 1 - .5) * 2; t.set(sun * (~low) * step(.95, .985, gap), rgb("c79a2f"), .55, .4)
    t.set(sun * (~low) * step(.020, .014, np.abs(r - .60)), rgb("1d4f78"), .5)
    sx, sz = ((t.x / .20) % 1 - .5) * .20, t.z - 2.785; sa = np.arctan2(sx, sz); star = np.hypot(sx, sz) / (.034 * (1 + .42 * np.cos(sa * 5))); t.set(sun * low * step(1.0, .9, star), rgb("ffd65a"), .5)
    t.set(sun * step(.66, .71, chips), rgb("6b563c") * (.7 + .5 * fine)[..., None], .15, 0, -.6); t.set(sun * step(.60, .85, mud) * .5, rgb("3a2d20"), .1)
    paint(I(TRIMG), "c9962a", .6, .02); t.me = np.maximum(t.me, I(TRIMG) * .35)
    gb = grain(8, (1, 8)); t.set(I(BACK, INNER), mix(rgb("5e4a33"), rgb("947553"), gb), .15, 0, .8 * gb); t.set(I(INNER) * .55, rgb("120e0a"), .1); t.set(I(SPLINT), mix(rgb("a98554"), rgb("e0c08a"), gb), .12, 0, 1.4 * gb)
    t.set(I(TIRE), rgb("1c1b1a") * (.7 + .6 * fine)[..., None], .25, 0, .8 * np.sin(np.arctan2(t.z, t.y) * 90) * (np.abs(t.x) < .022)); t.set(I(TIRE) * step(.45, .8, grime) * .7, rgb("5b4a35"), .08)
    t.steel(I(SPOKE)); t.set(I(CABLE), rgb("121214") * (.8 + .5 * t.seed)[..., None], .5); t.set(I(CABLE) * (np.abs(t.seed - .25) < .05), rgb("8f1a1a"), .5); t.set(I(CABLE) * (np.abs(t.seed - .5) < .05), rgb("b98a18"), .5)
    paint(I(GEN), "47503a", .4, .03); slot = I(GEN) * (t.ax != 2) * (np.abs((t.z * 34) % 1 - .5) < .22) * (np.abs(t.x + .1) < .22) * (t.z < 1.1) * (t.y > .3); t.set(slot, rgb("0c0d0b"), .2, 0, -1.5)
    t.set(I(YFOAM), mix(rgb("c98f1c"), rgb("f3c64a"), t.noise(9, 1400, beta=.9)), .05, 0, 2.0 * t.noise(9, 1400, beta=.9)); t.set(I(YFOAM) * step(.5, .8, grime) * .5, rgb("5a3c14"), .05)
    t.set(I(WEB), rgb("4a3524") * (.7 + .5 * fine)[..., None], .25, 0, .6 * fine)
    along = np.where((t.seed > .2) & (t.seed < .3) | (t.seed > .7) & (t.seed < .8), t.y, t.x); st = np.floor(along / .1063) % 2; sk = I(SKIRT); t.set(sk, mix(rgb("ddcda2"), rgb("b3172c"), st) * (.6 + .5 * grime)[..., None], .3); t.set(sk * (t.seed > .85), rgb("5b4a38"), .1); t.set(sk * step(.60, .44, t.z) * step(.3, .75, mud) * .8, rgb("3a2d20"), .08)
    t.store("Special_Showman", "Special_Showman_Cart")



def guard():
    t = Special("Guard", "Male_Adult_05"); t.pad(); t.parts_id(); KEPI, KBAND, VISOR, BADGE, KEYS, RINGK, TORCH, LENS, WHISTLE, LANYARD, SLIPPER, BELT = range(2, 14)
    I = lambda *k: np.isin(t.id, k).astype(np.float32) * ~t.body; pick = t.pick; warm = lambda v: v["col"][0] > v["col"][1] * 1.08
    grime, mud, rip = t.noise3(81, .22), t.noise3(82, .30), t.noise3(83, .15); fine, wear = t.noise(84, 3000, beta=1.2), t.noise(85, 1500, beta=1.6)
    sleeve = pick(lambda v: v["cloth"] > .5 and v["x"] > .28 and v["zmin"] > .8); vest = pick(lambda v: v["cloth"] > .5 and v["zmin"] > .74 and v["x"] <= .28 and warm(v)); tee = pick(lambda v: v["cloth"] > .5 and v["zmin"] > .74 and v["x"] <= .28 and not warm(v)); pants = pick(lambda v: v["cloth"] > .5 and v["zmin"] < .3 and v["zmax"] > .6); shoes = pick(lambda v: v["cloth"] > .5 and v["zmax"] < .3)
    shirt = np.maximum(sleeve, vest); det = np.clip(t.detail, .55, 1.45)[..., None]; ax = np.abs(t.x); front = t.y < 0
    fold = np.clip(cv2.GaussianBlur(t.lum, (0, 0), 7) / np.maximum(cv2.GaussianBlur(t.lum, (0, 0), 60), .03), .75, 1.2); weave = .5 + .5 * np.sin(t.u * 5200) * np.sin(t.v * 5200)
    t.set(shirt, mix(rgb("93b4cd"), rgb("a8c5d9"), grime) * (1 + .28 * (fold - 1))[..., None] * (.97 + .05 * weave)[..., None], .22, 0, .10 * weave); t.flat = np.maximum(t.flat, shirt * .80); navy = rgb("1d2b45")
    t.set(vest * step(1.478, 1.484, t.z), rgb("86a8c2"), .2)
    # plain shoulder tabs of the same cloth with one button: no rank, no emblem
    tab = shirt * (t.z > 1.40) * (t.N[..., 2] > .45) * (ax > .115) * (ax < .215) * (np.abs(t.y - .02) < .024); t.set(tab, rgb("6d8fab"), .25, 0, .5); t.set(tab * step(.0055, .0045, np.hypot(ax - .128, t.y - .02)), rgb("e8e6da"), .6)
    px, pz = np.abs(ax - .105), t.z - 1.262; line = np.maximum(np.abs(px - .040) < .0022, 0) * (np.abs(pz) < .045) + (np.abs(np.abs(pz) - .045) < .0022) * (px < .041) + (np.abs(pz - .020) < .0022) * (px < .041); pk = vest * front * np.clip(line, 0, 1); t.set(pk, rgb("6b8ba5"), .2, 0, -.5); t.set(vest * front * step(.0045, .0035, np.hypot(ax - .105, pz - .028)), rgb("e8e6da"), .6)
    band = sleeve * (t.x > .285) * (t.x < .372); t.set(band, mix(rgb("a5151f"), rgb("bf222a"), grime), .25); word = art((.13, .06), lambda q, c: text_(q, box(c, -.049, -.0145, .049, .0145), "BẢO VỆ")); outer = t.N[..., 0] * .70 + t.N[..., 2] * .66 > .25
    t.set(band * outer * word(t.y - .008, -(t.x - .3285) / .665 + (t.z - 1.303) * 0), rgb("f2efe6"), .3); t.set(band * step(.0030, .0018, np.abs(np.abs(t.x - .3285) - .0385)), rgb("f2efe6"), .3)
    t.set(tee, rgb("cfcabb") * det, .2); t.set(tee * step(.50, .66, t.noise3(86, .16)) * .9, rgb("4a0a0b"), .5)
    t.set(pants, mix(rgb("20283a"), rgb("2f3a50"), grime) * det, .2); lower = pants * step(.52, .26, t.z); t.set(lower * step(.35, .7, mud) * .8, rgb("4d3d2a"), .08)
    edge = np.clip(step(1.40, 1.47, t.z) * (ax < .16) + step(.455, .53, ax), 0, 1); t.set(tee * step(.58, .84, mud) * .5, rgb("54452f"), .1); t.set(shirt * edge * step(.30, .75, mud) * .75, rgb("5a4a33"), .1)
    t.set(shirt * edge * step(.56, .64, rip) * .9, rgb("3a0a09"), .4); sweat = shirt * step(.10, .03, np.abs(ax - .235)) * (t.z < 1.40) * .35; t.set(sweat, rgb("5f7d92"), .3)
    # the shoes become bare feet: skin tone with dirt between the toes
    sk = t.bc[(t.skin > .5) & (t.z > .9)]; tone = np.median(sk, 0) if len(sk) else rgb("7c7566"); t.set(shoes, tone * (.80 + .45 * grime)[..., None], .3); t.flat = np.maximum(t.flat, shoes * .8); toes = shoes * (t.y < -.135) * (np.abs(((ax - .14 + .26 * (t.y + .12)) * 62) % 1 - .5) < .10); t.set(toes, rgb("2a211b"), .1, 0, -1.6); t.set(shoes * step(.45, .8, mud) * .7, rgb("4a3b2a"), .08); t.idm[..., 1] = np.where(shoes > .5, 0, t.idm[..., 1]); t.idm[..., 0] = np.where(shoes > .5, 1, t.idm[..., 0])
    hair = t.body * (t.cloth < .5) * (t.skin < .5) * (t.z > 1.55); lum = (t.bc @ np.array([.3, .59, .11], np.float32)); scalp = t.body * (t.z > 1.60) * step(.20, .10, lum) * (t.cloth < .5); t.set(np.maximum(hair * .75, scalp * .6), rgb("b9b8b2") * np.clip(t.detail, .6, 1.4)[..., None], .3)
    t.idm[..., 1] = np.where(shirt > .5, .10, np.where(pants + tee > .5, .2, t.idm[..., 1]))
    k = I(KEPI); t.set(k, mix(rgb("7ba0bd"), rgb("9dbdd2"), grime) * (.85 + .3 * fine)[..., None], .25, 0, .4 * fine); t.set(k * step(.6, .85, mud) * .6, rgb("4b3d2b"), .1); t.set(k * step(.80, .86, rip), rgb("3b0b09"), .4); t.set(I(KBAND), rgb("172238") * (.8 + .5 * fine)[..., None], .3); t.set(I(VISOR), rgb("0f1013") * (.8 + .5 * wear)[..., None], .85)
    # the badge is a plain steel disc with a key on it
    b = I(BADGE); t.set(b, mix(rgb("8d9396"), rgb("c3c8ca"), fine), .65, .8); disc = b * (t.z > 1.5) * (t.seed < .3)
    if disc.any():
        cz = float(np.median(t.z[disc > 0])); kx, kz = t.x, t.z - cz; key = np.maximum.reduce([step(.0019, .0012, np.abs(np.hypot(kx, kz - .0075) - .0058)), (np.abs(kx) < .0019) * (kz < .002) * (kz > -.0160) * 1.0, (kx > 0) * (kx < .0085) * (np.abs(np.abs(kz + .0118) - .0030) < .0014)]); t.set(disc, rgb("b9bfc2"), .45, .5); t.set(disc * key, rgb("16233c"), .4, .1)
    t.set(I(BELT), rgb("241a14") * (.7 + .7 * wear)[..., None], .45)
    brass = I(KEYS) * (np.floor(t.seed * 9 + .5) % 3 == 0); t.steel(I(KEYS, RINGK)); t.set(brass, mix(rgb("8f7128"), rgb("cfae52"), fine), .65, .85)
    t.set(I(TORCH), mix(rgb("7d8183"), rgb("b8bcbd"), fine), .65, .85); u = I(TORCH); t.set(u * step(.45, .8, wear) * .55, rgb("40342a"), .3, .3); le = I(LENS); t.set(le, rgb("fff6df"), .9); t.e = mix(t.e, rgb("fff0cf"), le); t.crack = np.where(le > .5, 1.0, np.where(u > .5, .5, 0)).astype(np.float32)          # ID alpha: 1 lens (switched), .5 torch body
    t.set(I(WHISTLE), mix(rgb("c9ccca"), rgb("eceeed"), fine), .85, .9); t.set(I(LANYARD), rgb("b3202a") * (.7 + .5 * fine)[..., None], .2)
    # honeycomb: rows of six-sided holes in ivory plastic
    s = I(SLIPPER); t.set(s, mix(rgb("cdbf9c"), rgb("e4d9ba"), grime), .45); a, b2 = t.x / .0125, np.where(t.ax == 2, t.y, t.z + t.y * .7) / .0108; a = a + .5 * (np.floor(b2) % 2); q, w = np.abs(a % 1 - .5), np.abs(b2 % 1 - .5); hole = step(.40, .34, np.maximum(q * .87 + w * .5, w * .95)); strap = s * (t.seed > .5); t.set(strap * hole, rgb("2a231b"), .1, 0, -1.2); t.set(s * step(.5, .85, mud) * .7, rgb("5b4932"), .1)
    t.save()



if __name__ == "__main__":
    globals()[sys.argv[1].lower()]()
