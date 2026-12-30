"""Where everything of the karaoke house stands and which lamps are baked: PLACES and LIGHTS. No Blender import.

Read by karaoke_preview.py, which draws the house from it, and by karaoke_export.py, which writes both lists into
EnvKit_Karaoke.json for KaraokeArt.cs. Metres of a stage: x to the east, z to the north, y up; yaw as in Unity (0 looks north).
"""
import math

import karaoke_plan as K

PLACES, LIGHTS, MARKS = [], [], []
FACING = {"N": 180, "S": 0, "E": -90, "W": 90}          # a thing on that wall looks into the room


def zone_of(x, z):
    return next((n for n, x0, x1, z0, z1 in K.ROOMS if x0 <= x <= x1 and z0 <= z <= z1), "G0" if z < K.SOUTH else "G9")


def put(piece, x, z, yaw=0.0, y=0.0, scale=1.0, swap=None, zone=None, tilt=0.0, roll=0.0):
    """swap: {material of the piece: other material}, names without M_Env_."""
    PLACES.append(dict(piece=piece, zone=zone or zone_of(x, z), x=round(x, 3), y=round(y, 3), z=round(z, 3), yaw=round(yaw % 360, 1), tilt=round(tilt, 1), roll=round(roll, 1), scale=scale, swap=swap or {}))


def hang(piece, zone, side, t, y=0.0, off=0.0, yaw=0.0, **k):
    """On a wall. t: x or z along it, off: metres away from it."""
    _, x0, x1, z0, z1 = K.room(zone); w = K.WALL / 2 + off
    x, z = {"N": (t, z1 - w), "S": (t, z0 + w), "E": (x1 - w, t), "W": (x0 + w, t)}[side]
    put(piece, x, z, FACING[side] + yaw, y, zone=zone, **k)


def floor_mark(material, x, z, yaw, w, h, zone=None):
    """A stain on the floor; the top of its picture points along the yaw."""
    MARKS.append(dict(material=material, zone=zone or zone_of(x, z), x=round(x, 3), y=0.0, z=round(z, 3), yaw=round(yaw % 360, 1), pitch=90.0, turn=0.0, w=w, h=h))


def wall_mark(material, zone, side, t, y, w, h, turn=0.0):
    """A stain on a wall; y is the middle of the picture."""
    _, x0, x1, z0, z1 = K.room(zone); q = K.WALL / 2; x, z = {"N": (t, z1 - q), "S": (t, z0 + q), "E": (x1 - q, t), "W": (x0 + q, t)}[side]
    MARKS.append(dict(material=material, zone=zone, x=round(x, 3), y=round(y, 3), z=round(z, 3), yaw=float((FACING[side] + 180) % 360), pitch=0.0, turn=turn, w=w, h=h))


BRIGHT = 2.0                                                # of every lamp in the house except the strips of the ceiling recesses


def lamp(kind, x, y, z, colour, value, zone=None, yaw=0.0, pitch=90.0, w=0.0, h=0.0, reach=8.0, angle=0.0, live=False, gain=None):
    """kind: rect, point or spot. value: radiance of a rectangle, Unity's intensity of the others. pitch 90 looks down."""
    value = round(value * (gain or (1.0 if zone == "G0" else BRIGHT)), 3)
    LIGHTS.append(dict(kind=kind, zone=zone or zone_of(x, z), x=round(x, 3), y=round(y, 3), z=round(z, 3), yaw=round(yaw, 1), pitch=round(pitch, 1), w=round(w, 3), h=round(h, 3), colour=colour, value=value, reach=reach, angle=angle, live=live))


def strip(a, b, y, colour, value, pitch, zone, w=0.05, cut=0.0, gain=None):
    """A diode strip from a to b (x, z); it throws its light to the left of the way, up or down by the pitch."""
    dx, dz = b[0] - a[0], b[1] - a[1]
    lamp("rect", (a[0] + b[0]) / 2, y, (a[1] + b[1]) / 2, colour, value, zone, math.degrees(math.atan2(-dz, dx)), pitch, math.hypot(dx, dz) - cut, w, gain=gain)


def chords(line, slack):
    """Few straight pieces that follow a line no further away than slack."""
    if len(line) < 3:
        return line
    a, b = line[0], line[-1]; d = math.dist(a, b)
    off = [math.dist(a, p) if d < 1e-9 else abs((b[0] - a[0]) * (a[1] - p[1]) - (a[0] - p[0]) * (b[1] - a[1])) / d for p in line]
    i = max(range(len(line)), key=off.__getitem__)
    return [a, b] if off[i] < slack else chords(line[:i + 1], slack)[:-1] + chords(line[i:], slack)


SIDES = {"R1": 64, "R4": 72, "R5": 96, "L": 64, "C1": 56, "C2": 56}          # corners of the recess's outline in karaoke_house.py, elsewhere 48


def lip(zone):
    """Distance of the lip from the middle of the recess for an angle, as the mesh has it: straight from corner to corner."""
    t = K.TRAYS[zone]; _, x0, x1, z0, z1 = K.room(zone); (mx, my), n = t["middle"], SIDES.get(zone, 48); hx, hz = (x1 - x0 - K.WALL) / 2 - t["wash"], (z1 - z0 - K.WALL) / 2 - t["wash"]
    ang = sorted({round(2 * math.pi * i / n - math.pi, 6) for i in range(n)} | {round(math.atan2(y - my, x - mx), 6) for x in (-hx, hx) for y in (-hz, hz)})
    ang.append(ang[0] + 2 * math.pi)
    def r(a):
        a = (a - ang[0]) % (2 * math.pi) + ang[0]; k = max(i for i in range(len(ang) - 1) if ang[i] <= a + 1e-9); b, c = ang[k], ang[k + 1]; p, q = t["shape"](b), t["shape"](c)
        return p * q * math.sin(c - b) / (p * math.sin(a - b) + q * math.sin(c - a))
    return r


def tray(zone, colour, value, wash=None, wash_value=0.0, sides="SNEW", pitch=-40.0, dead=(), slack=0.11):
    """The strips along the lip of a ceiling recess, and those that wash the walls. dead: numbers of strips that went out.
    They lie right above the tube one sees, where nothing covers them: the slot behind the lip is too narrow for straight pieces."""
    t = K.TRAYS[zone]; _, x0, x1, z0, z1 = K.room(zone); cx, cz = (x0 + x1) / 2, (z0 + z1) / 2; (mx, my), edge = t["middle"], lip(zone)
    def at(a):
        r = edge(a) - 0.04; return cx - mx - math.cos(a) * r, cz - my - math.sin(a) * r
    if colour:
        line = [at(math.pi * i / 180) for i in range(361)]; ends = chords(line, slack); i = 0
        for k, (p, q) in enumerate(zip(ends, ends[1:])):
            j = len(line) - 1 if k == len(ends) - 2 else line.index(q, i + 1)
            if k not in dead and math.dist(p, q) > 0.22:
                d = math.dist(p, q); nx, nz = (p[1] - q[1]) / d, (q[0] - p[0]) / d          # towards the middle of the recess
                m = max((s[0] - p[0]) * nx + (s[1] - p[1]) * nz for s in line[i:j + 1])       # where the lip bends inwards the straight piece would cross it
                strip((p[0] + nx * m, p[1] + nz * m), (q[0] + nx * m, q[1] + nz * m), t["zb"] + 0.045, colour, value, pitch, zone, 0.05, 0.02, 1.0)
            i = j
    if wash:
        hx, hz = (x1 - x0) / 2 - K.WALL / 2 - 0.045, (z1 - z0) / 2 - K.WALL / 2 - 0.045
        c = {"S": ((cx + hx, cz - hz), (cx - hx, cz - hz)), "W": ((cx - hx, cz - hz), (cx - hx, cz + hz)), "N": ((cx - hx, cz + hz), (cx + hx, cz + hz)), "E": ((cx + hx, cz + hz), (cx + hx, cz - hz))}
        for s in sides:
            strip(*c[s], t["zw"] - 0.02, wash, wash_value, 78, zone, 0.05, 0.1)


PINK, VIOLET, BLUE, CYAN, AMBER, RED, WARM, COOL, TUBE = "#FF3C9E", "#A24DFF", "#3A78FF", "#2FE0FF", "#FFC23A", "#FF3020", "#FFB877", "#DCE6FF", "#D9F2EA"
T = K.CEILING                                             # where the solid ceiling begins


def spot(x, z, colour, value, y=2.72, angle=95.0, live=False, reach=6.0, zone=None):
    """A lamp in the ceiling that throws its light down."""
    lamp("spot", x, y, z, colour, value, zone, 0.0, 90.0, reach=reach, angle=angle, live=live)


def tube_lamp(x, z, yaw=0.0, y=2.88, value=2.2, colour=TUBE, piece="Lamp_Tube", zone=None):
    """A tube under the flat ceiling of a room the guests do not see. It throws its light down: a bare point burns a white spot into the ceiling and leaves the floor dark."""
    put(piece, x, z, yaw, y, tilt=90.0, zone=zone); lamp("rect", x, y - 0.12, z, colour, value * 42, zone, yaw, 90.0, 1.2, 0.28, 10.0, gain=1.0)


def glow(zone, x, z, w, d, colour, value, y=2.79, reach=7.0):
    """What a bright recess throws down into its room: a wide soft lamp in its opening. It shows the seats, the table and the walls."""
    lamp("rect", x, y, z, colour, value, zone, 0.0, 90.0, w, d, reach, gain=1.0)


def door_light(zone, side, t, colour, value=24.0):
    """The glow of the neon round a door: three strips that look into the corridor."""
    _, x0, x1, z0, z1 = K.room(zone); w = K.WALL / 2 + 0.13; yaw = FACING[side]
    at = lambda s: {"E": (x1 - w, s), "W": (x0 + w, s), "N": (s, z1 - w), "S": (s, z0 + w)}[side]
    for d in (-0.915, 0.915):
        lamp("rect", at(t + d)[0], 1.3, at(t + d)[1], colour, value, zone, yaw, 0.0, 0.05, 2.2, 5.0)
    lamp("rect", at(t)[0], 2.52, at(t)[1], colour, value, zone, yaw, 35.0, 1.7, 0.05, 5.0)


def television(zone, side, t, cell, colour, value, y=1.52, piece=None, w=1.22):
    hang(piece or "Kr_TV_%d" % cell, zone, side, t, y, 0.012)
    if colour:
        _, x0, x1, z0, z1 = K.room(zone); q = K.WALL / 2 + 0.13; x, z = {"N": (t, z1 - q), "S": (t, z0 + q), "E": (x1 - q, t), "W": (x0 + q, t)}[side]
        lamp("rect", x, y, z, colour, value, zone, FACING[side], 0.0, w * 0.9, w * 0.5, 7.0)


# --- the house: shells, trims, frames, holes ---------------------------------------------------------------

PAINT = {"R5": {"KrPaintNavy": "KrPaintSky"}, "C3": {"KrLacquerBlack": "KrLacquerPurple"}}          # a day in the cloud of the families; walls one can see
for name, x0, x1, z0, z1 in K.ROOMS:
    put("Kr_Shell_" + name, (x0 + x1) / 2, (z0 + z1) / 2, zone=name, swap=PAINT.get(name)); put("Kr_Trim_" + name, (x0 + x1) / 2, (z0 + z1) / 2, zone=name)

HOLES = {(22.5, "x", -9.4): "R1R2", (22.5, "x", 2.8): "R3R4", (30, "x", -8.8): "R2T", (39.6, "x", -2.7): "R5R6", (39.6, "x", 9.4): "R7R8", (5, "z", 18.2): "R3W", (-5.3, "z", 44.5): "R6K"}
for axis, doors in (("x", K.DOORS_X), ("z", K.DOORS_Z)):
    for line, a, b, top in doors:
        if line in (K.SOUTH, K.NORTH):
            continue                                       # the front has its own, the back those of the kit
        t = (a + b) / 2; x, z = (t, line) if axis == "x" else (line, t); inside = zone_of(x - 0.3, z - 0.3)
        if top < 2.2:
            put("Kr_Hole_" + HOLES[line, axis, round(t, 1)], x, z, 180 if axis == "x" else -90, zone=inside)
        else:
            put("Kr_Frame_%d_%d" % (round((b - a) * 100), round(top * 100)), x, z, 0 if axis == "x" else 90, zone=inside)

# Doors of the rooms to sing in: corridor, wall, middle of the opening, side the leaf hangs on, neon, its light.
for n, zone, side, t, hinge, neon, colour in ((1, "C1", "W", 18.2, -1, "KrNeonPink", PINK), (2, "C1", "W", 26.0, -1, "KrNeonBlue", BLUE), (3, "C1", "E", 20.2, 1, "KrNeonCyan", CYAN), (4, "C1", "E", 27.2, 1, "KrNeonWarm", WARM),
                                              (5, "C3", "W", 36.0, -1, "KrNeonYellow", AMBER), (6, "C3", "W", 43.2, -1, None, None), (7, "C3", "E", 37.6, 1, "KrNeonRed", RED), (8, "C3", "E", 41.6, -1, None, None)):
    hang("Kr_Door_Wide", zone, side, t + hinge * 1.46, 0.0, 0.105, swap={"KrLacquerBlack": "KrChar", "KrChesterBlack": "KrChar"} if n == 8 else None)
    hang("Kr_Blade_%d" % n, zone, side, t - hinge * 1.02, 2.36, 0.05)
    if neon:
        hang("Kr_Neon_Door", zone, side, t, 0.0, 0.085, swap={"KrNeonPink": neon} if neon != "KrNeonPink" else None); door_light(zone, side, t, colour)

# --- lamps of the ceilings ------------------------------------------------------------------------------------

tray("R1", PINK, 90, VIOLET, 45); tray("R2", BLUE, 95, CYAN, 40); tray("R3", CYAN, 60, BLUE, 30, "SW", dead=(0, 1)); tray("R4", WARM, 70, WARM, 45); tray("R5", "#FFF0D2", 42, "#FFE2B4", 18, slack=0.25); tray("R7", RED, 60, RED, 14, "W", dead=(2,))
tray("L", PINK, 80, VIOLET, 40); tray("C1", PINK, 80, VIOLET, 45); tray("C2", BLUE, 90, VIOLET, 40)
glow("R1", -8.65, 18.6, 3.2, 2.4, "#FFC2DC", 2.2); glow("R2", -8.65, 26.25, 3.4, 3.6, "#D0E0FF", 2.6); glow("R3", 1.6, 18.2, 3.4, 3.0, "#D2F4FF", 2.8); glow("R5", -1.65, 36.45, 3.2, 2.6, "#FFF4DE", 0.9); glow("R7", 8.6, 36.45, 3.0, 2.6, "#FFC2AC", 2.5)
glow("R4", 3.35, 26.25, 6.2, 3.2, "#FFE0B4", 1.9, reach=9.0)
for x_ in (-3.9, 1.0):
    glow("L", x_, 11.0, 3.4, 3.2, "#FFCCE2", 2.0)
for z_ in (18.8, 26.2):
    glow("C1", -3.65, z_, 0.9, 5.6, "#FFC6E2", 2.6)
for x_ in (-0.6, 7.3):
    glow("C2", x_, 31.65, 6.4, 0.9, "#CADCFF", 2.6)
for z_ in (36.4, 42.6):
    glow("C3", 3.65, z_, 1.6, 4.6, "#D0EAFF", 2.0, 2.94)
for s in (-1, 1):                                          # the cornices of C3 light their ceiling
    x = 3.65 + s * 1.38; strip((x, 33.5) if s > 0 else (x, 45.8), (x, 39.5) if s > 0 else (x, 39.8), 2.70, CYAN, 85, -52, "C3"); strip((x, 39.8) if s > 0 else (x, 39.5), (x, 45.8) if s > 0 else (x, 33.5), 2.70, CYAN if s > 0 else VIOLET, 85, -52, "C3")

# --- lobby --------------------------------------------------------------------------------------------------------

put("Kr_Desk", 2.2, 13.2, 180); put("Kr_Desk_Things", 2.2, 13.2, 180, 1.118); put("Kr_Drinks", 2.6, 14.62, 180); hang("Kr_Logo", "L", "N", -0.62, 1.72)
put("Kr_Aquarium", -7.55, 8.75, 90); put("Kr_Aquarium_Spill", -6.75, 8.7, 90); put("Kr_Sofa_2", -4.4, 7.62, 0, swap={"KrLeatherBlack": "KrLeatherRed", "KrChesterBlack": "KrChesterRed"}); put("Hq_ModernCoffeeTable01", -4.4, 8.72, 0); put("Kr_Beer_Lobby", -0.05, 13.3, 180)
put("Hq_PachiraAquatica01_3", 4.35, 7.7, 40, scale=0.9); put("Hq_PottedPlant02", -5.75, 7.75, 0); put("Shrine", -7.55, 13.9, 90, scale=1.0); put("Hq_BarChairRound01", 0.6, 12.2, 30, 0.24, tilt=90.0); put("Hq_BarChairRound01", 3.4, 12.35, 200)
hang("Kr_Poster_2", "L", "E", 9.4, 1.72, 0.03)
hang("Kr_Fire_Rules", "L", "S", 4.2, 1.6, 0.03); hang("Kr_Poster_1", "L", "S", -6.6, 1.7, 0.03); television("L", "S", -3.4, 6, "#C08AFF", 2.2, 1.85); hang("Kr_Rules", "L", "W", 12.95, 1.62, 0.03)
put("Kr_Exit", -3.65, 14.4, 0, 2.78)
spot(1.2, 11.9, WARM, 1.6, live=True); spot(3.4, 12.0, WARM, 1.2); spot(-4.4, 9.2, WARM, 1.1); spot(0.9, 8.8, "#FFE4CC", 1.3); lamp("rect", -0.62, 1.75, 14.62, "#FF7AC2", 5.0, "L", 180, 0, 2.2, 1.0); lamp("point", -7.0, 0.55, 13.9, "#FF4A2A", 0.35, "L", reach=3.0); lamp("rect", 2.6, 1.4, 14.36, VIOLET, 3.0, "L", 180, 0, 3.2, 1.2); lamp("rect", -7.2, 1.05, 8.75, "#3FA0FF", 3.0, "L", 90, 0, 1.7, 0.5)

# --- corridors ------------------------------------------------------------------------------------------------------

hang("Kr_Poster_1", "C1", "W", 21.3, 1.75, 0.03); hang("Kr_Poster_2", "C1", "E", 18.55, 1.75, 0.03); hang("Kr_Poster_3", "C1", "E", 23.72, 1.75, 0.03); hang("Kr_Rules", "C1", "W", 23.55, 1.65, 0.03); hang("Kr_Fire_Rules", "C1", "E", 25.62, 1.75, 0.03); put("Hq_KoreanFireExtinguisher01", -2.33, 25.62, -90)
hang("Kr_Exit_Plan", "C1", "E", 16.55, 1.65, 0.03); put("Kr_Exit", -3.65, 28.9, 0, 2.78); put("Kr_Fallen_Bottles", -3.2, 22.6, 30); put("Kr_Confetti", -4.5, 18.3, 90); put("Kr_Vent", -3.65, 24.2, 10, 2.80)
hang("Kr_Led_Hello", "C2", "S", 3.2, 2.25, 0.03); hang("Kr_Neon_Hat", "C2", "N", -1.55, 1.75, 0.02); hang("Kr_Menu_Box", "C2", "S", 0.1, 1.68, 0.03); hang("Kr_Poster_3", "C2", "N", 8.0, 1.75, 0.03); television("C2", "S", 6.4, 6, "#C08AFF", 2.5, 1.8); hang("Kr_Hose_Box", "C2", "N", 6.35, 1.25, 0.02)
put("Kr_Exit", 3.65, 32.0, 0, 2.78)
put("Kr_Fallen_Bottles", 0.8, 31.9, 200); put("Kr_Sofa_Loose", 6.9, 30.75, 30, swap={"KrLeatherBlack": "KrLeatherPink"}); hang("Kr_Label_Staff", "C2", "S", 8.35, 1.95, 0.05)
hang("Kr_Repair_Note", "C3", "W", 40.9, 1.62, 0.03); hang("Kr_Poster_2", "C3", "W", 39.3, 1.75, 0.03); hang("Kr_NoSmoke", "C3", "E", 39.8, 1.75, 0.03); hang("Kr_Poster_1", "C3", "E", 34.9, 1.75, 0.03); put("Kr_Exit", 3.65, 44.9, 0, 2.94); put("Kr_Fallen_Bottles", 4.4, 39.6, 80)
spot(-3.65, 18.9, "#FFD9E8", 1.5, live=True); spot(-3.65, 27.2, "#E6D8FF", 1.4); spot(3.4, 31.65, "#D8E4FF", 1.5, live=True); spot(-3.2, 31.65, "#E0D4FF", 1.2); spot(8.6, 31.65, "#D8E4FF", 1.2); spot(3.65, 37.2, "#D4F4FF", 1.4, 2.9); spot(3.65, 42.4, "#D4F4FF", 1.5, 2.9, live=True)
lamp("rect", -1.4, 1.75, 32.9, "#FF8AC8", 4.0, "C2", 180, 0, 2.8, 1.0)

# --- 1: twenty years old ------------------------------------------------------------------------------------------------

PINK_SEAT = {"KrLeatherBlack": "KrLeatherPink", "KrChesterBlack": "KrTuftPink"}
put("Kr_Sofa_4", -11.43, 18.4, 90, swap=PINK_SEAT); put("Kr_Sofa_4b", -9, 15.57, 0, swap=PINK_SEAT); put("Kr_Sofa_Loose", -7.3, 17.1, 40, swap={"KrLeatherBlack": "KrLeatherPink"}); put("Kr_Table_24", -9.4, 17.75); put("Kr_Set_Party", -9.4, 17.75, 0, 0.45)
put("Kr_Cabinet", -6.95, 22.12, 180); television("R1", "N", -6.95, 4, "#C79BFF", 3.5); put("Kr_Selector", -5.68, 20.2, -90); hang("Kr_Speaker_Wall", "R1", "N", -7.9, 2.28, 0.03); hang("Kr_Speaker_Wall", "R1", "N", -5.75, 2.28, 0.03)
for z in (17.35, 18.85):
    hang("Kr_Tinsel", "R1", "W", z, 2.72, 0.04)
hang("Kr_Foil_20", "R1", "W", 18.1, 1.78, 0.10); hang("Kr_Banner_Bday", "R1", "S", -9.1, 1.86, 0.05); hang("Kr_Bunting", "R1", "S", -9.0, 2.66, 0.05); hang("Kr_Balloons_Corner", "R1", "W", 15.25, 2.74, 0.02); put("Kr_Balloons_Bunch", -6.1, 15.9); put("Kr_Balloons_Floor", -7.6, 19.6, 20); put("Kr_Confetti", -8.7, 19.3); put("Kr_Gifts", -6.6, 15.6, -20)
hang("Kr_Ribbon", "R1", "S", -7.35, 2.6, 0.05); hang("Kr_Ribbon", "R1", "W", 20.3, 2.6, 0.05); put("Kr_MirrorBall", -8.65, 19.0, 0, 3.02); put("Kr_Stool", -7.6, 18.6, 0, swap={"KrLeatherBlack": "KrLeatherPink"}); put("Kr_Stool", -8.5, 19.9, 30, 0.22, tilt=90.0, swap={"KrLeatherBlack": "KrLeatherPink"})
spot(-9.4, 17.9, "#FFE3EE", 1.8, 2.98); spot(-7.4, 20.6, "#FFD6EC", 1.0, 2.76)

# --- 2: the class of 12A3 ------------------------------------------------------------------------------------------------------

BLUE_SEAT = {"KrLeatherBlack": "KrLeatherBlue", "KrChesterBlack": "KrTuftBlue", "KrNeonPink": "KrNeonBlue"}
put("Kr_Sofa_6", -11.43, 26.3, 90, swap=BLUE_SEAT)
for i, z in enumerate((25.4, 26.4, 27.4)):
    put("Kr_Table_Sq", -10.15, z, (0, 180, 0)[i]); put("Kr_Set_Beer" if i != 1 else "Kr_Set_Beer_B", -10.15, z, (0, 0, 180)[i], 0.72)
put("Kr_Cabinet", -6.85, 22.9, 0); television("R2", "S", -6.85, 3, "#9FE07A", 3.0); put("Kr_Selector", -5.68, 24.1, -90, swap={"KrNeonPink": "KrNeonCyan"}); put("Kr_Beer_R2", -6.4, 29.45, 180); hang("Kr_Speaker_Wall", "R2", "S", -7.85, 2.28, 0.03); hang("Kr_Speaker_Wall", "R2", "S", -5.75, 2.28, 0.03)
hang("Kr_Banner_Class", "R2", "W", 26.3, 1.95, 0.08); put("Kr_MirrorBall", -8.65, 26.25, 0, 2.90); put("Kr_Fallen_Bottles", -8.5, 25.0, 60); put("Kr_Fallen_Bottles", -7.4, 28.3, 190)
for x, z, y, tilt in ((-9.25, 25.3, 0, 0), (-9.2, 26.5, 0, 0), (-9.0, 27.6, 0.22, 90)):
    put("Kr_Stool", x, z, 60 if tilt else 0, y, tilt=float(tilt), swap={"KrLeatherBlack": "KrLeatherBlue"})
hang("Kr_NoSmoke", "R2", "E", 28.9, 1.7, 0.06); spot(-10.0, 26.3, "#DCEBFF", 1.7, 2.90); spot(-7.4, 24.6, "#CFE4FF", 1.1, 2.90)

# --- 3: the pipe that burst -------------------------------------------------------------------------------------------------------

TEAL_SEAT = {"KrLeatherBlack": "KrLeatherTeal", "KrChesterBlack": "KrTuftTeal", "KrNeonPink": "KrNeonCyan"}
put("Kr_Sofa_4b", 1, 15.57, 0, swap=TEAL_SEAT); put("Kr_Table_24", 1.1, 17.6, 0, swap={"KrNeonPink": "KrNeonCyan"}); put("Kr_Set_Wet", 1.1, 17.6, 0, 0.45); put("Kr_Cabinet", -0.3, 22.12, 180); television("R3", "N", -0.3, 6, "#B08CFF", 2.2, piece="Kr_TV_2_Cracked"); put("Kr_Selector", -1.62, 17.6, 90, swap={"KrNeonPink": "KrNeonCyan"})
put("Kr_Water", 1.5, 18.75, 0); put("Kr_Sofa_Loose", 3.2, 19.8, 24, swap={"KrLeatherBlack": "KrLeatherTeal"}); put("Kr_Wet_Sign", -0.9, 19.0, 60); put("Kr_Fallen_Bottles", 0.4, 19.9, 0); put("Bucket_Set", 4.3, 20.5, 20); hang("Kr_Speaker_Wall", "R3", "N", -1.35, 2.28, 0.03); hang("Kr_Speaker_Wall", "R3", "N", 0.95, 2.28, 0.03); hang("Kr_Shut_Note", "R3", "W", 21.6, 1.6, 0.03)
hang("Kr_Poster_1", "R3", "E", 21.2, 1.7, 0.03); spot(1.4, 18.0, "#D2F6FF", 1.3, 2.98); lamp("point", 2.2, 2.5, 21.0, "#BFEFFF", 0.35, "R3", reach=5.0)

# --- 4: V.I.P. ----------------------------------------------------------------------------------------------------------------------------

put("Kr_Sofa_VIP", 3.6, 29.43, 180); put("Kr_Table_VIP", 3.6, 27.55); put("Kr_Set_VIP", 3.6, 27.55, 0, 0.45); put("Kr_Cabinet_VIP", 6.3, 22.92, 0); television("R4", "S", 6.3, 1, "#7FB7FF", 3.2, 1.72, "Kr_TV_Big_1", 2.17)
put("Kr_Selector", -1.62, 24.8, 90, swap={"KrNeonPink": "KrNeonWarm", "KrChrome": "KrGold"}); put("Kr_Chandelier", 3.35, 26.25, 0, 2.99); put("Hq_StageSpeaker", 8.18, 23.0, -20); hang("Kr_Speaker_Wall", "R4", "S", 4.55, 2.2, 0.06); hang("Kr_Speaker_Wall", "R4", "S", 8.05, 2.2, 0.06); hang("Kr_VIP_Box", "R4", "W", 25.6, 2.32, 0.06)
put("Hq_PottedPlant01", -1.45, 29.4, 30); put("Hq_Ottoman01", 1.4, 27.2, 20); put("Hq_Ottoman01", 5.9, 27.5, -30); put("Kr_Fallen_Bottles", 1.6, 25.2, 120); put("Kr_MirrorBall", -0.6, 24.0, 0, 2.78)
spot(3.6, 27.5, "#FFE2BE", 1.6, 2.4); lamp("point", 3.35, 2.24, 26.25, "#FFC890", 1.5, "R4", reach=8.0); spot(-0.2, 24.6, WARM, 0.9, 2.74); spot(7.4, 28.6, WARM, 0.9, 2.74)

# --- 5: families ----------------------------------------------------------------------------------------------------------------------------------

put("Kr_Sofa_Kids", -4.73, 36.3, 90); put("Kr_Table_Kids", -2.55, 36.2); put("Kr_Set_Kids", -2.55, 36.2, 0, 0.48); put("Kr_Ball_Pit", 0.55, 34.28); put("Kr_Balls_Floor", -0.4, 36.0, 10); put("Kr_Mats", -1.3, 37.7, 0); put("Kr_Cabinet", -2.7, 33.7, 0, swap={"KrLacquerPurple": "KrLacquerWhite", "KrNeonPurple": "KrNeonYellow"}); television("R5", "S", -2.7, 2, "#8FE6C8", 3.0)
put("Kr_Selector", 1.62, 38, -90, swap={"KrNeonPink": "KrNeonYellow", "KrLacquerBlack": "KrLacquerWhite"}); put("Kr_Teddy", -4.65, 34.75, 80, 0.40); put("Kr_Teddy", -0.9, 37.9, 200); hang("Kr_Sticker_Rainbow", "R5", "W", 36.3, 1.82); hang("Kr_Sticker_Sun", "R5", "W", 38.6, 2.15); hang("Kr_Sticker_Cloud", "R5", "W", 34.4, 2.2); hang("Kr_Sticker_Bear", "R5", "S", 0.5, 1.72); hang("Kr_Sticker_Rabbit", "R5", "N", 0.4, 1.62); hang("Kr_Sticker_Cloud", "R5", "N", 1.25, 2.3); hang("Kr_Sticker_Star", "R5", "N", -0.45, 2.25); hang("Kr_Sticker_Star", "R5", "S", -0.9, 2.3); hang("Kr_Sticker_Notes", "R5", "S", 1.3, 2.3)
for z in (34.9, 37.7):
    hang("Kr_Bunting", "R5", "W", z, 2.62, 0.05)
put("Kr_Balloons_Bunch", -4.7, 39.1)
hang("Kr_Speaker_Wall", "R5", "S", -3.85, 2.25, 0.0); hang("Kr_Speaker_Wall", "R5", "S", -1.55, 2.25, 0.0); spot(-2.5, 36.4, "#FFF0D0", 1.6, 2.98); spot(0.5, 34.6, "#FFF0D0", 1.1, 2.76); spot(0.2, 38.2, "#FFF0D0", 0.9, 2.76)

# --- 6: under repair ----------------------------------------------------------------------------------------------------------------------------------------

put("Kr_Board_Stack", 0.8, 40.4); put("Kr_Workbench", -1.6, 45.42, 180); put("Kr_Sofa_Wrapped", -4.68, 41.3, 90); put("Kr_PullSpeaker", 1.55, 44.95, -90); put("Kr_Bucket", -3.15, 45.4, 30); put("Kr_Bucket", 1.6, 41.35, 200, swap={"KrPaintPink": "KrPaintMint"}); put("Floodlight_Tripod", -4.5, 42.85, 100); put("Hq_WoodenLadder", 0.4, 45.55, 180); put("Hq_CementBag", -4.15, 45.55, 70)
put("Kr_TV_Dead", -1.15, 40.0, 0, 0.42, tilt=-12.0); put("Debris_Paper", -1.3, 43.3, 40)
lamp("spot", -4.35, 2.05, 42.85, COOL, 9.0, "R6", 82, 14, reach=12.0, angle=110.0); lamp("point", -1.0, 2.3, 43.0, COOL, 0.9, "R6", reach=8.0)

# --- 7: they locked themselves in ------------------------------------------------------------------------------------------------------------------------------

RED_SEAT = {"KrLeatherBlack": "KrLeatherRed", "KrChesterBlack": "KrChesterRed", "KrNeonPink": "KrNeonRed"}
put("Kr_Sofa_Upturned", 6.75, 34.9, 90); put("Kr_Sofa_4", 9.7, 33.87, 0, swap=RED_SEAT); put("Kr_Table_12", 9.9, 35.75, 0, swap={"KrNeonPink": "KrNeonRed"}); put("Kr_Set_Siege", 9.9, 35.75, 0, 0.45); put("Kr_Cabinet", 11.6, 37.4, -90, swap={"KrLacquerPurple": "KrLacquerRed", "KrNeonPurple": "KrNeonRed"}); television("R7", "E", 37.4, 6, "#B07CFF", 2.0); put("Kr_Selector", 5.62, 39, 90, swap={"KrNeonPink": "KrNeonRed"})
put("Kr_Sleeping_Mats", 7.55, 38.1, 90); put("Kr_Candles", 11.35, 38.9); put("Kr_Candles", 8.7, 34.95, 40); hang("Kr_Planks_Door", "R7", "W", 37.6, 0.0, 0.02); hang("Kr_Tally", "R7", "N", 7.2, 1.85, 0.03); hang("Kr_Warning", "R7", "E", 35.05, 1.88, 0.03)          # red paint on the black wall, chalk on the red one
hang("Kr_Speaker_Wall", "R7", "E", 38.7, 2.28, 0.0)
lamp("point", 9.95, 0.66, 35.75, "#FF9A4A", 0.55, "R7", reach=5.0); lamp("point", 11.3, 0.25, 38.9, "#FF9A4A", 0.4, "R7", reach=4.0); lamp("point", 8.7, 0.25, 35.0, "#FF9A4A", 0.3, "R7", reach=4.0); spot(8.6, 37.2, "#FFD2B8", 1.3, 2.98)

# --- 8: the fire ----------------------------------------------------------------------------------------------------------------------------------------------------

BURNT = {"KrLacquerBlack": "KrChar", "KrLacquerPurple": "KrChar", "KrChrome": "KrBurnt", "KrNeonPink": "KrChar", "KrNeonPurple": "KrChar", "KaraokeScreens": "GlassDark"}
put("Kr_Sofa_Burnt", 8.4, 45.4, 180); put("Kr_Fallen_Ceiling", 7.3, 43.55, 20); put("Kr_Cabinet", 5.7, 44.55, 90, swap=BURNT); television("R8", "W", 44.55, 0, None, 0, piece="Kr_TV_Burnt"); put("Kr_Selector", 7.3, 39.95, 0, swap=BURNT); put("Kr_Welder", 11.35, 40.25, 300); put("Kr_Fallen_Bottles", 9.2, 42.9, 45); put("Kr_Embers", 7.3, 43.55); put("Kr_Embers", 9.7, 44.55, 70)
hang("Kr_Exit", "R8", "W", 41.6, 2.66, 0.10, roll=16.0); lamp("rect", 5.75, 2.36, 41.6, "#5CFFB0", 2.6, "R8", 90, 35, 0.5, 0.3, 9.0)          # the way out still shows, on one hook
lamp("rect", 11.7, 1.35, 42.8, "#9DBCFF", 10.0, "R8", -90, 4, 3.8, 2.4, 12.0); lamp("point", 7.3, 0.5, 43.4, "#FF5A1E", 0.8, "R8", reach=4.5); lamp("point", 9.4, 0.7, 45.0, "#FF5A1E", 0.5, "R8", reach=4.0)

# --- where the staff works ---------------------------------------------------------------------------------------------------------------------------------------------------

put("Kr_Lockers_36", -11.6, 10.2, 90); put("Kr_Dressing_Table", -10.6, 7.42, 0)
tube_lamp(-10.0, 11.0, 90); put("Stool_Red", -10.6, 8.3, 0); put("Trash_Bag", -8.5, 7.6, 30); hang("K01_Clock", "O", "N", -9.2, 2.2)
put("Kr_Beer_Wall", 7, 14.55, 180); tube_lamp(8.5, 11.0, 0, value=2.0); put("Hq_HandTruck", 5.65, 8.3, 60); put("Cardboard_Box", 11.3, 14.2, 20); hang("Kr_NoSmoke", "M", "W", 9.8, 1.8)
put("Kr_Stalls", 6.85, 15.85, 0); put("Kr_Basins", 5.45, 21.1, 90); tube_lamp(6.9, 19.2, 0, value=1.8); hang("Kr_Label_Wc", "S", "W", 19.6, 2.1); put("Bucket_Set", 8.2, 22.0, 0)
put("Kr_Rack", 11.55, 17.4, -90); put("Kr_Power_Board", 11.68, 24.6, -90); tube_lamp(10.35, 18.0, 90, value=1.6); tube_lamp(10.35, 26.8, 90, value=1.6); hang("Kr_Fire_Rules", "S", "E", 22.6, 1.65); put("Hq_KoreanFireExtinguisher01", 11.6, 22.6, -90); put("Trash_Bag", 9.14, 28.4, 60)
put("Kr_Shelves", -5.8, 37.4, -90); put("Kr_Beer_Pallet_S", -11.1, 31.7); put("Kr_Beer_Pallet_N", -11.15, 40.7); put("Kr_Beer_Island", -8.9, 39.4); put("Kr_Beer_Spill", -8.6, 37.2, 30); tube_lamp(-8.6, 33.2, 0, value=2.5); tube_lamp(-8.6, 38.4, 0, value=2.5)
put("Hq_HandTruck", -11.3, 34.0, 100); lamp("rect", -11.6, 1.3, 36.5, "#FFB070", 3.0, "T", 90, 10, 3.6, 2.0, 9.0)
put("Kr_Kitchen_Counter", -11.53, 47.4, 90); hang("Kr_Hood", "K", "W", 48.0, 2.75); put("Kr_Prep_Table", -8.4, 47.4, 0); put("K01_Cooler", -5.85, 46.9, -90); put("Kr_Rack_K", -5.8, 52.1, -90); tube_lamp(-8.6, 45.6, 0, value=2.0); tube_lamp(-8.6, 50.2, 0, value=2.0); put("Foam_Box", -11.3, 52.2, 10); put("Trash_Bag", -11.4, 43.7, 0); put("Gas_Cylinder", -11.45, 51.2, 0)
put("Kr_Towel_Shelf", -3, 46.42, 0); put("Kr_Beer_Back", -4.55, 52.35, 180); put("Kr_Lockers_18", 4.85, 47.5, -90); tube_lamp(-1.6, 49.6, 0, value=2.0); tube_lamp(2.8, 50.4, 0, value=1.8); put("Kr_Exit", 0.0, 52.3, 0, 2.9); hang("Kr_Exit_Plan", "B", "E", 51.4, 1.65); hang("Kr_Label_Owner", "B", "E", 49.6, 2.62, 0.02); hang("Kr_Label_Kitchen", "B", "W", 49.3, 2.62, 0.02); put("Hq_SnakePlant", 4.9, 52.5, 0, scale=1.6)
put("Bed_Wood", 10.56, 47.35, 90); put("Kr_Owner_Desk", 11.5, 50.6, -90); put("Kr_Safe", 8.8, 46.5, 0); tube_lamp(8.6, 49.8, 0, value=1.5, colour="#FFE3BC"); put("Chair_Plastic", 10.7, 50.6, 80); hang("Kr_Licence", "Y", "N", 7.4, 1.7); lamp("rect", 11.2, 1.05, 50.6, "#9FD8D0", 2.0, "Y", -90, 0, 1.0, 0.3, 5.0)

# --- small things of the household ----------------------------------------------------------------------------------------------------------------------------------------------

put("Hq_AnthuriumBotany01_1", 7.98, 29.1, 200); put("Hq_ThrowPillows01_2", 1.25, 29.47, 188, 0.455); put("Hq_ThrowPillows01_1", 5.95, 29.43, 170, 0.455); put("Hq_HousePlant_7", 11.52, 32.85, 30); put("Hq_HousePlant_2", 3.55, 13.2, 60, 1.118)
put("Hq_RiceCooker", -11.5, 48.72, 80, 0.90); put("Hq_MetalJug", -11.5, 46.2, 30, 0.90); put("Hq_PlasticBasin", -11.4, 50.35, 0); put("Hq_StreetRat", -10.95, 44.05, 130); put("Hq_StreetRat", -6.55, 36.0, 20)
put("Hq_MetalToolbox", -2.85, 44.85, 25); put("Hq_Sledgehammer01", -3.55, 45.6, 180, tilt=-12.0)
put("Hq_FlipFlops", 8.6, 38.75, 140); put("Hq_PlasticThermos", 11.6, 37.95, 20, 0.6); put("Hq_VintageSuitcase_1", 10.95, 39.2, 175)
put("Hq_KoreanFireExtinguisher01", 9.9, 43.75, 65, 0.135, roll=90.0)                    # somebody tried to put it out
put("Hq_RubberBoots_1", -9.4, 7.42, 20); put("Hq_FanStanding", -11.5, 12.35, 70); put("Hq_FanStanding", 9.45, 46.45, 10); put("Hq_AlarmClock01", 11.5, 51.2, -80, 0.757); put("Hq_Dustpan", 11.55, 18.85, -90)
hang("Hq_SecurityCamera01", "L", "N", -7.2, 2.42, yaw=-20); hang("Hq_SecurityCamera01", "C2", "E", 32.55, 2.42, yaw=15); hang("Hq_SecurityCamera02", "B", "N", 4.4, 2.6, yaw=20)

# --- the front --------------------------------------------------------------------------------------------------------------------------------------------------------------------

FRONT = K.SOUTH - K.WALL / 2
for piece in ("Kr_Front_Wall", "Kr_Front_Trim", "Kr_Front_Sign"):
    put(piece, 0, FRONT, 180, zone="G0")
put("Kr_Front_Doors", 1.0, FRONT, 180, zone="G0"); put("Kr_Front_Roller", 8.5, FRONT - 0.07, 180, zone="G0"); put("Kr_Front_Carpet", 1.0, 5.75, 180, zone="G0"); put("Kr_Front_Led", 1.0, FRONT - 1.33, 180, 3.52, zone="G0"); put("Kr_Front_Price", -4.65, FRONT - 0.14, 180, 1.72, zone="G0"); put("Kr_Front_Open", 4.15, FRONT - 0.14, 180, 2.2, zone="G0"); put("Kr_Poster_3", 4.15, FRONT - 0.14, 180, 1.25, zone="G0"); put("Kr_Poster_1", -6.9, FRONT - 0.14, 180, 1.7, zone="G0"); put("Kr_Poster_2", -2.6, FRONT - 0.14, 180, 1.7, zone="G0")
put("Kr_Blade", 6.35, FRONT - 0.07, 180, 6.3, zone="G0"); put("Kr_Lanterns", -6.5, 3.5, 90, 4.6, zone="G0"); put("Kr_Lanterns", 9.5, 3.5, 90, 4.6, zone="G0"); put("Hq_PachiraAquatica01_1", -1.95, 6.25, 0, zone="G0"); put("Hq_PachiraAquatica01_2", 3.95, 6.3, 80, zone="G0"); put("St_Menu_Board", -3.4, 5.9, 200, zone="G0")
lamp("rect", -0.55, 5.0, FRONT - 0.95, "#FF5FAE", 7.0, "G0", 180, 25, 9.5, 1.3, 16.0); lamp("rect", -0.75, 7.6, FRONT - 0.95, "#4FE0FF", 4.0, "G0", 180, 25, 7.0, 1.6, 16.0); lamp("rect", 1.0, 2.96, FRONT - 0.75, WARM, 14.0, "G0", 0, 90, 5.6, 0.35, 8.0); lamp("rect", 1.0, 3.5, FRONT - 1.55, "#FF5030", 3.0, "G0", 180, 20, 4.4, 0.4, 9.0); lamp("rect", -4.65, 1.72, FRONT - 0.36, "#B47CFF", 3.0, "G0", 180, 0, 0.9, 1.2, 7.0)
for s in (-1, 1):
    lamp("rect", 6.35 + s * 0.35, 6.3, FRONT - 0.9, "#FF7A9A", 4.0, "G0", 90 * s, 20, 0.9, 4.6, 12.0)
lamp("point", -6.5, 3.75, 3.5, "#FFB46A", 0.7, "G0", reach=8.0); lamp("point", 9.5, 3.75, 3.5, "#FFB46A", 0.7, "G0", reach=8.0)

# --- what happened here -----------------------------------------------------------------------------------------------------------------------------------------------------------------

DRAG, SOOT, SPILL, HANDS, BLOOD, LEAK_A, LEAK_B, DAMP = "KrDecalDrag", "KrDecalSoot", "KrDecalSpill", "KrDecalHands", "DecalBlood", "DecalLeakA", "DecalLeakB", "DecalDampFoot"
floor_mark(DRAG, 0.6, 9.4, 318, 0.75, 3.0); floor_mark(BLOOD, 1.7, 8.2, 40, 1.3, 1.3); wall_mark(HANDS, "L", "W", 9.75, 1.25, 1.1, 1.1); floor_mark(SPILL, -1.6, 13.0, 20, 1.5, 1.5)          # somebody was pulled from the door to the corridor
floor_mark(DRAG, -4.1, 20.6, 352, 0.75, 2.9); floor_mark(SPILL, -3.1, 22.7, 100, 1.4, 1.4); wall_mark(HANDS, "C1", "W", 19.75, 1.2, 1.0, 1.0); floor_mark(BLOOD, -3.0, 28.4, 200, 1.5, 1.5)
floor_mark(DRAG, 1.2, 32.2, 84, 0.75, 3.0); floor_mark(SPILL, 0.7, 31.5, 250, 1.5, 1.5); wall_mark(HANDS, "C2", "S", 5.15, 1.25, 1.0, 1.0); floor_mark(BLOOD, 9.8, 31.4, 130, 1.4, 1.4)
floor_mark(DRAG, 4.0, 40.9, 8, 0.75, 3.0); floor_mark(BLOOD, 2.95, 36.4, 0, 1.4, 1.4); wall_mark(SOOT, "C3", "E", 41.6, 2.15, 2.6, 2.4); wall_mark(HANDS, "C3", "W", 41.7, 1.2, 1.0, 1.0)
floor_mark(SPILL, -8.3, 18.6, 0, 1.6, 1.6); floor_mark(SPILL, -8.6, 27.0, 140, 1.8, 1.8); floor_mark(SPILL, 2.4, 25.3, 70, 1.5, 1.5); floor_mark(BLOOD, 0.2, 26.7, 20, 1.6, 1.6); floor_mark(SPILL, -1.2, 36.6, 200, 1.3, 1.3)
wall_mark(DAMP, "R3", "E", 21.0, 0.6, 2.6, 1.3); wall_mark(DAMP, "R3", "S", 3.9, 0.6, 2.0, 1.3); wall_mark(LEAK_A, "R3", "E", 18.0, 2.2, 1.6, 1.6)
floor_mark(BLOOD, 7.4, 37.5, 90, 1.7, 1.7); wall_mark(HANDS, "R7", "W", 36.3, 1.25, 1.1, 1.1); floor_mark(BLOOD, 10.6, 37.0, 200, 1.2, 1.2)
wall_mark(SOOT, "R8", "N", 8.4, 1.75, 4.6, 2.7); wall_mark(SOOT, "R8", "W", 44.4, 1.8, 2.4, 2.5); wall_mark(SOOT, "R8", "S", 7.3, 1.9, 2.0, 2.2)
for z_, n_ in ((9.0, "O"), (18.4, "S"), (26.4, "S"), (32.6, "T"), (40.6, "T"), (51.4, "K")):
    wall_mark(LEAK_A if int(z_) % 2 else LEAK_B, n_, "W" if n_ in "OTK" else "E", z_, 2.15, 1.8, 1.7)
wall_mark(LEAK_B, "M", "E", 12.6, 2.1, 2.0, 1.8); wall_mark(LEAK_A, "B", "N", -4.0, 2.1, 1.8, 1.7); wall_mark(DAMP, "T", "W", 40.7, 0.55, 3.2, 1.1); wall_mark(DAMP, "K", "N", -6.4, 0.55, 2.0, 1.1); floor_mark(SPILL, -8.7, 36.6, 30, 2.2, 2.2); floor_mark(BLOOD, -2.6, 48.3, 300, 1.6, 1.6)
floor_mark(DRAG, 0.5, 51.6, 175, 0.75, 2.8); floor_mark(BLOOD, 1.6, 4.6, 60, 1.5, 1.5, "G0")
