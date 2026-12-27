"""Prepare the source textures of the six survivors: remove lettering, recolour clothes, skin and hair, repaint the face.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/survivor_prep.py -- [Name ...]

Reads .tmp/asset-staging/downloads/rocketbox, writes .tmp/asset-work/blender/survivor-src/<Name>/{Export,Textures}.
The downloads are never changed. zombie_lod_build.py then reads the prepared folder like any other source.
"""
import math
import os
import shutil
import sys

import bpy
import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _atlas as atlas  # noqa: E402
import _lodlib as lib  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SOURCE = os.path.join(ROOT, ".tmp", "asset-staging", "downloads", "rocketbox")
OUT = os.path.join(ROOT, ".tmp", "asset-work", "blender", "survivor-src")

# Boxes are (left, top, right, bottom) as fractions, origin at the top left of the picture.
LETTERING = {
    "m171_body": [(.530, .446, .590, .478), (.118, .486, .192, .560), (.822, .486, .896, .560)],  # SECURITY patches
    "m171_equipment": [(.080, .122, .136, .152)],                                                # radio model name
    "m111_tools": [(.430, .432, .496, .466), (.120, .750, .284, .836), (.070, .900, .146, .938),
                   (.076, .950, .148, .988), (.006, .556, .060, .620), (.735, .300, .775, .370)],
}
BLANK = {"m152_body": [(.522, .878, .604, .956)]}  # name badge with a red cross and a portrait: one flat colour

PEOPLE = {
    # cloth: (box, kind of pixel, multiply by)
    "Survivor_Worker": dict(src="Construction_Male_01", id="m111", cloth=[("helmet", (0, 0, 1, 1), "bright", (1.0, .50, .08))]),
    "Survivor_Nurse": dict(src="Medical_Female_01", id="f152", cloth=[
        ("body", (0, .29, 1, 1), "grey", (.26, .66, .62)), ("body", (.33, 0, .67, .29), "grey", (.26, .66, .62))]),
    "Survivor_Doctor": dict(src="Medical_Male_01", id="m152", cloth=[
        ("body", (0, 0, .285, .43), "grey", (.52, .44, .34)), ("body", (.715, 0, 1, .43), "grey", (.52, .44, .34))]),
    "Survivor_Guard": dict(src="Security_Male_01", id="m171", cloth=[
        ("body", (0, 0, 1, 1), "grey", (.80, 1.15, 1.75))]),
    "Survivor_Mechanic": dict(src="Construction_Male_01", id="m111", cloth=[
        ("body", (0, .425, .315, .84), "red", None), ("body", (.68, .425, 1, .84), "red", None),
        ("body", (.32, .08, .68, .92), "red", None),
        ("body", (0, .025, .31, .425), "all", (.42, .40, .42)), ("body", (.69, .025, 1, .425), "all", (.42, .40, .42))]),
    "Survivor_Vendor": dict(src="Medical_Female_01", id="f152", cloth=[
        ("body", (.24, .29, .76, .57), "grey", (.92, .64, .16)), ("body", (.33, 0, .67, .29), "grey", (.92, .64, .16)),
        ("body", (.30, .57, .70, 1), "grey", (.92, .64, .16)),
        ("body", (0, .57, .30, 1), "grey", (.20, .21, .27)), ("body", (.70, .57, 1, 1), "grey", (.20, .21, .27))]),
}
SKIN = {"m111": (.88, .84, .78), "m152": (.90, .84, .76), "m171": (.86, .82, .76), "f152": (.98, .96, .95)}
HAIR = {"m111": .45, "m171": .45}  # grey hair and beard -> dark; eyes and teeth sit below v 0.6

# New faces: brow (height above the eye, thickness, arch, slant, inner gap, length) in texture units, skin tone, marks, seed.
FACES = {
    "Survivor_Worker": dict(brow=(.040, .0100, .006, .10, .030, .092), skin=(.93, .90, .86), marks=.9, seed=21),
    "Survivor_Nurse": dict(brow=(.041, .0058, .010, .02, .026, .086), skin=(1.0, .99, .98), marks=.3, seed=22),
    "Survivor_Doctor": dict(brow=(.037, .0085, .004, -.04, .026, .088), skin=(1.0, .98, .95), marks=.4, seed=23),
    "Survivor_Guard": dict(brow=(.036, .0110, .003, .16, .024, .090), skin=(.90, .87, .83), marks=1.0, seed=24),
    "Survivor_Mechanic": dict(brow=(.043, .0075, .012, .04, .034, .080), skin=(1.0, .97, .93), marks=.6, seed=25),
    "Survivor_Vendor": dict(brow=(.044, .0072, .005, -.06, .031, .078), skin=(.92, .88, .83), marks=.8, seed=26),
}
EYES = ((.4325, .282), (.5675, .282))  # middle of the eye openings on every Rocketbox head texture


def box_slice(shape, box):
    h, w = shape[:2]
    left, top, right, bottom = box
    return slice(int(h * (1 - bottom)), int(h * (1 - top))), slice(int(w * left), int(w * right))


def smooth(a, rounds):
    for _ in range(rounds):
        p = np.pad(a, ((1, 1), (1, 1), (0, 0)), "edge")
        a = (p[:-2, 1:-1] + p[2:, 1:-1] + p[1:-1, :-2] + p[1:-1, 2:]) / 4
    return a


def fill(a, box):
    """Replace a box by a smooth blend of its border plus the fine grain of the area beside it."""
    ys, xs = box_slice(a.shape, box)
    h, w = ys.stop - ys.start, xs.stop - xs.start
    top, bottom = a[max(ys.start - 1, 0), xs], a[min(ys.stop, a.shape[0] - 1), xs]
    left, right = a[ys, max(xs.start - 1, 0)], a[ys, min(xs.stop, a.shape[1] - 1)]
    v, u = np.linspace(0, 1, h)[:, None, None], np.linspace(0, 1, w)[None, :, None]
    rows, cols = top[None] * (1 - v) + bottom[None] * v, left[:, None] * (1 - u) + right[:, None] * u
    near_v, near_u = np.minimum(v, 1 - v) + 1e-3, np.minimum(u, 1 - u) + 1e-3
    blend = (rows / near_v + cols / near_u) / (1 / near_v + 1 / near_u)
    blend = smooth(blend, 12)
    start = xs.start - w if xs.start >= w else xs.stop
    beside = a[ys, start:start + w]
    grain = beside - smooth(beside, 6) if beside.shape == blend.shape else 0
    a[ys, xs] = np.clip(blend + np.clip(grain, -.06, .06), 0, 1)


def step(x, low, high):
    t = np.clip((x - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def recolour(rgb, box, kind, colour):
    ys, xs = box_slice(rgb.shape, box)
    part = rgb[ys, xs]
    high, low = part.max(axis=2), part.min(axis=2)
    saturation = (high - low) / np.maximum(high, 1e-3)
    if kind == "red":  # swap the blue and red channels; yellow stripes stay light
        changed = part[..., [2, 1, 0]] * np.array([.88, .48, .46], np.float32)
        weight = np.ones_like(high)
    else:
        changed = part * np.array(colour, np.float32)
        weight = {"all": np.ones_like(high), "grey": 1 - step(saturation, .20, .32),
                  "bright": (1 - step(saturation, .15, .3)) * step(high, .35, .55)}[kind]
    rgb[ys, xs] = np.clip(part + (changed - part) * weight[..., None], 0, 1)


def tint_person(rgb, ident, part):
    high, low = rgb.max(axis=2), rgb.min(axis=2)
    saturation = (high - low) / np.maximum(high, 1e-3)
    warm = (rgb[..., 0] > rgb[..., 1]) & (rgb[..., 1] > rgb[..., 2])
    skin = step(saturation, .22, .34) * step(high, .35, .5) * warm
    rows = np.arange(rgb.shape[0]) / rgb.shape[0]  # 0 at the bottom
    if part == "head":
        columns = np.arange(rgb.shape[1]) / rgb.shape[1]
        inner = (rows < .42)[:, None] & (columns < .22)[None] | (rows < .18)[:, None] & (columns < .38)[None]
        skin = skin * ~inner  # not the mouth and the eyeball
    else:
        columns = np.arange(rgb.shape[1]) / rgb.shape[1]
        side = (columns < .33) | (columns > .67) if ident == "f152" else (columns < .30) | (columns > .70)
        band = rows > .45 if ident == "f152" else rows < .2
        skin = skin * (band[:, None] & side[None])
    rgb *= 1 + (np.array(SKIN[ident], np.float32) - 1) * skin[..., None]
    if part == "head" and ident in HAIR:
        grey = (1 - step(saturation, .22, .36)) * (rows > .4)[:, None]
        rgb *= 1 + (HAIR[ident] - 1) * grey[..., None]


def blur(a, sigma):
    """Gaussian look from three box passes; edges repeat."""
    r = max(1, int(sigma * .95))
    for _ in range(3):
        for axis in (0, 1):
            p = np.concatenate([np.repeat(a.take([0], axis), r + 1, axis), a, np.repeat(a.take([-1], axis), r, axis)], axis)
            s = np.cumsum(p, axis, dtype=np.float64)
            n = a.shape[axis]
            a = ((s.take(range(2 * r + 1, 2 * r + 1 + n), axis) - s.take(range(n), axis)) / (2 * r + 1)).astype(np.float32)
    return a


def wobble(rng, x, y):
    """Smooth value noise in -1..1 at any coordinates (one knot per unit)."""
    g = rng.uniform(-1, 1, (256, 256))
    i, j = np.floor(y).astype(int), np.floor(x).astype(int)
    f, e = y - i, x - j
    f, e = f * f * (3 - 2 * f), e * e * (3 - 2 * e)
    at = lambda a, b: g[a % 256, b % 256]
    return (at(i, j) * (1 - e) + at(i, j + 1) * e) * (1 - f) + (at(i + 1, j) * (1 - e) + at(i + 1, j + 1) * e) * f


def restyle_face(rgb, kind, name, colour):
    """Turn the photographed face into a painted one. `colour` is the colour map (before the change), used to find skin.

    Brows, wrinkles, lids, beard and mouth go; the skin keeps only its broad tone, then gets painted pores, marks, brows
    and lids of its own. The lower face, which a mask hides, becomes plain skin.
    """
    face, rng = FACES[name], np.random.default_rng(FACES[name]["seed"])
    h, w = rgb.shape[:2]
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    u, t = x / w, 1 - y / h  # t = distance from the top
    high, low = colour.max(axis=2), colour.min(axis=2)
    saturation = (high - low) / np.maximum(high, 1e-3)
    skin = step(saturation, .24, .36) * step(high, .38, .55) * (colour[..., 0] > colour[..., 2])
    front = step(u, .265, .30) * (1 - step(u, .70, .735)) * step(t, .09, .13) * (1 - step(t, .56, .62))
    lower = step(t, .33, .36) * front
    near = [np.hypot((u - ex) / .040, (t - ey) / .021) for ex, ey in EYES]
    eye = np.minimum(*near)
    brows = np.maximum(*[(1 - step(np.hypot((u - ex) / .082, (t - ey + .040) / .034), .8, 1.0)) for ex, ey in EYES])
    brows = np.maximum(brows, (1 - step(abs(u - .5), .04, .06)) * step(t, .20, .22) * (1 - step(t, .33, .35)))
    solid = blur((skin * (1 - .9 * brows) * (eye > 1.5))[..., None], 5)
    fine = np.clip(solid, 1e-4, 1)
    broad = blur(rgb * fine, 26) / np.maximum(blur(fine, 26), 1e-4)
    plain = blur(rgb * fine, 95) / np.maximum(blur(fine, 95), 1e-4)
    tone = broad * (1 - lower[..., None]) + plain * lower[..., None]
    where = front * np.maximum(step(blur(np.maximum(np.maximum(skin, brows), eye < 2.0)[..., None], 5)[..., 0], .25, .6), lower)
    change = where.copy()
    keep_lid = 1 - step(eye, 1.05, 1.5)
    change = change * (1 - .55 * keep_lid)
    if kind != "color":
        rgb[:] = rgb + (tone - rgb) * (change * (.80 if kind == "normal" else .85))[..., None]
        return
    pores = wobble(rng, x / 2.1, y / 2.1) * .016 + wobble(rng, x / 5, y / 5) * .012 + wobble(rng, x / 60, y / 60) * .025
    tone = tone * (1 + pores)[..., None] * np.array(face["skin"], np.float32)
    socket = np.exp(-(eye / 1.9) ** 2)
    tone *= (1 - .16 * socket)[..., None] * np.array([1, .985, .97], np.float32) ** socket[..., None]
    cheeks = np.exp(-(((abs(u - .5) - .10) / .05) ** 2 + ((t - .335) / .03) ** 2))
    tone *= 1 + cheeks[..., None] * np.array([.03, -.02, -.02], np.float32)
    for _ in range(int(16 * face["marks"])):  # moles, sun marks
        mu, mt, r = rng.uniform(.32, .68), rng.uniform(.13, .33), rng.uniform(.0008, .0024)
        d = np.hypot(u - mu, t - mt) / r
        tone *= (1 - rng.uniform(.10, .38) * np.exp(-d ** 2))[..., None]
    line = np.zeros((h, w), np.float32)
    for k in range(3):  # a few forehead lines of its own
        at = .150 + .018 * k + rng.uniform(-.003, .003) + .004 * np.cos((u - .5) * 14 + rng.uniform(-1, 1))
        line += np.exp(-((t - at) / .0012) ** 2) * (1 - step(abs(u - .5), .05, .11)) * face["marks"]
    tone *= (1 - .10 * line)[..., None]
    shade = np.array(face["skin"], np.float32) * (1 - .16 * socket)[..., None] * np.array([1, .985, .97], np.float32) ** socket[..., None]
    kept = rgb * (1 + (shade - 1) * where[..., None])
    rgb[:] = kept + (tone - kept) * change[..., None]
    rise, thick, arch, slant, gap, length = face["brow"]
    for (ex, ey), side in zip(EYES, (-1, 1)):
        s = ((u - .5) * side - gap) / length  # 0 at the nose, 1 at the temple
        mid = ey - rise - arch * np.sin(np.clip(s, 0, 1) * math.pi * .9) - slant * .04 * (s - .4) + .010 * np.clip(s - .62, 0, 1) ** 1.3 * 2
        wide = thick * (.72 + .5 * np.clip(s * 3, 0, 1) - .95 * np.clip(s - .45, 0, 1)) + 1e-4
        across = (t - mid) / wide
        hair = wobble(rng, (x * .9 * side + y * 1.7) / 3.2, (y - x * side * .5) / 26) * .5 + .5
        shape = np.exp(-np.clip(abs(across), 0, 9) ** 2.6) * step(s, -.04, .10) * (1 - step(s, .84, 1.02))
        cover = np.clip(shape * (.42 + .75 * hair), 0, .93)[..., None]
        rgb[:] = rgb * (1 - cover) + np.array((.085, .062, .050), np.float32) * cover
        q = np.hypot((u - ex) / .0300, (t - ey + .001) / .0150)
        upper = step(ey - t, -.004, .004)
        lash = np.exp(-((q - 1.02) / .10) ** 2) * upper * .62 + np.exp(-((q - 1.60) / .12) ** 2) * upper * .12 * (1 - step(abs(u - ex), .026, .042))
        rgb *= (1 - lash)[..., None]
        # An eye painted in the opening: seen only at far LODs, where the eyeball is gone.
        hole = (1 - step(np.hypot((u - ex) / .0265, (t - ey) / .0130), .85, 1.0))[..., None]
        ball = np.hypot(u - ex, t - ey)
        paint = np.where((ball < .0105)[..., None], np.array((.13, .085, .06)), np.array((.62, .58, .55))).astype(np.float32)
        paint = np.where((ball < .0045)[..., None], np.float32(.03), paint)
        rgb[:] = rgb * (1 - hole) + paint * hole
    # Dark brown iris on the shared eyeball picture.
    d = np.hypot(u - .2625, t - .932) / .0185
    iris = (1 - step(d, .92, 1.06)) * step(d, .30, .42)
    lum = rgb.mean(axis=2, keepdims=True)
    rgb[:] = rgb + (lum * np.array((.92, .60, .40), np.float32) * .62 - rgb) * (iris * (1 - step(lum[..., 0], .6, .8)))[..., None]


def save_tga(path, pixels):
    h, w = pixels.shape[:2]
    image = bpy.data.images.new("out", w, h, alpha=pixels.shape[2] == 4)
    image.colorspace_settings.name = "Non-Color"
    rgba = np.ones((h, w, 4), np.float32)
    rgba[..., :pixels.shape[2]] = pixels
    image.pixels.foreach_set(rgba.ravel())
    image.filepath_raw, image.file_format = path, "TARGA_RAW"
    image.save()
    bpy.data.images.remove(image)


def colour_of(source, ident):
    image = bpy.data.images.load(os.path.join(source, "Textures", f"{ident}_head_color.tga"))
    image.colorspace_settings.name = "Non-Color"
    rgb = atlas.read_image(image)[..., :3].astype(np.float32).copy()
    bpy.data.images.remove(image)
    tint_person(rgb, ident, "head")
    return rgb


def main():
    for name in lib.script_args() or PEOPLE:
        person = PEOPLE[name]
        source, target = os.path.join(SOURCE, person["src"]), os.path.join(OUT, name)
        for sub in ("Export", "Textures"):
            os.makedirs(os.path.join(target, sub), exist_ok=True)
        shutil.copyfile(os.path.join(source, "Export", person["src"] + ".fbx"),
                        os.path.join(target, "Export", person["src"] + ".fbx"))
        for file in sorted(os.listdir(os.path.join(source, "Textures"))):
            ident, part, kind = os.path.splitext(file)[0].split("_")
            here, there = os.path.join(source, "Textures", file), os.path.join(target, "Textures", file)
            key = f"{ident}_{part}"
            cloth = [c for c in person["cloth"] if c[0] == part] if kind == "color" else []
            person_part = kind == "color" and part in ("head", "body")
            face = part == "head" and ident in SKIN
            if not (cloth or person_part or face or key in LETTERING or key in BLANK):
                shutil.copyfile(here, there)
                continue
            image = bpy.data.images.load(here)
            image.colorspace_settings.name = "Non-Color"
            rgb = atlas.read_image(image)[..., :3].astype(np.float32).copy()
            bpy.data.images.remove(image)
            for box in LETTERING.get(key, []):
                fill(rgb, box)
            for box in BLANK.get(key, []):
                ys, xs = box_slice(rgb.shape, box)
                rgb[ys, xs] = {"color": (.62, .66, .70), "normal": (.5, .5, 1), "specular": (.25, .25, .25)}[kind]
            for _, box, what, colour in cloth:
                recolour(rgb, box, what, colour)
            if person_part:
                tint_person(rgb, ident, part)
            if face:
                look = rgb.copy() if kind == "color" else colour_of(source, ident)
                restyle_face(rgb, kind, name, look)
            save_tga(there, rgb)
        print("PREPARED", name, target)


if __name__ == "__main__":
    main()
