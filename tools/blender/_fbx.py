"""Binary FBX 7.4 for static meshes, without Blender: write() makes the same tree as Blender's exporter with the settings of _props.export
(metres as FBX units, axes baked in), read() gives any binary FBX back as nested lists, for checks.

Why: exporting a few hundred small meshes through Blender needs a free place in the machine's queue for every page; this takes a second.
"""
import struct
import zlib

import numpy as np

MAGIC = b"Kaydara FBX Binary  \x00\x1a\x00"
FOOT = b"\xfa\xbc\xab\x09\xd0\xc8\xd4\x66\xb1\x76\xfb\x83\x1c\xf7\x26\x7e"
TAIL = b"\xf8\x5a\x8c\x6a\xde\xf5\xd9\x7e\xec\xe9\x0c\xe3\x75\x8f\x29\x0b"
KINDS = {"f": np.float32, "d": np.float64, "i": np.int32, "l": np.int64, "b": np.bool_, "c": np.bool_}


def read(path):
    raw = open(path, "rb").read()
    version = struct.unpack("<I", raw[23:27])[0]
    wide = version >= 7500
    head, size = ("<QQQB", 25) if wide else ("<IIIB", 13)

    def prop(at):
        t = chr(raw[at]); at += 1
        if t in "SR":
            n = struct.unpack("<I", raw[at:at + 4])[0]
            return (raw[at + 4:at + 4 + n] if t == "R" else raw[at + 4:at + 4 + n].decode("utf-8", "replace")), at + 4 + n
        if t in KINDS:
            n, packed, length = struct.unpack("<III", raw[at:at + 12])
            body = raw[at + 12:at + 12 + length]
            return np.frombuffer(zlib.decompress(body) if packed else body, KINDS[t], n), at + 12 + length
        f = {"Y": "<h", "C": "<B", "I": "<i", "F": "<f", "D": "<d", "L": "<q"}[t]
        return struct.unpack(f, raw[at:at + struct.calcsize(f)])[0], at + struct.calcsize(f)

    def node(at):
        end, count, _, n = struct.unpack(head, raw[at:at + size])
        if not end:
            return None, at + size
        name = raw[at + size:at + size + n].decode(); at += size + n
        props = []
        for _ in range(count):
            p, at = prop(at); props.append(p)
        kids = []
        while at < end:
            k, at = node(at)
            if k is None:
                break
            kids.append(k)
        return (name, props, kids), end

    at, out = 27, []
    while True:
        k, at = node(at)
        if k is None:
            return out
        out.append(k)


# --- writing

class I64(int):
    pass


def _prop(p):
    if isinstance(p, bool): return b"C" + struct.pack("<B", p)
    if isinstance(p, I64): return b"L" + struct.pack("<q", p)
    if isinstance(p, int): return b"I" + struct.pack("<i", p)
    if isinstance(p, float): return b"D" + struct.pack("<d", p)
    if isinstance(p, str): p = p.encode("utf-8"); return b"S" + struct.pack("<I", len(p)) + p
    if isinstance(p, bytes): return b"R" + struct.pack("<I", len(p)) + p
    code = {"float64": b"d", "float32": b"f", "int32": b"i", "int64": b"l", "bool": b"b"}[p.dtype.name]
    body = p.tobytes()
    if len(body) > 128:
        z = zlib.compress(body, 6)
        return code + struct.pack("<III", p.size, 1, len(z)) + z
    return code + struct.pack("<III", p.size, 0, len(body)) + body


def _node(n, at):
    name, props, kids = n[0], n[1], n[2] if len(n) > 2 else []
    body = b"".join(_prop(p) for p in props)
    name = name.encode()
    out = [name, body]
    here = at + 13 + len(name) + len(body)
    for k in kids:
        b = _node(k, here); out.append(b); here += len(b)
    if kids or not props:
        out.append(b"\0" * 13); here += 13
    return struct.pack("<IIIB", here, len(props), len(body), len(name)) + b"".join(out)


def P(name, kind, label, flags, *values): return ("P", [name, kind, label, flags, *values])


def V(name, *props): return (name, list(props))


# Defaults of every property, as Blender writes them.
_v3 = lambda names, x=0.0: [P(n, "Vector3D", "Vector", "", x, x, x) for n in names.split()]
_bool = lambda names, x=0: [P(n, "bool", "", "", x) for n in names.split()]
_num = lambda names, x=0.0: [P(n, "double", "Number", "", x) for n in names.split()]
_anim = lambda name, x: P(name, "Number", "", "A", x)
_colour = lambda name, *x: P(name, "Color", "", "A", *x)
MESH = [P("Color", "ColorRGB", "Color", "", 0.8, 0.8, 0.8), *_v3("BBoxMin BBoxMax"), P("Primary Visibility", "bool", "", "", 1), P("Casts Shadows", "bool", "", "", 1), P("Receive Shadows", "bool", "", "", 1)]
NODE = [P("QuaternionInterpolate", "enum", "", "", 0), *_v3("RotationOffset RotationPivot ScalingOffset ScalingPivot"), *_bool("TranslationActive"), *_v3("TranslationMin TranslationMax"),
        *_bool("TranslationMinX TranslationMinY TranslationMinZ TranslationMaxX TranslationMaxY TranslationMaxZ"), P("RotationOrder", "enum", "", "", 0), *_bool("RotationSpaceForLimitOnly"),
        *_num("RotationStiffnessX RotationStiffnessY RotationStiffnessZ"), *_num("AxisLen", 10.0), *_v3("PreRotation PostRotation"), *_bool("RotationActive"), *_v3("RotationMin RotationMax"),
        *_bool("RotationMinX RotationMinY RotationMinZ RotationMaxX RotationMaxY RotationMaxZ"), P("InheritType", "enum", "", "", 0), *_bool("ScalingActive"), *_v3("ScalingMin"), *_v3("ScalingMax", 1.0),
        *_bool("ScalingMinX ScalingMinY ScalingMinZ ScalingMaxX ScalingMaxY ScalingMaxZ"), *_v3("GeometricTranslation GeometricRotation"), *_v3("GeometricScaling", 1.0),
        *_num("MinDampRangeX MinDampRangeY MinDampRangeZ MaxDampRangeX MaxDampRangeY MaxDampRangeZ MinDampStrengthX MinDampStrengthY MinDampStrengthZ MaxDampStrengthX MaxDampStrengthY MaxDampStrengthZ PreferedAngleX PreferedAngleY PreferedAngleZ"),
        P("LookAtProperty", "object", "", ""), P("UpVectorProperty", "object", "", ""), *_bool("Show NegativePercentShapeSupport", 1), P("DefaultAttributeIndex", "int", "Integer", "", -1), *_bool("Freeze LODBox"),
        P("Lcl Translation", "Lcl Translation", "", "A", 0.0, 0.0, 0.0), P("Lcl Rotation", "Lcl Rotation", "", "A", 0.0, 0.0, 0.0), P("Lcl Scaling", "Lcl Scaling", "", "A", 1.0, 1.0, 1.0),
        P("Visibility", "Visibility", "", "A", 1.0), P("Visibility Inheritance", "Visibility Inheritance", "", "", 1)]
PHONG = [P("ShadingModel", "KString", "", "", "Phong"), *_bool("MultiLayer"), _colour("EmissiveColor", 0.0, 0.0, 0.0), _anim("EmissiveFactor", 1.0), _colour("AmbientColor", 0.2, 0.2, 0.2), _anim("AmbientFactor", 1.0),
         _colour("DiffuseColor", 0.8, 0.8, 0.8), _anim("DiffuseFactor", 1.0), _colour("TransparentColor", 0.0, 0.0, 0.0), _anim("TransparencyFactor", 0.0), _anim("Opacity", 1.0), *_v3("NormalMap Bump"), *_num("BumpFactor", 1.0),
         P("DisplacementColor", "ColorRGB", "Color", "", 0.0, 0.0, 0.0), *_num("DisplacementFactor", 1.0), P("VectorDisplacementColor", "ColorRGB", "Color", "", 0.0, 0.0, 0.0), *_num("VectorDisplacementFactor", 1.0),
         _colour("SpecularColor", 0.2, 0.2, 0.2), _anim("SpecularFactor", 1.0), _anim("Shininess", 20.0), _anim("ShininessExponent", 20.0), _colour("ReflectionColor", 0.0, 0.0, 0.0), _anim("ReflectionFactor", 1.0)]


def shared(a):
    """Different rows and where each corner finds its own."""
    a = np.ascontiguousarray(np.round(np.asarray(a, np.float64), 7)) + 0.0
    _, first, back = np.unique(a.view([("", a.dtype)] * a.shape[1]).ravel(), return_index=True, return_inverse=True)
    return a[first].ravel(), back.reshape(-1).astype(np.int32)


def write(path, objects):
    """objects: dicts with name, v (Blender axes), f (triangles), n (per corner), uv [per corner, ...], uvnames, slots (material names), s (slot of each face)."""
    ids = iter(range(1000000, 10 ** 9, 1111))
    turn = lambda v: np.stack([v[:, 0], v[:, 2], -v[:, 1]], 1)                 # -Z forward, Y up, baked into the points
    geometry, models, materials, seen = [], [], [], {}
    root, own, skin = [], [], []
    for o in objects:
        f = np.asarray(o["f"], np.int32)
        poly = f.copy(); poly[:, 2] = ~poly[:, 2]
        e = np.sort(np.stack([f, np.roll(f, -1, 1)], 2).reshape(-1, 2), 1)      # edge k runs from corner k to the next one
        _, first = np.unique(e[:, 0].astype(np.int64) * (len(o["v"]) + 1) + e[:, 1], return_index=True)
        gid, mid = I64(next(ids)), I64(next(ids))
        n, at = shared(turn(np.asarray(o["n"], np.float64)))
        how = lambda name, mapping, *more: [V("Version", 101), V("Name", name), V("MappingInformationType", mapping), V("ReferenceInformationType", "IndexToDirect"), *more]
        layers, first_layer, others = [("LayerElementNormal", [0], how("", "ByPolygonVertex", V("Normals", n), V("NormalsIndex", at)))], ["LayerElementNormal", "LayerElementUV"], []
        for i, (uv, name) in enumerate(zip(o["uv"], o["uvnames"])):
            u, at = shared(uv)
            layers.append(("LayerElementUV", [i], how(name, "ByPolygonVertex", V("UV", u), V("UVIndex", at))))
            if i:
                others.append(("Layer", [i], [V("Version", 100), ("LayerElement", [], [V("Type", "LayerElementUV"), V("TypedIndex", i)])]))
        same = len(o["slots"]) == 1
        layers.append(("LayerElementMaterial", [0], how("", "AllSame" if same else "ByPolygon", V("Materials", np.zeros(1, np.int32) if same else np.asarray(o["s"], np.int32)))))
        layers.append(("Layer", [0], [V("Version", 100)] + [("LayerElement", [], [V("Type", t), V("TypedIndex", 0)]) for t in first_layer + ["LayerElementMaterial"]]))
        geometry.append(("Geometry", [gid, o["name"] + "\x00\x01Geometry", "Mesh"], [("Properties70", [], []), V("GeometryVersion", 124), V("Vertices", turn(np.asarray(o["v"], np.float64)).ravel()),
                                                                               V("PolygonVertexIndex", poly.ravel()), V("Edges", np.sort(first).astype(np.int32)), *layers, *others]))
        models.append(("Model", [mid, o["name"] + "\x00\x01Model", "Mesh"], [V("Version", 232), ("Properties70", [], [P("DefaultAttributeIndex", "int", "Integer", "", 0), P("InheritType", "enum", "", "", 1)]),
                                                                       V("MultiLayer", 0), V("MultiTake", 0), V("Shading", True), V("Culling", "CullingOff")]))
        root.append(("C", ["OO", mid, I64(0)])); own.append(("C", ["OO", gid, mid]))
        for s in o["slots"]:
            if s not in seen:
                seen[s] = I64(next(ids))
                materials.append(("Material", [seen[s], s + "\x00\x01Material", ""], [V("Version", 102), V("ShadingModel", "Phong"), V("MultiLayer", 0), ("Properties70", [], [
                    _colour("DiffuseColor", 0.8, 0.8, 0.8), _colour("AmbientColor", 0.0, 0.0, 0.0), _anim("AmbientFactor", 0.0), *_num("BumpFactor"), _colour("SpecularColor", 0.8, 0.8, 0.8), _anim("SpecularFactor", 0.25),
                    _anim("Shininess", 36.0), _anim("ShininessExponent", 36.0), _colour("ReflectionColor", 0.8, 0.8, 0.8), _anim("ReflectionFactor", 0.0)])]))
            skin.append(("C", ["OO", seen[s], mid]))
    template = lambda name, count, kind, rows: ("ObjectType", [name], [V("Count", count), ("PropertyTemplate", [kind], [("Properties70", [], rows)])])
    whole = lambda *names: [P(n, "int", "Integer", "", x) for n, x in names]
    maker = "hq_build.py"
    top = [
        ("FBXHeaderExtension", [], [V("FBXHeaderVersion", 1003), V("FBXVersion", 7400), V("EncryptionType", 0),
            ("CreationTimeStamp", [], [V("Version", 1000), V("Year", 1970), V("Month", 1), V("Day", 1), V("Hour", 10), V("Minute", 0), V("Second", 0), V("Millisecond", 0)]), V("Creator", maker),
            ("SceneInfo", ["GlobalInfo\x00\x01SceneInfo", "UserData"], [V("Type", "UserData"), V("Version", 100), ("MetaData", [], [V("Version", 100)] + [V(k, "") for k in ("Title", "Subject", "Author", "Keywords", "Revision", "Comment")]),
                ("Properties70", [], [P("DocumentUrl", "KString", "Url", "", "/foobar.fbx"), P("SrcDocumentUrl", "KString", "Url", "", "/foobar.fbx"), P("Original", "Compound", "", ""), P("Original|ApplicationName", "KString", "", "", maker), P("LastSaved", "Compound", "", ""),
                                      P("LastSaved|ApplicationName", "KString", "", "", maker)])])]),
        V("FileId", b"\x28\xb3\x2a\xeb\xb6\x24\xcc\xc2\xbf\xc8\xb0\x2a\xa9\x2b\xfc\xf1"), V("CreationTime", "1970-01-01 10:00:00:000"), V("Creator", maker),
        ("GlobalSettings", [], [V("Version", 1000), ("Properties70", [], [*whole(("UpAxis", 1), ("UpAxisSign", 1), ("FrontAxis", 2), ("FrontAxisSign", 1), ("CoordAxis", 0), ("CoordAxisSign", 1), ("OriginalUpAxis", -1), ("OriginalUpAxisSign", 1)),
            *_num("UnitScaleFactor OriginalUnitScaleFactor", 100.0), P("AmbientColor", "ColorRGB", "Color", "", 0.0, 0.0, 0.0), P("DefaultCamera", "KString", "", "", "Producer Perspective"), P("TimeMode", "enum", "", "", 11),
            P("TimeSpanStart", "KTime", "Time", "", I64(0)), P("TimeSpanStop", "KTime", "Time", "", I64(46186158000)), *_num("CustomFrameRate", 24.0)])]),
        ("Documents", [], [V("Count", 1), ("Document", [I64(next(ids)), "Scene", "Scene"], [("Properties70", [], [P("SourceObject", "object", "", ""), P("ActiveAnimStackName", "KString", "", "", "")]), V("RootNode", I64(0))])]),
        ("References", [], []),
        ("Definitions", [], [V("Version", 100), V("Count", 1 + len(geometry) + len(models) + len(materials)), ("ObjectType", ["GlobalSettings"], [V("Count", 1)]), template("Geometry", len(geometry), "FbxMesh", MESH), template("Model", len(models), "FbxNode", NODE),
                             template("Material", len(materials), "FbxSurfacePhong", PHONG)]),
        ("Objects", [], geometry + models + materials), ("Connections", [], root + own + skin), ("Takes", [], [V("Current", "")])]
    out, at = [MAGIC, struct.pack("<I", 7400)], 27
    for n in top:
        b = _node(n, at); out.append(b); at += len(b)
    out.append(b"\0" * 13); at += 13
    out += [FOOT, b"\0" * 4]; at += 20
    out += [b"\0" * ((-at) % 16 or 16), struct.pack("<I", 7400), b"\0" * 120, TAIL]
    open(path, "wb").write(b"".join(out))
