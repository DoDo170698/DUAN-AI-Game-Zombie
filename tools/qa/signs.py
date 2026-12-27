"""signs.py [scene ...]  : how much of every shop sign do other things hide, seen by somebody in the street?

Reads the scenes and the meshes of the environment kit (read only), puts every piece where the scene has it and looks at a grid of
points on the face of each sign from many places in the street. Real triangles, so the bars of a window cage count as bars.
Run with: python -X utf8 -I tools/qa/signs.py Stage_P02_P01        (no scene: all five stages)
"""
import glob
import json
import math
import os
import re
import struct
import sys
import zlib
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2].as_posix() + '/'
STAGES = ['Stage_P01_P02', 'Stage_P02_P01', 'Stage_P04_P02', 'Stage_P01_P05', 'Stage_P03']
EYE = 1.65
NEAR = 1.5       # metres: what hangs this near to a sign belongs to its picture; walls and houses further on only hide it from odd corners
CUT = 0.28       # a letter is cut when this part of its height is hidden
LIMIT = 0.10     # part of the letters of the name that may be cut, on average over all places in the street
SEEN = 0.25      # the worst place: worth a line in the list


# ---- Meshes

def read_fbx(path):
    """[(vertices n x 3, triangles m x 3)] of a binary FBX, in the axes of the file."""
    b = open(path, 'rb').read()
    big = struct.unpack('<I', b[23:27])[0] >= 7500
    found = []

    def prop(i):
        c = chr(b[i])
        i += 1
        if c in 'YCIFDL':
            size = {'Y': 2, 'C': 1, 'I': 4, 'F': 4, 'D': 8, 'L': 8}[c]
            return struct.unpack('<' + {'Y': 'h', 'C': 'b', 'I': 'i', 'F': 'f', 'D': 'd', 'L': 'q'}[c], b[i:i + size])[0], i + size
        if c in 'SR':
            n = struct.unpack('<I', b[i:i + 4])[0]
            return b[i + 4:i + 4 + n], i + 4 + n
        n, packed, length = struct.unpack('<III', b[i:i + 12])
        raw = b[i + 12:i + 12 + length]
        raw = zlib.decompress(raw) if packed else raw
        kind = {'d': '<f8', 'f': '<f4', 'i': '<i4', 'l': '<i8', 'b': 'i1'}[c]
        return np.frombuffer(raw, dtype=kind, count=n), i + 12 + length

    def node(i, path):
        head = 24 if big else 12
        end, count, _ = struct.unpack('<QQQ' if big else '<III', b[i:i + head])
        if end == 0:
            return None
        length = b[i + head]
        name = b[i + head + 1:i + head + 1 + length].decode()
        j = i + head + 1 + length
        props = []
        for _ in range(count):
            value, j = prop(j)
            props.append(value)
        found.append((path + '/' + name, props))
        while j < end:
            k = node(j, path + '/' + name)
            if k is None:
                break
            j = k
        return end

    i = 27
    while True:
        k = node(i, '')
        if k is None or k >= len(b):
            break
        i = k
    meshes, points = [], None
    for path_, props in found:
        if path_.endswith('/Vertices'):
            points = np.array(props[0], dtype=float).reshape(-1, 3)
        if path_.endswith('/PolygonVertexIndex'):
            tris, poly = [], []
            for v in props[0].tolist():
                poly.append(v if v >= 0 else -v - 1)
                if v < 0:
                    tris += [(poly[0], poly[n], poly[n + 1]) for n in range(1, len(poly) - 1)]
                    poly = []
            meshes.append((points, np.array(tris, dtype=int)))
    return meshes


KIT, FILES, CACHE = {}, {}, {}


def load_kit():
    for suffix in ('', '_K01', '_Street'):
        for piece in json.load(open(ROOT + f'Assets/GameZombie/Art/Environment/EnvKit{suffix}.json', encoding='utf-8-sig'))['pieces']:
            KIT[piece['name']] = (np.array(piece['min'], float), np.array(piece['max'], float))
    for path in glob.glob(ROOT + 'Assets/GameZombie/Art/Environment/*/MS_Env_*.fbx'):
        FILES[os.path.basename(path)[7:-4]] = path


def triangles(name):
    """All triangles (n x 3 x 3) of a piece in the axes of Unity: x mirrored, as Unity does on import; checked against the size in the kit."""
    if name in CACHE:
        return CACHE[name]
    CACHE[name] = None
    if name in FILES and name in KIT:
        parts = [v[t] for v, t in read_fbx(FILES[name])]
        if parts:
            # The first mesh of a piece is the one that is seen up close; the others are its simpler versions.
            tri = np.array(parts[0])
            low, high = KIT[name]
            best = None
            for scale in (1.0, 0.01):
                for turn in (lambda p: p * [-1, 1, 1], lambda p: np.stack([-p[..., 0], p[..., 2], -p[..., 1]], -1)):
                    q = turn(tri * scale)
                    miss = np.abs(q.min((0, 1)) - low).max() + np.abs(q.max((0, 1)) - high).max()
                    if best is None or miss < best[0]:
                        best = (miss, q)
            CACHE[name] = best[1] if best[0] < 0.25 else None
            if best[0] >= 0.25:
                print(f'  [mesh of {name} does not fit its size in the kit: off by {best[0]:.2f} m, its box is used]')
    if CACHE[name] is None and name in KIT:
        low, high = KIT[name]
        c = np.array([[(low, high)[(n >> a) & 1][a] for a in range(3)] for n in range(8)])
        faces = [(0, 1, 3), (0, 3, 2), (4, 6, 7), (4, 7, 5), (0, 4, 5), (0, 5, 1), (2, 3, 7), (2, 7, 6), (0, 2, 6), (0, 6, 4), (1, 5, 7), (1, 7, 3)]
        CACHE[name] = c[np.array(faces)]
    return CACHE[name]


# ---- Scenes

def turned(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


class Piece:
    def __init__(self, path, name, place, turn, scale):
        self.path, self.name, self.tri = path, name, None
        self.place, self.turn, self.scale = np.array(place), turned(turn), np.array(scale)
        low, high = KIT[name]
        corners = np.array([[(low, high)[(n >> a) & 1][a] for a in range(3)] for n in range(8)])
        world = self.world(corners)
        self.low, self.high = world.min(0), world.max(0)

    def world(self, points):
        return (points * self.scale) @ self.turn.T + self.place

    def triangles(self):
        if self.tri is None:
            self.tri = self.world(triangles(self.name).reshape(-1, 3)).reshape(-1, 3, 3)
        return self.tri


def read_scene(name, guids):
    text = open(ROOT + f'Assets/GameZombie/Scenes/{name}.unity', encoding='utf8').read()
    docs = re.split(r'^--- !u!', text, flags=re.M)
    names, moves = {}, {}
    for doc in docs:
        head = re.match(r'(\d+) &(-?\d+)( stripped)?', doc)
        if not head or head[3]:
            continue
        if head[1] == '1':
            names[head[2]] = re.search(r'm_Name: (.*)', doc)[1]
        elif head[1] == '4':
            owner = re.search(r'm_GameObject: \{fileID: (-?\d+)', doc)[1]
            father = re.search(r'm_Father: \{fileID: (-?\d+)', doc)[1]
            place = [float(v) for v in re.search(r'm_LocalPosition: \{x: (.*?), y: (.*?), z: (.*?)\}', doc).groups()]
            size = [float(v) for v in re.search(r'm_LocalScale: \{x: (.*?), y: (.*?), z: (.*?)\}', doc).groups()]
            moves[head[2]] = (owner, father, place, size)
    pieces, walls = [], []
    for owner, father, place, size in moves.values():
        if names.get(owner, '').startswith(('Wall ', 'Baffle ')) and place[1] - size[1] / 2 < 1:
            walls.append((np.array(place) - np.array(size) / 2, np.array(place) + np.array(size) / 2))
    for doc in docs:
        if not doc.startswith('1001 '):
            continue
        guid = re.search(r'm_SourcePrefab: \{fileID: \d+, guid: (\w+)', doc)
        if not guid or guid[1] not in guids:
            continue
        at, path = re.search(r'm_TransformParent: \{fileID: (-?\d+)', doc)[1], []
        while at in moves:
            path.insert(0, names.get(moves[at][0], '?'))
            at = moves[at][1]
        if path[:1] != ['Environment']:
            continue
        v = {k: float(x) for k, x in re.findall(r'propertyPath: m_Local((?:Position|Rotation|Scale)\.\w)\n\s+value: (\S+)', doc)}
        name_ = guids[guid[1]]
        if name_ in KIT:
            pieces.append(Piece('/'.join(path[1:]), name_, [v.get('Position.' + a, 0) for a in 'xyz'],
                                [v.get('Rotation.' + a, 1 if a == 'w' else 0) for a in 'xyzw'], [v.get('Scale.' + a, 1) for a in 'xyz']))
    return pieces, walls


# ---- Looking

def blocked(walls, a, b):
    """Does the straight way from a to b go through one of the walls (boxes)?"""
    way = b - a
    for low, high in walls:
        near, far = 0.0, 1.0
        for k in range(3):
            if abs(way[k]) < 1e-9:
                if a[k] < low[k] or a[k] > high[k]:
                    break
                continue
            s, t = (low[k] - a[k]) / way[k], (high[k] - a[k]) / way[k]
            near, far = max(near, min(s, t)), min(far, max(s, t))
            if near > far:
                break
        else:
            return True
    return False


def hidden(eye, points, tri):
    """For every point: is there a triangle between the eye and it?"""
    result = np.zeros(len(points), bool)
    e1, e2, origin = tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0], eye - tri[:, 0]
    q = np.cross(origin, e1)
    e2q = np.einsum('ij,ij->i', e2, q)
    for n, point in enumerate(points):
        way = point - eye
        p = np.cross(way, e2)
        det = np.einsum('ij,ij->i', e1, p)
        with np.errstate(divide='ignore', invalid='ignore'):
            u = np.einsum('ij,ij->i', origin, p) / det
            v = (q @ way) / det
            t = e2q / det
        result[n] = bool(np.any((np.abs(det) > 1e-12) & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0.001) & (t < 0.999)))
    return result


def grid(sign):
    """[(side, points rows x columns x 3)] : points where the letters of the name are, for each face that is read."""
    low, high = KIT[sign.name]
    if sign.name.startswith(('Sign_Tall', 'St_Sign_Bia')):
        # The words stand under each other: a row of points is a line of letters.
        along, across = np.linspace(low[1], high[1], 26)[2:-2], np.linspace(max(low[2], 0.12), high[2], 8)[1:-1]
        a, b = np.meshgrid(along, across)
        return [(side, sign.world(np.stack([np.full(a.size, (high[0] if side > 0 else low[0]) + side * 0.01), a.ravel(), b.ravel()], -1)).reshape(a.shape + (3,)))
                for side in (-1, 1)]
    # The name is in the upper two thirds; a column of points is a letter.
    along, across = np.linspace(low[0], high[0], 44)[3:-3], np.linspace(low[1] + 0.42 * (high[1] - low[1]), high[1] - 0.12 * (high[1] - low[1]), 7)
    a, b = np.meshgrid(along, across)
    return [(1, sign.world(np.stack([a.ravel(), b.ravel(), np.full(a.size, high[2] + 0.01)], -1)).reshape(a.shape + (3,)))]


def eyes(sign, walls):
    """Places in the street from which the sign can be read, with the points on that face."""
    low, high = KIT[sign.name]
    right, front = sign.turn[:, 0], sign.turn[:, 2]
    middle = sign.world((low + high) / 2)
    foot, before = np.array([middle[0], EYE, middle[2]]), sign.world(np.array([(low[0] + high[0]) / 2, 0, high[2] + 0.5]))
    before[1] = EYE
    faces = grid(sign)
    if len(faces) == 2:
        places = [(foot + right * side * distance + front * lane, points) for side, points in faces for distance in (4, 6, 9) for lane in (0.8, 1.8, 3.0)]
    else:
        places = [(foot + (front * math.cos(t) + right * math.sin(t)) * distance, faces[0][1]) for distance in (3, 5, 8, 12) for t in np.radians((-50, -30, 0, 30, 50))]
    return [(eye, points) for eye, points in places if not blocked(walls, eye, before)]


def look(sign, pieces, walls):
    """(worst part of the letters that are cut, eye, {thing: part}, mean part over all places, places)"""
    near = [p for p in pieces if p is not sign and p.high[1] >= 2.2 and np.all(p.low - NEAR <= sign.high) and np.all(p.high + NEAR >= sign.low)]
    worst, parts = (0.0, None, {}), []
    for eye, points in eyes(sign, walls):
        flat = points.reshape(-1, 3)
        box_low, box_high = np.minimum(flat.min(0), eye), np.maximum(flat.max(0), eye)
        total, by = np.zeros(len(flat), bool), {}
        for piece in near:
            if np.any(piece.high < box_low) or np.any(piece.low > box_high):
                continue
            part = hidden(eye, flat, piece.triangles())
            if part.any():
                cut = (part.reshape(points.shape[:2]).mean(0) >= CUT).mean()
                if cut > 0:
                    key = f'{piece.name} ({piece.place[0]:.1f}, {piece.place[1]:.1f}, {piece.place[2]:.1f})'
                    by[key] = max(by.get(key, 0), cut)
                total |= part
        cut = (total.reshape(points.shape[:2]).mean(0) >= CUT).mean()
        parts.append(cut)
        if cut > worst[0]:
            worst = (cut, eye, by)
    return worst, (float(np.mean(parts)) if parts else 0.0), len(parts)


def main():
    load_kit()
    guids = {}
    for meta in glob.glob(ROOT + 'Assets/GameZombie/Art/Environment/Prefabs/PF_Env_*.prefab.meta'):
        guids[re.search(r'guid: (\w+)', open(meta).read())[1]] = os.path.basename(meta)[7:-12]
    bad = 0
    for scene in sys.argv[1:] or STAGES:
        pieces, walls = read_scene(scene, guids)
        signs = [p for p in pieces if p.name.startswith(('Sign_', 'St_Sign_')) and not p.name.endswith('_Light')]
        print(f'== {scene}: {len(pieces)} pieces, {len(signs)} signs, {len(walls)} walls', flush=True)
        rows = []
        for sign in signs:
            (worst, eye, by), mean, places = look(sign, pieces, walls)
            if places and worst >= SEEN:
                rows.append((mean, worst, sign, eye, by, places))
        for mean, worst, sign, eye, by, places in sorted(rows, key=lambda r: -r[0]):
            who = ', '.join(f'{k} {v:.0%}' for k, v in sorted(by.items(), key=lambda kv: -kv[1])[:3])
            mark = 'HIDDEN' if mean >= LIMIT else 'partly'
            bad += mark == 'HIDDEN'
            print(f'  {mark} {sign.name:20s} at ({sign.place[0]:6.1f}, {sign.place[1]:4.1f}, {sign.place[2]:6.1f})  letters cut: mean {mean:4.0%} of {places:2d} places, '
                  f'worst {worst:4.0%} from ({eye[0]:.1f}, {eye[2]:.1f}) by {who}', flush=True)
    print('FAIL' if bad else 'PASS', f'{bad} signs have {LIMIT:.0%} or more of the letters of their name cut, on average over the places in the street')
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main())
