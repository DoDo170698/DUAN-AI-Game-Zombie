"""Tiling surfaces of the karaoke house (piece P07). The printed sheet is made by karaoke_sheet.py.

    python -I tools/blender/karaoke_textures.py [output folder] [surface ...]      default: .tmp/asset-work/stage/karaoke/tex

Sources: ambientCG, CC0 (TPA-541 .. TPA-548): Leather011, Leather012, Leather025, Marble016, Marble014, Carpet012, Wallpaper001A,
AcousticFoam003; worn_plaster_wall of Poly Haven (already in the kit). Patterns, joints, waves, soot and dirt are drawn here.
Surfaces with a pale picture are tinted by the material (karaoke_materials.py), so one set serves many rooms.
T_Env_<Name>_BC, _N (OpenGL, +Y), _MOS (R metal, G AO, B 0, A smoothness). Everything random is seeded.
"""
import os
import sys

import cv2
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import env_textures as E  # noqa: E402
from env_textures import blend_n, cavity, load, lum, mix, noise, normal, rgb, step, tint, write_set  # noqa: E402

GOC = E.ROOT if os.path.isdir(os.path.join(E.ROOT, ".tmp", "asset-staging")) else os.path.abspath(os.path.join(E.ROOT, "..", "..", ".."))
ACG = os.path.join(GOC, ".tmp", "asset-staging", "extracted", "ambientcg")
PH = os.path.join(GOC, ".tmp", "asset-staging", "extracted", "polyhaven")


def acg(name, size=1024):
    d = os.path.join(ACG, name, name + "_1K-JPG_")
    return load(d + "Color.jpg", size), load(d + "NormalGL.jpg", size), 1 - load(d + "Roughness.jpg", size, True), load(d + "Displacement.jpg", size, True)


def uv(S):
    y, x = np.mgrid[0:S, 0:S].astype(np.float32)
    return (x + 0.5) / S, (y + 0.5) / S


def pale(bc, level=0.80, contrast=0.8):
    """The grain of a leather without its colour, for a tint."""
    l = lum(bc)
    low = cv2.GaussianBlur(np.pad(l, 128, mode="wrap"), (0, 0), 60)[128:-128, 128:-128]
    return np.clip(level * (l / low) ** contrast, 0, 1)[..., None] * np.ones(3, np.float32)


def sizes(d, a=4, b=0.6):
    """Turns a displacement map into shade in the creases."""
    return np.clip(1 + b * a * np.minimum(cavity(d, 12), 0), 0.35, 1)


# --- leather --------------------------------------------------------------------------------------

def tuft():
    bc, n, sm, d = acg("Leather012")
    S = bc.shape[0]
    ao, scuff = sizes(d, 6), step(0.55, 1.0, noise(S, 401, 2.4, low=2))
    c = pale(bc, 0.82, 0.7) * mix(0.72, 1.0, step(0.1, 0.45, d))[..., None]
    c = mix(c, c * rgb("#a89c90"), 0.4 * scuff)
    write_set("KrTuft", c, n, np.clip(0.52 + 0.22 * (sm - sm.mean()) - 0.16 * scuff, 0.1, 0.9), 0, ao)


def chester():
    bc, n, sm, d = acg("Leather011")
    S = bc.shape[0]
    ao, wear = sizes(d, 6, 0.8), step(0.6, 0.95, noise(S, 411, 1.3, low=2))
    c = pale(bc, 0.80, 0.9) * mix(0.5, 1.0, step(0.05, 0.6, d))[..., None]
    c = mix(c, c * rgb("#b3a596"), 0.4 * wear)
    write_set("KrChester", c, n, np.clip(0.56 + 0.25 * (sm - sm.mean()) - 0.14 * wear, 0.1, 0.9), 0, ao)


def leather():
    bc, n, sm, d = acg("Leather025", 512)
    S = bc.shape[0]
    crease = (1 - np.abs(cv2.GaussianBlur(noise(S, 421, 3.4, low=3), (0, 0), 2) * 2 - 1)) ** 14 * step(0.35, 0.7, noise(S, 423, 2.6, low=2))
    dirt = step(0.55, 1, noise(S, 422, 1.7))
    c = pale(bc, 0.84, 0.9) * (1 - 0.3 * crease)[..., None]
    c = mix(c, c * rgb("#8f8478"), 0.4 * dirt)
    write_set("KrLeather", c, blend_n(n, normal(cv2.GaussianBlur(-crease * 5, (0, 0), 1.6), 1)), np.clip(0.5 + 0.3 * (sm - sm.mean()) - 0.15 * dirt, 0.1, 0.9), 0, 1 - 0.4 * crease)


# --- floors ---------------------------------------------------------------------------------------

def tiles(S, k, seed, width=0.004):
    """k x k tiles: joint mask, a number per tile, and the tilt of every tile as a height."""
    u, v = uv(S)
    tx, ty = (u * k).astype(int) % k, (v * k).astype(int) % k
    fu, fv = u * k % 1, v * k % 1
    edge = np.minimum(np.minimum(fu, 1 - fu), np.minimum(fv, 1 - fv)) / k
    joint = 1 - step(width * 0.5, width * 1.4, edge)
    r = np.random.default_rng(seed)
    return joint, r.random((k, k)).astype(np.float32)[ty, tx], (tx, ty, fu, fv)


def floors():
    S = 1024
    # Black polished stone with white veins, slabs of 0.8 m: the floor of the corridors. Every slab is cut from another place.
    bc, _, _, _ = acg("Marble016")
    joint, tone, (tx, ty, fu, fv) = tiles(S, 2, 431, 0.0022)
    x, y = (np.arange(S)[None] + tx * 311 + ty * 97) % S, (np.arange(S)[:, None] + ty * 433 + tx * 151) % S
    stone = np.where(((tx + ty) % 2)[..., None] > 0, bc[y, x], bc[x, y])
    scratch = step(0.90, 1.0, noise(S, 432, 0.6, stretch=(5, 1))) + step(0.90, 1.0, noise(S, 433, 0.6, stretch=(1, 5)))
    film = step(0.42, 0.95, noise(S, 434, 1.8, low=2))
    c = np.clip(stone * 0.9 + 0.012, 0, 1) * (0.85 + 0.3 * tone[..., None])
    c = mix(c, rgb("#4b443c"), 0.18 * film + 0.55 * joint)
    write_set("KrFloorBlack", c, normal(cv2.GaussianBlur(-joint * 1.6 + tone * 0.5, (0, 0), 0.8), 1.4), np.clip(0.93 - 0.20 * film - 0.10 * scratch - 0.5 * joint, 0.05, 1), 0, 1 - 0.4 * joint)

    # Cream granite, slabs of 0.6 m, yellowed and trodden: rooms and lobby.
    bc, _, _, _ = acg("Marble014")
    joint, tone, (tx, ty, fu, fv) = tiles(S, 4, 441, 0.0016)
    x, y = (np.arange(S)[None] + tx * 311 + ty * 97) % S, (np.arange(S)[:, None] + ty * 433 + tx * 151) % S
    stone = np.where(((tx + ty) % 2)[..., None] > 0, bc[y, x], bc[x, y])
    film, spot = step(0.35, 0.95, noise(S, 442, 1.7, low=2)), step(0.80, 0.90, noise(S, 443, 1.0))
    c = tint(stone, "#b7a78c", 0.75, 1.1) * (0.9 + 0.14 * tone[..., None])
    c = mix(c, rgb("#6a5c48"), 0.30 * film + 0.22 * spot + 0.6 * joint)
    write_set("KrFloorCream", c, normal(cv2.GaussianBlur(-joint * 1.6 + tone * 0.5, (0, 0), 0.8), 1.4), np.clip(0.86 - 0.24 * film - 0.2 * spot - 0.5 * joint, 0.05, 1), 0, 1 - 0.4 * joint)

    # The same slabs under a hand of dirty water: the mirror of a flooded room.
    u, v = uv(S)
    joint, tone, _ = tiles(S, 2, 451, 0.003)
    # Seen through moving water the joints waver.
    wob = (noise(S, 452, 4.2, low=4) - 0.5) * 30, (noise(S, 453, 4.2, low=4) - 0.5) * 30
    gy, gx = np.mgrid[0:S, 0:S].astype(np.float32)
    joint = cv2.remap(joint.astype(np.float32), ((gx + wob[0]) % S).astype(np.float32), ((gy + wob[1]) % S).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)
    mud, foam = step(0.35, 0.95, noise(S, 454, 2.0, low=2)), step(0.86, 0.97, noise(S, 455, 0.9, low=3)) * step(0.5, 0.9, noise(S, 456, 2.4, low=2))
    c = mix(np.broadcast_to(rgb("#20302f"), (S, S, 3)), rgb("#3b3a2c"), mud) * (0.8 + 0.3 * tone[..., None]) * (1 - 0.35 * joint[..., None])
    c = mix(c, rgb("#8d8f80"), 0.35 * foam)
    ring = np.zeros((S, S), np.float32)
    r = np.random.default_rng(457)
    for _ in range(16):
        cx, cy, R = r.random() * S, r.random() * S, r.uniform(40, 150)
        dx, dy = (gx - cx + S / 2) % S - S / 2, (gy - cy + S / 2) % S - S / 2
        q = np.hypot(dx, dy)
        ring += np.sin(q / 5.5) * np.exp(-((q - R * 0.55) / (R * 0.30)) ** 2) * r.uniform(0.3, 1)
    waves = normal(cv2.GaussianBlur(noise(S, 458, 2.6, low=9), (0, 0), 3) * 26 + ring * 0.55, 1.0) * 2 - 1
    waves[..., :2] *= 0.045 / waves[..., :2].std()
    write_set("KrFloorFlood", c, waves * 0.5 + 0.5, 0.965 - 0.35 * foam, 0.04, 1)

    # Thick carpet, own pattern: medallions and stars of thread, wine red with old gold.
    bc, n, _, d = acg("Carpet012")
    ao = np.clip(0.55 + 0.9 * (d - d.min()) / (d.max() - d.min()), 0, 1)
    fibre = (lum(bc) / lum(bc).mean())[..., None]
    u, v = uv(S)
    pat = np.zeros((S, S), np.float32); second = pat.copy()
    aa = lambda q, w=0.0022: step(w, -w, q)
    for ox, oy in ((0.25, 0.25), (0.75, 0.75)):
        dx, dy = (u - ox + 0.5) % 1 - 0.5, (v - oy + 0.5) % 1 - 0.5
        q, a = np.hypot(dx, dy), np.arctan2(dy, dx)
        petal = 0.150 + 0.034 * np.cos(8 * a)
        pat = np.maximum(pat, aa(np.abs(q - petal) - 0.006)); pat = np.maximum(pat, aa(np.abs(q - petal * 0.72) - 0.0035))
        pat = np.maximum(pat, aa(q - 0.052 - 0.018 * np.cos(8 * a))); second = np.maximum(second, aa(q - 0.024))
        second = np.maximum(second, aa(np.abs(q - 0.205 - 0.010 * np.cos(16 * a)) - 0.005))
    for ox, oy in ((0.25, 0.75), (0.75, 0.25)):
        dx, dy = (u - ox + 0.5) % 1 - 0.5, (v - oy + 0.5) % 1 - 0.5
        q, a = np.hypot(dx, dy), np.arctan2(dy, dx)
        star = 0.060 / np.maximum(np.cos((a + np.pi / 8) % (np.pi / 4) - np.pi / 8) ** 6, 0.2)
        pat = np.maximum(pat, aa(np.abs(q - np.minimum(star, 0.13)) - 0.004)); second = np.maximum(second, aa(q - 0.036 - 0.016 * np.cos(4 * a)))
    lattice = np.minimum(np.abs(((u + v) * 2 + 0.5) % 1 - 0.5), np.abs(((u - v) * 2 + 0.5) % 1 - 0.5)) / 2.83
    pat = np.maximum(pat, aa(lattice - 0.004) * 0.8)
    trod, stain = step(0.3, 0.95, noise(S, 461, 1.9, low=2)), step(0.72, 0.86, noise(S, 462, 1.6, low=2))
    c = mix(np.broadcast_to(rgb("#5d0f22"), (S, S, 3)), rgb("#b88a3c"), pat); c = mix(c, rgb("#2b3f73"), second * (1 - pat))
    c = c * fibre ** 0.8; c = mix(c, rgb("#2a201c"), 0.28 * trod + 0.45 * stain)
    write_set("KrCarpet", c, blend_n(n, normal(cv2.GaussianBlur(pat * 0.9 + second * 0.6, (0, 0), 1.2), 1.3)), np.full((S, S), 0.10, np.float32), 0, ao)


# --- wall coverings ------------------------------------------------------------------------------------

def scroll(d, cx, cy, s, flip, turn=0.0, S=2048):
    """One acanthus arm: a spiral stem with leaves, drawn into a mask."""
    pts = []
    for i in range(90):
        t = i / 89
        a = turn + flip * (0.4 + t * 4.6); r = s * (1 - t) ** 0.8 * 0.55
        pts.append((cx + r * np.cos(a) + flip * s * 0.30 * (1 - t), cy + r * np.sin(a) - s * 0.42 * t))
    for i in range(89):
        w = int(max(3, s * 0.085 * (1 - i / 100)))
        cv2.line(d, tuple(int(q) for q in pts[i]), tuple(int(q) for q in pts[i + 1]), 255, w, cv2.LINE_AA)
    for i in range(6, 84, 9):
        (x0, y0), (x1, y1) = pts[i], pts[i + 1]
        a = np.arctan2(y1 - y0, x1 - x0) - flip * 0.9; L = s * 0.30 * (1 - i / 120)
        leaf = []
        for k in range(13):
            q = k / 12
            leaf.append((x0 + np.cos(a) * L * q - np.sin(a) * L * 0.30 * np.sin(np.pi * q), y0 + np.sin(a) * L * q + np.cos(a) * L * 0.30 * np.sin(np.pi * q)))
        for k in range(12, -1, -1):
            q = k / 12
            leaf.append((x0 + np.cos(a) * L * q + np.sin(a) * L * 0.30 * np.sin(np.pi * q), y0 + np.sin(a) * L * q - np.cos(a) * L * 0.30 * np.sin(np.pi * q)))
        cv2.fillPoly(d, [np.array(leaf, np.int32)], 255, cv2.LINE_AA)


def damask_mask(S):
    """A half-drop repeat, 2 across: palm crown, two pairs of scrolls and a drop. Own drawing."""
    H = 2048
    cell = np.zeros((H, H), np.uint8)
    cx, cy = H // 2, H // 2
    for flip in (-1, 1):
        scroll(cell, cx + flip * 210, cy + 330, 560, flip, 0.2 if flip > 0 else np.pi - 0.2)
        scroll(cell, cx + flip * 150, cy - 170, 430, flip, -0.3 if flip > 0 else np.pi + 0.3)
        scroll(cell, cx + flip * 330, cy - 460, 300, -flip, 0.9 if flip > 0 else np.pi - 0.9)
    for k in range(-4, 5):
        a = -np.pi / 2 + k * 0.30; L = 360 - 32 * abs(k); q = np.linspace(0, 1, 16)
        ox, oy = cx, cy - 520
        w = 46 * np.sin(np.pi * q)
        side = [(ox + np.cos(a) * L * t - np.sin(a) * e, oy + np.sin(a) * L * t + np.cos(a) * e) for t, e in zip(q, w)] + [(ox + np.cos(a) * L * t + np.sin(a) * e, oy + np.sin(a) * L * t - np.cos(a) * e) for t, e in list(zip(q, w))[::-1]]
        cv2.fillPoly(cell, [np.array(side, np.int32)], 255, cv2.LINE_AA)
    cv2.ellipse(cell, (cx, cy + 40), (92, 200), 0, 0, 360, 255, 16, cv2.LINE_AA); cv2.ellipse(cell, (cx, cy + 60), (44, 120), 0, 0, 360, 255, -1, cv2.LINE_AA)
    cv2.circle(cell, (cx, cy + 560), 60, 255, -1, cv2.LINE_AA); cv2.circle(cell, (cx, cy + 690), 34, 255, -1, cv2.LINE_AA); cv2.circle(cell, (cx, cy + 775), 18, 255, -1, cv2.LINE_AA)
    for k in range(6):
        a = k * np.pi / 3 + np.pi / 6
        cv2.ellipse(cell, (int(cx + 74 * np.cos(a)), int(cy + 940 + 74 * np.sin(a))), (62, 34), np.degrees(a), 0, 360, 255, -1, cv2.LINE_AA)
    cv2.circle(cell, (cx, cy + 940), 26, 0, -1, cv2.LINE_AA)
    for flip in (-1, 1):
        scroll(cell, cx + flip * 250, cy + 900, 330, -flip, 0.3 if flip > 0 else np.pi - 0.3)
    h, edge = S // 2, 341
    small = cv2.resize(cell[:, edge:-edge], (h, S * 3 // 4), interpolation=cv2.INTER_AREA).astype(np.float32) / 255
    out = np.zeros((S, S), np.float32)
    for col in range(2):
        for rep in range(-1, 3):
            top = int((rep + 0.5 * col) * S) + S // 8
            for yy in range(small.shape[0]):
                out[(top + yy) % S, col * h:(col + 1) * h] = np.maximum(out[(top + yy) % S, col * h:(col + 1) * h], small[yy])
    return out


def damask():
    S = 1024
    bc, n, sm, _ = acg("Wallpaper001A")
    grain = (lum(bc) / lum(bc).mean())[..., None]
    m = damask_mask(S)
    u, _ = uv(S)
    seam = 1 - step(0.0008, 0.0022, np.minimum(np.abs(u - 0.5), np.minimum(u, 1 - u)))
    dust, rub = step(0.35, 0.95, noise(S, 471, 1.8, stretch=(1, 3), low=2)), step(0.55, 0.9, noise(S, 472, 1.2))
    foil = m * (1 - 0.45 * rub)
    for name, base, gold in (("KrDamaskGold", "#5a1020", "#c49642"), ("KrDamaskSilver", "#2a1740", "#a9a3c2")):
        c = mix(np.broadcast_to(rgb(base), (S, S, 3)), rgb(gold), foil) * grain ** 0.9
        c = mix(c, c * rgb("#8a7f72"), 0.55 * dust); c = c * (1 - 0.4 * seam[..., None])
        write_set(name, c)
    write_set("KrDamask", None, blend_n(n, normal(cv2.GaussianBlur(m * 2.2 - seam, (0, 0), 1.0), 1.0)), np.clip(0.26 + 0.38 * foil + 0.1 * (sm - sm.mean()) - 0.08 * dust, 0.05, 0.9), 0.75 * foil, 1 - 0.3 * seam)


def waves():
    """White lacquered boards pressed into waves, 1.2 m wide: the "3D wall" every hall had in those years."""
    S = 1024
    u, v = uv(S)
    w = np.sin(2 * np.pi * (u * 6 + 0.42 * np.sin(2 * np.pi * v) + 0.20 * np.sin(2 * np.pi * (2 * v + 0.2))))
    h = (0.5 + 0.5 * w) ** 1.5
    seam = 1 - step(0.0006, 0.0018, np.minimum(u, 1 - u))
    dust, chip = step(0.4, 0.95, noise(S, 481, 1.8, stretch=(1, 4), low=2)), step(0.90, 0.95, noise(S, 482, 1.1)) * step(0.7, 1, h)
    c = np.broadcast_to(rgb("#d8d5cf"), (S, S, 3)) * (0.80 + 0.2 * h[..., None])
    c = mix(c, rgb("#7c7264"), 0.42 * dust * (1 - 0.6 * h)); c = mix(c, rgb("#8d7c5f"), 0.7 * chip); c = c * (1 - 0.55 * seam[..., None])
    write_set("KrWave", c, normal(h * 26 - seam * 2, 1.0), np.clip(0.74 - 0.25 * dust - 0.3 * chip, 0.05, 1), 0, 0.55 + 0.45 * h)


def paint():
    """Emulsion paint on filled boards, pale: ceilings, coves and plain walls."""
    S = 512
    bc, n, sm, _ = acg("Wallpaper001A", S)
    grain = (lum(bc) / lum(bc).mean())[..., None]
    roll, drip = noise(S, 491, 1.4), step(0.55, 0.98, noise(S, 492, 1.7, stretch=(1, 6), low=2))
    c = np.broadcast_to(rgb("#d6d2c8"), (S, S, 3)) * grain ** 0.5 * (0.93 + 0.1 * roll[..., None])
    c = mix(c, rgb("#8c8068"), 0.30 * drip)
    write_set("KrPaint", c, blend_n(E.flatten(n, 0.45), normal(cv2.GaussianBlur(roll * 2, (0, 0), 1), 0.8)), np.clip(0.24 + 0.1 * roll - 0.08 * drip, 0.05, 1), 0, 1)


def boards():
    """Bare plasterboard, 1.2 x 2.4 m on end: joints under tape and filler, screws, pencil and dust. For the room that was never done."""
    S = 1024
    u, v = uv(S)                                                       # 2.4 m across, 2.4 m up
    bc, n, _, _ = acg("Wallpaper001A")
    grain = (lum(bc) / lum(bc).mean())[..., None]
    d = np.minimum(np.abs(u - 0.5), np.minimum(u, 1 - u))
    ragged = 0.018 + 0.012 * noise(S, 501, 1.6, low=3) + 0.008 * (noise(S, 502, 0.9) - 0.5)
    fill = step(0.004, -0.004, d - ragged)
    c = mix(np.broadcast_to(rgb("#9d9a8e"), (S, S, 3)), rgb("#c9c4b6"), fill) * grain ** 0.6
    crack = (1 - step(0.0008, 0.0016, np.abs(u - 0.5 - 0.004 * (noise(S, 503, 2.0, stretch=(1, 2), low=2) - 0.5)))) * step(0.3, 0.5, noise(S, 504, 2.2, low=2))
    screw = np.zeros((S, S), np.float32)
    for k in range(2):
        for col in (0.03, 0.25, 0.47):
            for r in range(8):
                cv2.circle(screw, (int((col + 0.5 * k) * S), int((r + 0.5) / 8 * S)), 7, 1, -1, cv2.LINE_AA)
    smear = step(0.35, 0.65, noise(S, 505, 1.2, low=6))
    c = mix(c, rgb("#c4bfb2"), screw * (0.5 + 0.5 * smear)); c = c * (1 - 0.6 * crack[..., None])
    c = mix(c, rgb("#75695a"), 0.30 * step(0.45, 1, noise(S, 506, 1.8, stretch=(1, 3), low=2)) + 0.45 * step(0.93, 1.0, v))
    write_set("KrBoards", c, blend_n(E.flatten(n, 0.6), normal(cv2.GaussianBlur(fill * 1.5 + screw * 0.8 - crack * 3, (0, 0), 1.0), 1.0)), np.full((S, S), 0.12, np.float32), 0, 1 - 0.4 * crack)


# --- small surfaces ----------------------------------------------------------------------------------------

def mosaic():
    """Mirror mosaic, chips of 25 mm in 0.5 m. Every chip leans a little, so the neon breaks up on it."""
    S, k = 512, 20
    joint, tone, (tx, ty, fu, fv) = tiles(S, k, 511, 0.0045)
    r = np.random.default_rng(512)
    ax, ay = (r.normal(0, 0.075, (2, k, k)).astype(np.float32)[:, ty, tx])
    gone = (r.random((k, k)) < 0.035)[ty, tx].astype(np.float32)
    n = np.dstack([ax, ay, np.ones_like(ax)]); n = n / np.linalg.norm(n, axis=2, keepdims=True) * 0.5 + 0.5
    n = mix(n, normal(cv2.GaussianBlur(-np.maximum(joint, gone) * 2.5, (0, 0), 0.8), 1.0), np.maximum(joint, gone))
    c = np.broadcast_to(rgb("#c9ccd2"), (S, S, 3)) * (0.82 + 0.25 * tone[..., None])
    c = mix(c, rgb("#2c2927"), np.maximum(joint, gone * 0.8))
    metal = np.clip(1 - np.maximum(joint, gone), 0, 1)
    write_set("KrMosaic", c, n, 0.10 + 0.83 * metal, metal, 1 - 0.5 * joint)


def metal():
    """Polished sheet with fine scratches and finger marks: gold, chrome and steel are tints of it."""
    S = 512
    line, smear = noise(S, 521, 0.5, stretch=(24, 1)), step(0.5, 0.95, noise(S, 522, 1.6, low=2))
    c = np.broadcast_to(rgb("#e2e0dc"), (S, S, 3)) * (0.9 + 0.12 * line[..., None]); c = mix(c, c * rgb("#8d7d68"), 0.35 * smear)
    write_set("KrMetal", c, normal(line * 0.5, 0.8), np.clip(0.86 - 0.14 * line - 0.20 * smear, 0.1, 1), np.clip(1 - 0.12 * smear, 0, 1), 1)


def lacquer():
    """Glossy lacquered board: cabinets, desks, door leaves."""
    S = 512
    orange, smear = noise(S, 531, 1.0, low=20), step(0.45, 0.95, noise(S, 532, 1.7, low=2))
    scratch = step(0.88, 1.0, noise(S, 533, 0.6, stretch=(9, 1)))
    c = np.broadcast_to(rgb("#dad7d2"), (S, S, 3)) * (0.95 + 0.05 * orange[..., None]); c = mix(c, c * rgb("#a89a88"), 0.35 * smear + 0.2 * scratch)
    write_set("KrLacquer", c, normal(cv2.GaussianBlur(orange, (0, 0), 1.6) * 0.5 - scratch * 0.3, 0.8), np.clip(0.90 - 0.20 * smear - 0.3 * scratch, 0.1, 1), 0, 1)


def foam():
    """Grey egg-crate foam behind the torn covers, and the cloth of loudspeakers."""
    bc, n, _, d = acg("AcousticFoam003", 512)
    write_set("KrFoam", pale(bc, 0.42, 0.9), n, np.full((512, 512), 0.08, np.float32), 0, np.clip(0.45 + 0.75 * (d - d.min()) / (d.max() - d.min() + 1e-6), 0, 1))


# --- after the fire -------------------------------------------------------------------------------------------

def burnt():
    """A wall 3 m high that burnt from the ceiling down: v is the height, so the soot lies where smoke gathers."""
    S = 1024
    d = os.path.join(PH, "worn_plaster_wall", "worn_plaster_wall_")
    bc, n, arm = load(d + "diff_2k.jpg", S), load(d + "nor_gl_2k.jpg", S), load(d + "arm_2k.jpg", S)
    _, v = uv(S)
    up = 1 - v
    edge = up + 0.55 * (noise(S, 541, 1.9, stretch=(1, 3), low=2) - 0.5) + 0.15 * (noise(S, 542, 0.9) - 0.5)
    soot, char = step(0.16, 0.62, edge), step(0.60, 0.78, edge)
    # What is left of the paper that hung here: brown first, then only plaster.
    paper = step(0.52, 0.46, edge + 0.35 * (noise(S, 543, 1.7, low=3) - 0.5))
    rim = np.clip(paper * (1 - cv2.erode(paper, np.ones((9, 9)))) * 2, 0, 1)
    wall = tint(bc, "#7f766a", 0.8, 1.2)
    cover = np.broadcast_to(rgb("#6d2c33"), (S, S, 3)) * (0.75 + 0.4 * noise(S, 544, 1.2)[..., None])
    c = mix(wall, mix(cover, rgb("#2b1a10"), step(0.10, 0.45, edge)), paper)
    c = mix(c, rgb("#3e3630"), 0.84 * soot); c = mix(c, rgb("#2b2623"), 0.80 * char); c = mix(c, rgb("#2c1a12"), 0.8 * rim)          # soot, not black paint: a torch must find it
    ash = step(0.80, 0.95, noise(S, 545, 1.2)) * char
    c = mix(c, rgb("#837d76"), 0.6 * ash)
    write_set("KrBurnt", c, blend_n(n, normal(cv2.GaussianBlur(paper * 3 + noise(S, 546, 1.4) * 3 * char, (0, 0), 1), 1.0)), np.clip(0.10 + 0.16 * char * (1 - ash), 0.03, 1), 0, arm[..., 0] * (1 - 0.3 * char))


def charred():
    """Burnt wood and foam: scales like the back of a crocodile, black with grey edges."""
    S = 512
    r = np.random.default_rng(551)
    gy, gx = np.mgrid[0:S, 0:S].astype(np.float32)
    wx, wy = gx + (noise(S, 552, 1.8, low=2) - 0.5) * 40, gy + (noise(S, 553, 1.8, low=2) - 0.5) * 40
    a = b = np.full((S, S), 1e9, np.float32)
    for i in range(150):
        px, py = r.random() * S, r.random() * S
        dx, dy = (wx - px + S / 2) % S - S / 2, ((wy - py + S / 2) % S - S / 2) * 0.62
        q = np.hypot(dx, dy)
        b = np.where(q < a, a, np.minimum(b, q)); a = np.minimum(a, q)
    gap = 1 - step(1.0, 6.0, b - a); dome = np.clip((b - a) / 26, 0, 1) ** 0.6
    ash = step(0.55, 0.9, noise(S, 554, 1.4))
    c = mix(np.broadcast_to(rgb("#3b342f"), (S, S, 3)), rgb("#88817a"), 0.65 * ash * dome); c = c * (1 - 0.7 * gap[..., None])
    write_set("KrChar", c, normal(dome * 9 + noise(S, 555, 1.0) * 1.5, 1.0), np.clip(0.30 * dome * (1 - ash) + 0.08, 0, 1), 0, 1 - 0.75 * gap)


ALL = dict(tuft=tuft, chester=chester, leather=leather, floors=floors, damask=damask, waves=waves, paint=paint, boards=boards, mosaic=mosaic, metal=metal, lacquer=lacquer, foam=foam, burnt=burnt, charred=charred)

if __name__ == "__main__":
    E.OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(GOC, ".tmp", "asset-work", "stage", "karaoke", "tex")
    os.makedirs(E.OUT, exist_ok=True)
    for name in sys.argv[2:] or ALL:
        ALL[name]()
