"""Texture step of hq_build.py (numpy + PIL, no Blender): one atlas for all pieces of a page.

Every (source, material) becomes one block: the part of its pictures that the meshes of the page use, scaled to the wanted density
and never above the density of the source. Maps follow the project: BC colour, N normal (OpenGL, +Y), MOS = metal, occlusion, 0, smoothness.
Leaves keep their alpha, so their page is a PNG; the other colour and normal maps are JPEG to stay small in Git LFS.
"""
import json
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import hq_mesh
import hq_paint

Image.MAX_IMAGE_PIXELS = None
PAD = 8
GRADE = dict(sat=0.86, gain=0.95, soft=0.74, ao=0.35, dirt=0.35, tint=(1.0, 0.985, 0.95), floor=0.045, roof=0.42)


def srgb(c):
    c = np.clip(np.asarray(c, np.float32), 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(np.maximum(c, 1e-8), 1 / 2.4) - 0.055)


def read(path, size, mode="RGB"):
    """Picture as float 0..1 at `size` (w, h), row 0 on top."""
    im = Image.open(path)
    if im.mode in ("I;16", "I"):
        im = Image.fromarray((np.asarray(im, np.float32) / 257).astype(np.uint8))
    if im.mode == "P":
        im = im.convert("RGBA")
    if im.mode != mode:
        im = im.convert(mode)
    if im.size != size:
        im = im.resize(size, Image.LANCZOS if size[0] > im.size[0] else Image.BOX if im.size[0] % size[0] == 0 else Image.LANCZOS)
    return np.asarray(im, np.float32) / 255


def noise(h, w, seed, cells=(5, 11, 23, 47)):
    """Soft grime, 0..1."""
    rng = np.random.default_rng(seed)
    out = np.zeros((h, w), np.float32)
    total = 0.0
    for i, c in enumerate(cells):
        a = rng.random((min(c, h), min(c, w))).astype(np.float32)
        im = Image.fromarray((a * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
        out += np.asarray(im, np.float32) / 255 / (i + 1)
        total += 1 / (i + 1)
    return out / total


class Source:
    """The pictures of one material at one size, ready for the atlas."""

    def __init__(self, key, size, grade, seed):
        src = key.rsplit("#", 1)[0]
        m = hq_mesh.material(key)
        w, h = size
        full = lambda path: hq_paint.native(path) if hq_paint.steps(key) else (min(w, hq_paint.native(path)[0]), min(h, hq_paint.native(path)[1]))
        colour = srgb(m["colour"][:3])
        if m["base"]:
            rgba = hq_paint.colour(key, m, read(m["base"], full(m["base"]), "RGBA"))
            a = rgba[:, :, 3:] if m["alpha"] != "OPAQUE" or hq_paint.alpha(src, m) else np.ones_like(rgba[:, :, 3:])
            c = rgba[:, :, :3]
            other = hq_paint.alpha(src, m)
            if other:
                a = read(other, (c.shape[1], c.shape[0]), "L")[:, :, None]
            if a.min() < 0.99:                                      # colour must not bleed in from outside the leaf
                c = spread(c, a[:, :, 0])
            c = shrink(np.concatenate([c, a], 2), (w, h))
            c, a = c[:, :, :3], c[:, :, 3]
            c = c * colour
        else:
            c, a = np.broadcast_to(colour, (h, w, 3)).astype(np.float32).copy(), np.ones((h, w), np.float32)
        ao = np.ones((h, w), np.float32)
        rough, metal = np.full((h, w), m["rough"], np.float32), np.full((h, w), m["metal"], np.float32)
        if m["mr"]:
            t = shrink(hq_paint.mask(key, m, read(m["mr"], full(m["mr"]))), (w, h))
            rough, metal = t[:, :, 1] * m["rough"], t[:, :, 2] * m["metal"]
            if m["occlusion"] == m["mr"]:
                ao = t[:, :, 0]
        if m["occlusion"] and m["occlusion"] != m["mr"]:
            ao = read(m["occlusion"], (w, h))[:, :, 0]
        if m["normal"]:
            t = shrink(hq_paint.normal(key, m, read(m["normal"], full(m["normal"]))), (w, h)) * 2 - 1
            t[:, :, :2] *= m["normalScale"] * grade.get("bump", 1.0)
            n = t / np.maximum(np.linalg.norm(t, axis=2, keepdims=True), 1e-6)
        else:
            n = np.zeros((h, w, 3), np.float32); n[:, :, 2] = 1
        if grade.get("metal") is not None:
            metal = metal * grade["metal"]
        c = self.graded(c, ao, grade, seed)
        rough = np.clip(rough * grade.get("rough", 1.0) + grade.get("dirt", 0) * 0.12, 0.08, 1)
        self.bc = np.concatenate([c, a[:, :, None]], 2)
        self.n = n * 0.5 + 0.5
        self.mos = np.stack([metal, ao, np.zeros_like(ao), 1 - rough], 2)

    @staticmethod
    def graded(c, ao, grade, seed):
        g = {**GRADE, **grade}
        weight = np.array([0.2126, 0.7152, 0.0722], np.float32)
        lit = np.power(np.clip(c[::4, ::4], 0, 1), 2.2) @ weight       # black plastic still has to show at night, white must not glare
        mean, bend = float(lit.mean()), 1.0
        while bend > 0.5 and float((lit ** bend).mean()) < g["floor"]:
            bend -= 0.04
        if bend < 1:
            c = np.power(np.clip(c, 0, 1), bend)
        elif mean > g["roof"]:
            c = c * (g["roof"] / mean) ** (1 / 2.2)
        lum = (c @ weight)[:, :, None]
        c = (lum + (c - lum) * g["sat"]) * g["gain"] * np.array(g["tint"], np.float32)
        if "colour" in g:                                           # repaint: keep light and dark, take another hue
            new = np.array(g["colour"], np.float32) * np.maximum(lum / max(float(lum.mean()), 1e-3), g.get("least", 0.0)) ** g.get("contrast", 0.8)
            chroma = (c.max(2, keepdims=True) - c.min(2, keepdims=True)) / np.maximum(c.max(2, keepdims=True), 1e-3)
            t = np.maximum(np.clip((g.get("dull", 9) - chroma) * 12, 0, 1), np.clip((0.13 - lum) * 25, 0, 1))   # dull: only where the source has little colour
            c = c * (1 - t) + new * t
        top = g["soft"]
        c = np.where(c > top, top + (c - top) * 0.55, c)
        c = c * (1 - g["ao"] * (1 - ao))[:, :, None]
        if g["dirt"]:
            d = noise(*ao.shape, seed)
            d = np.clip((d - 0.45) * 2.2 + (1 - ao) * 0.8, 0, 1)[:, :, None] * g["dirt"]
            c = c * (1 - d * 0.45) + np.array([0.30, 0.26, 0.20], np.float32) * lum * d * 0.45
        return np.clip(c, 0, 1)


def shrink(a, size):
    h, w = a.shape[:2]
    if (w, h) == size:
        return a
    out = [np.asarray(Image.fromarray(a[:, :, i]).resize(size, Image.BOX if size[0] <= w else Image.BICUBIC), np.float32) for i in range(a.shape[2])]
    return np.stack(out, 2)


def spread(c, a, steps=6):
    """Fills the see-through parts with the colour of the nearest leaf."""
    full, weight = c * a[:, :, None], a.copy()
    h, w = a.shape
    levels = [(full, weight)]
    while min(levels[-1][1].shape) > 4:
        f, g = levels[-1]
        hh, ww = f.shape[0] // 2 * 2, f.shape[1] // 2 * 2
        f, g = f[:hh, :ww], g[:hh, :ww]
        levels.append((f.reshape(hh // 2, 2, ww // 2, 2, 3).sum((1, 3)), g.reshape(hh // 2, 2, ww // 2, 2).sum((1, 3))))
    f, g = levels[-1]
    out = f / np.maximum(g, 1e-6)[:, :, None]
    out = np.where(g[:, :, None] > 1e-3, out, (f.sum((0, 1)) / max(g.sum(), 1e-6)))
    for f, g in reversed(levels[:-1]):
        up = np.repeat(np.repeat(out, 2, 0), 2, 1)
        up = np.pad(up, ((0, max(0, f.shape[0] - up.shape[0])), (0, max(0, f.shape[1] - up.shape[1])), (0, 0)), mode="edge")[:f.shape[0], :f.shape[1]]
        t = np.clip(g, 0, 1)[:, :, None]
        out = f / np.maximum(g, 1e-6)[:, :, None] * t + up * (1 - t)
    return out


def margins(t, w, h, tri):
    """Scans have black between their patches. A far level with fewer corners along a seam looks past the patch, so the colours of the patches go on
    beyond their rim. tri: corners of the triangles in pixels of the block."""
    im = Image.new("L", (w, h)); d = ImageDraw.Draw(im)
    for q in tri:
        d.polygon([(float(x), float(y)) for x, y in q], fill=255, outline=255)
    own = np.asarray(im) > 0
    if own.mean() > 0.97 or t[0][:, :, 3].min() < 0.99:
        return t
    core = np.asarray(im.filter(ImageFilter.MinFilter(3))) > 0
    weight = core + 0.02 * (own & ~core)
    ring = (np.asarray(im.filter(ImageFilter.MaxFilter(9))) > 0) & ~own
    new = spread(t[0][:, :, :3], weight.astype(np.float32))
    if not ring.any() or np.abs(new - t[0][:, :, :3])[ring].mean() < 0.05:
        return t
    out = [np.concatenate([new, t[0][:, :, 3:]], 2), spread(t[1], weight.astype(np.float32)), np.concatenate([spread(t[2][:, :, [0, 1, 3]], weight.astype(np.float32))[:, :, :2], t[2][:, :, 2:3], spread(t[2][:, :, [3, 3, 3]], weight.astype(np.float32))[:, :, :1]], 2)]
    return out


# --- packing

def pack(sizes, side):
    """MaxRects, best short side. Returns places or None."""
    free, out = [(0, 0, side, side)], [None] * len(sizes)
    for i in sorted(range(len(sizes)), key=lambda k: (-max(sizes[k]), -min(sizes[k]))):
        w, h = sizes[i]
        best = None
        for x, y, fw, fh in free:
            if fw >= w and fh >= h:
                s = (min(fw - w, fh - h), max(fw - w, fh - h), y, x)
                if best is None or s < best[0]:
                    best = (s, x, y)
        if best is None:
            return None
        _, x, y = best
        out[i] = (x, y)
        more = []
        for a, b, fw, fh in free:
            if x >= a + fw or x + w <= a or y >= b + fh or y + h <= b:
                more.append((a, b, fw, fh)); continue
            if x > a: more.append((a, b, x - a, fh))
            if x + w < a + fw: more.append((x + w, b, a + fw - x - w, fh))
            if y > b: more.append((a, b, fw, y - b))
            if y + h < b + fh: more.append((a, y + h, fw, b + fh - y - h))
        free = [r for k, r in enumerate(more) if not any(k != j and r[0] >= q[0] and r[1] >= q[1] and r[0] + r[2] <= q[0] + q[2] and r[1] + r[3] <= q[1] + q[3] and (r != q or k > j) for j, q in enumerate(more))]
    return out


def blocks(page, pieces):
    """What the page has to hold. pieces: name -> (levels, material names, row of the table)."""
    out = {}
    for name, (levels, names, row) in pieces.items():
        for i, key in enumerate(names):
            if row["part"].get(i):                                  # glass and light: other materials
                continue
            lo, hi, a2, a3 = np.full(2, 1e9), np.full(2, -1e9), 0.0, 0.0
            for level, x in enumerate(levels):
                q = x.f[x.m[x.f[:, 0]] == i]
                if not len(q):
                    continue
                uv = x.uv[q]
                lo, hi = np.minimum(lo, uv.min((0, 1))), np.maximum(hi, uv.max((0, 1)))
                if level == 0:
                    e1, e2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
                    a2 += np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]).sum() / 2
                    a3 += np.linalg.norm(np.cross(x.v[q[:, 1]] - x.v[q[:, 0]], x.v[q[:, 2]] - x.v[q[:, 0]]), axis=1).sum() / 2
            if lo[0] > 1e8:
                continue
            m = hq_mesh.material(key)
            pictures = [m[k] for k in ("base", "mr", "normal") if m[k]]
            native = max((hq_paint.native(p) for p in pictures), default=None)
            b = out.setdefault(key, dict(lo=lo, hi=hi, a2=0.0, a3=0.0, den=0.0, native=native, grade=row.get("grade", {})))
            b["lo"], b["hi"] = np.minimum(b["lo"], lo), np.maximum(b["hi"], hi)
            b["a2"] += a2; b["a3"] += a3
            b["den"] = max(b["den"], row.get("den", page.get("den", 640)))
    return out


def layout(page, need):
    side = page.get("size", 4096)
    keys = list(need)

    def sizes(k):
        out = []
        for key in keys:
            b = need[key]
            if b["native"] is None:
                b["scale"] = None; out.append((16 + 2 * PAD, 16 + 2 * PAD)); continue
            w, h = b["native"]
            per = math.sqrt(max(b["a3"], 1e-12) / max(b["a2"] * w * h, 1e-9))      # metres for one source pixel
            s = min(1.0, max(b["den"] * k * per, 48 / max(w, h)))
            b["scale"] = s
            span = np.maximum(b["hi"] - b["lo"], 1e-4)
            out.append((int(math.ceil(span[0] * w * s)) + 2 * PAD + 2, int(math.ceil(span[1] * h * s)) + 2 * PAD + 2))
        return out

    lo, hi, best = 0.05, page.get("most", 1.6), None
    if pack(sizes(hi), side):
        lo = hi
    else:
        for _ in range(11):
            mid = (lo + hi) / 2
            if pack(sizes(mid), side):
                lo = mid
            else:
                hi = mid
    s = sizes(lo)
    at = pack(s, side)
    if at is None:
        raise ValueError("page does not fit")
    for key, size, pos in zip(keys, s, at):
        need[key].update(at=pos, size=size)
    fill = sum(w * h for w, h in s) / side / side
    return lo, fill


def make(name, page, pieces, folder):
    """Writes the maps of the page and returns the block table: material key -> (scale u, scale v, offset u, offset v) for uv with v up."""
    need = blocks(page, pieces)
    k, fill = layout(page, need)
    side = page.get("size", 4096)
    u8 = lambda a: (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)
    bc = np.zeros((side, side, 4), np.uint8); bc[:] = (90, 90, 90, 0 if page.get("leaf") else 255)
    nm = np.zeros((side, side, 3), np.uint8); nm[:] = (128, 128, 255)
    mos = np.zeros((side, side, 4), np.uint8); mos[:] = (0, 255, 0, 50)
    table = {}
    for i, (key, b) in enumerate(sorted(need.items())):
        x, y = b["at"]
        w, h = b["size"]
        if b["scale"] is None:
            t = Source(key, (w, h), b["grade"], 0)
            cut = lambda a: a
            table[key] = [0, 0, (x + w / 2) / side, 1 - (y + h / 2) / side]
        else:
            W, H = (max(1, round(n * b["scale"])) for n in b["native"])
            t = Source(key, (W, H), b["grade"], i + 1)
            x0, y0 = math.floor(b["lo"][0] * W) - PAD, math.floor((1 - b["hi"][1]) * H) - PAD      # rows run down
            cols, rows = (np.arange(w) + x0) % W, (np.arange(h) + y0) % H
            cut = lambda a: a[rows][:, cols]
            table[key] = [W / side, H / side, (x - x0) / side, 1 - (y - y0 + H) / side]
        maps = [cut(t.bc), cut(t.n), cut(t.mos)]
        if b["scale"] is not None:
            tri = [one.uv[one.f[one.m[one.f[:, 0]] == names.index(key)]] for levels, names, row in pieces.values() if key in names and not row["part"].get(names.index(key)) for one in levels[:1]]
            tri = np.concatenate(tri) * [W, -H] + [-x0 - 0.5, H - y0 - 0.5]
            maps = margins(maps, w, h, tri)
        bc[y:y + h, x:x + w], nm[y:y + h, x:x + w], mos[y:y + h, x:x + w] = (u8(q) for q in maps)
    os.makedirs(folder, exist_ok=True)
    base = os.path.join(folder, "T_Env_" + name)
    for old in ("_BC.jpg", "_BC.png", "_N.jpg", "_MOS.png"):
        if os.path.exists(base + old):
            os.remove(base + old)
    if page.get("leaf"):
        Image.fromarray(bc).save(base + "_BC.png", compress_level=6)
    else:
        Image.fromarray(bc[:, :, :3]).save(base + "_BC.jpg", quality=93, subsampling=0)
    Image.fromarray(nm).save(base + "_N.jpg", quality=93, subsampling=0)
    Image.merge("RGBA", [Image.fromarray(mos[:, :, i]).reduce(2) for i in range(4)]).save(base + "_MOS.png", compress_level=6)
    lit = np.power(bc[::4, ::4, :3] / 255, 2.2) @ np.array([0.2126, 0.7152, 0.0722])
    return dict(page=name, side=side, density=round(k, 3), fill=round(fill, 3), blocks=table, mean=round(float(lit.mean()), 3))
