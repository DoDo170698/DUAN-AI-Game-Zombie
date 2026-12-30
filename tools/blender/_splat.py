"""Small software renderer for checking models without Blender or a graphics card (numpy + PIL).

Surfaces are sampled as points and sorted by depth. Back faces are dropped like in the game, so a flipped or missing face shows
as a hole. Colours are display values lit by one lamp and a sky; good enough to judge shape, scale, textures and seams.
"""
import math

import numpy as np
from PIL import Image

_images = {}


def picture(path, limit=1024):
    """Image as float RGBA, row 0 at the bottom, at most `limit` pixels wide."""
    key = (path, limit)
    if key not in _images:
        im = Image.open(path)
        im.draft("RGB", (limit, limit))
        im = im.convert("RGBA")
        if max(im.size) > limit:
            im = im.resize((limit, max(1, round(limit * im.size[1] / im.size[0]))), Image.BOX)
        _images[key] = np.asarray(im, np.float32)[::-1] / 255
        while len(_images) > 24:
            _images.pop(next(iter(_images)))
    return _images[key]


def look(img, uv):
    h, w = img.shape[:2]
    x, y = np.floor(uv[:, 0] * w).astype(np.int64) % w, np.floor(uv[:, 1] * h).astype(np.int64) % h
    return img[y, x]


def turn(yaw, pitch):
    a, b = math.radians(yaw), math.radians(pitch)
    z = np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]])
    x = np.array([[1, 0, 0], [0, math.cos(b), -math.sin(b)], [0, math.sin(b), math.cos(b)]])
    return x @ z


def render(parts, size=300, yaw=-28, pitch=18, frame=None, background=(0.30, 0.32, 0.36), cull=True, over=2, density=2.6, seed=1):
    """parts: dicts with v, f, n (vertex normals or None), uv and shade(uv, face index) -> rgba; both=True draws back faces too, bent=True
    leaves their normals as they are (leaves in the game)."""
    S = size * over
    R = turn(yaw, pitch)
    allv = np.concatenate([p["v"] for p in parts])
    lo, hi = frame if frame else (allv.min(0), allv.max(0))
    c = (np.asarray(lo) + np.asarray(hi)) / 2
    q = (allv - c) @ R.T
    ext = max(np.ptp(q[:, 0]), np.ptp(q[:, 2])) if frame is None else np.linalg.norm(np.asarray(hi) - lo)
    mid = (q.min(0) + q.max(0)) / 2 if frame is None else np.zeros(3)
    scale = S * 0.94 / max(ext, 1e-9)
    rng = np.random.default_rng(seed)
    P, D, C = [], [], []
    light = np.array([-0.45, -0.62, 0.64]); light /= np.linalg.norm(light)
    for p in parts:
        v = ((p["v"] - c) @ R.T - mid) * scale
        f = p["f"]
        a, b, d = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]
        g = np.cross(b - a, d - a)
        area = np.abs(g[:, 1]) / 2                      # seen from -Y
        front = g[:, 1] < 0
        use = np.ones(len(f), bool) if (p.get("both") or not cull) else front
        n = np.where(use, np.minimum(area * density, 4e5) + rng.random(len(f)) + (area > 0.02), 0).astype(np.int64)
        total = int(n.sum())
        if not total:
            continue
        t = np.repeat(np.arange(len(f)), n)
        r1, r2 = rng.random(total), rng.random(total)
        s = np.sqrt(r1)
        w = np.stack([1 - s, s * (1 - r2), s * r2], 1)
        at = np.einsum("ij,ijk->ik", w, v[f[t]])
        uv = np.einsum("ij,ijk->ik", w, p["uv"][f[t]])
        rgba = p["shade"](uv, t)
        face = g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-12)
        if p.get("n") is not None:
            nn = np.einsum("ij,ijk->ik", w, p["n"][f[t]]) @ R.T
            nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)
        else:
            nn = face[t]
        flip = ~front[t] & (not p.get("bent"))
        nn = np.where(flip[:, None], -nn, nn)
        lit = 0.42 + 0.22 * nn[:, 2] + 0.85 * np.maximum(nn @ light, 0) + 0.12 * np.maximum(-nn[:, 1], 0)
        ok = rgba[:, 3] > 0.5
        x, y = np.floor(at[:, 0] + S / 2).astype(np.int64), np.floor(S / 2 - at[:, 2]).astype(np.int64)
        ok &= (x >= 0) & (x < S) & (y >= 0) & (y < S)
        P.append((y * S + x)[ok]); D.append(at[ok, 1]); C.append((np.power(np.clip(rgba[ok, :3], 0, 1), 2.2) * lit[ok, None]).astype(np.float32))
    img = np.empty((S * S, 3), np.float32); img[:] = np.power(np.array(background), 2.2)
    if P:
        P, D, C = np.concatenate(P), np.concatenate(D), np.concatenate(C)
        o = np.argsort(-D, kind="stable")
        img[P[o]] = C[o]
        # one-pixel gaps between samples
        hit = np.zeros(S * S, bool); hit[P] = True
        hit = hit.reshape(S, S); im = img.reshape(S, S, 3)
        near = sum(np.roll(hit, s, ax).astype(np.int8) for ax in (0, 1) for s in (1, -1))
        for y, x in zip(*np.nonzero(~hit & (near >= 3))):
            box = im[max(0, y - 1):y + 2, max(0, x - 1):x + 2][hit[max(0, y - 1):y + 2, max(0, x - 1):x + 2]]
            im[y, x] = box.mean(0)
        img = im
    img = img.reshape(size, over, size, over, 3).mean((1, 3))
    return Image.fromarray((np.power(np.clip(img, 0, 1), 1 / 2.2) * 255).astype(np.uint8)), ext


def sheet(cells, columns, size, path, title=None):
    """cells: (picture, [lines of text])"""
    from PIL import ImageDraw, ImageFont
    font = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 12)
    lines = max(len(t) for _, t in cells)
    H = size + 4 + 14 * lines
    rows = (len(cells) + columns - 1) // columns
    im = Image.new("RGB", (columns * size, rows * H + (18 if title else 0)), (28, 29, 32))
    d = ImageDraw.Draw(im)
    if title:
        d.text((4, 2), title, font=font, fill=(255, 255, 255))
    for k, (pic, text) in enumerate(cells):
        x, y = k % columns * size, k // columns * H + (18 if title else 0)
        im.paste(pic, (x, y))
        for i, t in enumerate(text):
            d.text((x + 3, y + size + 1 + 14 * i), t, font=font, fill=(255, 226, 150) if i == 0 else (180, 190, 200))
    im.save(path, quality=90)
    return im.size
