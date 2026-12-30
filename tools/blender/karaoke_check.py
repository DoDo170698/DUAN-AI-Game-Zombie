"""Compares the karaoke house of the Blender scripts with the piece P07 of the game, and looks for things in the way.

    python -X utf8 -I tools/blender/karaoke_check.py <plan.json> [pair] [list of pieces]

plan.json: what the C# piece writes into its plan (zones, doors, boxes, routes), dumped by the reflection tool of the stage
seat. The house stands 68 m north in it. With karaoke.json of karaoke_build.py at hand every placed piece is checked too:
nothing solid in a doorway or on the way of the bots, nothing outside its room. Ends with 1 when something is wrong.
"""
import json
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import karaoke_layout as Y  # noqa: E402
import karaoke_plan as K  # noqa: E402

TREE = HERE.parents[1]
ROOT = TREE if (TREE / ".tmp/asset-staging").is_dir() else TREE.parents[2]
SHIFT, EPS = 68, 0.011
# Lies or hangs over the way on purpose: thin things on the floor, things over the heads.
LOW, HIGH = 0.13, 2.02


def near(a, b):
    return all(abs(x - y) < EPS for x, y in zip(a, b))


def plan_errors(p):
    out = []
    zones = {z[0]: z for z in p["zones"]}
    for name, x0, x1, z0, z1 in K.ROOMS:
        z = zones.get(name)
        if z is None or not near((x0, x1, z0 + SHIFT, z1 + SHIFT), z[2:6]):
            out.append(f"ô {name}: Blender {x0, x1, z0, z1}, C# {z and [z[2], z[3], z[4] - SHIFT, z[5] - SHIFT]}")
    doors = [d for d in p["doors"]]
    for kind, table in ((1, K.DOORS_X), (0, K.DOORS_Z)):
        for line, a, b, top in table:
            want = (line + SHIFT, a, b, top) if kind else (line, a + SHIFT, b + SHIFT, top)
            if not any(int(d[0]) == kind and near(want, d[1:5]) for d in doors):
                out.append(f"cửa {'x' if kind else 'z'} {line} {a}..{b} cao {top}: không có trong C#")
    boxes = {}
    for zone, name, c, s in p["boxes"]:
        boxes.setdefault((zone, name), []).append((c, s))
    for zone, name, x, z, sx, sz, h in K.SOLIDS:
        have = boxes.get((zone, name), [])
        if not any(near((x, z + SHIFT, sx, sz), (c[0], c[2], s[0], s[2])) and abs(c[1] + s[1] / 2 - h) < 0.02 for c, s in have):
            out.append(f"khối {zone} {name}: Blender {x, z, sx, sz, h}, C# {[(round(c[0], 3), round(c[2] - SHIFT, 3), s[0], s[2], round(c[1] + s[1] / 2, 3)) for c, s in have]}")
    named = {(z, n) for z, n, *_ in K.SOLIDS}; rooms = {r[0] for r in K.ROOMS}
    for (zone, name), v in sorted(boxes.items()):
        if zone in rooms and (zone, name) not in named and name not in ("Ceiling", "Beam"):         # those are in the shells
            out.append(f"khối {zone} {name} chỉ có trong C#: {[(round(c[0], 2), round(c[2] - SHIFT, 2), s) for c, s in v]}")
    return out


def corners(p, e):
    """The footprint of a placed piece in metres of the stage, and its heights."""
    (ax, ay, az), (bx, by, bz) = e["boundsMin"], e["boundsMax"]                # Unity's axes: y is up
    s = p["scale"]; sx, sy, sz = (s[0], s[2], s[1]) if hasattr(s, "__len__") else (s, s, s)
    yaw, tilt, roll = (math.radians(p[k]) for k in ("yaw", "tilt", "roll"))
    pts = []
    for x in (ax * sx, bx * sx):
        for y in (ay * sy, by * sy):
            for z in (az * sz, bz * sz):
                x1, y1 = x * math.cos(roll) - y * math.sin(roll), x * math.sin(roll) + y * math.cos(roll)
                y2, z2 = y1 * math.cos(tilt) - z * math.sin(tilt), y1 * math.sin(tilt) + z * math.cos(tilt)
                pts.append((p["x"] + x1 * math.cos(yaw) + z2 * math.sin(yaw), p["y"] + y2, p["z"] - x1 * math.sin(yaw) + z2 * math.cos(yaw)))
    return pts


def overlap(pts, x0, x1, z0, z1):
    a, b = min(q[0] for q in pts), max(q[0] for q in pts); c, d = min(q[2] for q in pts), max(q[2] for q in pts)
    return min(b, x1) - max(a, x0) > 0.02 and min(d, z1) - max(c, z0) > 0.02


def distance(p, a, b):
    d = (b[0] - a[0], b[1] - a[1]); n = d[0] ** 2 + d[1] ** 2
    t = 0 if n < 1e-9 else max(0, min(1, ((p[0] - a[0]) * d[0] + (p[1] - a[1]) * d[1]) / n))
    return math.dist(p, (a[0] + d[0] * t, a[1] + d[1] * t))


def piece_errors(built, plan):
    out = []
    ways = [[(q[0], q[1] - SHIFT) for q in way] for way in plan["enter2"] + plan["leave2"]] + [[(q[0], q[1] - SHIFT) for q in r] for r in plan["rounds"] if all(q[1] > SHIFT for q in r)]
    for p in Y.PLACES:
        e = built.get(p["piece"])
        if e is None or e["structural"]:
            continue
        pts = corners(p, e); low, high = min(q[1] for q in pts), max(q[1] for q in pts); who = f"{p['piece']} ở {p['zone']} ({p['x']}, {p['z']})"
        frames = p["piece"].startswith(("Kr_Trim_", "Kr_Frame_", "Kr_Hole_", "Kr_Neon_Door", "Kr_Front_"))    # these go round the openings
        if (high < LOW or low > HIGH) and not frames:
            continue
        for z, a, b, top in K.DOORS_X:
            if not frames and overlap(pts, a + 0.1, b - 0.1, z - 0.35, z + 0.35) and low < top - 0.15:
                out.append(f"{who} đứng trong cửa z={z}, x {a}..{b}, cao {low:.2f}..{high:.2f}")
        for x, a, b, top in K.DOORS_Z:
            if not frames and overlap(pts, x - 0.35, x + 0.35, a + 0.1, b - 0.1) and low < top - 0.15:
                out.append(f"{who} đứng trong cửa x={x}, z {a}..{b}, cao {low:.2f}..{high:.2f}")
        room = next((r for r in K.ROOMS if r[0] == p["zone"]), None)
        if room and p["zone"] not in ("G0", "G9"):
            _, x0, x1, z0, z1 = room; w = K.WALL + 0.02
            if any(q[0] < x0 - w or q[0] > x1 + w or q[2] < z0 - w or q[2] > z1 + w for q in pts):
                out.append(f"{who} thò ra khỏi ô: x {min(q[0] for q in pts):.2f}..{max(q[0] for q in pts):.2f}, z {min(q[2] for q in pts):.2f}..{max(q[2] for q in pts):.2f}")
        middle = (sum(q[0] for q in pts) / 8, sum(q[2] for q in pts) / 8)
        for way in ways if not frames else ():
            if any(distance(middle, a, b) < 0.45 for a, b in zip(way, way[1:])):
                out.append(f"{who} nằm trên đường đi của bot hoặc tuần zombie, cao {low:.2f}..{high:.2f}")
                break
    return out


def main():
    data = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8")); p = data[sys.argv[2] if len(sys.argv) > 2 else next(iter(data))]
    errors = plan_errors(p); print("mặt bằng Blender và C#: %d chỗ khác nhau" % len(errors))
    f = Path(sys.argv[3]) if len(sys.argv) > 3 else ROOT / ".tmp/asset-work/stage/karaoke/karaoke.json"
    if f.is_file():
        more = piece_errors(json.loads(f.read_text(encoding="utf-8")), p); print("mẫu đã đặt: %d chỗ vướng" % len(more)); errors += more
    for e in errors:
        print("  " + e)
    sys.exit(1 if errors else 0)


main()
