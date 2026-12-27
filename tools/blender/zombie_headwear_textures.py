"""Shared 1K atlas of the zombie headwear: T_Zombie_Headwear_{BC,N,MOS}. Seeded, nothing sampled from a photograph.

    python -I tools/blender/zombie_headwear_textures.py <out folder>

Rectangles are in pixels from the top left; zombie_headwear.py reads the same table (CELLS). Channels as on the zombie
bodies: BC sRGB with A = 1, N OpenGL +Y, MOS linear with R metallic, G occlusion, B 0, A smoothness.
"""
import os
import sys

CELLS = {  # x, y, w, h. The three helmets and their visors are the same drawing one third of the atlas apart.
    "helmet": (0, 0, 340, 340), "visor": (0, 682, 340, 100), "leaf": (0, 341, 340, 340), "leaf_in": (341, 341, 340, 340), "bucket": (682, 341, 340, 340),
    "mask": (0, 784, 340, 238), "foam": (342, 784, 160, 160), "strap": (342, 948, 340, 34), "trim": (342, 986, 340, 36), "buckle": (506, 784, 60, 60), "canvas": (684, 784, 338, 238)}
STEP = 341
SIZE = 1024


def main(out):
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import cv2
    import numpy as np
    from PIL import Image
    from env_textures import mix, noise, normal, rgb, step

    S = SIZE
    rng = np.random.default_rng(77)
    bc, ht, sm = np.full((S, S, 3), .1, np.float32), np.zeros((S, S), np.float32), np.full((S, S), .2, np.float32)
    n = lambda seed, beta=2.0, stretch=(1, 1), low=2: noise(S, seed, beta, stretch, low)
    blood_c = rgb("#3a0d0a")

    def area(name, k=0):
        x, y, w, h = CELLS[name]
        return np.s_[y:y + h, x + k * STEP:x + k * STEP + w]

    def polar(w, h):
        y, x = np.mgrid[0:h, 0:w].astype(np.float32)
        dx, dy = (x - w / 2 + .5) / (w / 2 - 3), (y - h / 2 + .5) / (h / 2 - 3)
        return np.hypot(dx, dy), np.arctan2(dx, -dy), dx, dy          # angle 0 = front = top of the cell

    def scratches(w, h, count, seed):
        im = np.zeros((h * 2, w * 2), np.uint8); r = np.random.default_rng(seed)
        for _ in range(count):
            x, y, a, l = r.uniform(0, w * 2), r.uniform(0, h * 2), r.normal(.6, .5), r.uniform(12, 110)
            cv2.line(im, (int(x), int(y)), (int(x + np.cos(a) * l), int(y + np.sin(a) * l)), int(r.uniform(90, 255)), int(r.integers(1, 3)))
        return cv2.resize(im, (w, h), interpolation=cv2.INTER_AREA).astype(np.float32) / 255

    def blood(w, h, seed, amount):
        r = np.random.default_rng(seed); im = np.zeros((h * 2, w * 2), np.uint8)
        for _ in range(amount):
            cx, cy = r.uniform(.15, .85) * w * 2, r.uniform(.15, .85) * h * 2
            for _ in range(40):
                q = r.exponential(26); a = r.uniform(0, 6.283)
                cv2.circle(im, (int(cx + np.cos(a) * q * 1.6), int(cy + np.sin(a) * q)), int(max(1, r.normal(12 - q * .12, 4))), 255, -1)
        return cv2.GaussianBlur(cv2.resize(im, (w, h), interpolation=cv2.INTER_AREA), (0, 0), .8).astype(np.float32) / 255

    # Helmets: faded paint, a pair of plain stripes, chips down to grey plastic, long scratches, mud at the rim.
    fade, blot, chip, mud = n(1, 2.4), n(2, 1.8), n(3, 1.1, low=5), n(4, 1.6, low=4)
    for k, (paint, sun, stripe) in enumerate((("#7d2420", "#a4655a", "#b8ad98"), ("#28466a", "#6d8294", "#b8ad98"), ("#1b1c1e", "#4a4846", "#6b2320"))):
        for cell in ("helmet", "visor"):
            s = area(cell, k); h, w = bc[s].shape[:2]
            f, a, dx, dy = polar(w, h)
            if cell == "visor":
                f = np.linspace(.75, 1.0, h)[:, None] * np.ones((1, w)); dx = dx * 0 + 1
            c = mix(np.broadcast_to(rgb(paint), (h, w, 3)), rgb(sun), step(.35, .95, fade[s]) * .75 * (1 - .4 * np.clip(f, 0, 1)))
            line = ((np.abs(np.abs(dx) - .17) < .028) & (dy > -.95)).astype(np.float32)
            c = mix(c, rgb(stripe), line * .8 * step(.75, .5, chip[s]))
            sc = scratches(w, h, 60 if cell == "helmet" else 24, 20 + k)
            chips = step(.80, .84, chip[s] + .10 * step(.75, 1, f))
            c = mix(c, rgb("#8d8a84") if k == 2 else rgb("#b4b0a6"), np.clip(sc * .55 + chips * .8, 0, 1))
            dirt = np.clip(.75 * step(.45, .9, mud[s]) * (.35 + .65 * step(.55, 1, f)) + .3 * step(.5, 1, blot[s]), 0, .85)
            c = mix(c, rgb("#3b3126"), dirt)
            b = blood(w, h, 30 + k, 2 if cell == "helmet" else 1) * step(.3, .6, blot[s] * .5 + .35)
            c = mix(c, blood_c, b * .85)
            bc[s], ht[s] = c, -chips * 1.6 - sc * 1.2 + dirt * .5
            sm[s] = np.clip(.62 - .3 * step(.4, 1, fade[s]) - .3 * dirt - .25 * chips - .15 * sc - .1 * b, .05, 1)

    # Leaf hat, outside and inside: leaf blades from the tip, hoops every few centimetres, rot at the rim.
    for name, seed, tone, hoop in (("leaf", 50, 1.0, .12), ("leaf_in", 51, .62, .30)):
        s = area(name); h, w = bc[s].shape[:2]; f, a, _, _ = polar(w, h)
        r = np.random.default_rng(seed); blade = r.uniform(-1, 1, 61); q = (a / 6.28319 % 1) * 60
        ribs = np.exp(-((f * 13 % 1 - .5) / .12) ** 2); gap = np.exp(-((q % 1) / .09) ** 2)
        c = np.broadcast_to(rgb("#a98d57"), (h, w, 3)) * (tone * (1 + .13 * blade[q.astype(int) % 61] - .22 * gap - hoop * ribs))[..., None]
        rot_ = step(.42, .85, n(52, 1.7, low=3)[s] * .75 + .42 * step(.45, 1, f))
        c = mix(c, rgb("#3f3322"), rot_ * .8); c = mix(c, rgb("#56603a"), step(.62, .9, n(53, 1.6, low=4)[s]) * .4)
        b = blood(w, h, 54, 3) * (1 if name == "leaf" else .25); c = mix(c, blood_c, b * .9)
        bc[s], ht[s], sm[s] = c, 1.8 * ribs + .9 * blade[q.astype(int) % 61] - gap * 1.4, np.clip(.24 - .12 * rot_ + .06 * b, .05, 1)

    # Bucket hat: washed olive drab with stitching rings; plain canvas for its brim.
    y, x = np.mgrid[0:S, 0:S]
    weave = ((x // 2 + y // 2) % 2).astype(np.float32); fold = n(60, 2.8, low=5); worn = n(61, 1.6, low=4); stain = n(62, 2.0, low=3)
    for name in ("bucket", "canvas"):
        s = area(name); h, w = bc[s].shape[:2]; f, a, _, _ = polar(w, h)
        c = mix(np.broadcast_to(rgb("#4c5138"), (h, w, 3)), rgb("#8b8566"), step(.45, .9, worn[s]) * .7) * (.8 + .35 * fold[s] + .06 * weave[s])[..., None]
        v = np.linspace(0, 1, h)[:, None] * np.ones((1, w))
        seam = sum(np.exp(-((v - q) / .012) ** 2) for q in (.2, .45, .7, .95)) if name == "canvas" else np.exp(-((f - .52) / .012) ** 2) + np.exp(-((f - .97) / .02) ** 2)
        c = c * (1 - .3 * seam)[..., None]; c = mix(c, rgb("#2f281e"), step(.5, .95, stain[s]) * .65); b = blood(w, h, 63, 1); c = mix(c, blood_c, b * .8)
        bc[s], ht[s], sm[s] = c, fold[s] * 9 + weave[s] * .5 - seam * 2, .08 + .04 * b

    # Cloth mask: grey-blue checks gone dirty, blood soaked in from the mouth.
    s = area("mask"); h, w = bc[s].shape[:2]; v, u = np.mgrid[0:h, 0:w] / np.array([h, w]).reshape(2, 1, 1)
    checks = .5 * ((u * 22 % 1) < .4) + .5 * ((v * 13 % 1) < .4)
    c = mix(np.broadcast_to(rgb("#8f9490"), (h, w, 3)), rgb("#4a5d72"), checks.astype(np.float32) * .7) * (.8 + .3 * fold[s] + .06 * weave[s])[..., None]
    hem = ((v < .06) | (v > .94) | (u < .03) | (u > .97)).astype(np.float32); c = mix(c, rgb("#2f3a47"), hem * .8)
    c = mix(c, rgb("#40372b"), step(.4, .9, stain[s]) * .6); b = np.clip(step(.42, .16, np.hypot((u - .5) * 1.1, v - .25)) * step(.25, .5, n(70, 1.6, low=3)[s]) + .8 * blood(w, h, 71, 2), 0, 1)
    c = mix(c, blood_c, b * .88); bc[s], ht[s], sm[s] = c, fold[s] * 9 + weave[s] * .5 + hem * 1.5, .1 + .1 * b

    s = area("foam"); bc[s] = rgb("#2a2927") * (.8 + .5 * worn[s])[..., None]; ht[s] = worn[s] * 3; sm[s] = .08
    s = area("strap"); h, w = bc[s].shape[:2]; rib = np.sin(np.arange(h) * 1.1)[:, None] * np.ones((1, w)); bc[s] = rgb("#26262a") * (.85 + .5 * worn[s] + .08 * rib)[..., None]; ht[s] = rib; sm[s] = .16
    s = area("trim"); bc[s] = rgb("#151515") * (.8 + .9 * worn[s])[..., None]; sm[s] = .3
    s = area("buckle"); bc[s] = rgb("#1d1d1f") * (.9 + .5 * worn[s])[..., None]; sm[s] = .45

    bc = np.clip(bc * (.95 + .1 * n(90, .5)[..., None]), 0, 1)
    write = lambda k, a: Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(out, f"T_Zombie_Headwear_{k}.png"), compress_level=6)
    os.makedirs(out, exist_ok=True)
    one = np.ones((S, S), np.float32)
    write("BC", np.dstack([bc, one])); write("N", normal(cv2.GaussianBlur(ht, (0, 0), .7), 1.0)); write("MOS", np.dstack([one * 0, one, one * 0, sm]))
    print("ATLAS", out)


if __name__ == "__main__":
    main(os.path.abspath(sys.argv[1]))
