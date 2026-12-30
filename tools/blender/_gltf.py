"""Small glTF 2.0 reader (numpy only): geometry in Blender axes (Z up, front -Y, metres) and what the materials say.

Reads .gltf with side files, and .glb (its pictures are written next to the caller's cache). No Blender import, so the texture
script uses it too. Draco and sparse accessors are not supported.
"""
import base64
import json
import os
import struct
import urllib.parse

import numpy as np

KINDS = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDTH = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Part:
    """One primitive of one node, in world space."""
    __slots__ = ("node", "index", "path", "material", "v", "n", "uv", "f", "colour")

    @property
    def lo(self): return self.v.min(0)

    @property
    def hi(self): return self.v.max(0)


def _matrix(node):
    if "matrix" in node:
        return np.array(node["matrix"], float).reshape(4, 4).T
    m = np.eye(4)
    x, y, z, w = node.get("rotation", (0, 0, 0, 1))
    m[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                 [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
    m[:3, :3] = m[:3, :3] @ np.diag(node.get("scale", (1, 1, 1)))
    m[:3, 3] = node.get("translation", (0, 0, 0))
    return m


class Gltf:
    def __init__(self, path, cache=None, geometry=True):
        self.folder, self.cache, self.name = os.path.dirname(path), cache, os.path.splitext(os.path.basename(path))[0]
        self.buffers = {}
        self.parts = []
        raw = open(path, "rb").read()
        if raw[:4] == b"glTF":
            at = 12
            while at < len(raw):
                size, kind = struct.unpack("<II", raw[at:at + 8])
                body = raw[at + 8:at + 8 + size]
                at += 8 + size
                if kind == 0x4E4F534A:
                    self.g = json.loads(body)
                elif kind == 0x004E4942:
                    self.buffers[0] = np.frombuffer(body, np.uint8)
        else:
            self.g = json.loads(raw)
        scene = self.g["scenes"][self.g.get("scene", 0)]
        for n in scene["nodes"] if geometry else ():
            self._walk(n, np.eye(4), "")

    def _file(self, uri):
        if uri.startswith("data:"):
            return base64.b64decode(uri.split(",", 1)[1])
        p = os.path.normpath(os.path.join(self.folder, urllib.parse.unquote(uri)))
        if not p.startswith(os.path.normpath(self.folder)):
            raise ValueError("path outside the package: " + uri)
        return open(p, "rb").read()

    def accessor(self, i):
        a = self.g["accessors"][i]
        if "sparse" in a:
            raise ValueError("sparse accessor")
        kind, width = np.dtype(KINDS[a["componentType"]]), WIDTH[a["type"]]
        if "bufferView" not in a:
            return np.zeros((a["count"], width), np.float32)
        view = self.g["bufferViews"][a["bufferView"]]
        b = view["buffer"]
        if b not in self.buffers:
            self.buffers[b] = np.frombuffer(self._file(self.g["buffers"][b]["uri"]), np.uint8)
        start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
        stride = view.get("byteStride") or kind.itemsize * width
        raw = self.buffers[b]
        if stride == kind.itemsize * width:
            out = np.frombuffer(raw[start:start + stride * a["count"]].tobytes(), kind).reshape(-1, width)
        else:
            rows = np.lib.stride_tricks.as_strided(raw[start:], (a["count"], kind.itemsize * width), (stride, 1))
            out = np.frombuffer(rows.copy().tobytes(), kind).reshape(-1, width)
        if a.get("normalized"):
            out = np.maximum(out.astype(np.float32) / np.iinfo(kind).max, -1)
        return out

    def _walk(self, index, parent, path):
        node = self.g["nodes"][index]
        m = parent @ _matrix(node)
        name = node.get("name", "")
        path = path + "/" + name
        if "mesh" in node:
            mesh = self.g["meshes"][node["mesh"]]
            for prim in mesh["primitives"]:
                if prim.get("mode", 4) != 4:
                    continue
                at = prim["attributes"]
                p = Part()
                p.node, p.index, p.path, p.material = name, index, path, prim.get("material", -1)
                v = self.accessor(at["POSITION"]).astype(np.float64)
                v = v @ m[:3, :3].T + m[:3, 3]
                f = self.accessor(prim["indices"]).astype(np.int64).reshape(-1, 3) if "indices" in prim else np.arange(len(v)).reshape(-1, 3)
                if "NORMAL" in at:
                    n = self.accessor(at["NORMAL"]).astype(np.float64) @ np.linalg.inv(m[:3, :3])
                    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
                else:
                    n = None
                if np.linalg.det(m[:3, :3]) < 0:
                    f = f[:, ::-1]
                uv = self.accessor(at["TEXCOORD_0"]).astype(np.float64) if "TEXCOORD_0" in at else np.zeros((len(v), 2))
                p.colour = self.accessor(at["COLOR_0"]).astype(np.float32) if "COLOR_0" in at else None
                p.v = np.stack([v[:, 0], -v[:, 2], v[:, 1]], 1)
                p.n = np.stack([n[:, 0], -n[:, 2], n[:, 1]], 1) if n is not None else None
                p.uv = np.stack([uv[:, 0], 1 - uv[:, 1]], 1)      # v up, as in Blender and Unity
                p.f = f.copy()
                self.parts.append(p)
        for c in node.get("children", []):
            self._walk(c, m, path)

    # --- materials
    def _image(self, ref):
        if not ref:
            return None
        t = self.g["textures"][ref["index"]]
        src = t.get("source", t.get("extensions", {}).get("EXT_texture_webp", {}).get("source"))
        if src is None:
            return None
        image = self.g["images"][src]
        if "uri" in image:
            return os.path.normpath(os.path.join(self.folder, urllib.parse.unquote(image["uri"])))
        out = os.path.join(self.cache, "%s_%d%s" % (self.name, src, {"image/png": ".png", "image/webp": ".webp"}.get(image.get("mimeType"), ".jpg")))
        if not os.path.exists(out):
            view = self.g["bufferViews"][image["bufferView"]]
            start = view.get("byteOffset", 0)
            os.makedirs(self.cache, exist_ok=True)
            open(out, "wb").write(self.buffers[view["buffer"]][start:start + view["byteLength"]].tobytes())
        return out

    def material(self, i):
        m = self.g["materials"][i] if i >= 0 else {}
        p, e = m.get("pbrMetallicRoughness", {}), m.get("extensions", {})
        sg = e.get("KHR_materials_pbrSpecularGlossiness")
        return dict(name=m.get("name", "-"), base=self._image(p.get("baseColorTexture") or (sg or {}).get("diffuseTexture")), colour=p.get("baseColorFactor") or (sg or {}).get("diffuseFactor") or [1, 1, 1, 1],
                    mr=self._image(p.get("metallicRoughnessTexture")), metal=p.get("metallicFactor", 0.0 if sg else 1.0), rough=p.get("roughnessFactor", 1.0 - (sg or {}).get("glossinessFactor", 0.0)),
                    normal=self._image(m.get("normalTexture")), normalScale=(m.get("normalTexture") or {}).get("scale", 1.0), occlusion=self._image(m.get("occlusionTexture")),
                    emissive=self._image(m.get("emissiveTexture")), emissiveColour=m.get("emissiveFactor", [0, 0, 0]), alpha=m.get("alphaMode", "OPAQUE"), cutoff=m.get("alphaCutoff", 0.5),
                    both=m.get("doubleSided", False), transmission=e.get("KHR_materials_transmission", {}).get("transmissionFactor", 0.0),
                    transform=(p.get("baseColorTexture") or {}).get("extensions", {}).get("KHR_texture_transform"))
