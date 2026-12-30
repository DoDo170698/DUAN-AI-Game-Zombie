"""Keeps a lighter copy of the Sketchfab packages behind the HQ props, because those need a login and cannot be fetched again by a script.

    python -X utf8 -I tools/blender/hq_originals.py <folder> [slug ...]

Reads .tmp/asset-staging/downloads/sketchfab/<slug>/gltf and writes <folder>/<slug>/gltf (normally SourceArt/sketchfab): the same nodes, material numbers and
pictures as the package, without the parts, animations and pictures hq_table.py has no use for and with pictures of at most 2048 pixels. hq_build.py gives
the same props from either. A package without a row in the table (the bags of the survivors) keeps all its geometry and the names of its pictures. The SHA-256 of the untouched package stays in the notes of the manifest entry.
"""
import json
import os
import re
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image

import hq_cards
import hq_table
from _gltf import KINDS, WIDTH, Gltf
from hq_mesh import DOWNLOADS

CODE = {np.dtype(v): k for k, v in KINDS.items()}
KEEP = ("POSITION", "NORMAL", "TEXCOORD_0", "COLOR_0")


def wanted(slug):
    """Rules of every row that takes something from the package, and materials it lends as a skin."""
    rules, skins = [], set()
    for row in hq_table.ROWS.values():
        for s in row["sources"]:
            if s.get("src") == "s:" + slug:
                rules.append((s.get("take"), s.get("skip")))
            elif s.get("skin", "").startswith("s:" + slug + "#"):
                skins.add(int(s["skin"].split("#")[1]))
    rules += [(more.get("take"), None) for _, src, more in hq_cards.CARDS.values() if src == "s:" + slug]
    return rules, skins


def references(m):
    """The dictionaries of a material that point to a texture the build reads."""
    p, sg = m.get("pbrMetallicRoughness", {}), m.get("extensions", {}).get("KHR_materials_pbrSpecularGlossiness", {})
    found = [p.get("baseColorTexture"), p.get("metallicRoughnessTexture"), sg.get("diffuseTexture"), m.get("normalTexture"), m.get("occlusionTexture"), m.get("emissiveTexture")]
    return [r for r in found if r]


def slim(slug, out):
    folder = os.path.join(DOWNLOADS, "sketchfab", slug, "gltf")
    x = Gltf(os.path.join(folder, "scene.gltf"), geometry=False)
    g, (rules, skins) = x.g, wanted(slug)
    blob, views, accessors, used, prims = bytearray(), [], [], set(skins), 0

    def store(i):
        a = x.accessor(i); src = g["accessors"][i]
        if src.get("normalized") and src["componentType"] != 5126:
            a = np.asarray(a, np.float32)
        while len(blob) % 4:
            blob.append(0)
        views.append(dict(buffer=0, byteOffset=len(blob), byteLength=a.nbytes)); blob.extend(a.tobytes())
        new = dict(bufferView=len(views) - 1, componentType=CODE[a.dtype], count=len(a), type=src["type"])
        if src["type"] == "VEC3" and a.dtype == np.float32 and len(a):
            new.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        accessors.append(new)
        return len(accessors) - 1

    meshes = []

    def walk(index, path):
        nonlocal prims
        node = g["nodes"][index]; path += "/" + node.get("name", "")
        node.pop("skin", None); node.pop("weights", None)
        if "mesh" in node:
            keep = []
            for p in g["meshes"][node.pop("mesh")]["primitives"]:
                label = path + "|" + (g["materials"][p["material"]].get("name", "-") if "material" in p else "-")
                if p.get("mode", 4) == 4 and any((not t or re.search(t, label)) and not (s and re.search(s, label)) for t, s in rules):
                    new = dict(attributes={k: store(v) for k, v in p["attributes"].items() if k in KEEP})
                    if "indices" in p:
                        new["indices"] = store(p["indices"])
                    if "material" in p:
                        new["material"] = p["material"]; used.add(p["material"])
                    keep.append(new); prims += 1
            if keep:
                node["mesh"] = len(meshes); meshes.append(dict(name=path.rsplit("/", 1)[-1], primitives=keep))
        for c in node.get("children", []):
            walk(c, path)
    for n in g["scenes"][g.get("scene", 0)]["nodes"]:
        walk(n, "")
    if not prims:
        raise SystemExit(slug + ": nothing used")

    place = os.path.join(out, slug, "gltf"); shutil.rmtree(place, ignore_errors=True); os.makedirs(os.path.join(place, "textures"))
    images, textures, back = [], [], {}
    for i, m in enumerate(g["materials"]):
        if i not in used:
            g["materials"][i] = dict(name=m.get("name", "-"))
            continue
        for r in references(m):
            path = x._image(r)
            if not path:
                continue
            if path not in back:
                im = Image.open(path)
                clear = im.mode in ("RGBA", "LA", "P") and im.convert("RGBA").getextrema()[3][0] < 250 and m.get("alphaMode", "OPAQUE") != "OPAQUE"
                im = im.convert("RGBA" if clear else "RGB")
                if max(im.size) > 2048:
                    k = 2048 / max(im.size); im = im.resize((round(im.size[0] * k), round(im.size[1] * k)), Image.LANCZOS)
                stem = "%02d_%s" % (len(images), re.sub(r"[^A-Za-z0-9_.-]+", "_", os.path.splitext(os.path.basename(path))[0])[:60])
                name = "textures/" + stem + (".png" if clear else ".jpg")
                im.save(os.path.join(place, name), **({} if clear else dict(quality=93, subsampling=0)))
                back[path] = len(images); images.append(dict(uri=name)); textures.append(dict(source=len(images) - 1))
            r["index"] = back[path]
    small = dict(asset=dict(version="2.0", generator="hq_originals.py", copyright=g["asset"].get("copyright", ""), extras=g["asset"].get("extras", {})), scene=0, scenes=[g["scenes"][g.get("scene", 0)]], nodes=g["nodes"], meshes=meshes,
                 materials=g["materials"], textures=textures, images=images, accessors=accessors, bufferViews=views, buffers=[dict(uri="scene.bin", byteLength=len(blob))])
    names = sorted({e for m in g["materials"] for e in m.get("extensions", {})})
    if names:
        small["extensionsUsed"] = names
    json.dump({k: v for k, v in small.items() if v or k == "scene"}, open(os.path.join(place, "scene.gltf"), "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))
    open(os.path.join(place, "scene.bin"), "wb").write(blob)
    shutil.copyfile(os.path.join(folder, "license.txt"), os.path.join(place, "license.txt"))

    a, b = Gltf(os.path.join(folder, "scene.gltf")), Gltf(os.path.join(place, "scene.gltf"))             # the copy must give the same triangles
    label = lambda q, p: p.path + "|" + (q.material(p.material)["name"] if p.material >= 0 else "-")
    mine = [p for p in a.parts if any((not t or re.search(t, label(a, p))) and not (s and re.search(s, label(a, p))) for t, s in rules)]
    same = len(mine) == len(b.parts) and all(p.path == q.path and p.material == q.material and np.array_equal(p.f, q.f) and np.allclose(p.v, q.v, atol=1e-6) and np.allclose(p.uv, q.uv, atol=1e-5) for p, q in zip(mine, b.parts))
    size = sum(os.path.getsize(os.path.join(d, f)) for d, _, fs in os.walk(place) for f in fs)
    print("%-24s %4d phần, %2d ảnh, %6.1f MB  %s" % (slug, len(b.parts), len(images), size / 1e6, "khớp" if same else "LỆCH"), flush=True)
    return same


def shrink(slug, out):
    """A package another tool reads by the names of its pictures: the geometry as it came, pictures under the same name, at most 2048 pixels, JPEG when nothing is clear."""
    folder, place = os.path.join(DOWNLOADS, "sketchfab", slug, "gltf"), os.path.join(out, slug, "gltf")
    shutil.rmtree(place, ignore_errors=True); os.makedirs(os.path.join(place, "textures"))
    g = json.load(open(os.path.join(folder, "scene.gltf"), encoding="utf-8")); done = {}
    for im in g.get("images", []):
        uri = im["uri"]
        if uri not in done:
            Image.MAX_IMAGE_PIXELS = None
            p = Image.open(os.path.join(folder, uri)); p.draft("RGB", (2048, 2048))
            clear = p.mode in ("RGBA", "LA", "P") and p.convert("RGBA").getextrema()[3][0] < 250
            p = p.convert("RGBA" if clear else "RGB")
            if max(p.size) > 2048:
                k = 2048 / max(p.size); p = p.resize((round(p.size[0] * k), round(p.size[1] * k)), Image.LANCZOS, reducing_gap=2.0)
            done[uri] = os.path.splitext(uri)[0] + (".png" if clear else ".jpeg")
            p.save(os.path.join(place, done[uri]), **({} if clear else dict(quality=93, subsampling=0)))
        im["uri"] = done[uri]; im.pop("mimeType", None)
    json.dump(g, open(os.path.join(place, "scene.gltf"), "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))
    for f in ("scene.bin", "license.txt"):
        shutil.copyfile(os.path.join(folder, f), os.path.join(place, f))
    size = sum(os.path.getsize(os.path.join(d, f)) for d, _, fs in os.walk(place) for f in fs)
    print("%-24s nguyên lưới, %2d ảnh, %6.1f MB" % (slug, len(done), size / 1e6), flush=True)
    return True


def main():
    out, slugs = sys.argv[1], sys.argv[2:] or sorted({k[2:] for k in [s.get("src", "") for r in hq_table.ROWS.values() for s in r["sources"]] + list(hq_cards.SOURCES.values()) if k.startswith("s:")})
    if not all([slim(s, out) if any(wanted(s)) else shrink(s, out) for s in slugs]):
        raise SystemExit(1)


if __name__ == "__main__":
    main()
