"""Lines of the karaoke house (piece P07) for every script that draws it. No Blender import.

The same numbers as Assets/GameZombie/Scripts/Editor/Art/Pieces/P07KaraokeNgoNho.cs, which owns them; karaoke_check.py compares
both. Metres of a stage: x to the east, z to the north, the middle door of the south edge at (0, 0).
"""
import math

WEST, EAST, SOUTH, NORTH = -12, 12, 7, 53
WALL, CEILING = 0.3, 3.05            # thickness of a wall on its line; where the solid ceiling begins

# name, x0, x1, z0, z1
ROOMS = [
    ("O", -12, -8, 7, 15), ("L", -8, 5, 7, 15), ("M", 5, 12, 7, 15), ("R1", -12, -5.3, 15, 22.5),
    ("R2", -12, -5.3, 22.5, 30), ("C1", -5.3, -2, 15, 30), ("R3", -2, 5, 15, 22.5), ("W", 5, 8.7, 15, 22.5),
    ("R4", -2, 8.7, 22.5, 30), ("S", 8.7, 12, 15, 30), ("C2", -5.3, 12, 30, 33.3), ("T", -12, -5.3, 30, 43),
    ("R5", -5.3, 2, 33.3, 39.6), ("R6", -5.3, 2, 39.6, 46), ("C3", 2, 5.3, 33.3, 46), ("R7", 5.3, 12, 33.3, 39.6),
    ("R8", 5.3, 12, 39.6, 46), ("K", -12, -5.3, 43, 53), ("B", -5.3, 5.3, 46, 53), ("Y", 5.3, 12, 46, 53),
]
# z, from, to, lintel
DOORS_X = [
    (7, -1, 3, 2.8), (7, 6.9, 10.1, 2.6), (15, -5.15, -2.15, 2.6), (15, 9, 11.4, 2.4), (22.5, -10.4, -8.4, 2.15),
    (22.5, 1.8, 3.8, 2.15), (30, -9.8, -7.8, 2.15), (30, -5.15, -2.15, 2.6), (30, 8.85, 11.85, 2.4), (33.3, 2.15, 5.15, 2.6),
    (39.6, -3.7, -1.7, 2.15), (39.6, 8.4, 10.4, 2.15), (43, -9.6, -7.4, 2.4), (46, 2.15, 5.15, 2.6), (53, -2, 2, 2.6),
    (53, -10.2, -8, 2.4),
]
# x, from, to, lintel
DOORS_Z = [
    (-8, 10.4, 12, 2.4), (5, 10.9, 12.9, 2.4), (-5.3, 17.4, 19, 2.4), (-5.3, 25.2, 26.8, 2.4), (-2, 19.4, 21, 2.4),
    (-2, 26.4, 28, 2.4), (2, 35.2, 36.8, 2.4), (2, 42.4, 44, 2.4), (5.3, 36.8, 38.4, 2.4), (5.3, 40.8, 42.4, 2.4),
    (5, 17.2, 19.2, 2.15), (8.7, 20, 21.6, 2.4), (8.7, 24.6, 26.2, 2.4), (-5.3, 30.9, 32.5, 2.4), (-5.3, 43.6, 45.4, 2.15),
    (-5.3, 48.4, 50.2, 2.4), (5.3, 48.8, 50.4, 2.4),
]
# room, name, x, z, size x, size z, height
SOLIDS = [
    ("L", "Desk", 2.2, 13.2, 4, 0.75, 1.12), ("L", "Drinks", 2.6, 14.62, 3.4, 0.4, 2.1), ("L", "Aquarium", -7.55, 8.75, 0.55, 1.8, 1.35),
    ("L", "Sofa", -4.4, 7.62, 2, 0.84, 0.85), ("L", "Low Table", -4.4, 8.72, 1.2, 0.6, 0.42), ("L", "Beer", -0.05, 13.3, 0.5, 0.4, 0.8),
    ("L", "Tree", 4.35, 7.7, 0.5, 0.5, 1.4), ("O", "Lockers", -11.6, 10.2, 0.5, 3.6, 1.85), ("O", "Dressing Table", -10.6, 7.42, 1.8, 0.5, 0.8),
    ("O", "Table", -10.84, 14.34, 1.98, 0.98, 0.8), ("M", "Beer Wall", 7, 14.55, 3, 0.45, 1.35), ("R1", "Sofa West", -11.43, 18.4, 0.84, 4, 0.85),
    ("R1", "Sofa South", -9, 15.57, 4, 0.84, 0.85), ("R1", "Glass Table", -9.4, 17.75, 2.4, 0.75, 0.45), ("R1", "Screen Cabinet", -6.95, 22.12, 1.8, 0.45, 0.6),
    ("R1", "Selector", -5.68, 20.2, 0.4, 0.5, 1.3), ("R2", "Sofa West", -11.43, 26.3, 0.84, 6, 0.85), ("R2", "Tables", -10.15, 26.4, 0.75, 3, 0.72),
    ("R2", "Screen Cabinet", -6.85, 22.9, 1.8, 0.45, 0.6), ("R2", "Selector", -5.68, 24.1, 0.4, 0.5, 1.3), ("R2", "Beer", -6.4, 29.45, 1.7, 0.7, 1.15),
    ("R3", "Sofa South", 1, 15.57, 4, 0.84, 0.85), ("R3", "Glass Table", 1.1, 17.6, 2.4, 0.75, 0.45), ("R3", "Screen Cabinet", -0.3, 22.12, 1.8, 0.45, 0.6),
    ("R3", "Selector", -1.62, 17.6, 0.4, 0.5, 1.3), ("W", "Stalls", 6.85, 15.85, 3.4, 1.4, 2.1), ("W", "Basins", 5.45, 21.1, 0.6, 2, 0.86),
    ("R4", "Sofa North", 3.6, 29.43, 6, 0.84, 0.95), ("R4", "Glass Table", 3.6, 27.55, 2.6, 1, 0.45), ("R4", "Screen Cabinet", 6.3, 22.92, 3, 0.5, 0.6),
    ("R4", "Selector", -1.62, 24.8, 0.4, 0.5, 1.3), ("S", "Rack", 11.55, 17.4, 0.6, 2.2, 2), ("S", "Power Board", 11.68, 24.6, 0.34, 1, 1.9),
    ("T", "Shelves", -5.8, 37.4, 0.7, 6.6, 2.1), ("T", "Pallet South", -11.1, 31.7, 1.3, 2.4, 1.5), ("T", "Pallet North", -11.15, 40.7, 1.2, 2.8, 1.5),
    ("T", "Island", -8.9, 39.4, 1.5, 1.1, 1.1), ("R5", "Sofa West", -4.73, 36.3, 0.84, 4, 0.7), ("R5", "Ball Pit", 0.55, 34.28, 2.2, 1.6, 0.5),
    ("R5", "Glass Table", -2.55, 36.2, 1, 0.7, 0.48), ("R5", "Screen Cabinet", -2.7, 33.7, 1.8, 0.45, 0.6), ("R5", "Selector", 1.62, 38, 0.4, 0.5, 1.3),
    ("R6", "Plaster", 0.8, 40.4, 1.9, 1.1, 0.75), ("R6", "Workbench", -1.6, 45.42, 2.2, 0.8, 0.86), ("R6", "Sofa Wrapped", -4.68, 41.3, 0.9, 2, 0.9),
    ("R6", "Pull Speaker", 1.55, 44.95, 0.45, 0.5, 1.05), ("R7", "Sofa Upturned", 6.75, 34.9, 0.95, 2, 1.2), ("R7", "Sofa South", 9.7, 33.87, 4, 0.84, 0.85),
    ("R7", "Glass Table", 9.9, 35.75, 1.2, 0.75, 0.45), ("R7", "Screen Cabinet", 11.6, 37.4, 0.45, 1.8, 0.6), ("R7", "Selector", 5.62, 39, 0.4, 0.5, 1.3),
    ("R8", "Sofa Burnt", 8.4, 45.4, 4, 0.84, 0.75), ("R8", "Fallen Ceiling", 7.3, 43.55, 1.2, 0.9, 0.5), ("R8", "Screen Cabinet", 5.7, 44.55, 0.45, 1.7, 0.55),
    ("R8", "Selector", 7.3, 39.95, 0.5, 0.4, 1.3), ("K", "Counter", -11.53, 47.4, 0.64, 6.4, 0.9), ("K", "Prep Table", -8.4, 47.4, 1, 2.2, 0.88),
    ("K", "Fridge", -5.85, 46.9, 0.7, 0.9, 1.8), ("K", "Rack", -5.8, 52.1, 0.6, 1.3, 2), ("B", "Towel Shelf", -3, 46.42, 3.4, 0.5, 1.9),
    ("B", "Beer", -4.55, 52.35, 1, 0.8, 1.2), ("B", "Lockers", 4.85, 47.5, 0.5, 1.8, 1.85), ("Y", "Bed", 10.75, 47.35, 2.1, 1.7, 0.5),
    ("Y", "Desk", 11.5, 50.6, 0.62, 1.5, 0.76), ("Y", "Safe", 8.8, 46.5, 0.6, 0.6, 0.9), ("Y", "Table", 9.4, 52.34, 1.98, 0.98, 0.8),
]
# x, z, half width: mouths of the alleys inside the house (4 m wide, a beam over them)
MOUTHS = [("T", -12, 36.5, 2.4), ("R8", 12, 42.8, 2.6)]


def room(name):
    return next(r for r in ROOMS if r[0] == name)


def solid(zone, name):
    return next(s for s in SOLIDS if s[0] == zone and s[1] == name)


def openings(name):
    """Holes in the four walls of a room: {side: [(from, to, lintel, neighbour)]}, side one of S N W E, from and to along x or z."""
    _, x0, x1, z0, z1 = room(name)
    out = {"S": [], "N": [], "W": [], "E": []}
    for z, a, b, top in DOORS_X:
        for side, line in (("S", z0), ("N", z1)):
            if z == line and a < x1 and b > x0:
                out[side].append((a, b, top))
    for x, a, b, top in DOORS_Z:
        for side, line in (("W", x0), ("E", x1)):
            if x == line and a < z1 and b > z0:
                out[side].append((a, b, top))
    for zone, x, z, top in MOUTHS:
        if zone == name:
            out["W" if x == x0 else "E"].append((z - 2, z + 2, top))
    return out


# --- outlines of the ceiling recesses: a distance from the middle for an angle ---------------------------

def rounded(hx, hz, e=5.0):
    """Outline of a ceiling recess as a distance for an angle: a rectangle with round corners (superellipse)."""
    return lambda a: 1 / (abs(math.cos(a) / hx) ** e + abs(math.sin(a) / hz) ** e) ** (1 / e)


def heart(size):
    """Seen from the notch between its two bows: it reaches 0.24 of its size above that point and 1.52 below."""
    def r(a):
        s, c = math.sin(a), math.cos(a)
        return size * 0.38 * (2 - 2 * s + s * math.sqrt(abs(c)) / (s + 1.4))
    return r


def cloud(hx, hz, n=9, depth=0.10):
    base = rounded(hx, hz, 2.6)
    return lambda a: base(a) * (1 - depth + depth * abs(math.sin(a * n / 2)) ** 0.7 * 1.6)


# The recess of every room to sing in, of the lobby and of the corridors: outline, middle (Blender x, y of the shell), height of the
# border and of the recess, width of the slot behind the lip, gap along the walls. The lamps lie in the slot and in the gap.
def _tray(shape, middle=(0.0, 0.0), zb=2.80, zt=3.02, slot=0.14, wash=0.09, zw=2.98):
    return dict(shape=shape, middle=middle, zb=zb, zt=zt, slot=slot, wash=wash, zw=zw)


TRAYS = {
    "R1": _tray(heart(3.05), (0.0, 1.95)), "R2": _tray(rounded(2.2, 2.5, 9)), "R3": _tray(rounded(2.35, 2.5, 5)), "R4": _tray(rounded(3.7, 2.45, 2.2), zb=2.78, slot=0.18), "R5": _tray(cloud(2.35, 1.95)),
    "R7": _tray(rounded(2.2, 2.0, 12)), "L": _tray(rounded(4.7, 2.55, 7), zb=2.78, slot=0.18), "C1": _tray(rounded(0.62, 6.7, 14), wash=0.10), "C2": _tray(rounded(7.9, 0.62, 14), wash=0.10),
}
