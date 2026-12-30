"""Walls and grounds of the environment kit from real scans, each at its true size (system Python: numpy, OpenCV, Pillow; no Blender).

    python -I tools/blender/surface_scans.py [name ...]      names: brick ochre teal cream broken cement mossy wet damp concrete raw grain noise

Reads the untouched scans in .tmp/asset-staging/downloads/polyhaven (fetch-assets.py brings them back) and writes straight into
Assets/GameZombie/Art/Textures/Surfaces: T_Env_<Name>_BC (sRGB), _N (OpenGL, +Y), _MOS (R metal, G AO, B height, A smoothness).
EnvSurfaces.cs says how large a picture is in the world; GZ_Surface.shader lays them over each other. These replace the
stretched walls that env_textures.py once drew. Everything random is seeded, so a second run gives the same files.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cv2
import numpy as np
from PIL import Image
from env_textures import ROOT, STAGE, blend_n, cavity, flatten, load, lum, mix, noise, normal, rgb, step

SCANS = os.path.join(STAGE, "downloads", "polyhaven")
OUT = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Textures", "Surfaces")
S = 2048


def scan(name):
    """Colour, normal, occlusion, smoothness and height 0..1 of a scan."""
    at = lambda tag: os.path.join(SCANS, name, f"{name}_{tag}_2k.jpg")
    arm, height = load(at("arm"), S), load(at("disp"), S, True) if os.path.exists(at("disp")) else None
    if height is not None:
        low, high = np.percentile(height, [0.5, 99.5])
        height = np.clip((height - low) / max(high - low, 1e-3), 0, 1)
    # Most of a flat wall is open, whatever the scan says: only its hollows are in shade.
    return load(at("diff"), S), load(at("nor_gl"), S), np.clip(arm[..., 0] / np.percentile(arm[..., 0], 70), 0, 1), 1 - arm[..., 1], height


def grade(bc, target, grey=0.0, contrast=1.0):
    """Moves the average colour to target and keeps every stain; grey takes colour out, contrast works on the light only."""
    bc = mix(bc, np.repeat(lum(bc)[..., None], 3, 2), grey)
    light = lum(bc)[..., None]
    bc = bc * np.maximum(light / light.mean(), 0.02) ** (contrast - 1)
    return np.clip(bc * (rgb(target) / bc.mean((0, 1))), 0, 1)


def write(name, bc=None, n=None, ao=None, height=None, smooth=None):
    def save(suffix, a):
        Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, f"T_Env_{name}_{suffix}.png"), compress_level=9)
    if bc is not None:
        save("BC", bc)
    if n is not None:
        save("N", n)
    if smooth is not None:
        save("MOS", np.dstack([np.zeros_like(smooth), ao, height, np.clip(smooth, 0, 1)]))
    print("TEX", name, "" if bc is None else "#%02x%02x%02x" % tuple((bc.mean((0, 1)) * 255).astype(int)), flush=True)


def level(bc, radius, amount):
    """Takes out what is wider than radius pixels: broad stains come from the noise of the shader, which never repeats."""
    pad = min(int(radius * 3), S // 2)
    low = cv2.GaussianBlur(np.pad(bc, ((pad, pad), (pad, pad), (0, 0)), mode="wrap"), (0, 0), radius)[pad:-pad, pad:-pad]
    return np.clip(bc * (bc.mean((0, 1)) / np.maximum(low, 0.02)) ** amount, 0, 1)


def clay(c):
    """Takes blue out of what is red, as light as before. Under the blue of the night sky red bricks would turn purple; mortar and render stay grey."""
    red = cv2.GaussianBlur((c[..., 0] - c[..., 2]) / np.maximum(c.sum(2), 1e-3), (0, 0), 1.0)
    fired = step(0.07, 0.20, red)[..., None]
    return np.clip(c * mix(np.ones(3), np.array([0.995, 1.015, 0.84]), fired), 0, 1)


def near(mask, radius):
    """What lies within so many pixels of a tileable mask."""
    disc = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * radius + 1, 2 * radius + 1))
    return cv2.dilate(np.pad(mask.astype(np.uint8), radius, mode="wrap"), disc)[radius:-radius, radius:-radius] > 0


def small(mask, area):
    """The islands of a tileable mask with fewer pixels than area."""
    count, which, stats, _ = cv2.connectedComponentsWithStats(np.tile(mask, (2, 2)).astype(np.uint8), connectivity=8)
    few = stats[:, cv2.CC_STAT_AREA] < area
    few[0] = False
    few = few[which]
    # One that is cut by the border is whole in the middle of the four copies.
    return few[:S, :S] & few[S:, S:] & few[S:, :S] & few[:S, S:]


# --- walls ----------------------------------------------------------------------------------

def brick():
    """Small solid bricks, 22 x 6 cm with pale lime mortar, 40 courses in 3 m."""
    bc, n, ao, sm, h = scan("brick_wall_006")
    c = grade(level(bc, 180, 0.35), "#7d5949", 0.22, 1.10)
    soot = noise(S, 301, 2.2, low=2)
    c = c * (0.86 + 0.24 * soot)[..., None]
    mould = step(0.62, 0.95, noise(S, 302, 1.7, stretch=(1, 3), low=2) + 0.18 * (0.5 - h))
    c = mix(c, lum(c)[..., None] * rgb("#a7a48f") * 1.05, 0.55 * mould)
    write("BrickExposed", clay(c), n, ao, h, 0.10 + 0.5 * sm)


def ochre():
    """Yellow lime wash: scratches and a grey film, not one crack."""
    bc, n, ao, sm, h = scan("yellow_plaster")
    write("PlasterOchre", grade(level(bc, 300, 0.4), "#ad9465", 0.12, 1.15))
    write("Plaster", None, n, ao, h, 0.06 + 0.55 * sm)


def teal():
    bc, n, ao, sm, h = scan("blue_plaster_weathered")
    write("PlasterTeal", grade(level(bc, 300, 0.4), "#7b9487", 0.30, 1.25), n, ao, h, 0.06 + 0.5 * sm)


def cream():
    """Black mould and hair cracks on what was white once."""
    bc, n, ao, sm, h = scan("concrete_wall_003")
    write("PlasterCream", grade(level(bc, 260, 0.45), "#b3ab96", 0.32, 1.1), n, ao, h, 0.06 + 0.5 * sm)


def broken():
    """Render that has fallen off in sheets, with the bricks behind it. Alpha: 1 render, which the shader paints in the colour of the house, 0 brick."""
    bc, n, ao, sm, h = scan("damaged_plaster")
    red = (bc[..., 0] - bc[..., 2]) / np.maximum(bc.sum(2), 1e-3)
    render = 1 - cv2.GaussianBlur(step(0.085, 0.135, cv2.GaussianBlur(red, (0, 0), 2.0)), (0, 0), 1.0)
    light = lum(bc)[..., None]
    # Grey as light as the paint is meant to be, so that the colour of the house comes out right; stains stay.
    # Brick dust in it would come out pink.
    dust = step(0.03, 0.085, cv2.GaussianBlur(red, (0, 0), 2.0))[..., None]
    pale = mix(bc, np.repeat(light, 3, 2), 0.6 + 0.4 * dust)
    pale = np.clip(pale * (rgb("#bab3ac") / pale[render > 0.8].mean(0)), 0, 1)
    # As orange as the bare walls next door: dark red patches would pass for blood. A chip smaller than a hand does not reach the bricks.
    brick = mix(bc, np.repeat(light, 3, 2), 0.18)
    brick = clay(brick * (rgb("#845f48") / brick[render < 0.2].mean(0)))
    chip = cv2.GaussianBlur((small(near(render < 0.5, 14), 9000) & (render < 0.5)).astype(np.float32), (0, 0), 1.5)
    brick = mix(brick, light * (0.52 / light[render < 0.2].mean()) * rgb("#b3a282"), chip)
    c = mix(brick, pale, render)
    Image.fromarray((np.clip(np.dstack([c, render]), 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "T_Env_PlasterBroken_BC.png"), compress_level=9)
    write("PlasterBroken", None, n, ao, np.clip(0.55 * render + 0.45 * h, 0, 1), 0.07 + 0.45 * sm)


def cement():
    """The grey render under every coat of paint."""
    bc, n, ao, sm, h = scan("rough_plaster_brick_04")
    write("PlasterCement", grade(level(bc, 260, 0.4), "#676155", 0.25, 0.95), n, ao, h, 0.08 + 0.5 * sm)


def mossy():
    bc, n, ao, sm, h = scan("white_plaster_rough_02")
    # One metre of it covers a wall: whatever is wider than a hand would be seen again and again.
    write("PlasterMossy", grade(level(bc, 220, 0.7), "#54563f", 0.35, 0.95), n, ao, h, 0.10 + 0.5 * sm)


# --- grounds --------------------------------------------------------------------------------

def pebbles(size, across, seed):
    """Tileable stones: which one a pixel belongs to, how high it is there (0 in the gaps), and a random number per stone."""
    rng = np.random.default_rng(seed)
    cells = (np.stack(np.meshgrid(np.arange(across), np.arange(across)), 2) + 0.5 + rng.uniform(-0.46, 0.46, (across, across, 2))) * size / across
    luck = rng.random((across, across)).astype(np.float32)
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) + 0.5
    cx, cy = (x * across / size).astype(int), (y * across / size).astype(int)
    first, second = np.full((size, size), 1e9, np.float32), np.full((size, size), 1e9, np.float32)
    who = np.zeros((size, size), np.float32)
    for dy in range(-2, 3):
        for dx in range(-2, 3):
            i, j = (cx + dx) % across, (cy + dy) % across
            px, py = cells[j, i, 0] + (cx + dx - i) * size / across, cells[j, i, 1] + (cy + dy - j) * size / across
            d = np.hypot(x - px, y - py).astype(np.float32)
            near = d < first
            second = np.where(near, first, np.minimum(second, d))
            who = np.where(near, luck[j, i], who)
            first = np.minimum(first, d)
    return who, np.clip((second - first) * across / size * 1.6, 0, 1)


def asphalt(name, source, target, seed, grey, contrast, mend=0.0):
    bc, n, ao, sm, h = scan(source)
    if mend > 0:
        # A crack from edge to edge comes back with every picture: part of it is filled with the road from elsewhere.
        low = cv2.GaussianBlur(np.pad(lum(bc), 64, mode="wrap"), (0, 0), 9)[64:-64, 64:-64]
        crack = near(low < 0.80 * np.median(low), 14)
        crack = cv2.GaussianBlur(np.pad(crack.astype(np.float32), 64, mode="wrap"), (0, 0), 9)[64:-64, 64:-64] * mend
        away = lambda a: np.roll(a, (S * 3 // 7, S // 4), (0, 1))
        print("crack", round(float((crack > 0.1).mean()), 3), "under itself", round(float((crack * away(crack) > 0.1).mean()), 4))
        bc, n, ao, sm, h = mix(bc, away(bc), crack), blend_n(flatten(n, crack), flatten(away(n), 1 - crack)), mix(ao, away(ao), crack), mix(sm, away(sm), crack), mix(h, away(h), crack)
    # Flecks of road paint and leaves.
    odd = cv2.GaussianBlur(step(0.10, 0.18, bc.max(2) - bc.min(2)), (0, 0), 1.0)
    bc = mix(bc, np.repeat(np.minimum(lum(bc), 1.3 * lum(bc).mean())[..., None], 3, 2), odd)
    c = grade(level(bc, 200, 0.5), target, grey, contrast)
    grit = noise(S, seed, 0.4)
    fine = cavity(h, 6)
    fine = np.clip(0.5 + fine / (fine.std() * 5), 0, 1)
    # Bitumen in the gaps is darker and smoother than the stones worn bare by the wheels.
    c = c * (0.80 + 0.24 * fine + 0.16 * grit)[..., None]
    write(name, c, blend_n(n, normal(cv2.GaussianBlur(fine, (0, 0), 0.8), 1.2)), ao, 0.65 * fine + 0.35 * h, 0.22 + 0.22 * (1 - fine) + 0.12 * sm)


def wet():
    asphalt("AsphaltWet", "asphalt_04", "#5d5c59", 311, 0.35, 1.7)


def damp():
    asphalt("AsphaltDamp", "asphalt_02", "#5b5a56", 312, 0.2, 0.85, 0.65)


def concrete():
    """Cast slabs of one metre, joints 15 mm wide and full of dirt. Four metres, like the scan twice each way."""
    bc, n, ao, sm, h = scan("concrete_floor_worn_02")
    half = lambda a: cv2.resize(np.tile(a, (2, 2) + (1,) * (a.ndim - 2)), (S, S), interpolation=cv2.INTER_AREA)
    bc, n, ao, sm, h = half(bc), half(n), half(ao), half(sm), half(h)
    c = grade(level(bc, 150, 0.5), "#625e55", 0.45, 1.2)
    v, u = np.mgrid[0:S, 0:S].astype(np.float32) / S * 4
    d = np.minimum(np.abs(u - np.round(u)), np.abs(v - np.round(v))) + 0.005 * (noise(S, 27, 1.2) - 0.5)
    joint, rim, stain = 1 - step(0.004, 0.010, d), 1 - step(0.01, 0.09, d), noise(S, 21, 1.5, low=6)
    tone = (0.93 + 0.14 * np.random.default_rng(28).random((4, 4))).astype(np.float32)[v.astype(int) % 4, u.astype(int) % 4]
    c = c * (tone * (1 - 0.45 * joint - 0.12 * rim * (0.4 + 0.6 * stain)))[..., None]
    write("ConcreteFloor", c, blend_n(n, normal(-cv2.GaussianBlur(joint, (0, 0), 0.8), 1.8)), ao * (1 - 0.5 * joint), np.clip(0.35 + 0.5 * h - 0.35 * joint - 0.1 * rim, 0, 1), 0.16 + 0.55 * sm)


def raw():
    """Structural concrete: poles, columns, barriers. The boards of the formwork still show."""
    bc, n, ao, sm, h = scan("rough_plaster_brick_04")
    v = np.mgrid[0:S, 0:S][0].astype(np.float32) / S * 10
    board = (0.95 + 0.1 * np.random.default_rng(321).random(10)).astype(np.float32)[v.astype(int) % 10]
    seam = 1 - step(0.0, 0.05, np.abs(v - np.round(v)) + 0.02 * (noise(S, 322, 1.5) - 0.5))
    c = grade(level(bc, 200, 0.6), "#827f77", 0.6, 0.85) * (board * (1 - 0.25 * seam) * (0.86 + 0.26 * noise(S, 25, 2.2, stretch=(1, 3), low=2)))[..., None]
    write("ConcreteRaw", c, blend_n(flatten(n, 0.25), normal(-cv2.GaussianBlur(seam, (0, 0), 1.0), 0.8)), ao, h, 0.12 + 0.45 * sm)


# --- what the shader lays over all of them --------------------------------------------------

def grain():
    """Seen from less than four metres: stones in bitumen, or sand in lime when it is laid smaller. RG normal, B colour (half is none), A how high."""
    size = 1024
    who, high = pebbles(size, 46, 331)
    small, low = pebbles(size, 118, 332)
    # Four stones in ten stick out, the rest lie deep in sand.
    out = step(0.52, 0.62, who)
    height = np.maximum(out * high ** 0.45 * (0.6 + 0.4 * who), 0.42 * low ** 0.5 * (0.5 + 0.5 * small)) + 0.10 * noise(size, 333, 0.6)
    n = normal(cv2.GaussianBlur(height, (0, 0), 1.0), 5.0)
    tone = np.where(out > 0.5, 0.36 + 0.5 * ((who * 37.7) % 1), 0.40 + 0.2 * small) * (0.80 + 0.35 * np.clip(height, 0, 1))
    tone = tone + 0.5 - tone.mean()
    Image.fromarray((np.clip(np.dstack([n[..., 0], n[..., 1], tone, height]), 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "T_Env_SurfaceGrain_MOS.png"), compress_level=9)
    print("TEX SurfaceGrain", flush=True)


def cracks(size, cells, seed):
    """A few long hair cracks that fork and run out: borders of large bent cells, where a second noise lets them be."""
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
    bend = lambda k: (noise(size, seed + k, 2.4, low=2) - 0.5) * 0.16 + (noise(size, seed + k + 2, 1.7, low=8) - 0.5) * 0.035
    x, y = x + bend(1), y + bend(2)
    points = rng.random((cells, 2))
    first, second = np.full((size, size), 9.0, np.float32), np.full((size, size), 9.0, np.float32)
    for px, py in points:
        for ox in (-1, 0, 1):
            for oy in (-1, 0, 1):
                d = np.hypot(x - px - ox, y - py - oy).astype(np.float32)
                second = np.where(d < first, first, np.minimum(second, d))
                first = np.minimum(first, d)
    wide = 0.0016 + 0.0030 * noise(size, seed + 5, 1.8, low=4)
    return np.clip(1 - (second - first) / wide, 0, 1) ** 0.7


def noise_map():
    """Four unlike noises in one picture, read twice at two sizes. R broad stains, G ragged patches, B hair cracks, A water run down a wall."""
    size = 1024
    ragged = 0.72 * noise(size, 341, 2.0, low=3) + 0.28 * noise(size, 342, 1.1, low=10)
    a, b = np.percentile(ragged, [1, 99])
    runs = noise(size, 343, 1.5, stretch=(1, 14), low=5) * 0.75 + noise(size, 344, 1.8, stretch=(1, 5), low=3) * 0.25
    c, d = np.percentile(runs, [1, 99])
    out = np.dstack([noise(size, 345, 2.8, low=2), np.clip((ragged - a) / (b - a), 0, 1), cracks(size, 13, 351), np.clip((runs - c) / (d - c), 0, 1)])
    Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "T_Env_SurfaceNoise_MOS.png"), compress_level=9)
    print("TEX SurfaceNoise", flush=True)


NAMES = {"brick": brick, "ochre": ochre, "teal": teal, "cream": cream, "broken": broken, "cement": cement, "mossy": mossy, "wet": wet, "damp": damp, "concrete": concrete, "raw": raw,
         "grain": grain, "noise": noise_map}
if __name__ == "__main__":
    for one in sys.argv[1:] or NAMES:
        NAMES[one]()
