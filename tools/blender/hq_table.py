"""What the HQ props are made of: one row per piece, grouped by atlas page. Read by hq_build.py.

Row: src (p: Poly Haven, s: Sketchfab, a: open model), take / skip (regular expressions on "node path|material"), rot (degrees about Z, or x, y, z),
size (axis, metres), on (ground, wall, hang, table), tris (level 0), mid / far (share of level 1 and 2), leaf (materials that are leaves) with leaves
[(share kept, triangles)] * 3, glass / glow / drop (materials), den (pixels per metre), grade (see hq_textures.GRADE), box (False: nothing to bump into).
"""
import math

import numpy as np

PAGES = {
    "HqKaraoke": dict(den=700),
    "HqStage": dict(den=700),
    "HqGreen": dict(den=900, leaf=0.5),
    "HqCut": dict(den=700, leaf=0.5, size=2048),
    "HqTree": dict(den=450, leaf=0.5, size=2048),
    "HqStreetA": dict(den=640),
    "HqStreetB": dict(den=640),
    "HqStreetC": dict(den=640),
    "HqHomeA": dict(den=640),
    "HqHomeB": dict(den=640),
    "HqHomeC": dict(den=640),
    "HqMarket": dict(den=520, size=2048),
    "HqVehicles": dict(den=560),
}
ROWS = {}


def add(page, name, src, tris, **more):
    sources = more.pop("sources", None) or [dict(src=src, take=more.pop("take", None), skip=more.pop("skip", None))] + more.pop("plus", [])
    ROWS["Hq_" + name] = dict(page=page, sources=sources, tris=tris, **more)


def proud(mm, *marks):
    """Labels stand this far off a bottle, so a bottle with fewer sides does not come through them."""
    def edit(x, names):
        q = np.isin(x.m, [i for i, n in enumerate(names) if n.split("~")[0].endswith(marks)])
        x.v[q, :2] *= 1 + mm / 1000 / np.maximum(np.linalg.norm(x.v[q, :2], axis=1, keepdims=True), 1e-6)
        return x
    edit.__name__ = "proud %g %s" % (mm, marks)
    return edit


def unwired(x, names):
    """Without the wires of a fan: they come back as cards."""
    import hq_mesh
    return x.keep(~hq_mesh.strands(x, 0.004, 0.14) | (x.m[x.f[:, 0]] > 0))


# --- karaoke: furniture
K = "HqKaraoke"
add(K, "Sofa02", "p:sofa_02", 2800, grade=dict(colour=(0.21, 0.105, 0.13), dull=0.45, contrast=0.55, least=0.35, dirt=0.2))
add(K, "Sofa03", "p:sofa_03", 3000)
add(K, "SofaLeatherRed", "s:leather-sofa", 3000, rot=-90, size=("x", 2.1))
add(K, "Ottoman01", "p:Ottoman_01", 1400)
# --- karaoke: sound, light and what hangs on the walls
S = "HqStage"
add(S, "ModernCoffeeTable01", "p:modern_coffee_table_01", 1800, rot=90)
add(S, "ModernCoffeeTable02", "p:modern_coffee_table_02", 2400)
add(S, "BarChairRound01", "p:bar_chair_round_01", 1500, far=0.16)
add(S, "StageMonitor", "s:stage-monitor", 1500, rot=90, size=("x", 0.72), grade=dict(colour=(0.21, 0.21, 0.22), contrast=0.22, dirt=0.05))
add(S, "StageSpeaker", "s:stage-speaker", 1800, rot=180, size=("z", 1.15), den=550, grade=dict(dirt=0.1, sat=0.4))
add(S, "Subwoofer", "s:subwoofer", 1500, skip="no_material|darkgraymetal|darkwood", size=("z", 0.6), far=0.2, grade=dict(colour=(0.17, 0.17, 0.18), contrast=0.3, dirt=0.05))
add(S, "Microphone", "s:microphone", 900, size=("d", 0.2), box=False, grade=dict(dirt=0.1))
add(S, "AudioMixer", "s:stereo-mixer", 3000)
add(S, "DiscoBall", "s:disco-ball", 1500, size=("x", 0.4), on="hang")
W, D, H = 0.60, 0.2555, 0.5106                     # half width, half depth, height of the tank
_frame = [("box", x - 0.012, -D - 0.006, z, x + 0.012, D + 0.006, z + 0.022) for x in (-W, W) for z in (0, H - 0.02)] + [("box", -W, y - 0.012, z, W, y + 0.012, z + 0.022) for y in (-D, D) for z in (0, H - 0.02)]
_frame += [("box", x - 0.01, y - 0.01, 0, x + 0.01, y + 0.01, H) for x in (-W, W) for y in (-D, D)] + [("box", -W + 0.05, -0.05, H - 0.03, W - 0.05, 0.05, H + 0.035)]
add(S, "Aquarium", None, 3400, sources=[dict(src="s:aquarium", rot=90, scale=1.2 / 469.7, move=(0, 0, H / 2)), dict(flat=("#23262a", 0.45, 0), shapes=_frame)], glass="aquarium.*Aquarium", whole=True)
add(S, "ModernCeilingLamp01", "p:modern_ceiling_lamp_01", 1500, skip="globe", on="hang")
add(S, "KoreanFireExtinguisher01", "p:korean_fire_extinguisher_01", 1400, skip="_glass|_paper")
add(S, "Megaphone01", "p:Megaphone_01", 1400)
add(S, "ProjectorScreen", "p:projector_screen", 2600, den=350)

# --- plants. Page materials are cut out and drawn from both sides, pots included, so a plant is one draw call.
SOIL = "s:house-plants#3"


def soil(x, y, z, r, tile=0.3): return dict(skin=SOIL, tile=tile, shapes=[("disc", x, y, z, r)])


def clay(k, x=0, y=0):
    """Clay pot, k times 27 cm wide and 22 cm high, filled with soil."""
    return [dict(src="p:planter_pot_clay", scale=k, move=(x, y + 0.011 * k, 0)), soil(x, y, 0.186 * k, 0.108 * k)]


ALL = (1, 1, 1)                                   # few large leaves: none may go


def leaves(near, mid=0.36, far=0.11, keep=(1, 0.62, 0.34)): return [(keep[0], near), (keep[1], round(near * mid)), (keep[2], round(near * far))]


G = "HqGreen"
add(G, "PottedPlant01", "p:potted_plant_01", 1100, skip="_pebbles", plus=[soil(-0.005, 0.005, 0.5, 0.205)], leaf="_leaves", leaves=leaves(1700))
add(G, "PottedPlant02", "p:potted_plant_02", 700, skip="_dirt", plus=[soil(0, 0.005, 0.312, 0.2)], leaf="_leaves", leaves=leaves(900))
add(G, "PottedPlant04", "p:potted_plant_04", 1500, den=1400)
for i, (n, x, y, k) in enumerate((("a", -1.975, 0.01, 1.35), ("b", 0.055, -0.085, 1.0), ("c", 2.05, 0.1, 1.45), ("d", 4.05, 0.08, 1.8))):
    add(G, f"PachiraAquatica01_{i + 1}", None, 800, sources=[dict(src="p:pachira_aquatica_01", take=f"_(bark|leaves)_{n}", move=(-x, -y, 0.186 * k)), *clay(k)], leaf="_leaves", leaves=leaves(1500 if i < 2 else 2200))
for i, (n, x, y, k) in enumerate((("01_a", -0.97, -0.08, 1.35), ("01_b", 0, 0.01, 1.25), ("01_c", 1.08, 0.01, 1.1), ("04_d", -1.01, 0.97, 0.95), ("05_e", -0.04, 0.92, 0), ("06_f", 1.02, 0.96, 0))):
    add(G, f"AnthuriumBotany01_{i + 1}", None, 500, sources=[dict(src="p:anthurium_botany_01", take=n, move=(-x, -y, 0.186 * k)), *(clay(k) if k else [])], leaf="anthurium", leaves=leaves(1500 if k > 1 else 900, keep=ALL))
for i, (n, x, y, k) in enumerate((("a", -0.99, 0.05, 1.2), ("b", 0, -0.02, 1.0), ("c", 1.01, 0.03, 1.0), ("d", -0.465, -0.785, 0), ("e", 0.495, -0.755, 0))):
    add(G, f"CalatheaOrbifolia01_{i + 1}", None, 500, sources=[dict(src="p:calathea_orbifolia_01", take=f"_{n}(\\||/)", move=(-x, -y, 0.186 * k)), *(clay(k) if k else [])], leaf="calathea", leaves=leaves(1300 if k else 700, keep=ALL))
HP = "s:house-plants"
VASE_A, VASE_B, VASE_C, POT = ("Vase_A_", (1.0, 0.503)), ("Vase_B_", (0, 0.5)), ("Vase_C_", (0.5, 0.5)), ("Pot_Plant_A", (0, 1.0))


def house(n, plant, at, z, pot, k=1.0, more=700, own=1500):
    """A plant of the pack put into one of its pots. at: where the plant stands in the pack, z: how high its foot goes."""
    sources = [dict(src=HP, take=plant, move=(-at[0], -at[1], z))]
    if pot:
        sources.append(dict(src=HP, take=pot[0], scale=k, move=(pot[1][0] * k, pot[1][1] * k, 0)))
    add(G, f"HousePlant_{n}", None, more, sources=sources, leaf="Foliage|Plants_Living|Orchid|Cactus|Aloe", leaves=leaves(own, keep=(1, 0.75, 0.5) if plant in ("Mint", "Money_Tree") else ALL))


house(1, "Flowerbox_A|FlowerBox_A", (0.75, -0.52), 0, None, own=560)
house(2, "Mint", (0, -1.0), 0, POT, own=1250)
house(3, "Basil", (-0.99, -1.0), 0.15, POT, own=940)
house(4, "Thyme", (0.58, -1.04), 0.15, POT, own=62)
house(5, "Rosemary", (-0.47, -1.0), 0.13, VASE_C, own=95)
house(6, "Grass", (1.03, -1.01), 0.22, VASE_B, own=52)
house(7, "Money_Tree", (-0.46, 0.0), 0.2, VASE_B, k=1.2, own=2200)
house(8, "Cactus", (-1.02, 0.02), 0.15, POT, k=1.25, own=1800)
house(9, "Aloe_Vera", (0, 0.01), 0.10, VASE_C, own=1800)
house(10, "Orchid", (0.48, 0.02), 0.12, VASE_A, own=1700)
add(G, "SnakePlant", "s:snake-plant", 2400)
add(G, "FanPalm", "s:livistona-palm", 250, leaf="Foglie", leaves=leaves(2700, keep=(1, 1, 0.6)))

Y = "HqGreen"
add(Y, "BananaPlant", "s:banana-plant", 900, skip="Tree_[123]", leaf="Tree_[123]Mat", leaves=leaves(2300, keep=(1, 1, 1)))
ROWS["Hq_BananaPlant"]["sources"][0]["skip"] = None
add(Y, "Bamboo", "s:bamboo", 420, leaf="Tree_1Mat", leaves=leaves(1760))
for i, k in enumerate(("wall_1", "wall_2", "wall_3", "corner_1", "corner_2", "corner_3", "ground_3")):
    add(Y, f"Ivy_{i + 1}", "s:ivy-pack", 260, take=f"Ivy_{k}_LOD1_", on="climb" if i < 6 else "ground", leaf="Ivy_Mat", leaves=leaves(540), box=False)
for i, n in enumerate("abcd"):
    add(Y, f"Fern02_{i + 1}", "p:fern_02", 100, take=f"_{n}(\\||/)", leaf="fern", leaves=leaves(600, keep=ALL), box=False)
    add(Y, f"Shrub02_{i + 1}", "p:shrub_02", 100, take=f"_{n}(\\||/)", leaf="shrub", leaves=leaves(1900), box=False)
for i, n in enumerate("abcde"):
    add(Y, f"WeedPlant02_{i + 1}", "p:weed_plant_02", 100, take=f"_{n}_LOD0", leaf="weed", leaves=leaves(200, 0.4, 0.17, ALL), box=False)
for i, n in enumerate(("tall_a", "tall_b", "medium_a", "medium_b")):
    add(Y, f"NettlePlant_{i + 1}", "p:nettle_plant", 100, take=f"_{n}_LOD0", leaf="nettle", leaves=leaves(200, 0.4, 0.18, (1, 0.8, 0.6)), size=("z", (0.42, 0.36, 0.27, 0.22)[i]), box=False)
for i in range(6):
    add(Y, f"PeriwinklePlant_{i + 1}", "p:periwinkle_plant", 100, take=f"_0{i + 1}_LOD0", leaf="periwinkle", leaves=leaves(600 if i < 4 else 400, 0.4, 0.15, (1, 0.8, 0.5)), box=False)
for i, n in enumerate(("tall_a", "tall_b", "tall_c", "mid_b", "mid_a", "small_a")):
    add(Y, f"GrassMedium01_{i + 1}", "p:grass_medium_01", 100, take=f"_{n}_LOD0", leaf="grass", leaves=leaves(200, 0.45, 0.18), box=False)
for i, n in enumerate("abcde"):
    add(Y, f"GrassMedium02_{i + 1}", "p:grass_medium_02", 100, take=f"_{n}(\\||/)", leaf="grass", leaves=leaves(200, 0.45, 0.18), box=False)
# --- lattice walls and tree crowns, photographed onto a few triangles by hq_cards.py
CUT = "HqCut"


def cards(name, *things, **more):
    """things: (card set, x, y, z, turn about Z). All of it is `leaf`, so the triangles are only a cap."""
    add(CUT, name, None, 200, sources=[dict(src="c:" + c, move=(x, y, z), rot=r) for c, x, y, z, r in things], leaf="card", leaves=[(1, 400), (1, 260), (1, 160)], box=False, **more)


cards("PlasticCrate03", ("crate", 0, 0, 0, 0), grade=dict(sat=0.75, gain=0.82))
cards("WickerBasket01", ("wicker", 0, 0, 0, 0))
cards("PlasticBasket_1", ("basket_big", 0, 0, 0, 0), grade=dict(sat=0.8))
cards("PlasticBasket_2", ("basket_blue", 0, 0, 0, 0), grade=dict(sat=0.8))
cards("PlasticBasket_3", ("basket_green", 0, 0, 0, 0), grade=dict(sat=0.8))
cards("PlasticBasket_4", ("basket_big", 0, 0, 0, 3), ("basket_big", 0.01, 0.006, 0.075, -2), ("basket_blue", 0.012, 0.0, 0.17, 5))
for _n, _c in (("TreeSmall02", "tree_small"), ("IslandTree02", "tree_island")):
    add("HqTree", _n, "c:" + _c, 1600, leaf="card", leaves=[(1, 1600), (0.6, 960), (0.15, 240)], den=450, mid=0.14, far=0.04, stout=0.05, firm=True)
add("HqCut", "FanStanding", None, 1500, sources=[dict(src="s:electric-fan"), dict(src="c:fan_cage")], rot=(90, 0, 0), size=("z", 0.95), edit=unwired, leaf="card", leaves=[(1, 192), (1, 192), (1, 96)], mid=0.34, far=0.12)
add("HqCut", "PlasticBroom", "p:plastic_broom", 700, leaf="bristles", leaves=leaves(700, 0.4, 0.15), on="free", box=False, rot=180)
add("HqCut", "WoodenBroom", "p:wooden_broom", 700, leaf="bristles", leaves=leaves(700, 0.4, 0.15), on="free", box=False)

# --- street: what stands about in every alley
A = "HqStreetA"
add(A, "ConcreteRoadBarrier", "p:concrete_road_barrier", 1800, den=560)
add(A, "ConcreteRoadBarrier02", "p:concrete_road_barrier_02", 1500, den=560)
add(A, "UtilityBox01", "p:utility_box_01", 1600)
add(A, "UtilityBox02", "p:utility_box_02", 1700)
add(A, "PowerBox01", "p:power_box_01", 2600, on="wall")
add(A, "PortableGenerator", "p:portable_generator", 5000, skip="_glass")
add(A, "OldTyre", "p:old_tyre", 1000, on="free", box=False)
add(A, "WoodenCrate01", "p:wooden_crate_01", 1200)
add(A, "SecurityCamera01", "p:security_camera_01", 1300, skip="_glass", on="wall", den=800)
add(A, "SecurityCamera02", "p:security_camera_02", 1200, skip="_glass", on="wall", den=800)
add(A, "VintageSuitcase_1", "p:vintage_suitcase", 1500, take="_01_", on="free", grade=dict(colour=(0.30, 0.20, 0.12), contrast=0.7))
add(A, "VintageSuitcase_2", "p:vintage_suitcase", 1500, take="_02_", on="free")
add(A, "WoodenLadder", "p:wooden_ladder", 1500)
add(A, "HandTruck", "p:hand_truck", 3000)
add(A, "CementBag", "p:cement_bag", 700)
add(A, "Dustpan", "p:dustpan", 700, box=False)
add(A, "GardenHoseWallMounted01", "p:garden_hose_wall_mounted_01", 1900, on="wall")
add(A, "StreetRat", "p:street_rat", 900, size=("y", 0.32), den=1400, box=False)
add(A, "IndustrialPasticContainer", "p:industrial_pastic_container", 1300, grade=dict(sat=0.62, dirt=0.5))

# --- street: cans, bins, pots and hand tools
B = "HqStreetB"
add(B, "MetalTrashCan_1", "p:metal_trash_can", 2200, skip="rust", den=520)
add(B, "MetalTrashCan_2", "p:metal_trash_can", 2200, take="rust", den=520)
add(B, "Barrel02", "p:Barrel_02", 1000, grade=dict(sat=0.68, dirt=0.5))
add(B, "Barrel03", "p:barrel_03", 1000)
add(B, "BarrelStove", "p:barrel_stove", 1500, den=520)
add(B, "SmallLpgTank", "p:small_lpg_tank", 1500, den=850)
add(B, "MetalJerrycan", "p:metal_jerrycan", 1300)
add(B, "MetalJerrycanGreen", "p:metal_jerrycan_green", 1300)
add(B, "PlasticJerrycan", "p:plastic_jerrycan", 1300)
add(B, "PlasticBottleGallon", "p:plastic_bottle_gallon", 700)
add(B, "OilTin", "p:oil_tin", 600)
add(B, "PlanterBox01", "p:planter_box_01", 1400, den=560)
add(B, "PlanterBox03", "p:planter_box_03", 1800, den=560)
add(B, "PlanterPotClay", "p:planter_pot_clay", 700)
add(B, "WateringCanMetal01", "p:watering_can_metal_01", 1300)
add(B, "WetFloorSign01", "p:WetFloorSign_01", 228, box=False)
add(B, "TirePump", "p:tire_pump", 1000, box=False)
add(B, "RustedSpade01", "p:rusted_spade_01", 700, on="free", box=False)
add(B, "RustedWheelRim01", "p:rusted_wheel_rim_01", 1000, on="free", box=False)
add(B, "BoltCutters01", "p:bolt_cutters_01", 700, on="free", box=False)
add(B, "Crowbar01", "p:crowbar_01", 400, on="free", box=False)
add(B, "Sledgehammer01", "p:sledgehammer_01", 500, on="free", box=False)

# --- street: workshops, lamps, large things
C = "HqStreetC"
add(C, "CoveredCar", "p:covered_car", 6000, den=340)
add(C, "ToolCart", "p:tool_cart", 3500)
add(C, "MetalToolChest", "p:metal_tool_chest", 2200, far=0.2)
add(C, "MetalToolbox", "p:metal_toolbox", 1500)
add(C, "OldMilitaryCrate_1", "p:old_military_crate", 1600, take="_(lid|loop|latch)_a|crate_a", skip="cloth")
add(C, "OldMilitaryCrate_2", "p:old_military_crate", 2200, take="_(lid|loop|latch|cloth)_b|crate_b")
add(C, "OldMilitaryCompressor", "p:old_military_compressor", 7000, skip="_glass", rot=180, den=520)
add(C, "PortableSearchlight", "p:portable_searchlight", 1200, skip="_glass", den=900)
add(C, "SecurityLight", "p:security_light", 1100, glass="_glass", glow=("_bulb", "GlowWarm"), on="wall")
_chain = [("rod", x * 0.2115, 0, -0.02, x * 0.1275, 0, -0.525, 0.007) for x in (-1, 1)]
add(C, "CagedHangingLight", None, 2400, sources=[dict(src="p:caged_hanging_light", without=[(-0.23, -0.015, -0.535, 0.23, 0.015, -0.015)]), dict(flat=("#6b6862", 0.5, 1), shapes=_chain)], far=0.16, on="hang")
for i, k in enumerate(("standing_double_a", "floor_double_a", "floor_single_b")):
    add(C, f"FloodLights_{i + 1}", "p:flood_lights", 3000 if not i else 1500, take=f"_{k}_", skip="cable", glass="_glass", mid=0.4, far=0.2)
SB = "p:modular_street_seating"                    # the kit lies apart: pushed together into one bench
add(C, "ModularStreetSeating", None, 3000, sources=[dict(src=SB, take="/(crossbar|seat|seat_back)\\|", move=(1.16, 0, 0)), dict(src=SB, take="/back_support_r", move=(1.21, 0, 0)), dict(src=SB, take="/back_support_l", move=(1.11, 0, 0)),
    *[dict(src=SB, take="/legs_double", move=(x, 0, 0)) for x in (-0.98, 0.98)], *[dict(src=SB, take="/arm_rest_01", move=(x, 0, -0.1)) for x in (1.34, 3.30)]])

# --- rooms: painted and worn wood, electric things
H = "HqHomeA"
add(H, "Television01", "p:Television_01", 1400)
add(H, "Television02", "p:television_02", 1400)
add(H, "VintageRadioTransceiver", "p:vintage_radio_transceiver", 3500, far=0.14)
add(H, "Boombox", "p:boombox", 1500)
add(H, "CeilingFan", "p:ceiling_fan", 1800, on="hang", den=520)
add(H, "WallClock", "p:wall_clock", 900, skip="_glass", on="wall")
add(H, "PaintedWoodenCabinet", "p:painted_wooden_cabinet", 1700)
add(H, "PaintedWoodenCabinet02", "p:painted_wooden_cabinet_02", 966, size=("z", 2.1))
add(H, "PaintedWoodenChair01", "p:painted_wooden_chair_01", 724, grade=dict(dirt=0.6))
add(H, "PaintedWoodenChair02", "p:painted_wooden_chair_02", 1246, size=("z", 1.0))
add(H, "PaintedWoodenStool", "p:painted_wooden_stool", 676)
add(H, "WoodenBookshelfWorn", "p:wooden_bookshelf_worn", 1800, far=0.27, den=520)
add(H, "DrawerCabinet", "p:drawer_cabinet", 2600, far=0.28, den=520, grade=dict(tint=(0.5, 0.41, 0.34)))  # new plywood, stained like old wood
add(H, "WoodenStool01", "p:wooden_stool_01", 900)
_strips = [(a, 0.655, b, 0.98) for a, b in ((0.012, 0.108), (0.118, 0.218), (0.226, 0.332), (0.36, 0.45), (0.46, 0.562), (0.574, 0.678))]
_slats = [("box", -0.425, y / 1000, 0.474, 0.425, y / 1000 + 0.142, 0.494) for y in range(-921, 800, 212)]        # boards instead of 45,000 triangles of springs
add(H, "OldBedFrame", None, 2600, sources=[dict(src="p:old_bed_frame", without=[(-0.43, -0.935, 0.3, 0.44, 0.935, 0.7)]), dict(skin="p:wooden_crate_01#0", patch=_strips, shapes=_slats)], far=0.15)

# --- rooms: dark carved wood, shelves, the barber's chair
I = "HqHomeB"
add(I, "ChineseArmchair", "p:chinese_armchair", 2200, size=("z", 1.18))
add(I, "ChineseCabinet", "p:chinese_cabinet", 3000, size=("z", 2.2), den=560)
add(I, "ChineseCommode", "p:chinese_commode", 2700, size=("x", 1.9))
add(I, "ChineseSofa", "p:chinese_sofa", 704, den=560)
add(I, "ChineseTeaTable", "p:chinese_tea_table", 1800)
add(I, "ChineseConsoleTable", "p:chinese_console_table", 2400)
add(I, "ChineseStool", "p:chinese_stool", 900, size=("z", 0.48))
add(I, "BarberShopChair01", "p:BarberShopChair_01", 3000)
add(I, "SteelFrameShelves01", "p:steel_frame_shelves_01", 1800, size=("z", 1.9), far=0.14)
add(I, "SteelFrameShelves02", "p:steel_frame_shelves_02", 1800, far=0.14)
add(I, "WoodenDisplayShelves01", "p:wooden_display_shelves_01", 1600, rot=-90, den=520)
add(I, "DoorOld", "s:old-door", 2200, take="/01/", size=("z", 2.15), den=560)

# --- rooms: kitchen, laundry, small things, pictures
J = "HqHomeC"
ALU = dict(sat=0.12, gain=0.80)
add(J, "BrassPot01", "p:brass_pot_01", 900, grade=ALU)
add(J, "BrassPan01", "p:brass_pan_01", 800, grade=ALU)
add(J, "PotEnamel01", "p:pot_enamel_01", 1100)
add(J, "CeramicVase01", "p:ceramic_vase_01", 700)
for k in (1, 2):
    add(J, f"HangingPictureFrame01_{k}", None, 500, sources=[dict(src="p:hanging_picture_frame_01", skip="_glass", look=str(k))], on="wall", box=False)
    add(J, f"HangingPictureFrame02_{k}", None, 600, sources=[dict(src="p:hanging_picture_frame_02", skip="_glass", look=str(k))], on="wall", box=False)
add(J, "PlasticThermos", "p:plastic_thermos", 1000)
add(J, "AlarmClock01", "p:alarm_clock_01", 1200, skip="_Glass", mid=0.33, far=0.3)
add(J, "CassettePlayer", "p:cassette_player", 900, skip="_flap", on="free", box=False)
add(J, "RubberBoots_1", "p:rubber_boots", 1200, skip="_dirt", box=False)
add(J, "RubberBoots_2", "p:rubber_boots", 1200, take="_dirt", box=False)
add(J, "VintageOilLamp", "p:vintage_oil_lamp", 1000, skip="_glass|_flame")
add(J, "Lantern01", "p:Lantern_01", 1500, skip="_glass")
add(J, "ThrowPillows01_1", "p:throw_pillows_01", 500, take="pillow01", box=False)
add(J, "ThrowPillows01_2", "p:throw_pillows_01", 500, take="pillow02", box=False)
add(J, "WashingMachine", "s:washing-machine", 2300, skip="cable_low", rot=90, size=("z", 0.85))
add(J, "RiceCooker", None, 1500, sources=[dict(src="s:rice-cooker", skip="Uchibuta|TottePlastic", paint={2: ("#5a5650", 0.45, 0), 4: ("#23302c", 0.25, 0)})], size=("z", 0.35))
add(J, "FridgeOld", "s:old-fridge", 2300, skip="_Element_", rot=-90, size=("z", 1.45))
add(J, "SewingMachine", "s:treadle-sewing-machine", 5000, rot=90, den=800)
add(J, "PlasticBasin", "s:plastic-basin", 500, size=("x", 0.45), grade=dict(sat=0.7), box=False)
add(J, "IncenseBurner", "s:incense-burner", 1400, size=("z", 0.35), box=False)
add(J, "FlipFlops", None, 700, sources=[dict(src="s:flip-flops", move=(-0.19, 0, 0)), dict(src="s:flip-flops", rot=17, move=(0.06, 0.03, 0))], size=("y", 0.29), box=False)
add(J, "LanternRound", "s:round-lantern", 900, on="hang")
add(J, "LanternPaper", "s:paper-lantern", 800, on="hang", size=("z", 0.75))

# --- market: a small page, these are bought by the kilo
M = "HqMarket"
add(M, "Bananas_1", "p:bananas", 700, take="_bunch", box=False)
add(M, "Bananas_2", "p:bananas", 220, take="_a\\|", box=False)
for n, k, t, z, half, far in (("FoodLychee01", "food_lychee_01", 240, None, 0.5, 0.36), ("FoodLime01", "food_lime_01", 300, None, 0.5, 0.3), ("FoodGinger01", "food_ginger_01", 500, 0.17, 0.42, 0.24),
                              ("FoodPomegranate01", "food_pomegranate_01", 420, None, 0.45, 0.28), ("FoodPearsAsian01", "food_pears_asian_01", 800, 0.085, 0.5, 0.3), ("SweetPotato", "sweet_potato", 200, 0.15, 0.5, 0.3),
                              ("YellowOnion", "yellow_onion", 240, None, 0.55, 0.32)):
    add(M, n, "p:" + k, t, box=False, mid=half, far=far, **(dict(size=("z", z)) if z else {}))
add(M, "WickerBasket02", "p:wicker_basket_02", 1500, box=False)
add(M, "PlasticContainer", "p:plastic_container", 1500, den=360)
add(M, "WoodenCuttingBoard", "p:wooden_cutting_board", 320, box=False)
add(M, "FishKnife", "p:fish_knife", 260, on="free", box=False)
add(M, "MetalJug", "p:metal_jug", 800, box=False)
GLASS = {0: ("#2b1a0c", 0.12, 0), 4: ("#8d8a5e", 0.12, 0), 7: ("#5f6f6c", 0.12, 0), 10: ("#16301c", 0.12, 0)}
for i, k in enumerate(("bordeaux", "alsace", "burgundy", "champagne")):
    add(M, f"WineBottles01_{i + 1}", None, 900, edit=proud(1, "#3", "#6", "#9", "#11"), sources=[dict(src="p:wine_bottles_01", take=k, skip="_wine_(red|clear|light)", paint=GLASS)], box=False)
for k, t in (("Pomegranate", 220), ("Banana", 200), ("Apple", 200), ("Peach", 200), ("Cut Yellow Peach", 260), ("Decorative Gourd", 320), ("Mandarin Orange", 200), ("Watermelon", 320), ("Pumpkin", 420), ("Mango", 220), ("Red Pear", 220)):
    add(M, "Fruit_" + k.replace(" ", ""), "s:fruit-pack", t, take=f"RootNode/{k}/", box=False)

# --- on wheels, and what hangs high above the street
V = "HqVehicles"
add(V, "MotorbikeCub", "s:super-cub", 11000, size=("y", 1.86), den=620, mid=0.27, wheels=True)      # level 1 below 3000: that is what a row of bikes gets
_stem = dict(flat=("#23262a", 0.4, 0.7), shapes=[("rod", 39.4, -38.6, 296, 38.6, -40.2, 309, 1.0)])                   # the scan lost the stem of the mirror
add(V, "ScooterOld", "s:scooter-ds50", 7000, plus=[_stem], rot=90, size=("y", 1.75), den=700)
add(V, "BusAbandoned", "s:abandoned-bus", 12000, rot=-90, size=("y", 7.98), den=260, mid=0.49, seams=True)
for i, k in enumerate(("New_3", "Rusty_4")):
    add(V, f"BicycleOld_{i + 1}", "s:bicycles", 5500, take=f"Bicycle_{k}/", rot=90, size=("y", 1.8), den=560)
_spokes = [("rod", x, -740 + 7 * math.cos(a), 75 + 7 * math.sin(a), x, -740 + 62 * math.cos(a + 0.12 * t), 75 + 62 * math.sin(a + 0.12 * t), 1.1) for x in (-86.6, 86.6) for i in range(16) for a, t in ((i * math.pi / 8, (-1) ** i),)]
add(V, "FoodCart", None, 7800, sources=[dict(src="s:street-food-cart", skip="glass_0|translucent|Cylinder\\.005/|Cube\\.034/|eggo\\.018/|sosig\\.010/", paint={4: ("#d9d0ba", 0.3, 0)}), dict(flat=("#8c8a84", 0.45, 1), shapes=_spokes)],
    rot=90, size=("x", 2.3), den=640)
CONCRETE = dict(sat=0.14, gain=1.25, dirt=0.5)                       # wooden poles in the source; ours are cast
for i, k in enumerate(("01", "02", "08")):
    add(V, f"UtilityPoles_{i + 1}", "s:street-lights-pack", 1600, take=f"/pillar_{k}/", size=("z", 7.6), den=240, grade=CONCRETE)
add(V, "PoleTransformer", "s:pole-transformer", 3000, rot=-90, on="wall")
add(V, "LoudspeakerHorn", "s:horn-loudspeaker", 1500, take="/Horn_Speaker/", on="wall", size=("d", 0.55), den=800)
add(V, "BreakerPanel", "s:breaker-panel", 2600, skip="_Glass_", on="wall", den=560)
