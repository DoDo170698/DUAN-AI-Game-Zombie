"""Builds the environment kit: one FBX per piece (all LODs), collision FBX, kit.json.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\\blender\\env_kit_build.py [-- piece name filter ...]

Needs env_textures.py to have run (signs.json). With a filter only those pieces are rebuilt; kit.json keeps the others.
"""
import ast, json, os, sys, traceback, zlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import env_lib as L
import env_materials

OUT = os.path.join(L.ROOT, ".tmp", "asset-staging", "processed", "environment")
MESH = os.path.join(OUT, "Meshes")
FOLDER = {"tường": "Modular", "mặt tiền": "Modular", "khung cửa": "Modular", "tầng trên": "Modular", "nền": "Modular", "mái": "Modular", "cổng": "Modular", "biển hiệu": "Signs"}
UNITY = "Assets/GameZombie/Art/Environment"


def read_tables():
    tree = ast.parse(open(os.path.join(os.path.dirname(__file__), "env_textures.py"), encoding="utf-8").read())
    for node in tree.body:
        if isinstance(node, ast.Assign) and node.targets[0].id == "SWATCHES":
            L.SWATCH_NAMES[:] = [t[0] for t in ast.literal_eval(node.value)]
    L.SIGNS.update(json.load(open(os.path.join(L.ROOT, ".tmp", "env-work", "signs.json"), encoding="utf-8")))
    L.HOME.update(json.load(open(os.path.join(L.ROOT, ".tmp", "env-work", "home.json"), encoding="utf-8")))


def lightmap_uv(ob):
    me = ob.data
    me.uv_layers.active = me.uv_layers.new(name="Lightmap")
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.01, area_weight=0.0, correct_aspect=False, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    me.uv_layers.active = me.uv_layers[0]
    me.uv_layers[0].active_render = True


def weighted(ob):
    m = ob.modifiers.new("n", "WEIGHTED_NORMAL"); m.keep_sharp = True; m.weight = 60
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="n")


def export(path, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             apply_scale_options="FBX_SCALE_UNITS", mesh_smooth_type="OFF", use_mesh_modifiers=False, use_tspace=False, bake_anim=False, path_mode="STRIP", embed_textures=False)


def unity(p):
    return [round(-p[0], 4), round(p[2], 4), round(-p[1], 4)]


def build(name, spec):
    seed = zlib.crc32(name.encode())
    obs, tris, prev, cols, slots = [], [], None, [], []
    for lod in range(spec["lods"]):
        P = L.Piece(name, lod, seed)
        for s in slots:
            P.mat(s)                       # same slot order at every level
        spec["fn"](P)
        ob = P.to_object(f"MS_Env_{name}_LOD{lod}")
        n = len(ob.data.polygons)
        if lod and n > tris[-1] * 0.8:      # not worth a level
            bpy.data.objects.remove(ob); continue
        if not lod:
            cols, slots = P.colliders, list(P.mats)
        obs.append(ob); tris.append(n)
        if n < 300:
            break
    for i, ob in enumerate(obs):
        ob.name = ob.data.name = f"MS_Env_{name}" + (f"_LOD{i}" if len(obs) > 1 else "")
        weighted(ob)
        if spec["lightmap"]:
            lightmap_uv(ob)
    folder = FOLDER.get(spec["group"], "Props")
    rel = f"Meshes/{folder}/MS_Env_{name}.fbx"
    os.makedirs(os.path.join(OUT, os.path.dirname(rel)), exist_ok=True)
    export(os.path.join(OUT, rel), obs)
    v = [x.co for x in obs[0].data.vertices]
    lo, hi = [min(p[i] for p in v) for i in range(3)], [max(p[i] for p in v) for i in range(3)]
    a, b = unity(lo), unity(hi)
    entry = dict(file=rel, unityPath=f"{UNITY}/{folder}/MS_Env_{name}.fbx", group=spec["group"], cover=spec["cover"], replaces=spec["replaces"], pivot=spec["pivot"], note=spec["note"],
                 size=[round(abs(x - y), 3) for x, y in zip(a, b)], boundsMin=[min(x, y) for x, y in zip(a, b)], boundsMax=[max(x, y) for x, y in zip(a, b)],
                 triangles=tris, materialSlots=["M_Env_" + s for s in slots], materialSwaps={"M_Env_" + k: ["M_Env_" + x for x in w] for k, w in spec["swaps"].items()},
                 lightmapUV=spec["lightmap"], sources=spec["src"])
    script = spec["fn"].__module__
    if script != "env_pieces":
        entry["script"] = script
    if cols:
        cp = f"Meshes/Collision/MS_Env_{name}_COL.fbx"
        os.makedirs(os.path.join(MESH, "Collision"), exist_ok=True)
        C = L.Piece(name, 0, 0)
        for c, s in cols:
            C.box(c, s, "@concrete", keep=True)
        co = C.to_object(f"MS_Env_{name}_COL"); co.data.materials.clear()
        export(os.path.join(OUT, cp), [co])
        entry["collision"] = dict(file=cp, boxes=[dict(center=unity(c), size=[round(s[0], 4), round(s[2], 4), round(s[1], 4)]) for c, s in cols])
    from env_pieces import SOCKETS
    if name in SOCKETS:
        entry["sockets"] = {k: unity(p) for k, p in SOCKETS[name]}
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for me in list(bpy.data.meshes):
        if not me.users:
            bpy.data.meshes.remove(me)
    return entry


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    bpy.ops.wm.read_factory_settings(use_empty=True)
    read_tables()
    from env_pieces import PIECES
    import env_pieces_home, env_pieces_station  # noqa: F401  (they register their pieces)
    path = os.path.join(OUT, "kit.json")
    old = json.load(open(path, encoding="utf-8")) if wanted and os.path.exists(path) else {"pieces": {}}
    pieces, failed = {}, []
    for name, spec in PIECES.items():
        if wanted and not any(w.lower() in name.lower() for w in wanted):
            if name in old["pieces"]:
                pieces[name] = old["pieces"][name]
            continue
        try:
            pieces[name] = build(name, spec)
            print("PIECE", name, pieces[name]["triangles"], pieces[name]["size"], flush=True)
        except Exception:
            failed.append(name); traceback.print_exc()
            for o in list(bpy.data.objects):
                bpy.data.objects.remove(o)
    kit = dict(version=1, units="mét", axes="Unity: Y lên, mặt trước +Z. Kích thước, tâm và socket ở đây đã theo hệ Unity.",
               textures=dict(folder="Materials", unityFolder="Assets/GameZombie/Art/Textures/Surfaces", decalFolder="Assets/GameZombie/Art/Textures/Decals", mask="R kim loại, G AO, B vũng nước (0 nếu không có), A độ nhẵn", normal="OpenGL, +Y"),
               materials=env_materials.table(L.TILE), pieces=pieces)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(kit, f, ensure_ascii=False, indent=1)
    print("KIT", len(pieces), "pieces,", len(kit["materials"]), "materials, failed:", failed)
    if failed:
        raise SystemExit(1)


main()
