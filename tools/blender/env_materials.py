"""Material table of the environment kit: which texture files each M_Env_* uses. No Blender import, read by every env script."""
SHARED = {**{f"Plaster{c}": "Plaster" for c in ("Ochre", "Teal", "Cream")}, **{f"Metal{c}": "MetalPaint" for c in ("Green", "Blue", "Grey")},
          **{f"Shutter{c}": "Shutter" for c in ("Grey", "Blue", "Green")}, **{f"Tarp{c}": "Tarp" for c in ("Blue", "Orange", "Stripe", "Green")},
          **{f"Stool{c}": "Stool" for c in ("Red", "Blue", "Green")}}
SURFACE_SOURCES = {
    "AsphaltDamp": "TPA-041", "AsphaltWet": "TPA-041", "ConcreteFloor": "TPA-043", "ConcreteRaw": "TPA-043", "PlasterOchre": "TPA-048", "PlasterTeal": "TPA-048",
    "PlasterCream": "TPA-048", "PlasterCement": "TPA-046", "PlasterMossy": "TPA-049", "BrickExposed": "TPA-050", "TinGrey": "TPA-054", "TinRust": "TPA-055",
    "TileWhite": "TPA-078", "MetalGreen": "TPA-080", "MetalBlue": "TPA-080", "MetalGrey": "TPA-080"}
OWN_SURFACES = ["Sidewalk", "FloorPattern", "ShutterGrey", "ShutterBlue", "ShutterGreen", "WoodPlank", "TarpBlue", "TarpOrange", "TarpStripe", "TarpGreen", "GlassDark"]
ATLASES = {"Swatch": "", "Signs": "TPA-117, TPA-118", "Home": "TPA-117, TPA-118"}
PROPS = {"Cardboard": "TPA-014", "GasCylinder": "TPA-015", "TrashBag": "TPA-013", "ChairPlastic": "TPA-009", "CrateOpen": "TPA-011", "TableWood": "TPA-038",
         "ShutterKiosk": "TPA-001", "TubeLight": "TPA-008", "AirconA": "TPA-005", "AirconB": "TPA-005", "StoolRed": "TPA-138", "StoolBlue": "TPA-138", "StoolGreen": "TPA-138", "Umbrella": "TPA-143"}
ALPHA_CLIP = {"CrateOpen", "AirconA"}
DECALS = {"DecalLeakA": "TPA-066", "DecalLeakB": "TPA-069", "DecalDampFoot": "", "DecalStencil": "TPA-118"}
GLOW = {"GlowSodium": ("#FFA64D", 6.0), "GlowWarm": ("#FFC98A", 5.0), "GlowRed": ("#B3261E", 1.2), "GlowFlood": ("#E6F0FF", 9.0)}


def table(tile):
    """name -> description, texture names relative to Materials/."""
    out = {}
    def add(name, kind, source, **kw):
        s = SHARED.get(name, name)
        d = dict(kind=kind, shader="Universal Render Pipeline/Lit", baseMap=f"T_Env_{name}_BC.png", normalMap=f"T_Env_{s}_N.png", maskMap=f"T_Env_{s}_MOS.png", source=source or "tự làm")
        d.update(kw)
        out["M_Env_" + name] = d
    for n, s in SURFACE_SOURCES.items():
        add(n, "lát", s, metresPerTile=tile[n])
    for n in OWN_SURFACES:
        add(n, "lát", "", metresPerTile=tile[n])
    for n, s in ATLASES.items():
        add(n, "atlas", s)
    out["M_Env_Signs"].update(emissionMap="T_Env_Signs_E.png", emissionIntensity=3.0)
    add("TVStatic", "riêng", "", emissionMap="T_Env_TVStatic_E.png", emissionIntensity=2.5)
    for n, s in PROPS.items():
        add(n, "riêng", s, **({"alphaClip": 0.5} if n in ALPHA_CLIP else {}))
    out["M_Env_TubeLight"].update(emissionMap="T_Env_TubeLight_E.png", emissionIntensity=6.0)
    for n, s in DECALS.items():
        out["M_Env_" + n] = dict(kind="decal", shader="Shader Graphs/Decal (URP Decal Projector)", baseMap=f"T_Env_{n}_BC.png", maskMap=f"T_Env_{n}_MOS.png", source=s or "tự làm")
    for n, (c, i) in GLOW.items():
        out["M_Env_" + n] = dict(kind="phát sáng", shader="Universal Render Pipeline/Lit", baseColor="#101010", emissionColor=c, emissionIntensity=i, source="tự làm")
    return out
