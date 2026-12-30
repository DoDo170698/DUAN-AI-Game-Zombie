"""A small picture maker in numpy: posed meshes, textures, one shadowed key light, a rim and a fill. No Blender, no GPU.

render(parts, size, eye, aim, tall) with parts = [dict(co, tri, uv, no, bc, n, mos)] in Blender's axes; textures as bytes or floats, row 0 = top."""
import cv2
import numpy as np


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)


def raster(xy, z, tri, w, h, keep=None):
    """Depth test for all triangles, by classes of size. Returns triangle number (-1: none) and barycentrics per pixel. Larger z wins."""
    zb = np.full(w * h, -np.inf)
    ids = np.full(w * h, -1, np.int64)
    bar = np.zeros((w * h, 3), np.float32)
    p, d = xy[tri], z[tri]
    lo, hi = np.floor(p.min(1)).astype(int), np.ceil(p.max(1)).astype(int)
    area = (p[:, 1, 0] - p[:, 0, 0]) * (p[:, 2, 1] - p[:, 0, 1]) - (p[:, 1, 1] - p[:, 0, 1]) * (p[:, 2, 0] - p[:, 0, 0])
    ok = (np.abs(area) > 1e-9) & (hi[:, 0] >= 0) & (hi[:, 1] >= 0) & (lo[:, 0] < w) & (lo[:, 1] < h)
    if keep is not None:
        ok &= keep
    lo = np.maximum(lo, 0)
    hi = np.minimum(hi, [w - 1, h - 1])
    side = np.maximum(hi - lo + 1, 1).max(1)
    order = np.flatnonzero(ok)
    cls = np.ceil(np.log2(np.maximum(side[order], 1))).astype(int)
    for c in np.unique(cls):
        s = 2 ** c
        some = order[cls == c]
        step = max(1, int(1e6 / (s * s)))
        gx, gy = np.meshgrid(np.arange(s), np.arange(s))
        gx, gy = gx.ravel(), gy.ravel()
        for k in range(0, len(some), step):
            t = some[k:k + step]
            x, y = lo[t, 0][:, None] + gx, lo[t, 1][:, None] + gy
            a, b, q = p[t, 0], p[t, 1], p[t, 2]
            A = area[t][:, None]
            X, Y = x + .5, y + .5
            w0 = ((b[:, 0, None] - X) * (q[:, 1, None] - Y) - (b[:, 1, None] - Y) * (q[:, 0, None] - X)) / A
            w1 = ((q[:, 0, None] - X) * (a[:, 1, None] - Y) - (q[:, 1, None] - Y) * (a[:, 0, None] - X)) / A
            w2 = 1 - w0 - w1
            inside = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6) & (x < w) & (y < h)
            r, col = np.nonzero(inside)
            if not len(r):
                continue
            pix = y[r, col] * w + x[r, col]
            ww = np.stack([w0[r, col], w1[r, col], w2[r, col]], 1)
            dd = (ww * d[t[r]]).sum(1)
            o = np.argsort(dd, kind="stable")
            pix, dd, ww, tt = pix[o], dd[o], ww[o], t[r][o]
            near = dd > zb[pix]
            pix, dd, ww, tt = pix[near], dd[near], ww[near], tt[near]
            zb[pix], ids[pix], bar[pix] = dd, tt, ww
    return ids, bar, zb


def fetch(tex, uv):
    """Bilinear, wrapping."""
    h, w = tex.shape[:2]
    x, y = uv[:, 0] * w - .5, (1 - uv[:, 1]) * h - .5
    x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = (x - x0)[:, None], (y - y0)[:, None]
    g = lambda a, b: tex[b % h, a % w].astype(np.float32) * ((1 / 255) if tex.dtype == np.uint8 else 1)
    return (g(x0, y0) * (1 - fx) + g(x0 + 1, y0) * fx) * (1 - fy) + (g(x0, y0 + 1) * (1 - fx) + g(x0 + 1, y0 + 1) * fx) * fy


def load(stem, small=None):
    """The three pictures of a material in bytes, red first."""
    out = {}
    for k in ("BC", "N", "MOS"):
        im = cv2.imdecode(np.fromfile(f"{stem}_{k}.png", np.uint8), cv2.IMREAD_UNCHANGED)
        if small and im.shape[0] > small:
            im = cv2.resize(im, (small, small), interpolation=cv2.INTER_AREA)
        out[k] = im[..., [2, 1, 0, 3][:im.shape[2]]]
    return dict(bc=out["BC"], n=out["N"], mos=out["MOS"])


def tangents(co, tri, uv):
    p, u = co[tri], uv
    e1, e2 = p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]
    d1, d2 = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]
    det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]
    r = 1 / np.where(np.abs(det) < 1e-14, 1e-14, det)
    return unit((e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) * r[:, None]), unit((e2 * d1[:, 0:1] - e1 * d2[:, 0:1]) * r[:, None])


def render(parts, size, eye, aim, tall, light="street", ss=2, floor=0.0, back=(.030, .036, .050), shadow=2600, exposure=1.0, clay=False):
    w, h = size[0] * ss, size[1] * ss
    eye, aim = np.array(eye, float), np.array(aim, float)
    f = unit(aim - eye)
    r = unit(np.cross(f, [0, 0, 1]))
    u = np.cross(r, f)
    dist = np.linalg.norm(aim - eye)
    focal = h / tall * dist
    if floor is not None:
        c = np.array([[-14, -14, floor], [14, -14, floor], [14, 14, floor], [-14, 14, floor]], float)
        parts = parts + [dict(co=c, tri=np.array([[0, 1, 2], [0, 2, 3]]), uv=np.zeros((2, 3, 2)), no=np.tile([0, 0, 1.], (2, 3, 1)), flat=((.10, .10, .11), .55))]
    base, tris, owner = 0, [], []
    for i, m in enumerate(parts):
        tris.append(m["tri"] + base)
        owner.append(np.full(len(m["tri"]), i))
        base += len(m["co"])
    co = np.vstack([m["co"] for m in parts])
    tri, owner = np.vstack(tris), np.concatenate(owner)
    uv = np.concatenate([m["uv"] for m in parts])
    no = np.concatenate([m["no"] for m in parts])
    tan = np.concatenate([np.stack(tangents(m["co"], m["tri"], m["uv"]), 1) for m in parts])
    v = co - eye
    z = np.maximum(v @ f, .05)
    xy = np.stack([w / 2 + v @ r / z * focal, h / 2 - v @ u / z * focal], 1)
    near = (v @ f)[tri].min(1) > .06

    def alpha_of(ids, bar, some):
        """Cut-out texels are holes."""
        hole = np.zeros(len(some), bool)
        for i, m in enumerate(parts):
            if m.get("bc") is not None and m["bc"].shape[2] == 4:
                k = owner[ids[some]] == i
                if k.any():
                    q = (uv[ids[some[k]]] * bar[some[k]][..., None]).sum(1)
                    hole[np.flatnonzero(k)] = fetch(m["bc"][..., 3:], q)[:, 0] < .4
        return hole

    def visible(xy, depth, w, h, keep):
        ids, bar, zb = raster(xy, depth, tri, w, h, keep)
        for _ in range(3):
            some = np.flatnonzero(ids >= 0)
            hole = alpha_of(ids, bar, some)
            if not hole.any():
                break
            bad = np.zeros(len(tri), bool)
            bad[np.unique(ids[some[hole]])] = True       # draw once more without the triangles that had holes there
            i2, b2, z2 = raster(xy, depth, tri, w, h, keep & ~bad)
            px = some[hole]
            ids[px], bar[px], zb[px] = i2[px], b2[px], z2[px]
        return ids, bar, zb

    ids, bar, _ = visible(xy, 1 / z, w, h, near)
    hit = np.flatnonzero(ids >= 0)
    t, b = ids[hit], bar[hit][..., None].astype(float)
    # 1/z interpolation for the perspective
    iz = (1 / z)[tri[t]][..., None]
    b = b * iz
    b = b / b.sum(1, keepdims=True)
    P = (co[tri[t]] * b).sum(1)
    N = unit((no[t] * b).sum(1))
    UV = (uv[t] * b).sum(1)
    V = unit(eye - P)
    flip = (N * V).sum(1) < -.15
    col, rough, metal, ao = np.full((len(hit), 3), .5), np.full(len(hit), .6), np.zeros(len(hit)), np.ones(len(hit))
    for i, m in enumerate(parts):
        k = np.flatnonzero(owner[t] == i)
        if not len(k):
            continue
        if "flat" in m:
            col[k], rough[k] = m["flat"][0], m["flat"][1]
            continue
        c = fetch(m["bc"][..., :3], UV[k])
        col[k] = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
        s = fetch(m["mos"], UV[k])
        metal[k], ao[k], rough[k] = s[:, 0], s[:, 1], 1 - s[:, 3]
        q = fetch(m["n"], UV[k])[:, :3] * 2 - 1
        T, B = tan[t[k], 0], tan[t[k], 1]
        T = unit(T - N[k] * (T * N[k]).sum(1, keepdims=True))
        side = np.sign((np.cross(N[k], T) * B).sum(1, keepdims=True))
        B = np.cross(N[k], T) * side
        N[k] = unit(T * q[:, :1] + B * q[:, 1:2] + N[k] * np.maximum(q[:, 2:3], .05))
    if clay:
        body = owner[t] < len(parts) - (floor is not None)
        col[body], rough[body], metal[body] = .42, .62, 0
    N = np.where(flip[:, None], -N, N)
    mid = np.array([aim[0], aim[1], .9])
    if light == "street":
        keys = [(np.array([-.62, -.62, .82]), np.array([1.0, .80, .58]) * 3.1, True), (np.array([.75, .35, .55]), np.array([.55, .72, 1.0]) * 1.5, False), (np.array([.4, -.9, .25]), np.array([.8, .9, 1.0]) * .35, False)]
        sky, ground = np.array([.16, .20, .28]), np.array([.07, .06, .055])
    else:
        keys = [(np.array([-.55, -.75, .75]), np.array([1.0, .96, .90]) * 2.9, True), (np.array([.8, .3, .5]), np.array([.85, .92, 1.0]) * 1.1, False), (np.array([.6, -.8, .1]), np.array([.9, .95, 1.0]) * .55, False)]
        sky, ground = np.array([.34, .36, .40]), np.array([.17, .16, .15])
    out = np.zeros((len(hit), 3))
    nv = np.clip((N * V).sum(1), .02, 1)
    f0 = .04 * (1 - metal)[:, None] + col * metal[:, None]
    dif = col * (1 - metal)[:, None] / np.pi
    a2 = np.maximum(rough, .08) ** 4
    # light directions are given for a lens on the -y side; turn them with the lens
    yaw = np.arctan2(-f[0], f[1])
    R = np.array([[np.cos(yaw), -np.sin(yaw), 0], [np.sin(yaw), np.cos(yaw), 0], [0, 0, 1]])
    for d, power, shaded in keys:
        L = unit(R @ d)
        nl = np.clip((N @ L), 0, 1)
        H = unit(V + L)
        nh, vh = np.clip((N * H).sum(1), 0, 1), np.clip((V * H).sum(1), 0, 1)
        D = a2 / (np.pi * ((nh * nh) * (a2 - 1) + 1) ** 2)
        k = (np.maximum(rough, .08) ** 2) / 2
        G = 1 / ((nl * (1 - k) + k) * (nv * (1 - k) + k) * 4)
        F = f0 + (1 - f0) * ((1 - vh) ** 5)[:, None]
        lit = (dif + (D * G)[:, None] * F) * nl[:, None] * power
        if shaded and shadow:
            sx = unit(np.cross(L, [0, 0, 1]))
            sy = np.cross(sx, L)
            q = co - mid
            on = np.abs(co[tri]).max((1, 2)) < 12
            lo, hi = (np.array([(q[np.unique(tri[on])] @ a).min() for a in (sx, sy)]), np.array([(q[np.unique(tri[on])] @ a).max() for a in (sx, sy)]))
            scale = (shadow - 4) / (hi - lo).max()
            sxy = np.stack([(q @ sx - lo[0]) * scale + 2, (q @ sy - lo[1]) * scale + 2], 1)
            _, _, zb = visible(sxy, q @ L, shadow, shadow, on)
            zb = zb.reshape(shadow, shadow)
            pq = P + unit((no[t] * b).sum(1)) * .004 - mid
            px, py, pd = (pq @ sx - lo[0]) * scale + 2, (pq @ sy - lo[1]) * scale + 2, pq @ L
            seen = np.zeros(len(P))
            taps = [(i, j) for i in (-2, 0, 2) for j in (-2, 0, 2)]
            for i, j in taps:
                X, Y = np.clip((px + i).astype(int), 0, shadow - 1), np.clip((py + j).astype(int), 0, shadow - 1)
                seen += pd > zb[Y, X] - .006
            inside = (px > 0) & (py > 0) & (px < shadow) & (py < shadow)
            lit = lit * np.where(inside, seen / len(taps), 1)[:, None]
        out += lit
    amb = ground + (sky - ground) * (N[:, 2:3] * .5 + .5)
    out += amb * (col * (1 - metal)[:, None] + f0 * .35) * ao[:, None]
    im = np.tile(np.array(back) * 1.0, (w * h, 1))
    far = np.clip((np.linalg.norm(P - eye, axis=1) - dist - 1.5) / 7, 0, 1)[:, None] if floor is not None else 0
    im[hit] = out * (1 - far) + np.array(back) * far
    im = im.reshape(h, w, 3) * exposure
    im = np.clip((im * (2.51 * im + .03)) / (im * (2.43 * im + .59) + .14), 0, 1)
    im = np.where(im <= .0031308, im * 12.92, 1.055 * im ** (1 / 2.4) - .055)
    return cv2.resize(im, size, interpolation=cv2.INTER_AREA)


def save(path, im):
    cv2.imencode(os_ext(path), np.clip(im[..., ::-1] * 255 + .5, 0, 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 92])[1].tofile(path)


def os_ext(path):
    return "." + path.rsplit(".", 1)[1]
