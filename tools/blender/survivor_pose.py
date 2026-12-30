"""The survivors' poses outside Unity: a port of SurvivorAnimator, SurvivorBody and ViewModelRig, for previews and for
checking that nothing a survivor carries goes through him.

    body = Body("Nurse")                  # reads PF_Body_Nurse.prefab and SM_Survivor.asset
    matrices = body.pose("aim", "Rifle")  # bone name -> 4x4, how the bone moved away from the bind pose, Blender axes
    body.gun_parts("Rifle")               # [(mesh name, 4x4 in Blender axes)] of the gun in the hands or on the back

Everything inside is in Unity's space (x right, y up, z ahead, left-handed); FLIP turns it into Blender's (Z up, the
character looks along -Y). Only numpy, so it also runs without Blender.
"""
import math
import os
import re

import numpy as np

ROOT = os.environ.get("GZ_ROOT") or os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ASSETS = os.path.join(ROOT, "Assets", "GameZombie")


def originals():
    """The survivors as survivors.cmd makes them, without gear. survivor_base.py keeps a copy, so that a second run does not put gear on gear."""
    kept = os.path.join(ROOT, ".tmp", "asset-work", "gear", "base")
    return kept if os.path.isdir(kept) else os.path.join(ASSETS, "Art", "Characters", "Survivors")


FLIP = np.array([[-1.0, 0, 0, 0], [0, 0, -1, 0], [0, 1, 0, 0], [0, 0, 0, 1]])  # unity -> blender
JOINTS = ["Hips", "Spine", "Chest", "UpperChest", "Neck", "Head", "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
          "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "LeftToes",
          "RightUpperLeg", "RightLowerLeg", "RightFoot", "RightToes"]
J = {name: i for i, name in enumerate(JOINTS)}
CLIPS = ["Idle", "Walk", "Jog", "Sprint", "CrouchIdle", "CrouchWalk", "Air", "Aim", "Kneel", "Fall", "Hit"]
GUNS = ["Pistol", "Rifle", "Shotgun", "Smg", "Machete", "Carbine", "Sniper", "Lmg", "Sawed", "Launcher", "Crossbow", "Axe", "Revolver"]
LIKE = {"Carbine": "Rifle", "Sniper": "Rifle", "Lmg": "Rifle", "Sawed": "Shotgun", "Launcher": "Shotgun", "Crossbow": "Rifle",
        "Axe": "Machete", "Revolver": "Pistol"}

# low, low euler, ready, ready euler, aim, run, run euler, twist: SurvivorAnimator.Carries
CARRY = {
    "Pistol": ((.05, -.33, .27), (38, -12, 0), (.04, -.06, .4), (0, 0, 0), (.02, .045, .42), (.13, -.26, .22), (-48, -10, 0), 4),
    "Rifle": ((.12, -.29, .12), (26, -24, 0), (.1, -.13, .17), (0, 0, 0), (.055, -.03, .18), (.13, -.32, .12), (-28, -52, 10), 32),
    "Shotgun": ((.12, -.28, .1), (26, -24, 0), (.1, -.12, .14), (0, 0, 0), (.055, -.02, .12), (.13, -.32, .1), (-28, -52, 10), 36),
    "Smg": ((.12, -.28, .14), (26, -24, 0), (.1, -.11, .19), (0, 0, 0), (.055, -.005, .2), (.13, -.31, .13), (-28, -52, 10), 28),
    "Machete": ((.27, -.4, .16), (38, -6, 8), (.23, -.17, .3), (-58, -16, 10), (.23, -.15, .31), (.26, -.27, .2), (-66, 6, 6), 0),
}


# ------------------------------------------------------------------------------------------- quaternions (x, y, z, w)

def q(x, y, z, w):
    return np.array([x, y, z, w], float)


ONE = q(0, 0, 0, 1)


def mul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return q(aw * bx + ax * bw + ay * bz - az * by, aw * by + ay * bw + az * bx - ax * bz,
             aw * bz + az * bw + ax * by - ay * bx, aw * bw - ax * bx - ay * by - az * bz)


def inv(a):
    return a * (-1, -1, -1, 1) / a.dot(a)


def rot(a, v):
    u, w = a[:3], a[3]
    t = 2 * np.cross(u, v)
    return np.asarray(v, float) + w * t + np.cross(u, t)


def axis(v, degrees):
    v = np.asarray(v, float)
    n = np.linalg.norm(v)
    if n < 1e-9:
        return ONE
    h = math.radians(degrees) / 2
    return np.append(v / n * math.sin(h), math.cos(h))


def euler(x, y, z):
    return mul(mul(axis((0, 1, 0), y), axis((1, 0, 0), x)), axis((0, 0, 1), z))


def slerp(a, b, t):
    t = min(max(t, 0.0), 1.0)
    d = a.dot(b)
    if d < 0:
        b, d = -b, -d
    if d > .9995:
        r = a + (b - a) * t
        return r / np.linalg.norm(r)
    k = math.acos(min(d, 1))
    return (a * math.sin((1 - t) * k) + b * math.sin(t * k)) / math.sin(k)


def unit(v):
    v = np.asarray(v, float)
    return v / max(np.linalg.norm(v), 1e-12)


def between(a, b):
    a, b = unit(a), unit(b)
    d = a.dot(b)
    if d < -.999999:
        side = np.cross((1, 0, 0), a)
        return axis(side if np.linalg.norm(side) > 1e-6 else np.cross((0, 1, 0), a), 180)
    r = np.append(np.cross(a, b), 1 + d)
    return r / np.linalg.norm(r)


def matrix(a):
    x, y, z, w = a
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def from_matrix(m):
    t = np.trace(m)
    if t > 0:
        s = math.sqrt(t + 1) * 2
        return q((m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / 4)
    i = int(np.argmax(np.diag(m)))
    j, k = (i + 1) % 3, (i + 2) % 3
    s = math.sqrt(max(m[i, i] - m[j, j] - m[k, k] + 1, 1e-12)) * 2
    r = np.zeros(4)
    r[i], r[j], r[k], r[3] = s / 4, (m[j, i] + m[i, j]) / s, (m[k, i] + m[i, k]) / s, (m[k, j] - m[j, k]) / s
    return r


def look(ahead, up):
    z = unit(ahead)
    x = unit(np.cross(up, z))
    return from_matrix(np.stack([x, np.cross(z, x), z], 1))


def lerp(a, b, t):
    return np.asarray(a, float) + (np.asarray(b, float) - np.asarray(a, float)) * min(max(t, 0), 1)


def smooth(a, b, t):
    t = min(max(t, 0), 1)
    return a + (b - a) * t * t * (3 - 2 * t)


def ease(t):
    return smooth(0, 1, t)


# ----------------------------------------------------------------------------------------------------------- files

NUMBER = r"(-?[\d.]+(?:e-?\d+)?)"
QUAT = re.compile(r"\{x: " + NUMBER + ", y: " + NUMBER + ", z: " + NUMBER + ", w: " + NUMBER + r"\}")
VEC = re.compile(r"\{x: " + NUMBER + ", y: " + NUMBER + ", z: " + NUMBER + r"\}")


def quats(text):
    return np.array([[float(x) for x in m] for m in QUAT.findall(text)])


def vecs(text):
    return np.array([[float(x) for x in m] for m in VEC.findall(text)])


class Node:
    def __init__(self):
        self.name, self.parent, self.children = "", None, []
        self.position, self.rotation, self.scale = np.zeros(3), ONE, np.ones(3)
        self.active = True

    # World transform; the few scales in these prefabs are uniform or on leaves without children.
    def world(self):
        if self.parent is None:
            return self.position, self.rotation
        p, r = self.parent.world()
        return p + rot(r, self.position), mul(r, self.rotation)

    @property
    def at(self):
        return self.world()[0]

    @property
    def turn(self):
        return self.world()[1]

    def set(self, at=None, turn=None):
        p, r = self.parent.world() if self.parent else (np.zeros(3), ONE)
        if turn is not None:
            self.rotation = mul(inv(r), turn)
        if at is not None:
            self.position = rot(inv(r), np.asarray(at, float) - p)

    def matrix(self):
        p, r = self.world()
        m = np.eye(4)
        m[:3, :3], m[:3, 3] = matrix(r), p
        return m


class Clips:
    def __init__(self):
        text = open(os.path.join(ASSETS, "Art", "Characters", "Survivors", "SM_Survivor.asset"), encoding="utf-8").read()
        head, rest = text.split("  _hips:\n")
        hips, turns = rest.split("  _turns:\n")
        self.hips, self.turns = vecs(hips), quats(turns).reshape(-1, len(JOINTS), 4)
        self.clips = {}
        for motion, block in zip(CLIPS, head.split("  - Name: ")[1:]):
            f = dict(re.findall(r"(\w+): ([-\d.]+)", block))
            self.clips[motion] = (int(f["Start"]), int(f["Count"]), f["Loop"] == "1", float(f["Seconds"]), float(f["Stride"]))

    def sample(self, motion, seconds):
        start, count, loop, length, _ = self.clips[motion]
        at = (seconds / length % 1) * count if loop else min(max(seconds / length, 0), 1) * (count - 1)
        a = min(int(at), count - 1)
        b = (a + 1) % count if loop else min(a + 1, count - 1)
        t = at - a
        a, b = a + start, b + start
        return lerp(self.hips[a], self.hips[b], t), np.array([slerp(self.turns[a, i], self.turns[b, i], t) for i in range(len(JOINTS))])


CLIP_CACHE = []


class Body:
    def __init__(self, person):
        self.person = person
        if not CLIP_CACHE:
            CLIP_CACHE.append(Clips())
        self.clips = CLIP_CACHE[0]
        text = open(os.path.join(ASSETS, "Prefabs", f"PF_Body_{person}.prefab"), encoding="utf-8").read()
        self.nodes, names, behaviours, owner, meshes = {}, {}, {}, {}, {}
        for block in text.split("\n--- !u!")[1:]:
            kind, ident = re.match(r"(\d+) &(-?\d+)", block).groups()
            if kind == "1":
                names[ident] = (re.search(r"m_Name: (.*)", block).group(1).strip(), "m_IsActive: 1" in block)
            elif kind == "4":
                n = self.nodes[ident] = Node()
                owner[ident] = re.search(r"m_GameObject: \{fileID: (-?\d+)\}", block).group(1)
                n.position = vecs(re.search(r"m_LocalPosition: (.*)", block).group(1))[0]
                n.rotation = quats(re.search(r"m_LocalRotation: (.*)", block).group(1))[0]
                n.scale = vecs(re.search(r"m_LocalScale: (.*)", block).group(1))[0]
                n.father = re.search(r"m_Father: \{fileID: (-?\d+)\}", block).group(1)
            elif kind == "114":
                behaviours[ident] = block
            elif kind == "33":
                meshes[re.search(r"m_GameObject: \{fileID: (-?\d+)\}", block).group(1)] = re.search(r"m_Mesh: \{fileID: (-?\d+), guid: (\w+)", block).groups()
        for ident, n in self.nodes.items():
            n.name, n.active = names[owner[ident]]
            n.mesh = meshes.get(owner[ident])
            n.parent = self.nodes.get(n.father)
            if n.parent:
                n.parent.children.append(n)
        ref = lambda s: self.nodes.get(re.search(r"fileID: (-?\d+)", s).group(1))
        main = next(b for b in behaviours.values() if "SurvivorBody" in b)
        part = lambda key, stop: main.split(f"  {key}:\n")[1].split(f"\n  {stop}")[0]
        self.joints = [ref(x) for x in part("_joints", "_straight").splitlines() if "fileID" in x]
        self.straight = quats(part("_straight", "_legLength"))
        self.leg, self.ankle, self.toe = (float(re.search(rf"  {k}: ([-\d.]+)", main).group(1)) for k in ("_legLength", "_ankleHeight", "_toeHeight"))
        self.guns = {}
        for name, ident in zip(GUNS, re.findall(r"fileID: (-?\d+)", part("_guns", "_gunSpace"))):
            b = behaviours[ident]
            game = re.search(r"m_GameObject: \{fileID: (-?\d+)\}", b).group(1)
            gun = dict(root=next(self.nodes[i] for i in self.nodes if owner[i] == game), one="_oneHanded: 1" in b, arms={})
            for side, stop in (("_left", "  _right:"), ("_right", "  _slideTravel")):
                arm = b.split(f"  {side}:\n")[1].split("\n" + stop)[0]
                one = lambda key: ref(re.search(rf"    {key}: (.*)", arm).group(1))
                lists = lambda key, to: quats(arm.split(f"    {key}:")[1].split(f"    {to}:")[0])
                gun["arms"][side] = dict(upper=one("Upper"), elbow=one("Elbow"), forearm=one("Forearm"), hand=one("Hand"), grip=one("Grip"),
                                         fingers=[ref(x) for x in arm.split("    Fingers:")[1].split("    Closed:")[0].splitlines() if "fileID" in x],
                                         closed=lists("Closed", "OnMagazine"), open=lists("Open", "ToElbow"))
            self.guns[name] = gun
        self.space = ref(re.search(r"  _gunSpace: (.*)", main).group(1))
        self.root = self.space.parent
        self.bones = [n for n in self.nodes.values() if n.name.startswith("Bip01") or n.name.startswith("Socket_Weapon")]
        self.rest = {n.name: n.matrix() for n in self.bones}
        self.start = {n: (n.position.copy(), n.rotation.copy()) for n in self.nodes.values()}
        self.size = self.leg / .756

    # ------------------------------------------------------------------------------------------ SurvivorAnimator

    def pose(self, state="low", gun="Rifle", seconds=1.0, pitch=0.0, speed=None, phase=.2, stowed=None):
        """States: low, ready, aim, walk, sprint, crouch, crouchwalk, revive, heal, air, downed, dead, falling, turned."""
        for n, (p, r) in self.start.items():
            n.position, n.rotation = p.copy(), r.copy()
        rig, like = self.guns[gun], LIKE.get(gun, gun)
        low, low_e, ready_p, ready_e, aim_p, run_p, run_e, twist = CARRY[like]
        ready = 1.0 if state in ("ready", "aim", "walk", "crouch", "downed", "dead", "falling", "turned") else 0.0
        aim = 1.0 if state == "aim" else 0.0
        run = 1.0 if state == "sprint" else 0.0
        crouch = 1.0 if state in ("crouch", "crouchwalk") else 0.0
        busy = 1.0 if state in ("revive", "heal") else 0.0
        kneel = 1.0 if state == "revive" else 0.0
        air = 1.0 if state == "air" else 0.0
        yaw = 45.0 if state == "turned" else 0.0
        if speed is None:
            speed = dict(walk=4.0, sprint=6.0, crouchwalk=2.0).get(state, 0.0)
        S = self.clips.sample
        hips, turns = S("Idle", seconds)

        def blend(other, w):
            nonlocal hips
            if w <= 0:
                return
            hips = lerp(hips, other[0], w)
            for i in range(len(JOINTS)):
                turns[i] = slerp(turns[i], other[1][i], w)

        # legs
        in_run = 0.0
        if speed > 0 and crouch < 1:
            _, _, _, length, stride = self.clips.clips["Walk"]
            here = stride * self.leg / length
            blend(S("Walk", phase * length), smooth(0, 1, speed / (here * .7)))
            for clip in ("Jog", "Sprint"):
                _, _, _, length, stride = self.clips.clips[clip]
                there = stride * self.leg / length
                t = min(max((speed - here) / (there - here), 0), 1)
                if t <= 0:
                    break
                blend(S(clip, phase * length), t)
                here, in_run = there, max(in_run, t)
        if crouch > 0:
            c = S("CrouchIdle", seconds)
            w = S("CrouchWalk", phase * self.clips.clips["CrouchWalk"][3])
            k = min(speed / .8, 1)
            blend((lerp(c[0], w[0], k), np.array([slerp(c[1][i], w[1][i], k) for i in range(len(JOINTS))])), 1)
        if air:
            blend(S("Air", seconds), 1)
        grounded = (1 - air) * (1 - in_run * (1 - crouch))

        # upper body
        firm = 1 + (.55 - 1) * run
        view = euler(0, yaw, 0)
        turn = twist * (.55 + .45 * ready) * (1 - busy)
        before = turns[J["UpperChest"]].copy()
        arms = S("Aim", seconds)[1]
        torso = lambda share: mul(mul(view, euler(pitch * share, 0, 0)), euler(0, turn, 0))
        put = lambda name, t, w: turns.__setitem__(J[name], slerp(turns[J[name]], mul(t, arms[J[name]]), w * firm))
        put("Spine", torso(.2), .4)
        put("Chest", torso(.4), .75)
        top = torso(.55)
        put("UpperChest", top, .92)
        turned = mul(turns[J["UpperChest"]], inv(before))
        for i in range(J["LeftShoulder"], J["RightHand"] + 1):
            turns[i] = mul(turned, turns[i]) if rig["one"] and i <= J["LeftHand"] else mul(top, arms[i])
        head = mul(view, euler(pitch * .85, 0, -9 * ready if turn > 10 else 0))
        turns[J["Neck"]], turns[J["Head"]] = slerp(top, head, .55), head

        if busy:
            k = S("Kneel", seconds)
            for i in range(J["LeftShoulder"], J["RightHand"] + 1):
                turns[i] = slerp(turns[i], k[1][i], busy)
            blend(k, kneel)
            grounded += (1 - grounded) * kneel

        lying = state in ("downed", "dead", "falling")
        both = prop = 0.0
        if lying:
            length = self.clips.clips["Fall"][3]
            time = dict(falling=seconds * 1.3).get(state, length)
            a = list(S("Fall", time))
            if state == "downed":
                prop, both = 1.0, 0.0 if rig["one"] or like == "Pistol" else 1.0
                self._prop(a, pitch, both, view)
            blend(a, 1)
            grounded = 1.0

        # SurvivorBody.Apply
        self._place(hips, turns, lying, grounded)

        # hold
        up = max(ready, aim)
        place = lerp(lerp(lerp(low, ready_p, ready), aim_p, aim), run_p, run)
        way = slerp(slerp(euler(*low_e), euler(*ready_e), up), euler(*run_e), run)
        if lying:
            place = lerp((.12, .02, .44), np.add(aim_p, (.03, .04, .07)), both)
        self.space_turn = mul(view, euler(pitch * (.35 + .65 * up) * (1 - .7 * run), 0, 0))
        armed = state != "dead" and busy < .5 and (not lying or prop > 0)
        hold = 1.0 if armed else 0.0
        self.space.set(self.joints[J["Neck"]].at, self.space_turn)
        node = rig["root"]
        if armed:
            node.set(self.space.at + rot(self.space_turn, place * self.size), mul(self.space_turn, way))
            self._reach(rig["arms"]["_right"], node, -1, hold)
            for f, turn_ in zip(rig["arms"]["_right"]["fingers"], rig["arms"]["_right"]["closed"]):
                f.rotation = turn_.copy()
            left = rig["arms"]["_left"]
            on = hold * (1 if not lying else both)
            if rig["one"] or on == 0:
                for f, turn_ in zip(left["fingers"], left["open"]):
                    f.rotation = turn_.copy()
            else:
                self._reach(left, node, 1, on)
                for f, turn_ in zip(left["fingers"], left["closed"]):
                    f.rotation = turn_.copy()
        else:
            for side in ("_left", "_right"):
                for f, turn_ in zip(rig["arms"][side]["fingers"], rig["arms"][side]["open"]):
                    f.rotation = turn_.copy()
        self.shown = [gun] if armed else []
        if stowed is None:
            stowed = gun if not armed and not lying else None
        if stowed and stowed not in self.shown:
            self._stow(self.guns[stowed]["root"])
            self.shown.append(stowed)
        return self.moves()

    def _prop(self, a, pitch, both, view):
        turns, twist = a[1], 30 * both

        def put(name, t, share=1.0):
            turns[J[name]] = slerp(turns[J[name]], mul(view, t), share)

        def knee(name, outward, share):
            i = J[name]
            for k, x in enumerate((-128, -28, 0, 0)):
                turns[i + k] = slerp(turns[i + k], mul(view, euler(x, outward, 0)), share)
        put("Hips", euler(-66, 0, 0))
        put("Spine", euler(-56, twist * .3, 0))
        put("Chest", euler(-44, 6 + twist * .6, 0))
        put("UpperChest", euler(-34, 10 + twist, 0))
        put("Neck", euler(-16 + pitch * .4, 0, 0))
        put("Head", euler(-4 + pitch * .7, 0, 0))
        put("LeftShoulder", euler(-34, 10 + twist, 0))
        put("LeftUpperArm", between((-1, 0, 0), (-.75, -.5, -.42)))
        put("LeftLowerArm", between((-1, 0, 0), (-.2, -.95, .02)))
        put("LeftHand", euler(0, -35, 0))
        put("RightShoulder", euler(-20, 6 + twist, 0))
        put("RightUpperArm", between((1, 0, 0), (.35, -.3, .9)))
        put("RightLowerArm", between((1, 0, 0), (-.05, .1, 1)))
        put("RightHand", between((1, 0, 0), (0, 0, 1)))
        knee("RightUpperLeg", 8, 1 - both)
        knee("LeftUpperLeg", -8, both)

    # ---------------------------------------------------------------------------------------------- SurvivorBody

    def _place(self, hips, turns, lying, grounded):
        joints = self.joints
        joints[0].set(hips * self.leg)
        for i, n in enumerate(joints):
            n.set(turn=mul(turns[i], self.straight[i]))

        def foot(i):
            heel = joints[i].at + rot(turns[i], (0, -self.ankle, -.04))
            toe = joints[i + 1].at + rot(turns[i + 1], (0, -self.toe, .05))
            return min(heel[1], toe[1])
        lowest = min(foot(J["LeftFoot"]), foot(J["RightFoot"]))
        y = lambda name: joints[J[name]].at[1]
        if lying or y("Hips") < self.leg * .6:
            lowest = min(lowest, y("Hips") - .11, y("UpperChest") - .12, y("Head") - .07, y("LeftLowerLeg") - .055,
                         y("RightLowerLeg") - .055, y("LeftHand") - .03)
        joints[0].set(joints[0].at - np.array([0, lowest * grounded if lowest > 0 else lowest, 0]))

    @staticmethod
    def _stowed():
        """Where the game hangs a gun on each person's bag (SurvivorGear.cs), in the space of the chest."""
        path = os.path.join(ASSETS, "Scripts", "Editor", "Art", "SurvivorGear.cs")
        text = open(path, encoding="utf-8").read() if os.path.exists(path) else ""
        return {m[1]: tuple(float(x) for x in m.groups()[1:]) for m in re.finditer(r'case "(\w+)": return new Vector3\((-?[\d.]+)f, (-?[\d.]+)f, (-?[\d.]+)f\)', text)}

    def _stow(self, node):
        chest = self.joints[J["UpperChest"]]
        turn = mul(chest.turn, inv(self.straight[J["UpperChest"]]))
        place = self._stowed().get(self.person, (.07, .02, -.115))
        node.set(chest.at + rot(turn, place), mul(turn, look((-.42, -.9, 0), (.9, -.42, 0))))

    # ---------------------------------------------------------------------------------------------- ViewModelRig

    def _reach(self, arm, gun, outward, weight):
        upper, elbow, hand, grip = arm["upper"], arm["elbow"], arm["hand"], arm["grip"]
        wrist, turn = grip.world()
        a, b = np.linalg.norm(upper.at - elbow.at), np.linalg.norm(elbow.at - hand.at)
        shoulder = upper.at
        way = wrist - shoulder
        distance, longest = np.linalg.norm(way), (a + b) * .985
        way = way / max(distance, 1e-5)
        if distance > longest:
            shoulder = shoulder + way * min(distance - longest, .07)
            upper.set(shoulder)
            back, off = -rot(gun.turn, (0, 0, 1)), wrist - shoulder
            half = off.dot(back)
            rest = half * half - off.dot(off) + longest ** 2
            wrist = wrist + back * max(0, -half - math.sqrt(rest)) if rest >= 0 else shoulder + unit(off) * longest
            way = wrist - shoulder
            distance = np.linalg.norm(way)
            way = way / distance
        distance = max(distance, abs(a - b) * 1.05)
        pole = rot(self.space_turn, (-.55 * outward, -1, -.1))
        pole = unit(pole - way * pole.dot(way))
        along = (a * a - b * b + distance ** 2) / (2 * distance)
        bend = shoulder + way * along + pole * math.sqrt(max(0, a * a - along * along))
        upper.set(turn=mul(between(elbow.at - shoulder, bend - shoulder), upper.turn))
        elbow.set(turn=mul(between(hand.at - elbow.at, wrist - elbow.at), elbow.turn))
        ax = unit(wrist - bend)
        t = mul(turn, inv(hand.turn))
        roll = 2 * math.degrees(math.atan2(t[:3].dot(ax), t[3]))
        roll = (roll + 180) % 360 - 180
        arm["forearm"].set(turn=mul(axis(ax, roll * .55), arm["forearm"].turn))
        hand.set(wrist, turn)

    # ------------------------------------------------------------------------------------------------------ result

    def moves(self):
        """Bone name -> 4x4 in Blender axes that takes a point of the bind pose to where it is now."""
        back = np.linalg.inv(FLIP)
        return {n.name: FLIP @ n.matrix() @ np.linalg.inv(self.rest[n.name]) @ back for n in self.bones}

    def joint(self, name):
        return (FLIP @ np.append(self.joints[J[name]].at, 1))[:3]

    def gun_parts(self):
        """(gun, part name, 4x4) of every mesh of the guns in sight. The matrix takes Unity's mesh space to Blender's world."""
        out = []

        def walk(gun, n):
            if n.mesh and n.name != "Fingers":
                out.append((gun, n.name, FLIP @ n.matrix()))
            for c in n.children:
                walk(gun, c)
        for gun in self.shown:
            walk(gun, self.guns[gun]["root"])
        return out


if __name__ == "__main__":
    body = Body("Nurse")
    print("leg", body.leg, "bones", len(body.bones))
    for state in ("low", "aim", "sprint", "crouch", "downed", "dead", "revive"):
        body.pose(state)
        print(state, "head", body.joint("Head").round(2), "left hand", body.joint("LeftHand").round(2), "right hand", body.joint("RightHand").round(2),
              [p[1] for p in body.gun_parts()])
