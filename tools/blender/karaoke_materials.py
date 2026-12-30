"""Materials of the karaoke house: which pictures, which tint, how many metres one repeat covers. No Blender import; read by the
builder, by the preview and by the exporter, so all three show the same thing."""

# name: (colour map, map with normal and mask, metres per repeat, tint)
SURFACES = {
    # padded walls and the covers of the seats
    "KrTuftPink": ("KrTuft", "KrTuft", 1.6, "#C2447C"), "KrTuftBlue": ("KrTuft", "KrTuft", 1.6, "#2C4F9E"), "KrTuftPurple": ("KrTuft", "KrTuft", 1.6, "#54307E"), "KrTuftTeal": ("KrTuft", "KrTuft", 1.6, "#2A807E"),
    "KrTuftCream": ("KrTuft", "KrTuft", 1.6, "#D9C6A6"), "KrChesterCream": ("KrChester", "KrChester", 1.6, "#D8C29A"), "KrChesterRed": ("KrChester", "KrChester", 1.6, "#8A1A24"), "KrChesterBlack": ("KrChester", "KrChester", 1.6, "#2B2730"),
    "KrLeatherBlack": ("KrLeather", "KrLeather", 0.8, "#27242B"), "KrLeatherRed": ("KrLeather", "KrLeather", 0.8, "#8E1E26"), "KrLeatherCream": ("KrLeather", "KrLeather", 0.8, "#D2BC92"), "KrLeatherPink": ("KrLeather", "KrLeather", 0.8, "#C24F80"),
    "KrLeatherBlue": ("KrLeather", "KrLeather", 0.8, "#2B4A8C"), "KrLeatherTeal": ("KrLeather", "KrLeather", 0.8, "#2C7470"), "KrLeatherYellow": ("KrLeather", "KrLeather", 0.8, "#D7A02E"),
    # floors
    "KrFloorBlack": ("KrFloorBlack", "KrFloorBlack", 1.6, ""), "KrFloorCream": ("KrFloorCream", "KrFloorCream", 2.4, ""), "KrFloorFlood": ("KrFloorFlood", "KrFloorFlood", 1.6, ""), "KrCarpet": ("KrCarpet", "KrCarpet", 1.8, ""),
    # walls and ceilings
    "KrDamaskGold": ("KrDamaskGold", "KrDamask", 1.2, ""), "KrDamaskSilver": ("KrDamaskSilver", "KrDamask", 1.2, ""),
    "KrWave": ("KrWave", "KrWave", 1.2, ""), "KrWavePurple": ("KrWave", "KrWave", 1.2, "#6E4A9E"), "KrWaveBlue": ("KrWave", "KrWave", 1.2, "#4A7FC0"),
    "KrPaint": ("KrPaint", "KrPaint", 2.0, ""), "KrPaintDark": ("KrPaint", "KrPaint", 2.0, "#3A3145"), "KrPaintPink": ("KrPaint", "KrPaint", 2.0, "#E3A3C0"), "KrPaintYellow": ("KrPaint", "KrPaint", 2.0, "#E8BE55"),
    "KrPaintMint": ("KrPaint", "KrPaint", 2.0, "#8FC7AE"), "KrPaintNavy": ("KrPaint", "KrPaint", 2.0, "#1C2A52"), "KrPaintTeal": ("KrPaint", "KrPaint", 2.0, "#4F9C97"), "KrPaintCream": ("KrPaint", "KrPaint", 2.0, "#D9C49A"), "KrPaintSky": ("KrPaint", "KrPaint", 2.0, "#9CCBEE"),
    "KrBoards": ("KrBoards", "KrBoards", 2.4, ""), "KrBurnt": ("KrBurnt", "KrBurnt", 3.0, ""), "KrChar": ("KrChar", "KrChar", 0.8, ""), "KrFoam": ("KrFoam", "KrFoam", 0.6, "#D8C48E"), "KrFoamGrey": ("KrFoam", "KrFoam", 0.6, "#8A8A92"),
    # surfaces the kit already has, under another colour
    "KrAshFloor": ("ConcreteFloor", "ConcreteFloor", 4, "#827A72"), "KrScreed": ("ConcreteFloor", "ConcreteFloor", 4, "#B9B4AA"), "KrTile": ("TileWhite", "TileWhite", 1.6, "#CFD6CB"), "KrPattern": ("FloorPattern", "FloorPattern", 1.6, "#C9BBAA"),
    "KrLimeCream": ("PlasterCream", "Plaster", 4, "#D8CDB2"), "KrLimeTeal": ("PlasterTeal", "Plaster", 4, "#B9D0C6"), "KrBrick": ("BrickExposed", "BrickExposed", 3, "#D8B7A4"), "KrCement": ("PlasterCement", "PlasterCement", 4, ""),
    "KrBrickBurnt": ("BrickExposed", "BrickExposed", 3, "#4A3830"),
    # smooth things
    "KrMosaic": ("KrMosaic", "KrMosaic", 0.5, ""), "KrGold": ("KrMetal", "KrMetal", 0.6, "#D9A441"), "KrChrome": ("KrMetal", "KrMetal", 0.6, "#D6D9DE"), "KrRose": ("KrMetal", "KrMetal", 0.6, "#E08AAE"),
    "KrLacquerBlack": ("KrLacquer", "KrLacquer", 1.0, "#1B181F"), "KrLacquerWhite": ("KrLacquer", "KrLacquer", 1.0, "#E6E2DA"), "KrLacquerRed": ("KrLacquer", "KrLacquer", 1.0, "#8C1520"), "KrLacquerWood": ("KrLacquer", "KrLacquer", 1.0, "#6B3F22"),
    "KrLacquerPurple": ("KrLacquer", "KrLacquer", 1.0, "#5A2C86"),
}
# light tubes and diode strips: colour, strength
GLOWS = {"KrNeonPink": ("#FF3C9E", 5.5), "KrNeonPurple": ("#A24DFF", 6.0), "KrNeonBlue": ("#3A78FF", 6.0), "KrNeonCyan": ("#2FE0FF", 4.5), "KrNeonYellow": ("#FFC23A", 4.5), "KrNeonRed": ("#FF3020", 5.0), "KrNeonWarm": ("#FFB877", 5.0),
         "KrNeonWhite": ("#DCE6FF", 5.0), "KrEmber": ("#FF5A14", 4.0),
         # lit acrylic: the faces of the big letters, weak enough to keep their colour
         "KrMicaPink": ("#FF4FA3", 1.5), "KrMicaWhite": ("#FFE9D0", 1.3), "KrMicaGold": ("#FFB52E", 1.5)}
SHEET = "Karaoke"                      # printed sheet; KaraokeGlow is the same print giving light, KaraokeCut the same with holes
SCREENS = "KaraokeScreens"             # the six pictures of the televisions (TPA-500), two across and three down, 1024 x 576 each
GLASS = "GlassClear"                   # shared with the kit
DECALS = ("DecalDrag", "DecalSoot", "DecalSpill", "DecalHands")
OF_THE_KIT = {"M_Env_DecalBlood", "M_Env_Litter", "M_Env_WindowWarm", "M_Env_WindowCold"}   # made by EnvMaterials.cs, in no list


def table():
    """Entries as the kit writes them."""
    e = lambda name, kind, **k: {**{"name": "M_Env_" + name, "kind": kind, "baseMap": "", "normalMap": "", "maskMap": "", "emissionMap": "", "baseColor": "", "emissionColor": "", "emissionIntensity": 0, "alphaClip": 0, "metresPerTile": 0}, **k}
    t = lambda name, k: "T_Env_%s_%s.png" % (name, k)
    out = [e(n, "tile", baseMap=t(b, "BC"), normalMap=t(m, "N"), maskMap=t(m, "MOS"), baseColor=c, metresPerTile=r) for n, (b, m, r, c) in SURFACES.items()]
    out += [e(n, "glow", baseColor="#101010", emissionColor=c, emissionIntensity=i) for n, (c, i) in GLOWS.items()]
    maps = dict(baseMap=t(SHEET, "BC"), normalMap=t(SHEET, "N"), maskMap=t(SHEET, "MOS"))
    out += [e(SHEET, "atlas", **maps), e(SHEET + "Glow", "atlas", emissionMap=t(SHEET, "BC"), emissionIntensity=2.2, **maps), e(SHEET + "Cut", "atlas", alphaClip=0.45, **maps)]
    out += [e(SCREENS, "screen", emissionMap=t(SCREENS, "E"), baseColor="#08080A", emissionIntensity=1.6)]
    out += [e(GLASS, "glass", baseColor="#CCE6E61A")]
    out += [e("Kr" + d, "decal", baseMap=t("Kr" + d, "BC")) for d in DECALS]
    return out


def textures():
    """Every picture file the table asks for that is not one of the kit."""
    return sorted({m[k] for m in table() for k in ("baseMap", "normalMap", "maskMap", "emissionMap") if m[k] and m[k].startswith(("T_Env_Kr", "T_Env_Karaoke")) and m["kind"] != "decal"})
