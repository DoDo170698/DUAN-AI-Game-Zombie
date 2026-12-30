"""Painting in atlas space with the baked position, normal, occlusion of every texel: noise without seams, weaves, wear, normals.

A Sheet keeps flat arrays of the covered texels only; `full` and `flat` go to and from pictures (row 0 = bottom, as Blender bakes)."""
import functools

import cv2
import numpy as np
from scipy import ndimage


def peak():
    """Most memory this process has held so far, in MB: in use, reserved (nothing where the system is not Windows)."""
    try:
        import ctypes
        from ctypes import wintypes as t

        class Counters(ctypes.Structure):
            _fields_ = [("cb", t.DWORD), ("faults", t.DWORD)] + [(n, ctypes.c_size_t) for n in ("peak", "now", "a", "b", "c", "d", "page", "peak_page")]
        c = Counters()
        c.cb = ctypes.sizeof(c)
        k = ctypes.WinDLL("kernel32")
        k.GetCurrentProcess.restype = t.HANDLE
        k.K32GetProcessMemoryInfo.argtypes = [t.HANDLE, ctypes.POINTER(Counters), t.DWORD]
        k.K32GetProcessMemoryInfo(k.GetCurrentProcess(), ctypes.byref(c), c.cb)
        return f"{c.peak // 2 ** 20} ({c.peak_page // 2 ** 20} reserved)"
    except (AttributeError, OSError, ImportError):
        return "?"


def srgb(r, g, b):
    """0..255 display colour -> linear."""
    c = np.array([r, g, b], np.float32) / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4).astype(np.float32)


def to_linear(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4).astype(np.float32)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055).astype(np.float32)


def step(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, k):
    if np.ndim(k) == 1 and (np.ndim(a) == 2 or np.ndim(b) == 2 or np.shape(a)[-1:] == (3,) or np.shape(b)[-1:] == (3,)):
        k = k[:, None]
    return a * (1 - k) + b * k


def lum(c):
    return c @ np.array([.2126, .7152, .0722], np.float32)


_PRIMES = (np.uint32(374761393), np.uint32(668265263), np.uint32(2147483647 & 0x7FFFFFFF))


def _hash(ix, iy, iz, seed):
    with np.errstate(over="ignore"):
        h = ix.astype(np.uint32) * np.uint32(374761393) + iy.astype(np.uint32) * np.uint32(668265263) + iz.astype(np.uint32) * np.uint32(2246822519) + np.uint32(seed) * np.uint32(3266489917)
        h = (h ^ (h >> np.uint32(13))) * np.uint32(1274126177)
        h = h ^ (h >> np.uint32(16))
    return (h & np.uint32(0xFFFFFF)).astype(np.float32) / np.float32(0xFFFFFF)


def value3(p, seed=0):
    """Smooth value noise in 0..1; p in cells."""
    i = np.floor(p).astype(np.int32)
    f = (p - i).astype(np.float32)
    f = f * f * f * (f * (f * 6 - 15) + 10)
    x, y, z = i[:, 0], i[:, 1], i[:, 2]
    out = 0
    for dz in (0, 1):
        wz = f[:, 2] if dz else 1 - f[:, 2]
        for dy in (0, 1):
            wy = f[:, 1] if dy else 1 - f[:, 1]
            for dx in (0, 1):
                wx = f[:, 0] if dx else 1 - f[:, 0]
                out = out + _hash(x + dx, y + dy, z + dz, seed) * wx * wy * wz
    return out


def pieces(f, size=300000):
    """Run a function of many points in parts, so that its scratch arrays stay small."""
    @functools.wraps(f)
    def g(p, *a, **k):
        if len(p) <= size:
            return f(p, *a, **k).astype(np.float32)
        return np.concatenate([f(p[i:i + size], *a, **k).astype(np.float32) for i in range(0, len(p), size)])
    return g


@pieces
def fbm(p, per_metre, octaves=4, seed=0, gain=.5):
    """0..1 with mean near .5; per_metre: cells of the first octave in one metre (scalar or per axis)."""
    q = p * np.asarray(per_metre, np.float32)
    out, amp, total = 0, 1.0, 0
    for k in range(octaves):
        out = out + value3(q * 2 ** k + 17.3 * k, seed + k * 7) * amp
        total += amp
        amp *= gain
    return out / total


@pieces
def ridges(p, per_metre, octaves=3, seed=0):
    """0..1, bright thin lines: creases, cracks."""
    q = p * np.asarray(per_metre, np.float32)
    out, amp, total = 0, 1.0, 0
    for k in range(octaves):
        out = out + (1 - np.abs(value3(q * 2 ** k + 9.1 * k, seed + k * 5) * 2 - 1)) ** 2 * amp
        total += amp
        amp *= .5
    return out / total


@pieces
def drops(p, per_metre, seed, size=(.12, .42), share=.5):
    """Round spots of random size: 0 outside, up to 1 inside. For splashes and holes."""
    q = p * np.float32(per_metre)
    i = np.floor(q).astype(np.int32)
    best = np.full(len(p), 9.0, np.float32)
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                x, y, z = i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz
                c = np.stack([x + _hash(x, y, z, seed), y + _hash(x, y, z, seed + 1), z + _hash(x, y, z, seed + 2)], 1)
                r = size[0] + (size[1] - size[0]) * _hash(x, y, z, seed + 3) ** 2
                on = _hash(x, y, z, seed + 4) < share
                d = np.linalg.norm(q - c, axis=1) / r
                best = np.where(on, np.minimum(best, d), best)
    return 1 - step(best, .75, 1.0)


class Sheet:
    def __init__(self, cover, **maps):
        self.cover = cover
        self.shape = cover.shape
        self.at = np.flatnonzero(cover)
        for k, v in maps.items():
            setattr(self, k, v.reshape(-1, v.shape[2])[self.at].astype(np.float32) if v.ndim == 3 else v.reshape(-1)[self.at])
        self.near = None

    def __len__(self):
        return len(self.at)

    def full(self, a, fill=True, reach=None):
        """Flat values -> picture; the space between the islands takes the nearest covered texel."""
        a = np.asarray(a, np.float32)
        out = np.zeros((self.shape[0] * self.shape[1],) + a.shape[1:], np.float32)
        out[self.at] = a
        out = out.reshape(self.shape + a.shape[1:])
        if fill:
            if self.near is None:
                self.near = ndimage.distance_transform_edt(~self.cover, return_distances=False, return_indices=True)
            out = out[self.near[0], self.near[1]]
        return out

    def flat(self, picture):
        return picture.reshape((-1,) + picture.shape[2:])[self.at]

    def blur(self, a, sigma):
        """Blur that stays inside the islands."""
        w = cv2.GaussianBlur(self.cover.astype(np.float32), (0, 0), sigma)
        b = cv2.GaussianBlur(self.full(a, fill=False), (0, 0), sigma)
        w = np.maximum(w, 1e-4)
        return self.flat(b / (w if b.ndim == 2 else w[..., None]))

    def slope(self, height, density):
        """Tangent-space slopes (du, dv) of a height in metres."""
        h = self.full(height)
        du = cv2.Sobel(h, cv2.CV_32F, 1, 0, ksize=3) / 8 * density
        dv = cv2.Sobel(h, cv2.CV_32F, 0, 1, ksize=3) / 8 * density
        return np.stack([self.flat(du), self.flat(dv)], 1)


def add_height(normal, slope, strength=1.0):
    """Bend unit tangent normals by the slopes of a height field (whiteout blend)."""
    n = np.stack([-slope[:, 0] * strength, -slope[:, 1] * strength, np.ones(len(slope), np.float32)], 1)
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    out = np.stack([normal[:, 0] + n[:, 0], normal[:, 1] + n[:, 1], np.maximum(normal[:, 2], .05) * n[:, 2]], 1)
    return out / np.linalg.norm(out, axis=1, keepdims=True)


def curvature(sheet, normal, sigma=2.0):
    """> 0 on ridges, < 0 in creases, from the tangent normals. Roughly -1..1."""
    nx, ny = sheet.full(normal[:, 0]), sheet.full(normal[:, 1])
    nx, ny = cv2.GaussianBlur(nx, (0, 0), sigma), cv2.GaussianBlur(ny, (0, 0), sigma)
    c = cv2.Sobel(nx, cv2.CV_32F, 1, 0, ksize=3) / 8 + cv2.Sobel(ny, cv2.CV_32F, 0, 1, ksize=3) / 8
    return np.clip(sheet.flat(c) * sigma * 6, -1, 1)


# ---- weaves: heights in 0..1 from metres across (u) and along (v)

def plain_weave(u, v, pitch):
    a, b = np.sin(np.pi * u / pitch), np.sin(np.pi * v / pitch)
    return .5 + .5 * np.where((np.floor(u / pitch) + np.floor(v / pitch)) % 2 < 1, np.abs(a) ** .7, np.abs(b) ** .7) - .25


def twill(u, v, pitch):
    return .5 + .5 * np.sin(2 * np.pi * (u + v) / pitch / np.sqrt(2))


def webbing(u, v, pitch=.0042):
    """Belt webbing: fine ribs across, a rib along both edges."""
    rib = .5 + .5 * np.cos(2 * np.pi * v / pitch + np.pi * (np.floor(u / (pitch * 1.6)) % 2))
    return rib


def write(path, rgb, alpha=None):
    a = np.clip(np.round(rgb * 255), 0, 255).astype(np.uint8)[::-1]
    if a.ndim == 3:
        a = a[..., ::-1]
        if alpha is not None:
            a = np.dstack([a, np.clip(np.round(alpha * 255), 0, 255).astype(np.uint8)[::-1]])
    ok, data = cv2.imencode(".png", a, [cv2.IMWRITE_PNG_COMPRESSION, 7])
    data.tofile(path)


def shrink(a, size):
    return cv2.resize(a, (size, size), interpolation=cv2.INTER_AREA) if a.shape[0] != size else a


def save_set(stem, sheet, colour, normal, metal, occlusion, smooth, size, extra=None, alpha=None, small=None):
    """T_*_BC (sRGB), _N, _MOS (metallic, occlusion, extra, smoothness)."""
    bc = to_srgb(shrink(sheet.full(colour), size))
    write(stem + "_BC.png", bc, None if alpha is None else shrink(alpha, size))
    n = shrink(sheet.full(normal), size)
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6)
    write(stem + "_N.png", n * .5 + .5)
    small = small or size
    m = np.dstack([shrink(sheet.full(np.broadcast_to(x, (len(sheet),)).astype(np.float32)), small) for x in (metal, occlusion, 0 if extra is None else extra)])
    write(stem + "_MOS.png", m, shrink(sheet.full(np.broadcast_to(smooth, (len(sheet),)).astype(np.float32)), small))
