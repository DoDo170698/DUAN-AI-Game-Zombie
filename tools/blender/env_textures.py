"""Builds every texture of the environment kit (system Python: numpy, OpenCV, Pillow; no Blender).

    python -I tools/blender/env_textures.py [group ...]      groups: surfaces procedural swatch signs decals props

Run env_exr.py first (props need its PNG files). Output: .tmp/asset-staging/processed/environment/Materials/
T_Env_<Name>_BC (sRGB), _N (OpenGL, +Y), _MOS (R metal, G AO, B puddle mask or 0, A smoothness), _E (sRGB, emission).
Everything random is seeded, so a second run gives the same files.
"""
import os
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
STAGE = os.path.join(ROOT, ".tmp", "asset-staging")
PH = os.path.join(STAGE, "extracted", "polyhaven")
ACG = os.path.join(STAGE, "extracted", "ambientcg")
SK = os.path.join(STAGE, "extracted", "sketchfab")
EXR = os.path.join(ROOT, ".tmp", "env-work", "exr")
FONTS = os.path.join(STAGE, "downloads", "googlefonts")
OUT = os.path.join(STAGE, "processed", "environment", "Materials")


# --- helpers --------------------------------------------------------------------------------

def load(path, size=None, gray=False):
    im = Image.open(path)
    im = im.convert("L" if gray else "RGB")
    if size and im.size != (size, size):
        im = im.resize((size, size), Image.LANCZOS)
    return np.asarray(im, np.float32) / 255


def save(name, suffix, a):
    a = np.clip(a, 0, 1)
    Image.fromarray((a * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, f"T_Env_{name}_{suffix}.png"), compress_level=6)


def write_set(name, bc=None, n=None, smooth=None, metal=0.0, ao=1.0, mask=0.0, alpha=None):
    if bc is not None:
        save(name, "BC", np.dstack([bc, alpha]) if alpha is not None else bc)
    if n is not None:
        save(name, "N", n)
    if smooth is not None:
        full = lambda v: np.broadcast_to(np.asarray(v, np.float32), smooth.shape)
        save(name, "MOS", np.dstack([full(metal), full(ao), full(mask), smooth]))
    print("TEX", name, flush=True)


def noise(size, seed, beta=2.0, stretch=(1, 1), low=1, normalise=True):
    """Tileable 1/f noise in 0..1. stretch=(x, y) > 1 makes features longer along that axis."""
    rng = np.random.default_rng(seed)
    f = np.fft.rfft2(rng.standard_normal((size, size)))
    fy = np.fft.fftfreq(size)[:, None] * size * stretch[1]
    fx = np.fft.rfftfreq(size)[None, :] * size * stretch[0]
    r = np.sqrt(fx * fx + fy * fy)
    r[0, 0] = 1
    amp = r ** (-beta / 2 - 0.5)
    amp[r < low] = 0
    amp[0, 0] = 0
    h = np.fft.irfft2(f * amp, s=(size, size)).astype(np.float32)
    if normalise:
        a, b = np.percentile(h, [0.5, 99.5])
        h = np.clip((h - a) / (b - a), 0, 1)
    return h


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    if np.ndim(t) == 2 and (np.ndim(a) == 3 or np.ndim(b) in (1, 3)):
        t = t[..., None]
    return a * (1 - t) + b * t


def rgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


def lum(c):
    return c @ np.array([0.299, 0.587, 0.114], np.float32)


def normal(height, strength):
    """Height in the units of `strength` pixels to an OpenGL normal map; wraps at the borders."""
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * strength
    gd = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * strength
    n = np.dstack([-gx, gd, np.ones_like(gx)])
    return n / np.linalg.norm(n, axis=2, keepdims=True) * 0.5 + 0.5


def flatten(n, amount):
    v = n * 2 - 1
    v[..., :2] *= (1 - amount)[..., None] if np.ndim(amount) else 1 - amount
    return v / np.maximum(np.linalg.norm(v, axis=2, keepdims=True), 1e-6) * 0.5 + 0.5


def blend_n(a, b):
    a, b = a * 2 - 1, b * 2 - 1
    v = np.dstack([a[..., 0] + b[..., 0], a[..., 1] + b[..., 1], a[..., 2] * b[..., 2]])
    return v / np.linalg.norm(v, axis=2, keepdims=True) * 0.5 + 0.5


def cavity(h, radius):
    pad = int(radius * 3)
    b = cv2.GaussianBlur(np.pad(h, pad, mode="wrap"), (0, 0), radius)[pad:-pad, pad:-pad]
    return h - b


def ph(name, size=2048):
    d = os.path.join(PH, name)
    arm = load(os.path.join(d, name + "_arm_2k.jpg"), size)
    return (load(os.path.join(d, name + "_diff_2k.jpg"), size), load(os.path.join(d, name + "_nor_gl_2k.jpg"), size),
            arm[..., 0], 1 - arm[..., 1], arm[..., 2])


def tint(bc, target, amount=1.0, contrast=1.0):
    """Keeps the detail of bc and moves its average to target."""
    l = lum(bc)
    d = (l / l.mean()) ** contrast
    return mix(bc, np.clip(d[..., None] * rgb(target), 0, 1), amount)


# --- scanned surfaces -----------------------------------------------------------------------

def surfaces():
    S = 2048
    # Asphalt after rain: one colour map, two wetness levels.
    bc, n, ao, sm, _ = ph("asphalt_02")
    # Blotches wider than half a metre would show the four-metre repeat; large pools are separate pieces (Puddle).
    puddle = step(0.66, 0.92, noise(S, 11, 2.4, low=6) + 0.10 * (noise(S, 12, 1.2) - 0.5))
    damp = step(0.25, 0.75, noise(S, 13, 1.5, low=6))
    grit = 0.86 + 0.28 * noise(S, 14, 0.5)[..., None]
    base = np.clip(bc * 0.62 * grit, 0, 1)
    write_set("AsphaltDamp", base, n, 0.38 + 0.18 * damp + 0.1 * sm, 0, ao)
    write_set("AsphaltWet", base * (1 - 0.16 * puddle[..., None]), flatten(n, 0.45 * puddle),
              np.maximum(0.44 + 0.2 * damp + 0.1 * sm, 0.72 * puddle), 0, mix(ao, 1.0, puddle), puddle)

    bc, n, ao, sm, _ = ph("concrete_floor_worn_001")
    stain = noise(S, 21, 1.5, low=6)
    grime = step(0.55, 0.9, noise(S, 22, 1.3, low=5))
    wet = step(0.66, 0.95, noise(S, 23, 2.6, low=5))
    c = tint(bc, "#726c60", 0.8, 1.15) * (0.86 + 0.16 * stain[..., None] + 0.16 * (noise(S, 26, 0.5)[..., None] - 0.5))
    c = mix(c, c * rgb("#8a7a63"), grime * 0.35) * (1 - 0.2 * wet[..., None])
    # Slabs of one metre. The joints are 15 mm wide and full of dirt of nearly the same brown.
    v, u = np.mgrid[0:S, 0:S].astype(np.float32) / S * 4
    d = np.minimum(np.abs(u - np.round(u)), np.abs(v - np.round(v))) + 0.005 * (noise(S, 27, 1.2) - 0.5)
    joint, rim = 1 - step(0.004, 0.010, d), 1 - step(0.01, 0.09, d)
    tone = (0.95 + 0.1 * np.random.default_rng(28).random((4, 4))).astype(np.float32)[v.astype(int) % 4, u.astype(int) % 4]
    c = c * tone[..., None] * (1 - 0.3 * joint - 0.09 * rim * (0.4 + 0.6 * stain))[..., None]
    write_set("ConcreteFloor", c, flatten(blend_n(n, normal(-joint, 1.8)), 0.8 * wet), np.maximum(0.12 + sm * 0.9 + 0.12 * (1 - grime), 0.88 * wet) * (1 - 0.5 * joint),
              0, ao * (1 - 0.5 * joint), wet)
    # Four pools in a 2 x 2 atlas, blended over the ground: a damp band that fades out, then dark water as smooth as a mirror.
    P, H = 1024, 512
    y, x = np.mgrid[0:H, 0:H].astype(np.float32) / H * 2 - 1
    fields = []
    for k in range(4):
        shape = 1 - np.hypot(x * (1.0 + 0.25 * (k % 2)), y * (1.25 - 0.25 * (k % 2))) + 0.9 * (noise(H, 30 + k, 3.0, low=2) - 0.5)
        fields.append(shape * step(1.0, 0.86, np.maximum(np.abs(x), np.abs(y))) - 0.12)
    field = np.vstack([np.hstack(fields[:2]), np.hstack(fields[2:])]) + 0.04 * (noise(P, 34, 1.4) - 0.5)
    rim = lambda level, reach: step(0.08, 0.92, cv2.GaussianBlur((field > level).astype(np.float32), (0, 0), reach) + 0.10 * (noise(P, 40, 1.8) - 0.5))
    damp, deep = rim(-0.04, 26), step(0.35, 1, rim(0.03, 15))
    # A third darker than the market floor; the material for asphalt has a darker tint.
    # The water is partly metal in the mask: at night the plain mirror of water drowns in the light on the floor below it.
    c = mix(np.broadcast_to(rgb("#40392f"), (P, P, 3)), rgb("#736c60"), deep)
    # Hardly visible ripples: they pull the image of a lamp into the long streak one expects on water.
    waves = normal(cv2.GaussianBlur(noise(P, 41, 2.6, low=14), (0, 0), 3), 10.0) * 2 - 1
    waves[..., :2] *= 0.03 / waves[..., :2].std()
    write_set("Puddle", c, mix(normal(noise(P, 36, 1.6), 0.5), waves * 0.5 + 0.5, deep), 0.42 + 0.53 * deep, 0.72 * deep, 1, deep, alpha=0.40 * damp + 0.47 * deep)
    litter(P)
    # Road paint, worn through.
    worn = noise(P, 37, 1.3, low=3) * 0.7 + noise(P, 38, 0.4) * 0.3
    write_set("PaintWorn", np.broadcast_to(rgb("#b9b4a2"), (P, P, 3)) * (0.7 + 0.4 * noise(P, 39, 1.4)[..., None]), normal(noise(P, 38, 0.4), 1.5),
              0.35 + 0.2 * worn, 0, 1, alpha=np.clip(0.5 + (worn - 0.40) * 6, 0, 1))
    # One wheel of a coach, from the first touch to the last: V runs along the whole mark, both ends fade.
    along, across = np.linspace(0, 1, P)[:, None], np.abs(np.linspace(-1, 1, P))[None]
    tread = step(1.0, 0.7, across) * (0.55 + 0.45 * step(0.12, 0.2, np.abs(across - 0.42)))
    write_set("TyreMark", np.broadcast_to(rgb("#141311"), (P, P, 3)) * 1.0, normal(noise(P, 42, 1.0), 0.5), np.full((P, P), 0.4, np.float32), 0, 1,
              alpha=0.35 * tread * step(0, 0.25, along) * step(1, 0.75, along) * (0.45 + 0.55 * step(0.3, 0.7, noise(P, 43, 1.4, stretch=(6, 1), low=2))))
    # Structural concrete: poles, columns, barriers.
    pores = noise(S, 24, 0.6)
    c = tint(bc, "#8f8b82", 0.85, 1.5) * (0.78 + 0.4 * noise(S, 25, 2.2, stretch=(1, 3), low=2)[..., None])
    h = -step(0.93, 1.0, pores)
    write_set("ConcreteRaw", c * (1 + 0.35 * h[..., None]), blend_n(n, normal(cv2.GaussianBlur(h, (0, 0), 1), 1.2)),
              0.16 + 0.12 * stain, 0, ao)

    # Lime-washed wall: the scan is red, so only the paint is recoloured; N and MOS are shared by the colours.
    bc, n, ao, sm, _ = ph("peeling_painted_wall")
    chroma = (bc[..., 0] - bc[..., 2]) / np.maximum(bc.sum(2), 1e-3)
    paint = cv2.GaussianBlur(step(0.105, 0.145, chroma), (0, 0), 1.2)
    l = lum(bc)
    detail = (l / l[paint > 0.5].mean())[..., None]
    fade, drip = noise(S, 31, 2.2, low=2), noise(S, 32, 1.8, stretch=(1, 8), low=3)
    bare = tint(bc, "#8C8578", 1.0, 1.1)
    for name, main, pale in (("PlasterOchre", "#AD8C4B", "#B8A67A"), ("PlasterTeal", "#6A8C80", "#8FA598"), ("PlasterCream", "#B5AA92", "#C4BDAE")):
        colour = mix(np.broadcast_to(rgb(main), bc.shape), rgb(pale), step(0.1, 1.0, fade))
        c = mix(bare, colour * detail ** 1.3, paint)
        c = c * (1 - 0.34 * step(0.55, 0.95, drip)[..., None] * rgb("#5a6a78"))
        write_set(name, c)
    write_set("Plaster", None, n, np.clip(sm * 0.7 + 0.1 * step(0.55, 0.95, drip), 0, 1), 0, ao)

    for src, dst, dark in (("worn_plaster_wall", "PlasterCement", 0.86), ("worn_mossy_plasterwall", "PlasterMossy", 0.72), ("rough_plaster_brick", "BrickExposed", 0.8)):
        bc, n, ao, sm, _ = ph(src)
        if dst != "BrickExposed":
            # Hand-sized dark patches read as camouflage on a wall seen across the square: keep the grain, level the patches.
            pad = 256
            low = cv2.GaussianBlur(np.pad(bc, ((pad, pad), (pad, pad), (0, 0)), mode="wrap"), (0, 0), 22)[pad:-pad, pad:-pad]
            even = (bc.mean((0, 1)) / np.maximum(low, 0.02)) ** (0.9 if dst == "PlasterCement" else 0.6)
            streak = 0.86 + 0.2 * noise(bc.shape[0], 51, 1.6, stretch=(1, 9), low=3)
            bc = np.clip(mix(bc * even, np.broadcast_to(bc.mean((0, 1)), bc.shape), 0.3) * streak[..., None], 0, 1)
        write_set(dst, bc * dark * (rgb("#f2f5e4") if dst == "PlasterMossy" else 1), n, np.clip(sm * 0.8 + 0.08, 0, 1), 0, ao)

    bc, n, ao, sm, mt = ph("corrugated_iron_02")
    rust = step(0.56, 0.78, noise(S, 41, 2.0, stretch=(1, 4), low=2) + 0.18 * (noise(S, 42, 0.9) - 0.5))
    c = mix(tint(bc, "#8b9294", 0.9, 1.2), mix(rgb("#7a4326"), rgb("#4a2a1a"), noise(S, 43, 1.0)) * (0.6 + 0.6 * l.mean()), rust * 0.85)
    write_set("TinGrey", c, n, np.clip(0.5 - 0.32 * rust + 0.1 * (noise(S, 44, 1.6) - 0.5), 0, 1), 0.85 * (1 - rust), ao)
    bc, n, ao, sm, mt = ph("rusty_corrugated_iron")
    write_set("TinRust", bc * 0.95, n, np.clip(sm * 0.8, 0, 0.5), mt * 0.3, ao)

    d = os.path.join(ACG, "Tiles107", "Tiles107_2K-JPG_")
    bc, n, sm, ao = load(d + "Color.jpg", 1024), load(d + "NormalGL.jpg", 1024), 1 - load(d + "Roughness.jpg", 1024, True), load(d + "AmbientOcclusion.jpg", 1024, True)
    grout = step(0.9, 0.7, lum(bc))
    dirt = step(0.45, 0.95, noise(1024, 51, 1.9, stretch=(1, 2)))
    c = mix(bc * rgb("#dcdccf") * 0.92, rgb("#5d5342"), np.clip(grout * 0.75 + dirt * 0.45, 0, 1))
    write_set("TileWhite", c, n, np.clip(0.82 - 0.45 * dirt - 0.5 * grout, 0.05, 1), 0, ao)

    d = os.path.join(ACG, "PaintedMetal006", "PaintedMetal006_2K-JPG_")
    bc, n = load(d + "Color.jpg"), load(d + "NormalGL.jpg")
    sm, mt, ao = 1 - load(d + "Roughness.jpg", gray=True), load(d + "Metalness.jpg", gray=True), load(d + "AmbientOcclusion.jpg", gray=True)
    paint = cv2.GaussianBlur(step(-0.02, 0.06, bc[..., 1] - bc[..., 0]), (0, 0), 0.8)
    l = lum(bc)
    detail = (l / l[paint > 0.5].mean())[..., None]
    for name, colour in (("MetalGreen", "#2f6152"), ("MetalBlue", "#355a78"), ("MetalGrey", "#73777a")):
        write_set(name, mix(bc * 0.85, rgb(colour) * detail, paint))
    write_set("MetalPaint", None, n, np.clip(sm, 0, 0.7), mt * 0.4, ao)


# --- generated surfaces ---------------------------------------------------------------------

def procedural():
    # Pavement: 0.4 m pressed cement tiles with 4 x 4 raised squares, two colours. 8 tiles across 3.2 m.
    S, k = 2048, 8
    p = S // k
    y, x = np.mgrid[0:S, 0:S]
    ty, tx, u, v = y // p, x // p, (x % p) / p, (y % p) / p
    rng = np.random.default_rng(61)
    lvl, shift = rng.uniform(-1, 1, (k, k)).astype(np.float32), rng.uniform(0, 1, (k, k))
    edge = np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v))
    cu, cv_ = np.abs((u * 4) % 1 - 0.5), np.abs((v * 4) % 1 - 0.5)
    stud = 1 - step(0.36, 0.44, np.maximum(cu, cv_))
    joint = 1 - step(0.008, 0.022, edge)
    wear, grit = noise(S, 62, 2.2, low=2), noise(S, 63, 0.7)
    h = 0.35 * stud * (1 - 0.7 * step(0.6, 0.9, wear)) + 0.12 * grit + 0.25 * lvl[ty, tx] - 1.0 * joint
    red = ((tx + ty) % 2 == 0)
    c = np.where(red[..., None], rgb("#7d4a3c"), rgb("#8f8468")) * (0.78 + 0.28 * shift[ty, tx][..., None] + 0.3 * (grit[..., None] - 0.5))
    dirt = np.clip(step(0.4, 0.9, wear) * 0.55 + (1 - stud) * 0.35 + joint * 0.7, 0, 1)
    c = mix(c, rgb("#2e2a24"), dirt * 0.8)
    wet = step(0.64, 0.76, noise(S, 64, 2.6, low=2))
    write_set("Sidewalk", c * (1 - 0.35 * wet[..., None]), flatten(normal(cv2.GaussianBlur(h, (0, 0), 1.2), 5), 0.6 * wet),
              np.maximum(0.3 + 0.15 * wear, 0.85 * wet), 0, 1 - 0.6 * joint - 0.15 * (1 - stud), wet)

    # Encaustic cement floor tiles, own pattern. 8 tiles of 0.2 m across 1.6 m.
    S = 1024; p = S // k
    y, x = np.mgrid[0:S, 0:S]
    ty, tx, u, v = y // p, x // p, ((x % p) + 0.5) / p, ((y % p) + 0.5) / p
    a, b = np.where(tx % 2 == 0, u, 1 - u), np.where(ty % 2 == 0, v, 1 - v)
    r0, r1 = np.hypot(a, b), np.hypot(1 - a, 1 - b)
    c = np.broadcast_to(rgb("#b3a37d"), (S, S, 3)).copy()
    aa = lambda d: step(0.012, -0.012, d)
    c = mix(c, rgb("#3c5d59"), aa(np.abs(r0 - 0.78) - 0.09))
    c = mix(c, rgb("#94703a"), aa(r1 - 0.42))
    c = mix(c, rgb("#c9b98f"), aa(np.abs(a - b) + 0.9 * np.abs(a + b - 1.45) - 0.2))
    c = mix(c, rgb("#6d3a2a"), aa(a + b - 0.3))
    c = mix(c, rgb("#c9b98f"), aa(a + b - 0.17))
    edge = np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v))
    joint = 1 - step(0.004, 0.02, edge)
    wear = noise(S, 71, 2.0, low=2)
    rng = np.random.default_rng(72)
    lvl = rng.uniform(0.86, 1.08, (k, k)).astype(np.float32)[ty, tx]
    scratch = step(0.8, 1.0, noise(S, 73, 0.8))
    c = mix(c * lvl[..., None], rgb("#6b6352"), 0.45 * step(0.4, 0.95, wear) + 0.15 * scratch)
    c = mix(c, rgb("#2a251e"), joint * 0.85)
    write_set("FloorPattern", c * 0.86, normal(cv2.GaussianBlur(-joint + 0.3 * lvl, (0, 0), 0.8), 2.5),
              np.clip(0.55 - 0.3 * wear - 0.4 * joint, 0.05, 1), 0, 1 - 0.5 * joint)

    # Rolling shutter: 24 curved slats across 2 m.
    S, k = 1024, 24
    y, x = np.mgrid[0:S, 0:S].astype(np.float32)
    t = (y * k / S) % 1
    prof = np.sqrt(np.clip(1 - ((t - 0.52) / 0.5) ** 2, 0, 1))
    groove = 1 - step(0.0, 0.1, np.minimum(t, 1 - t))
    dent = noise(S, 81, 3.0, low=2)
    h = prof * 9 - groove * 3 + dent * 5
    streak = noise(S, 82, 1.3, stretch=(1, 14), low=2)
    blotch = noise(S, 83, 1.9, low=2)
    rust = step(0.62, 0.86, 0.5 * streak + 0.5 * blotch + 0.14 * groove)
    under = step(0.55, 1.0, t)
    for name, colour in (("ShutterGrey", "#9aa0a0"), ("ShutterBlue", "#46697f"), ("ShutterGreen", "#4c7566")):
        c = rgb(colour) * (0.8 + 0.35 * blotch[..., None])
        c = mix(c, rgb("#3b3630"), np.clip(0.42 * step(0.45, 0.95, streak) + 0.35 * under * blotch + 0.7 * groove, 0, 0.9))
        c = mix(c, mix(rgb("#74401f"), rgb("#3f2417"), noise(S, 84, 0.9)), rust * 0.8)
        write_set(name, c)
    write_set("Shutter", None, normal(h, 1.0), np.clip(0.5 - 0.18 * blotch - 0.3 * rust - 0.2 * groove, 0.05, 1), 0.25 * (1 - rust), 1 - 0.7 * groove)

    # Weathered boards: 10 across 2 m, grain along U.
    S, k = 1024, 10
    y, x = np.mgrid[0:S, 0:S]
    row = (y * k // S)
    t = (y * k / S) % 1
    rng = np.random.default_rng(91)
    off = rng.integers(0, S, k)
    warp = (noise(S, 92, 2.6, stretch=(4, 1), low=2) - 0.5) * 60
    grain0, fine0 = noise(S, 93, 1.3, stretch=(26, 1), low=3), noise(S, 94, 0.7, stretch=(40, 1), low=8)
    yy, xx = (y + warp + off[row] * 1.7).astype(int) % S, (x + off[row]) % S
    grain, fine = grain0[yy, xx], fine0[yy, xx]
    gap = 1 - step(0.02, 0.07, np.minimum(t, 1 - t))
    # Butt joints and nail heads, one joint per board.
    jx = rng.integers(0, S, k)[row]
    dj = np.abs((x - jx + S // 2) % S - S // 2)
    gap = np.maximum(gap, 1 - step(1, 3, dj))
    nail = np.zeros((S, S), np.float32)
    for r in range(k):
        for o in (-14, 14):
            for f in (0.25, 0.75):
                cv2.circle(nail, (int((jx[int((r + 0.5) * S / k), 0] + o) % S), int((r + f) * S / k)), 3, 1, -1, cv2.LINE_AA)
    tone = rng.uniform(0.72, 1.12, k).astype(np.float32)[row]
    c = mix(np.broadcast_to(rgb("#8a6a48"), (S, S, 3)), rgb("#5a412c"), step(0.2, 0.95, grain)) * tone[..., None]
    c = mix(c, rgb("#7d776c"), 0.45 * step(0.45, 0.9, noise(S, 95, 2.0, stretch=(3, 1), low=2)))
    c = c * (0.82 + 0.36 * fine[..., None])
    c = mix(c, rgb("#17110c"), np.clip(gap * 0.95 + nail * 0.75, 0, 1))
    write_set("WoodPlank", c, normal(cv2.GaussianBlur(fine * 1.6 + grain * 1.4 - gap * 7 - nail, (0, 0), 0.7), 1.3),
              np.clip(0.3 - 0.14 * grain + 0.1 * fine, 0.05, 1), 0, 1 - 0.75 * gap)

    # PVC tarpaulin with creases: plain blue, plain orange and the three-colour stripes of market awnings.
    y, x = np.mgrid[0:S, 0:S].astype(np.float32)
    ridge = lambda seed, s=(1, 1): 1 - np.abs(noise(S, seed, 2.3, stretch=s, low=2) * 2 - 1)
    crease = ridge(101, (1, 2)) ** 6 + 0.7 * ridge(102, (2, 1)) ** 8
    weave = 0.5 + 0.25 * (np.sin(x * 2 * np.pi / 4) + np.sin(y * 2 * np.pi / 4))
    sag = noise(S, 103, 3.2, low=2)
    grime = step(0.4, 0.95, noise(S, 104, 1.8, stretch=(1, 3), low=2))
    stripe = np.zeros((S, S, 3), np.float32)
    band = (x * 16 / S).astype(int) % 4
    for i, h_ in enumerate(("#8c2f2a", "#c9c4b4", "#2f5688", "#c9c4b4")):
        stripe[band == i] = rgb(h_)
    for name, c in (("TarpBlue", rgb("#2c5f93")), ("TarpOrange", rgb("#a8632a")), ("TarpStripe", stripe), ("TarpGreen", rgb("#3b5f45"))):
        c = np.broadcast_to(c, (S, S, 3)) * (0.86 + 0.16 * weave[..., None])
        c = mix(c, c * 0.45 + 0.28 * rgb("#c8c8c0"), np.clip(crease * 0.5, 0, 0.6))
        c = mix(c, rgb("#3a362c"), grime * 0.42)
        write_set(name, c)
    write_set("Tarp", None, normal(sag * 34 + crease * 3 + weave * 0.35, 1.0), np.clip(0.52 - 0.3 * grime - 0.15 * crease, 0.05, 1), 0, 1.0)

    # Dark roofed windows seen from outside: opaque glass with dust; no reflection of a real place.
    dust = noise(S, 111, 2.0, stretch=(1, 2), low=2)
    c = mix(np.broadcast_to(rgb("#0d1416"), (S, S, 3)), rgb("#4a4a42"), step(0.45, 1.0, dust) * 0.5)
    write_set("GlassDark", c, normal(noise(S, 112, 3.0, low=2) * 6, 1.0), np.clip(0.93 - 0.5 * step(0.45, 1, dust), 0, 1), 0, 1.0)


# --- one shared atlas for small generated props -----------------------------------------------

# name: (colour, second colour, metal, smoothness, style). Order is the cell index, row by row from the top left.
SWATCHES = [
    ("plastic_red", "#7f1d1c", "#5c1716", 0, .55, "plastic"), ("plastic_blue", "#1f4a86", "#183763", 0, .55, "plastic"),
    ("plastic_green", "#2a6b45", "#1d4c33", 0, .55, "plastic"), ("plastic_yellow", "#b08a24", "#8a6a1c", 0, .55, "plastic"),
    ("plastic_white", "#b9b7ac", "#8f8b7c", 0, .5, "plastic"), ("plastic_black", "#1a1b1c", "#26272a", 0, .5, "plastic"),
    ("plastic_orange", "#a5501f", "#7c3a17", 0, .55, "plastic"), ("plastic_pink", "#a4566d", "#7f4054", 0, .55, "plastic"),
    ("metal_galvanised", "#9ba1a3", "#7b8184", .9, .55, "metal"), ("metal_stainless", "#b9bcbc", "#9da1a2", 1, .72, "brushed"),
    ("metal_black", "#2a2b2c", "#3b3632", .5, .4, "metal"), ("metal_rust", "#6B3A24", "#3a2116", .1, .18, "rust"),
    ("metal_brass", "#9a7a3c", "#6d5526", 1, .6, "metal"), ("metal_iron", "#5f6163", "#4a3a30", .7, .4, "rusty"),
    ("metal_aluminium", "#a7abad", "#8c9092", 1, .5, "brushed"), ("metal_chrome", "#c9cccd", "#b0b4b6", 1, .88, "metal"),
    ("paint_green", "#2f6152", "#5b3520", 0, .42, "rusty"), ("paint_blue", "#355a78", "#5b3520", 0, .42, "rusty"),
    ("paint_red", "#74231d", "#4a2a1a", 0, .42, "rusty"), ("paint_yellow", "#a88436", "#5b3520", 0, .42, "rusty"),
    ("paint_white", "#b4b2a6", "#6b4a34", 0, .42, "rusty"), ("paint_grey", "#74797b", "#5b3f30", 0, .42, "rusty"),
    ("paint_teal", "#4d7f7c", "#5b3520", 0, .42, "rusty"), ("paint_cream", "#a99c7c", "#5f4631", 0, .42, "rusty"),
    ("wood_light", "#97734c", "#6a4c30", 0, .3, "wood"), ("wood_dark", "#523824", "#312013", 0, .38, "wood"),
    ("plywood", "#a08258", "#83663f", 0, .25, "wood"), ("cardboard", "#8f7149", "#735836", 0, .16, "paper"),
    ("styrofoam", "#c6c6be", "#a29f92", 0, .2, "foam"), ("rubber", "#19191a", "#2a2826", 0, .3, "paper"),
    ("concrete", "#837f76", "#605c54", 0, .2, "paper"), ("paper", "#b5ad98", "#8d836b", 0, .2, "paper"),
    ("cloth_red", "#7a2424", "#541717", 0, .12, "cloth"), ("cloth_blue", "#33506f", "#223750", 0, .12, "cloth"),
    ("cloth_green", "#48644a", "#304632", 0, .12, "cloth"), ("cloth_yellow", "#a88840", "#7a612b", 0, .12, "cloth"),
    ("cloth_white", "#b3aea1", "#87806f", 0, .12, "cloth"), ("cloth_black", "#202226", "#121316", 0, .12, "cloth"),
    ("sack", "#9a8257", "#6b5836", 0, .12, "cloth"), ("canvas", "#6d6247", "#4c432f", 0, .12, "cloth"),
    ("leaf_green", "#3c6428", "#24451b", 0, .42, "leaf"), ("leaf_light", "#76923f", "#4e6d28", 0, .4, "leaf"),
    ("tomato", "#9c2a1a", "#7a2414", 0, .72, "fruit"), ("orange_fruit", "#bd7420", "#99581a", 0, .5, "fruit"),
    ("pumpkin", "#a8652a", "#7d4a22", 0, .4, "fruit"), ("eggplant", "#3b2140", "#28152d", 0, .75, "fruit"),
    ("radish", "#c0bba6", "#99936f", 0, .45, "fruit"), ("mango", "#8e9a3a", "#b08c2c", 0, .5, "fruit"),
    ("meat", "#7d2f2b", "#b79a8b", 0, .62, "meat"), ("meat_fat", "#b99f90", "#8a4a42", 0, .55, "meat"),
    ("fish", "#8d979b", "#59646b", .35, .72, "fruit"), ("rice", "#c4beac", "#a59d86", 0, .2, "grain"),
    ("egg", "#b98f6d", "#a37a58", 0, .4, "fruit"), ("banana", "#b59a35", "#6d6a26", 0, .4, "fruit"),
    ("bean", "#5d3521", "#8a5a34", 0, .35, "grain"), ("cabbage", "#8fa36a", "#b9c08f", 0, .4, "leaf"),
    ("glass", "#0f1719", "#1c2628", 0, .94, "plastic"), ("ceramic_white", "#c2c1b8", "#a8a59a", 0, .8, "plastic"),
    ("ceramic_blue", "#3c5877", "#a9b0b2", 0, .8, "fruit"), ("ash", "#57534c", "#3a3733", 0, .08, "paper"),
    ("gold", "#a27d2e", "#7a5a1f", .9, .68, "metal"), ("lamp_off", "#c2c6c0", "#aeb2ab", 0, .75, "plastic"),
    ("cable", "#141414", "#232220", 0, .35, "plastic"), ("shrine_red", "#6e1a17", "#4a1110", 0, .6, "plastic"),
]


def swatch():
    C = 256
    bc, ht, sm, mt = (np.zeros((8 * C, 8 * C) + s, np.float32) for s in ((3,), (), (), ()))
    for i, (name, a, b, metal, smooth, style) in enumerate(SWATCHES):
        s = 2000 + i * 10
        lo, mid, hi = noise(C, s, 2.4, low=1), noise(C, s + 1, 1.4), noise(C, s + 2, 0.5)
        t, h, g, m = step(0.45, 0.95, lo) * 0.6, mid * 0.6, smooth + 0.14 * (0.5 - mid), np.full((C, C), metal, np.float32)
        dirt = 0.35 * step(0.55, 1.0, noise(C, s + 3, 1.8))
        if style == "plastic":
            scratch = step(0.86, 1.0, noise(C, s + 4, 0.7, stretch=(6, 1)))
            h, g = mid * 0.3 - scratch * 0.4, g - 0.2 * scratch
        elif style == "brushed":
            line = noise(C, s + 4, 0.4, stretch=(30, 1)); t, h, dirt = t * 0.5 + line * 0.3, line * 0.4, dirt * 0.7
        elif style in ("rusty", "rust"):
            r = step(0.60, 0.72, 0.65 * lo + 0.35 * mid) if style == "rusty" else mid
            t, h, g, m = r, hi * 0.8 * r - r * 1.5, g - 0.25 * r, m * (1 - r)
        elif style == "wood":
            line = noise(C, s + 4, 1.2, stretch=(20, 1), low=2); t, h = step(0.25, 0.85, line), line * 1.4
        elif style == "cloth":
            y, x = np.mgrid[0:C, 0:C]
            w = ((x // 2 + y // 2) % 2).astype(np.float32); fold = noise(C, s + 5, 3.0, low=1)
            t, h = 0.35 * w + 0.5 * step(0.4, 0.9, fold), w * 0.8 + fold * 14
        elif style == "leaf":
            vein = (1 - np.abs(noise(C, s + 5, 1.8, low=4) * 2 - 1)) ** 5
            t, h = np.clip(mid * 0.8 + vein * 0.5, 0, 1), vein * 2 + mid * 3
        elif style == "meat":
            marble = (1 - np.abs(noise(C, s + 5, 2.0, stretch=(3, 1), low=3) * 2 - 1)) ** 7
            t, h, dirt = np.clip(marble * 0.9 + 0.2 * mid, 0, 1), mid * 2, dirt * 0.3
        elif style == "grain":
            blob = noise(C, s + 5, 0.2, low=16); blob = step(0.35, 0.65, cv2.GaussianBlur(blob, (0, 0), 1.4)); t, h = 1 - blob, blob * 3
        elif style == "foam":
            blob = cv2.GaussianBlur(noise(C, s + 5, 0.1, low=10), (0, 0), 1.6); h = blob * 2; t = t * 0.6
        elif style == "fruit":
            t, h = step(0.4, 0.95, mid) * 0.7, mid * 0.5
        c = mix(np.broadcast_to(rgb(a), (C, C, 3)), rgb(b), t) * (0.92 + 0.16 * hi[..., None])
        c = mix(c, rgb("#2b2620"), dirt * (0.75 if style not in ("fruit", "leaf", "meat") else 0.2))
        if style not in ("fruit", "leaf", "meat", "grain"):
            c = mix(lum(c)[..., None], c, 0.82)
        r_, c_ = divmod(i, 8)
        w = np.s_[r_ * C:(r_ + 1) * C, c_ * C:(c_ + 1) * C]
        bc[w], ht[w], sm[w], mt[w] = c, h, np.clip(g - 0.3 * dirt, 0.04, 0.96), m
    write_set("Swatch", bc, normal(cv2.GaussianBlur(ht, (0, 0), 0.7), 1.0), sm, mt)


# --- signs ------------------------------------------------------------------------------------

def font(kind, size):
    return ImageFont.truetype(os.path.join(FONTS, {"bold": "bevietnampro/BeVietnamPro-Bold.ttf", "cond": "barlowcondensed/BarlowCondensed-SemiBold.ttf",
                                                    "regular": "bevietnampro/BeVietnamPro-Regular.ttf"}[kind]), size)


def text(d, box, s, kind, colour, stroke=None, width=0, fit=0.9):
    x0, y0, x1, y1 = box
    size = int((y1 - y0) * 1.1)
    while size > 6:
        f = font(kind, size)
        b = d.textbbox((0, 0), s, font=f, stroke_width=width)
        if b[2] - b[0] <= (x1 - x0) * fit and b[3] - b[1] <= (y1 - y0) * fit:
            break
        size -= 2
    d.text(((x0 + x1 - b[0] - b[2]) / 2, (y0 + y1 - b[1] - b[3]) / 2), s, font=f, fill=colour, stroke_width=width, stroke_fill=stroke)


# Atlas pixel rectangles (x, y, w, h); env_pieces.py reads the same table from signs.json.
SIGN_RECTS = {}


def litter(P):
    """What a market drops: cabbage leaves, paper, plastic. Four scatterings of 1.4 m in a 2 x 2 atlas, cut out."""
    rng, H = np.random.default_rng(171), P
    im = Image.new("RGBA", (P * 2, P * 2), (60, 56, 48, 0))
    d = ImageDraw.Draw(im)
    metre = H / 1.4

    def shape(cx, cy, length, width, turn, wobble, n=14):
        t = np.linspace(0, 2 * np.pi, n, endpoint=False)
        r = 1 + wobble * (rng.random(n) - 0.5)
        x, y = np.cos(t) * length / 2 * r, np.sin(t) * width / 2 * r
        c, s = np.cos(turn), np.sin(turn)
        return [(cx + (a * c - b * s) * metre, cy + (a * s + b * c) * metre) for a, b in zip(x, y)]

    for k, (leaves, papers, plastics, straws) in enumerate(((30, 2, 2, 12), (14, 7, 3, 8), (9, 4, 6, 12), (22, 5, 3, 18))):
        ox, oy = (k % 2) * H, (k // 2) * H
        spot = lambda: (ox + H * (0.5 + 0.40 * np.clip(rng.normal(0, 0.5), -1, 1)), oy + H * (0.5 + 0.40 * np.clip(rng.normal(0, 0.5), -1, 1)))
        for _ in range(plastics):
            x, y = spot()
            col = [(150, 36, 40), (172, 176, 178), (46, 84, 130), (160, 150, 120)][rng.integers(4)]
            turn, l, w = rng.random() * 6.3, 0.10 + 0.10 * rng.random(), 0.08 + 0.06 * rng.random()
            d.polygon(shape(x, y, l, w, turn, 0.6, 11), fill=(*col, 255))
            for s in (0.7, 0.4):
                d.line(shape(x, y, l * s, w * s, turn, 0.7, 7), fill=(*[int(v * 0.72) for v in col], 255), width=5)
        for _ in range(papers):
            x, y = spot()
            t, a, b, v = rng.random() * 6.3, 0.07 + 0.06 * rng.random(), 0.05 + 0.06 * rng.random(), int(120 + 55 * rng.random())
            c, s = np.cos(t), np.sin(t)
            q = [(x + (p * a * c - r * b * s) * metre, y + (p * a * s + r * b * c) * metre) for p, r in ((-1, -1), (0.9, -1.05), (1, 0.8), (0.1, 1.1), (-1.05, 0.9))]
            d.polygon(q, fill=(v, v - 6, v - 24, 255))
            for i in range(1, 6):
                f = i / 6
                d.line([(q[0][0] * (1 - f) + q[4][0] * f, q[0][1] * (1 - f) + q[4][1] * f), (q[1][0] * (1 - f) + q[2][0] * f, q[1][1] * (1 - f) + q[2][1] * f)], fill=(v - 45, v - 48, v - 58, 255), width=3)
        for _ in range(leaves):
            x, y = spot()
            t, l = rng.random() * 6.3, 0.07 + 0.11 * rng.random()
            g = rng.random()
            col = (int(62 + 66 * g), int(84 + 34 * g), int(34 + 10 * g))
            d.polygon(shape(x, y, l, l * (0.45 + 0.35 * rng.random()), t, 0.35), fill=(*col, 255))
            c, s = np.cos(t) * l * 0.46 * metre, np.sin(t) * l * 0.46 * metre
            d.line([(x - c, y - s), (x + c, y + s)], fill=(*[min(255, int(v * 1.55)) for v in col], 255), width=7)
        for _ in range(straws):
            x, y = spot()
            t, l = rng.random() * 6.3, 0.05 + 0.08 * rng.random()
            d.line([(x, y), (x + np.cos(t) * l * metre, y + np.sin(t) * l * metre)], fill=(*[(126, 108, 66), (150, 146, 134), (128, 40, 40)][rng.integers(3)], 255), width=9)
    a = np.asarray(im.resize((P, P), Image.BOX), np.float32) / 255
    c = a[..., :3] * (0.6 + 0.35 * noise(P, 172, 1.4)[..., None])
    write_set("Litter", c, normal(cv2.GaussianBlur(a[..., 3], (0, 0), 2) * 2 + noise(P, 173, 1.2), 1.2), 0.25 + 0.3 * noise(P, 174, 1.6), 0, 1, alpha=a[..., 3])


def signs():
    import json
    S = 2048
    im = Image.new("RGB", (S, S), (40, 40, 40))
    lit = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(im)
    dl = ImageDraw.Draw(lit)

    def wide(i, bg, title, sub, fg, sub_fg, bar=None, lit_level=0):
        x, y = (i % 2) * 1024, (i // 2) * 256
        SIGN_RECTS[f"wide_{i:02d}"] = (x, y, 1024, 256)
        d.rectangle([x, y, x + 1023, y + 255], fill=bg)
        dl.rectangle([x, y, x + 1023, y + 255], fill=lit_level)
        if bar:
            d.rectangle([x, y + 178, x + 1023, y + 255], fill=bar)
        d.rectangle([x + 8, y + 8, x + 1015, y + 247], outline=fg, width=4)
        text(d, (x + 24, y + 14, x + 1000, y + 176), title, "bold", fg)
        text(d, (x + 24, y + 184, x + 1000, y + 244), sub, "cond", sub_fg)

    wide(0, "#8d1f1b", "TẠP HÓA CÔ MẬN", "GẠO · MẮM · MUỐI · NƯỚC NGỌT · ĐỒ DÙNG GIA ĐÌNH", "#e8c84a", "#f0ead8", lit_level=235)
    wide(1, "#d8d2bd", "HỦ TIẾU GÕ TƯ LÙN", "MỞ CỬA 17 GIỜ ĐẾN KHUYA", "#8d1f1b", "#f0ead8", "#8d1f1b", 235)
    wide(2, "#1f4a7c", "SỬA XE BA TÀI", "VÁ VỎ · THAY NHỚT · BƠM HƠI", "#f0ead8", "#e8c84a")
    wide(3, "#205c43", "NHÀ THUỐC HẺM BẢY", "BÁN THUỐC THEO ĐƠN", "#f0ead8", "#205c43", "#dfe6da", 235)
    wide(4, "#e0b030", "VẢI VÓC CHỊ BẢY LỤA", "MAY ĐO · SỬA ĐỒ LẤY LIỀN", "#5c1b3c", "#f0ead8", "#5c1b3c")
    wide(5, "#5c1b3c", "CÀ PHÊ VÕNG ÚT LÀNH", "CÀ PHÊ · NƯỚC MÍA · TRÀ ĐÁ", "#f3b6cd", "#f0ead8", lit_level=255)
    wide(6, "#8d1f1b", "CHỢ BẾN SƯƠNG", "KÍNH CHÀO QUÝ KHÁCH", "#f0d060", "#f0ead8", lit_level=0)
    wide(7, "#24507a", "BẾN XE BẾN SƯƠNG", "PHÒNG VÉ · KHU CHỜ", "#f0ead8", "#24507a", "#d9d6c8", 235)
    wide(8, "#cfd3cf", "ĐIỆN NƯỚC NĂM THỢ", "ỐNG NHỰA · BÓNG ĐÈN · DÂY ĐIỆN", "#1f4a7c", "#f0ead8", "#1f4a7c")
    wide(9, "#b25a1c", "CƠM TẤM ĐÊM MƯA", "SƯỜN · BÌ · CHẢ · TRỨNG", "#f5efdc", "#f3d060", lit_level=235)

    def panel(name, x, y, w, h, bg, lines, lit_level=0, border=None):
        SIGN_RECTS[name] = (x, y, w, h)
        d.rectangle([x, y, x + w - 1, y + h - 1], fill=bg)
        dl.rectangle([x, y, x + w - 1, y + h - 1], fill=lit_level)
        if border:
            d.rectangle([x + 8, y + 8, x + w - 9, y + h - 9], outline=border, width=5)
        for (a, b), s, kind, colour in lines:
            text(d, (x + 14, y + a * h, x + w - 14, y + b * h), s, kind, colour)

    y = 1280
    for i, (bg, fg, words) in enumerate((("#7c1a3c", "#f7a8c4", ("HỚT", "TÓC", "NAM")), ("#0f5963", "#a9eef2", ("NHÀ", "TRỌ", "ĐÊM")),
                                         ("#8d1f1b", "#f0d060", ("PHỞ", "BÒ", "TÁI")), ("#dcd8c6", "#1f4a7c", ("GIẶT", "ỦI", "SẤY")))):
        panel(f"tall_{i}", i * 256, y, 256, 512, bg, [((0.05 + 0.3 * j, 0.33 + 0.3 * j), w, "bold", fg) for j, w in enumerate(words)], 255, fg)
    # Bread cart: front and end panels, no phone number, no food photograph.
    panel("cart_front", 1024, y, 640, 256, "#96221c", [((0.06, 0.6), "BÁNH MÌ", "bold", "#f0d060"), ((0.62, 0.92), "PATE · CHẢ · TRỨNG · THỊT NƯỚNG", "cond", "#f0ead8")], 0, "#f0d060")
    panel("cart_top", 1024, y + 256, 640, 128, "#96221c", [((0.08, 0.92), "BÁNH MÌ NÓNG · XÔI", "bold", "#f0ead8")])
    panel("cart_side", 1024, y + 384, 384, 128, "#c99a26", [((0.08, 0.92), "XÔI MẶN", "bold", "#5c1a16")])
    panel("price_a", 1664, y, 192, 192, "#c9b98f", [((0.08, 0.5), "10.000", "bold", "#7a1d18"), ((0.52, 0.9), "MỘT KÝ", "cond", "#2a2622")])
    panel("price_b", 1856, y, 192, 192, "#d8d4c4", [((0.08, 0.5), "25.000", "bold", "#1f4a7c"), ((0.52, 0.9), "MỘT KÝ", "cond", "#2a2622")])
    # Every wall of the kit carries this plate, so it says what may repeat; real house numbers hang beside it (LevelDress).
    panel("house_no", 1664, y + 192, 192, 128, "#8d1f1b", [((0.12, 0.5), "GIA ĐÌNH", "bold", "#f0d060"), ((0.5, 0.88), "VĂN HÓA", "bold", "#f0d060")], 0, "#f0d060")
    panel("no_parking", 1856, y + 192, 192, 128, "#cfcabb", [((0.06, 0.5), "KHÔNG", "bold", "#8d1f1b"), ((0.5, 0.94), "ĐẬU XE", "bold", "#8d1f1b")])
    panel("electric", 1664, y + 320, 192, 192, "#c9a62c", [((0.1, 0.5), "ĐIỆN", "bold", "#1b1b1b"), ((0.52, 0.9), "NGUY HIỂM", "cond", "#1b1b1b")], 0, "#1b1b1b")
    panel("bus_dest", 1408, y + 384, 256, 128, "#0c0c0c", [((0.08, 0.92), "BẾN SƯƠNG", "bold", "#e8892a")], 200)
    panel("gate_plate", 1856, y + 320, 192, 192, "#d8d4c4", [((0.05, 0.36), "CỔNG CHỢ", "bold", "#24507a"), ((0.36, 0.64), "ĐÓNG CỬA", "bold", "#8d1f1b"), ((0.66, 0.94), "SAU 22 GIỜ", "cond", "#2a2622")])
    # Loose paper adverts for walls and poles.
    y = 1792
    panel("station_plate", 1152, y, 384, 192, "#d8d4c4", [((0.04, 0.42), "BẾN XE BẾN SƯƠNG", "bold", "#24507a"), ((0.46, 0.94), "CỔNG VÀO", "bold", "#8d1f1b")], 0, "#24507a")
    for i, (bg, l1, l2, l3) in enumerate((("#d2cdbb", "CHO THUÊ", "PHÒNG TRỌ", "HỎI NHÀ 7/12"), ("#c9c08e", "NHẬN", "SỬA KHÓA", "TẬN NHÀ"), ("#c5cfcb", "TÌM CHÓ LẠC", "LÔNG VÀNG", "XIN HẬU TẠ"),
                                          ("#d6d0c4", "TUYỂN", "PHỤ BẾP", "BAO ĂN Ở"), ("#cdb9b0", "THÔNG BÁO", "CÚP ĐIỆN", "TỪ 18 GIỜ"), ("#d2cdbb", "DẠY KÈM", "TOÁN LÝ HÓA", "LỚP 6 ĐẾN 9"))):
        panel(f"paper_{i}", i * 192, y, 192, 256, bg, [((0.04, 0.34), l1, "bold", "#25221e"), ((0.34, 0.66), l2, "bold", "#7a1d18" if i % 2 else "#24507a"), ((0.68, 0.94), l3, "cond", "#25221e")])
    a = np.asarray(im, np.float32) / 255
    e = np.asarray(lit, np.float32) / 255
    # Ageing: fading, water streaks from the top edge, chips. Fixed noise, not tied to the panels.
    streak, blotch, chip = noise(S, 121, 1.4, stretch=(1, 10), low=3), noise(S, 122, 2.0, low=3), noise(S, 123, 1.3, low=6)
    c = mix(a, lum(a)[..., None] * 0.6 + a * 0.4, 0.45 * blotch)
    grime = np.clip(0.55 * step(0.5, 0.95, streak) + 0.3 * step(0.55, 1, blotch), 0, 0.75)
    c = mix(c, rgb("#38322a"), grime)
    chips = step(0.93, 0.96, chip)
    c = mix(c, rgb("#5b4334"), chips * 0.8)
    write_set("Signs", c, normal(blotch * 5 - chips * 1.2, 1.0), np.clip(0.55 - 0.35 * grime - 0.2 * chips, 0.05, 1), 0, 1.0)
    save("Signs", "E", np.clip(a ** 1.1 * (1 - 0.7 * grime[..., None]) * (1 - chips[..., None]) * e[..., None], 0, 1))
    with open(os.path.join(ROOT, ".tmp", "env-work", "signs.json"), "w", encoding="utf-8") as f:
        json.dump({"size": S, "rects": SIGN_RECTS}, f, indent=1)


# --- decals -------------------------------------------------------------------------------------

def decals():
    S = 1024
    for src, dst in (("Leaking012A", "LeakA"), ("Leaking016A", "LeakB")):
        d = os.path.join(ACG, src, src + "_2K-JPG_")
        dark = 1 - load(d + "Color.jpg", S, True)
        wet = cavity(load(d + "Roughness.jpg", S, True), 40)
        a = np.clip(step(0.02, 0.16, dark - np.median(dark)) + 0.6 * step(0.05, 0.3, np.abs(wet)), 0, 1)
        fall = step(0, 0.06, np.linspace(0, 1, S))[:, None] * step(1, 0.85, np.linspace(0, 1, S))[:, None]
        # The scans only hold thin runs; broad dirty streaks from the top edge are generated.
        k = 138 if dst == "LeakA" else 139
        reach = 0.25 + 0.75 * np.repeat(noise(S, k, 1.6, stretch=(1, 60), low=1)[:1], S, 0)
        body = step(0.42, 0.85, noise(S, k + 20, 1.3, stretch=(1, 16), low=2)) * step(1.0, 0.1, np.linspace(0, 1, S)[:, None] / reach)
        a = np.clip(a + 0.75 * body * (0.6 + 0.4 * noise(S, k + 40, 0.8)), 0, 1)
        c = mix(np.broadcast_to(rgb("#2c251d"), (S, S, 3)), rgb("#4d3524"), noise(S, 131, 1.6))
        write_set("Decal" + dst, c, None, np.full((S, S), 0.45, np.float32), alpha=np.clip(a * fall * 0.9, 0, 1))
    # Old blood on the ground: one large stain with drops around it.
    y, x = np.mgrid[0:S, 0:S].astype(np.float32) / S * 2 - 1
    stain = 1 - np.hypot(x * 1.5, y) * 1.25 + 1.0 * (noise(S, 151, 2.2, low=2) - 0.5)
    drops = 0.75 * step(0.86, 0.9, noise(S, 152, 1.2, low=12)) * step(0.95, 0.5, np.hypot(x, y))
    a = np.maximum(step(0.12, 0.2, stain), drops) * (0.75 + 0.25 * noise(S, 153, 1.4)) * step(1.0, 0.85, np.maximum(np.abs(x), np.abs(y)))
    write_set("DecalBlood", mix(np.broadcast_to(rgb("#2b0806"), (S, S, 3)), rgb("#120403"), step(0.2, 0.6, stain)), None, 0.3 + 0.4 * step(0.2, 0.6, stain), alpha=a * 0.93)
    # Damp and moss creeping up from the foot of a wall: tiles along U, V 0 is the ground.
    v = np.linspace(1, 0, S)[:, None]
    edge = 0.35 + 0.45 * noise(S, 132, 2.0, stretch=(1, 3), low=2)
    a = step(1.0, 0.55, v / edge) * (0.55 + 0.45 * noise(S, 133, 1.2)) * step(1.0, 0.8, v)
    c = mix(np.broadcast_to(rgb("#26231c"), (S, S, 3)), rgb("#3e4a26"), step(0.5, 0.8, noise(S, 134, 1.6)))
    write_set("DecalDampFoot", c, None, 0.3 + 0.25 * noise(S, 135, 1.8), alpha=a * 0.92)
    # Stencilled street adverts, a very Vietnamese wall detail. Hidden digits: no real phone number.
    im = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(im)
    for i, (l1, l2) in enumerate((("KHOAN CẮT", "BÊ TÔNG"), ("RÚT HẦM CẦU", "THÔNG CỐNG"), ("CẤM ĐỔ RÁC", "PHẠT NẶNG"), ("NHÀ BÁN", "CHÍNH CHỦ"))):
        x, y = (i % 2) * 512, (i // 2) * 512
        text(d, (x + 20, y + 90, x + 492, y + 250), l1, "cond", 255)
        text(d, (x + 20, y + 250, x + 492, y + 420), l2, "cond", 255)
    a = np.asarray(im, np.float32) / 255
    a = cv2.GaussianBlur(a, (0, 0), 1.6) * step(0.25, 0.5, noise(S, 136, 1.1) * 0.7 + 0.3) * (0.7 + 0.3 * noise(S, 137, 0.6))
    c = np.empty((S, S, 3), np.float32); c[:512] = rgb("#1d2a3a"); c[512:, :512] = rgb("#6b1f19"); c[512:, 512:] = rgb("#1d2a3a")
    write_set("DecalStencil", c, None, np.full((S, S), 0.25, np.float32), alpha=a * 0.85)


# --- scanned props ------------------------------------------------------------------------------

def patch(maps, box, offset):
    """Covers box (fractions) with the area at box + offset, feathered, in every map."""
    out = []
    for m in maps:
        h, w = m.shape[:2]
        x0, y0, x1, y1 = [int(round(v * s)) for v, s in zip(box, (w, h, w, h))]
        dx, dy = int(offset[0] * w), int(offset[1] * h)
        mask = np.zeros((h, w), np.float32)
        f = max(3, (x1 - x0) // 14)
        mask[y0 + f:y1 - f, x0 + f:x1 - f] = 1
        mask = cv2.GaussianBlur(mask, (0, 0), f / 2)
        out.append(mix(m, np.roll(m, (-dy, -dx), (0, 1)), mask))
    return out


def props():
    S = 1024
    def maps(name, bc=None, extra=""):
        t = os.path.join(PH, name, "textures", name + extra)
        e = os.path.join(EXR, name, name + extra)
        get = lambda k, g: load(e + f"_{k}.png", S, g) if os.path.exists(e + f"_{k}.png") else load(t + f"_{k}_2k.png", S, g)
        b = bc if bc is not None else load(t + ("_diff_2k.jpg" if os.path.exists(t + "_diff_2k.jpg") else "_diff_2k.png"), S)
        metal = get("metal", True) if os.path.exists(e + "_metal.png") or os.path.exists(t + "_metal_2k.png") else np.zeros((S, S), np.float32)
        return b, get("nor_gl", False), 1 - get("rough", True), metal

    # Cardboard: letters and symbols removed from colour, normal and roughness.
    b, n, sm, mt = maps("cardboard_box_01")
    at = lambda x, y: ((0.15 + x / 1500) * S, (0.12 + y / 1500) * S)
    mask = np.zeros((S, S), np.uint8)
    for quad in (((40, 335), (235, 125), (275, 160), (75, 375)), ((155, 285), (350, 80), (385, 115), (190, 315)),
                 ((340, 285), (480, 185), (525, 265), (400, 365)), ((135, 480), (300, 335), (330, 360), (170, 505)), ((0, 370), (60, 330), (80, 365), (0, 440))):
        cv2.fillPoly(mask, [np.array([at(*p) for p in quad], np.int32)], 255)
    def clean(m, keep):
        u8 = (np.clip(m, 0, 1) * 255).astype(np.uint8)
        fill = cv2.inpaint(u8, mask, 7, cv2.INPAINT_TELEA).astype(np.float32) / 255
        soft = cv2.GaussianBlur(mask.astype(np.float32) / 255, (0, 0), 2)
        grit = (noise(S, 141, 0.7) - 0.5) * keep
        return mix(m, fill + (grit[..., None] if m.ndim == 3 else grit), soft)
    write_set("Cardboard", clean(b, 0.1) * 0.85, clean(n, 0.03), clean(sm, 0.05), mt)

    b, n, sm, mt = maps("propane_tank")
    b, n, sm, mt = patch((b, n, sm, mt), (0.262, 0.48, 0.502, 0.615), (0.0, -0.2))
    grey = tint(b, "#6f7d86", 1.0, 1.0)
    red = cv2.GaussianBlur(step(0.05, 0.14, b[..., 0] - b[..., 1]), (0, 0), 1)
    write_set("GasCylinder", mix(b, grey, red) * 0.92, n, sm, mt)

    b, n, sm, mt = maps("trashbag")
    write_set("TrashBag", np.broadcast_to(rgb("#131416"), b.shape) * (0.8 + 0.5 * noise(S, 142, 1.8)[..., None]), n, np.clip(sm * 0.75, 0, 0.8))

    b, n, sm, mt = maps("plastic_monobloc_chair_01")
    write_set("ChairPlastic", tint(b, "#3d6190", 0.9, 1.0), n, np.clip(sm * 0.8, 0, 0.7), mt)
    b, n, sm, mt = maps("plastic_crate_02")
    alpha = load(os.path.join(PH, "plastic_crate_02", "textures", "plastic_crate_02_opacity_2k.png"), S, True)
    write_set("CrateOpen", tint(b, "#2f6b4a", 0.9, 1.0), n, np.clip(sm * 0.9, 0, 0.7), mt, alpha=alpha)
    b, n, sm, mt = maps("painted_wooden_table")
    write_set("TableWood", b * 0.9, n, sm, mt)
    b, n, sm, mt = maps("rollershutter_door")
    write_set("ShutterKiosk", b * rgb("#a9b0a8"), n, np.clip(sm, 0, 0.6), mt * 0.4)
    b, n, sm, mt = maps("mounted_fluorescent_lights")
    write_set("TubeLight", b, n, np.clip(sm, 0, 0.85), mt)
    save("TubeLight", "E", load(os.path.join(PH, "mounted_fluorescent_lights", "textures", "mounted_fluorescent_lights_emission_2k.png"), S) * rgb("#CFE8DC"))

    b, n, sm, mt = maps("exterior_aircon_unit", extra="_01")
    # Rating plate: the sheet metal around it is flat, so fill the colour from its border and level the normal.
    mask = np.zeros((S, S), np.uint8); mask[int(0.70 * S):int(0.775 * S), int(0.35 * S):int(0.426 * S)] = 255
    soft = cv2.GaussianBlur(mask.astype(np.float32) / 255, (0, 0), 1.5)
    fill = cv2.inpaint((b * 255).astype(np.uint8), mask, 5, cv2.INPAINT_TELEA).astype(np.float32) / 255
    b = mix(b, cv2.GaussianBlur(fill, (0, 0), 4) + (noise(S, 147, 1.0)[..., None] - 0.5) * 0.03, soft)
    n = mix(n, np.array([0.5, 0.5, 1.0], np.float32), soft)
    sm = mix(sm, np.float32(np.median(sm[mask > 0])), soft)
    alpha = load(os.path.join(PH, "exterior_aircon_unit", "textures", "exterior_aircon_unit_01_opacity_2k.png"), S, True)
    dirt = step(0.45, 0.95, noise(S, 143, 1.8, stretch=(1, 3), low=2))
    write_set("AirconA", mix(b, rgb("#4a4236"), dirt * 0.4), n, np.clip(sm - 0.2 * dirt, 0, 0.8), mt, alpha=alpha)
    b, n, sm, mt = maps("exterior_aircon_unit", extra="_02")
    write_set("AirconB", mix(b, rgb("#4a4236"), dirt * 0.35), n, np.clip(sm, 0, 0.8), mt)

    b = load(os.path.join(SK, "red-plastic-stool", "textures", "VN_PlasticStool_Red_Mat_baseColor.png"), S)
    n = load(os.path.join(SK, "red-plastic-stool", "textures", "VN_PlasticStool_Red_Mat_normal.png"), S)
    mr = load(os.path.join(SK, "red-plastic-stool", "textures", "VN_PlasticStool_Red_Mat_metallicRoughness.png"), S)
    wear = noise(S, 144, 1.6)[..., None]
    for name, colour in (("StoolRed", "#7f1d1c"), ("StoolBlue", "#24508c"), ("StoolGreen", "#2b6b48")):
        write_set(name, mix(np.broadcast_to(rgb(colour), b.shape) * (0.8 + 0.35 * wear), rgb("#2b2620"), 0.4 * step(0.6, 1, noise(S, 145, 1.4))))
    write_set("Stool", None, n, np.clip(1 - mr[..., 1], 0, 0.7), mr[..., 2])
    b = load(os.path.join(SK, "outdoor-umbrella", "textures", "Patio_Umbrella_baseColor.png"), S)
    write_set("Umbrella", b * 0.8, normal(noise(S, 146, 2.4, low=3) * 5, 1.0), np.full((S, S), 0.25, np.float32))


GROUPS = {"surfaces": surfaces, "procedural": procedural, "swatch": swatch, "signs": signs, "decals": decals, "props": props}
if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for g in sys.argv[1:] or GROUPS:
        GROUPS[g]()
