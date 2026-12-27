"""Pack every material of one body into a single UV atlas and resample its textures (numpy only).

Islands are moved and scaled, never rotated or mirrored, so tangent-space normals stay valid as they are.
"""
import struct
import zlib

import numpy as np

CELL = 4  # packing grid, in atlas pixels


# --- images ---------------------------------------------------------------------------------

def read_image(image):
    """8-bit values as floats, row 0 at the bottom (UV v = 0). No colour conversion."""
    w, h = image.size
    a = np.empty(w * h * image.channels, np.float32)
    image.pixels.foreach_get(a)
    a = a.reshape(h, w, image.channels)
    if image.channels < 4:
        full = np.ones((h, w, 4), np.float32)
        full[..., :image.channels] = a if image.channels == 3 else a[..., :1]
        a = full
    return a


def write_png(path, pixels):
    """pixels: float 0-1 or uint8, (h, w, 1|3|4), row 0 at the bottom."""
    if pixels.dtype != np.uint8:
        pixels = np.clip(np.rint(pixels * 255.0), 0, 255).astype(np.uint8)
    h, w, c = pixels.shape
    rows = pixels[::-1].reshape(h, w * c)
    up = rows.copy()
    up[1:] -= rows[:-1]
    raw = np.concatenate([np.full((h, 1), 2, np.uint8), up], axis=1).tobytes()

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, {1: 0, 3: 2, 4: 6}[c], 0, 0, 0)))
        f.write(chunk(b"IDAT", zlib.compress(raw, 7)))
        f.write(chunk(b"IEND", b""))


def _to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def _to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


# --- rasterising ----------------------------------------------------------------------------

def coverage(tris, width, height):
    """How many triangles contain each pixel centre. tris: (n, 3, 2) in pixels."""
    out = np.zeros((height, width), np.int32)
    for t in tris:
        x0, y0 = np.maximum(np.floor(t.min(0) - 0.5).astype(int), 0)
        x1, y1 = np.ceil(t.max(0) + 0.5).astype(int)
        x1, y1 = min(x1, width), min(y1, height)
        if x1 <= x0 or y1 <= y0:
            continue
        x, y = np.arange(x0, x1) + 0.5, (np.arange(y0, y1) + 0.5)[:, None]
        e = [(t[j, 0] - t[i, 0]) * (y - t[i, 1]) - (t[j, 1] - t[i, 1]) * (x - t[i, 0])
             for i, j in ((0, 1), (1, 2), (2, 0))]
        out[y0:y1, x0:x1] += ((e[0] > 0) & (e[1] > 0) & (e[2] > 0)) | ((e[0] < 0) & (e[1] < 0) & (e[2] < 0))
    return out


def dilate(mask, steps):
    for _ in range(steps):
        m = mask.copy()
        m[1:] |= mask[:-1]
        m[:-1] |= mask[1:]
        m[:, 1:] |= mask[:, :-1]
        m[:, :-1] |= mask[:, 1:]
        mask = m
    return mask


def nearest_source(valid, reach):
    """For each pixel the (y, x) of the closest valid pixel, by jump flooding."""
    h, w = valid.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.int32)
    sy, sx = np.where(valid, yy, -10 ** 6), np.where(valid, xx, -10 ** 6)
    best = np.where(valid, 0.0, 1e12)
    step = 1
    while step * 2 <= reach:
        step *= 2
    steps = []
    while step >= 1:
        steps.append(step)
        step //= 2
    for step in steps + [1]:
        for dy in (-step, 0, step):
            for dx in (-step, 0, step):
                if not (dy or dx):
                    continue
                dst = (slice(max(0, -dy), h - max(0, dy)), slice(max(0, -dx), w - max(0, dx)))
                src = (slice(max(0, dy), h + min(0, dy)), slice(max(0, dx), w + min(0, dx)))
                cy, cx = sy[src], sx[src]
                d = (yy[dst] - cy).astype(np.float64) ** 2 + (xx[dst] - cx).astype(np.float64) ** 2
                closer = d < best[dst]
                best[dst] = np.where(closer, d, best[dst])
                sy[dst] = np.where(closer, cy, sy[dst])
                sx[dst] = np.where(closer, cx, sx[dst])
    lost = sy < 0
    sy[lost], sx[lost] = yy[lost], xx[lost]
    return sy, sx


# --- layout ---------------------------------------------------------------------------------

def _components(keys_per_face):
    ids, parent = {}, []

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    firsts = []
    for keys in keys_per_face:
        roots = []
        for k in keys:
            if k not in ids:
                ids[k] = len(parent)
                parent.append(ids[k])
            roots.append(find(ids[k]))
        low = min(roots)
        for r in roots:
            parent[find(r)] = low
        firsts.append(low)
    return [find(i) for i in firsts]


def clusters_of(uv, material):
    """Face -> cluster id. A cluster is one UV island, plus islands stacked on top of it on purpose."""
    keys = [[(int(material[f]), round(float(u), 5), round(float(v), 5)) for u, v in uv[f]] for f in range(len(uv))]
    comp = np.array(_components(keys))
    names, comp = np.unique(comp, return_inverse=True)
    masks = [coverage(uv[comp == i] * 512, 512, 512) > 0 for i in range(len(names))]
    mats = [int(material[comp == i][0]) for i in range(len(names))]
    group = list(range(len(names)))
    for i in range(len(names)):
        for j in range(i):
            if mats[i] == mats[j] and group[i] != group[j]:
                shared = (masks[i] & masks[j]).sum()
                if shared > 0.05 * max(1, min(masks[i].sum(), masks[j].sum())):
                    old, new = group[i], group[j]
                    group = [new if g == old else g for g in group]
    comp = np.array(group)[comp]
    return np.unique(comp, return_inverse=True)[1]


def _try_pack(shapes, scale, size, pad):
    n = size // CELL
    gap = int(np.ceil(pad / CELL))
    edge = int(np.ceil(pad / 2 / CELL))
    blocked = np.zeros((n, n), bool)
    blocked[:edge] = blocked[-edge:] = blocked[:, :edge] = blocked[:, -edge:] = True
    at = {}
    order = sorted(range(len(shapes)), key=lambda i: (-shapes[i]["area"] * shapes[i]["rel"] ** 2, i))
    for i in order:
        s = shapes[i]
        tris = s["tris"] * (s["rel"] * scale / CELL)
        w, h = (np.ceil(tris.reshape(-1, 2).max(0)).astype(int) + 2)
        if w > n or h > n:
            return None
        mask = dilate(coverage(tris + 1, w, h) > 0, 1)
        kernel = np.zeros((n, n), np.float32)
        kernel[:h, :w] = mask
        hits = np.fft.irfft2(np.fft.rfft2(blocked.astype(np.float32)) * np.conj(np.fft.rfft2(kernel)), s=(n, n))
        free = hits[:n - h + 1, :n - w + 1] < 0.5
        spots = np.argwhere(free)
        if not len(spots):
            return None
        y, x = spots[np.argmin(spots.max(axis=1) * n + spots.sum(axis=1))]
        at[i] = (x * CELL + CELL, y * CELL + CELL)
        view = np.zeros((n, n), bool)
        view[y:y + h, x:x + w] = mask
        blocked |= dilate(view, gap)
    return at


def build(uv, tri_area, material, sizes, size, pad, balance):
    """Lay out the atlas.

    uv: (faces, 3, 2) source UVs; material: face -> slot; sizes: slot -> (w, h) of its source texture;
    balance: 1 gives every material the same texel density, 0 keeps the source proportions.
    Returns the atlas UVs, face -> cluster, and per-cluster placement.
    """
    uv = uv.astype(np.float64)
    cluster = clusters_of(uv, material)
    shapes = []
    density = {}
    for m in np.unique(material):
        f = material == m
        px = uv[f] * np.array(sizes[m])
        a, b = px[:, 1] - px[:, 0], px[:, 2] - px[:, 0]
        density[int(m)] = float(np.sqrt(np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]).sum() / 2 / tri_area[f].sum()))
    main = int(max(np.unique(material), key=lambda m: tri_area[material == m].sum()))
    for c in range(cluster.max() + 1):
        f = cluster == c
        m = int(material[f][0])
        shift = np.floor(uv[f].reshape(-1, 2).mean(0))
        local = uv[f] - shift
        if local.min() < -0.02 or local.max() > 1.02:
            raise SystemExit("A UV island spans more than one texture tile; tiling UVs cannot go into an atlas")
        px = local * np.array(sizes[m])
        origin = px.reshape(-1, 2).min(0)
        tris = px - origin
        a, b = tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0]
        shapes.append({"faces": np.where(f)[0], "material": m, "origin": origin, "tris": tris,
                       "area": float(np.prod(tris.reshape(-1, 2).max(0))),
                       "rel": min(1.0, (density[main] / density[m]) ** balance)})
    low, high, best = 0.0, 1.0, None
    scale = 1.0
    for _ in range(9):
        at = _try_pack(shapes, scale, size, pad)
        if at:
            best, low = (scale, at), scale
            if scale == 1.0:
                break
        else:
            high = scale
        scale = (low + high) / 2
    if not best:
        raise SystemExit("Atlas packing failed")
    scale, at = best
    out = np.empty_like(uv)
    for i, s in enumerate(shapes):
        s["scale"] = s["rel"] * scale
        s["offset"] = np.array(at[i], float)
        out[s["faces"]] = (s["tris"] * s["scale"] + s["offset"]) / size
    return out, cluster, shapes, density


class Baker:
    """Resamples source maps into the atlas; every map shares one pixel mapping."""

    def __init__(self, uv_atlas, cluster, shapes, material, sizes, size):
        self.size, self.shapes, self.sizes = size, shapes, sizes
        self.label = np.full((size, size), -1, np.int32)
        for c in range(len(shapes)):
            covered = coverage(uv_atlas[cluster == c] * size, size, size) > 0
            self.label[dilate(covered, 1) & (self.label < 0)] = c
        valid = self.label >= 0
        self.fill = nearest_source(valid, size)
        self.used = float(valid.mean())
        yy, xx = np.mgrid[0:size, 0:size]
        self.distance = np.hypot(yy - self.fill[0], xx - self.fill[1])
        self.nearest = self.label[self.fill]
        # Source pixels outside any island hold darkened bleed, so sample only what the islands cover.
        self.source_fill = {}
        for m, (w, h) in sizes.items():
            tris = [(s["tris"] + s["origin"]) for s in shapes if s["material"] == m]
            if tris:
                self.source_fill[m] = nearest_source(coverage(np.concatenate(tris), w, h) > 0, 16)

    def bake(self, images, default, kind):
        """images: slot -> (h, w, 4) array or None. default: slot -> rgba used where there is no map."""
        out = np.zeros((self.size, self.size, 4), np.float32)
        clean = {}
        for c, s in enumerate(self.shapes):
            m = s["material"]
            ys, xs = np.nonzero(self.label == c)
            if images.get(m) is None:
                out[ys, xs] = default[m]
                continue
            if m not in clean:
                src = images[m]
                w, h = self.sizes[m]
                if src.shape[:2] != (h, w):
                    raise SystemExit("Maps of one material must share a size")
                src = src[self.source_fill[m]]
                if kind == "color":
                    src = src.copy()
                    src[..., :3] = _to_linear(src[..., :3])
                clean[m] = src
            src = clean[m]
            h, w = src.shape[:2]
            n = max(1, int(np.ceil(1.0 / s["scale"])))
            acc = np.zeros((len(ys), 4), np.float64)
            for a in range(n):
                for b in range(n):
                    px = (xs + (a + 0.5) / n - s["offset"][0]) / s["scale"] + s["origin"][0] - 0.5
                    py = (ys + (b + 0.5) / n - s["offset"][1]) / s["scale"] + s["origin"][1] - 0.5
                    x0, y0 = np.floor(px).astype(int), np.floor(py).astype(int)
                    fx, fy = (px - x0)[:, None], (py - y0)[:, None]
                    xa, xb = np.clip(x0, 0, w - 1), np.clip(x0 + 1, 0, w - 1)
                    ya, yb = np.clip(y0, 0, h - 1), np.clip(y0 + 1, 0, h - 1)
                    acc += ((src[ya, xa] * (1 - fx) + src[ya, xb] * fx) * (1 - fy)
                            + (src[yb, xa] * (1 - fx) + src[yb, xb] * fx) * fy)
            out[ys, xs] = acc / (n * n)
        if kind == "normal":
            v = out[..., :3] * 2 - 1
            length = np.linalg.norm(v, axis=2, keepdims=True)
            out[..., :3] = np.where(length > 1e-4, v / np.maximum(length, 1e-4), (0, 0, 1)) * 0.5 + 0.5
        elif kind == "color":
            out[..., :3] = _to_srgb(out[..., :3])
        return out[self.fill]

    def foreign_fraction(self, uv, cluster):
        """Share of drawn texels that read colour belonging to another island (seams cut by a LOD)."""
        wrong = total = 0
        for c in range(len(self.shapes)):
            f = cluster == c
            if f.any():
                covered = coverage(uv[f] * self.size, self.size, self.size) > 0
                total += int(covered.sum())
                wrong += int((covered & (self.nearest != c)).sum())
        return wrong / max(1, total)
