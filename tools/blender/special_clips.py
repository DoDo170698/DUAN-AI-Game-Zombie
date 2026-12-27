"""Clips the clip library does not have, for Bầu Sô (Showman) and Ông Gác (Guard), posed by code on the Bip01 skeleton:
  tools\\blender.cmd -b ... --python tools/blender/special_clips.py -- export|preview [clip ...]
One clip per FBX, armature only, 30 fps, in place, same rest pose as the bodies. World here: Z up, face towards -Y, metres."""
import json, math, os, sys
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import special_build as S  # noqa: E402
import special_cart as C  # noqa: E402
from special_build import T, lib, body_build, hw  # noqa: E402

OUT = os.path.join(S.OUT, "Clips"); FPS = 30; B = "Bip01 "; rad = math.radians
FINGER = Vector((.519, -.250, -.818)).normalized()
SHAFT = Vector((C.SHAFT["x"] / 1.35, 0, C.SHAFT["z"] / 1.35))                               # in body units


def rot(x=0, y=0, z=0): return (Matrix.Rotation(rad(z), 3, "Z") @ Matrix.Rotation(rad(y), 3, "Y") @ Matrix.Rotation(rad(x), 3, "X"))


def frame(d, pole):
    """Rotation matrix whose columns are the direction, the pole made square to it, and their normal."""
    d = d.normalized(); p = (pole - d * pole.dot(d)).normalized(); return Matrix((d, p, d.cross(p))).transposed()


def ease(t): t = max(0, min(1, t)); return t * t * (3 - 2 * t)
def keys(t, *kv):
    """Eased interpolation through (time, value) pairs."""
    for (a, u), (b, v) in zip(kv, kv[1:]):
        if t <= b: return u + (v - u) * ease((t - a) / (b - a))
    return kv[-1][1]


class Rig:
    def __init__(self, arm):
        self.arm = arm; W = arm.matrix_world; self.rest = {b.name: W @ b.matrix_local for b in arm.data.bones}; self.order = []; self.parent = {b.name: b.parent and b.parent.name for b in arm.data.bones}
        def walk(b):
            self.order.append(b.name)
            for c in b.children: walk(c)
        for b in arm.data.bones:
            if not b.parent: walk(b)
        self.r3 = {n: m.to_quaternion().to_matrix() for n, m in self.rest.items()}; self.h = {n: m.translation.copy() for n, m in self.rest.items()}
        q = lambda s, v: Vector((v.x * s, v.y, v.z)); self.grip = {s: (self.h[B + ("L" if s > 0 else "R") + " Hand"], q(s, FINGER)) for s in (1, -1)}; self.mir = q

    def fix(self):
        """The bar axis always points forward."""
        for g in GRIP.values():
            if g["axis"].y > 0: g["axis"] = -g["axis"]

    def solve(self, pose, reach):
        """pose: extra rotation per bone in the axes of the standing body, 'move': shift of the pelvis, 'feet'/'hands': targets."""
        D, H = {}, {}                                                    # world rotation from rest, joint position
        limb = {}
        for n in self.order:
            p = self.parent[n]; e = pose.get(n.replace(B, ""), None); e = rot(*e) if e else Matrix.Identity(3)
            if n in limb: D[n], H[n] = limb[n]; continue
            if not p: D[n], H[n] = e, self.h[n].copy()
            else: D[n] = D[p] @ e; H[n] = H[p] + D[p] @ (self.h[n] - self.h[p])
            if n == B + "Pelvis": H[n] = H[n] + Vector(pose.get("move", (0, 0, 0)))
            for s in (1, -1):
                k = B + ("L " if s > 0 else "R ")
                # the loop is already at the thigh / upper arm: take the solved turn back, or only the calf / forearm gets it and a game that keeps rotations alone never bends the limb
                if n == k + "Thigh" and "feet" in pose: self.two(limb, H[n], k + "Thigh", k + "Calf", k + "Foot", *pose["feet"][s], reach); D[n], H[n] = limb[n]
                if n == k + "UpperArm" and pose.get("hands", {}).get(s): self.two(limb, H[n], k + "UpperArm", k + "Forearm", k + "Hand", *pose["hands"][s], reach, True); D[n], H[n] = limb[n]
        return {n: Matrix.Translation(H[n]) @ (D[n] @ self.r3[n]).to_4x4() for n in self.order}, D, H

    def two(self, limb, a, n1, n2, n3, target, Rend, pole, reach, arm=False):
        h = self.h; l1, l2 = (h[n2] - h[n1]).length, (h[n3] - h[n2]).length; d = target - a; L = d.length; reach.append(L / (l1 + l2)); L2 = min(L, (l1 + l2) * .9985); u = d.normalized(); end = a + u * L2
        x = (l1 * l1 - l2 * l2 + L2 * L2) / (2 * L2); y = math.sqrt(max(l1 * l1 - x * x, 0)); p = (pole - u * pole.dot(u)).normalized(); mid = a + u * x + p * y
        rd = h[n3] - h[n1]; ru = rd.normalized(); rp = h[n2] - h[n1]; rp = rp - ru * rp.dot(ru)
        R1 = frame(mid - a, p) @ frame(h[n2] - h[n1], rp).transposed(); R2 = frame(end - mid, p) @ frame(h[n3] - h[n2], rp).transposed()
        if arm:                                                          # half of the wrist's roll goes into the forearm
            ax = (h[n3] - h[n2]).normalized(); q = (R2.transposed() @ Rend).to_quaternion(); w = 2 * math.atan2(Vector((q.x, q.y, q.z)).dot(ax), q.w); w = (w + math.pi) % (2 * math.pi) - math.pi; R2 = R2 @ Quaternion(ax, w * .5).to_matrix()
        limb[n1] = (R1, a.copy()); limb[n2] = (R2, mid); limb[n3] = (Rend, end)

    def hold(self, s, grip, d, axis):
        """Wrist position and hand rotation that put the closed fist round a bar: d where the fingers' roots point, axis along the bar."""
        w, f = self.grip[s]; g = GRIP[s]; Rh = frame(d, axis) @ frame(f, g["axis"]).transposed(); return grip - Rh @ (g["center"] - w), Rh

    def foot(self, s, y, lift, pitch, x=0.0, yaw=0.0):
        """Ankle for a flat foot shifted by y; heel up turns about the ball, toe up about the heel."""
        n = B + ("L " if s > 0 else "R ") + "Foot"; a = self.h[n]; ball = Vector((a.x, -.105, .012)) if pitch > 0 else Vector((a.x, .065, .0)); Rf = rot(pitch, 0, yaw)
        return ball + Rf @ (a - ball) + Vector((x, y, lift)), Rf


GRIP = {}
OPEN = []                                                                                    # clips that end in another pose than they start


def step(ph, duty, front, back, lift, heel, toe):
    """Foot on the ground from front to back at constant speed, then swung forward. Returns y, lift, pitch."""
    if ph < duty:
        t = ph / duty; return front + (back - front) * t, 0.0, (toe * (1 - ease(t / .16)) if t < .16 else heel * ease((t - .58) / .42))
    t = (ph - duty) / (1 - duty); y = back + (front - back) * ease(t) ; v = (back - front) / duty * (1 - duty)              # leave and arrive with the ground's speed
    y += v * (t * (1 - t) ** 2 * 1.0 - t * t * (1 - t) * 1.0) * .9; return y, lift * math.sin(math.pi * t) ** 1.2, heel * (1 - ease(t / .55)) + toe * ease((t - .5) / .5)


def showman_arms(rig, H_like=0.0, bob=0.0, y=.10):
    out = {}
    for s in (1, -1):
        w, Rh = rig.hold(s, Vector((SHAFT.x * s, y, SHAFT.z + bob)), Vector((s * .05, .10, -1)), Vector((0, -1, 0))); out[s] = (w, Rh, Vector((s * .55, .9, .1)))
    return out


def haul(rig, f, n=24):
    p = f / n; c = 2 * math.pi * p; feet = {}; duty = .58; travel = 1.9 * n / FPS * duty
    for s in (1, -1):
        y, l, a = step((p + (0 if s > 0 else .5)) % 1, duty, -.43, -.43 + travel, .085, 40, -10); w, Rf = rig.foot(s, y, l, a, -s * .015, s * 7); feet[s] = (w, Rf, Vector((s * .18, -1, .1)))
    push = math.cos(2 * c - .7)                                                             # a pull with every step
    return {"move": (.030 * math.sin(c + .35), -.10 + .018 * push, -.118 + .014 * math.cos(2 * c + 2.6)), "Pelvis": (12 + 2 * push, 3 * math.sin(c + .3), 6 * math.cos(c)), "Spine": (9 + 2 * push, 0, -3 * math.cos(c)), "Spine1": (7, -2 * math.sin(c), -3 * math.cos(c)), "Spine2": (4, -2 * math.sin(c), -3 * math.cos(c)),
            "Neck": (-9 - 2 * push, 0, 2 * math.cos(c)), "Head": (-13, 9 + 3 * math.sin(c + .6), 7), "L Clavicle": (0, 8, 8), "R Clavicle": (0, -8, -8), "feet": feet, "hands": showman_arms(rig), "toe": True}


def stance(rig, dz=0.0, spread=.05, knee=1.0):
    out = {}
    for s in (1, -1): w, Rf = rig.foot(s, -.06 if s > 0 else .10, 0, 0, s * spread, s * 12); out[s] = (w, Rf, Vector((s * .35, -1, .1)))
    return out


def stomp(rig, f, n=42):
    t = f / FPS; hit = .7; up = keys(t, (0, 0), (.12, 0), (.48, 1), (.58, 1), (hit, 0), (1.4, 0)); jolt = 0 if t < hit else math.exp(-(t - hit) * 6) * math.cos((t - hit) * 26); crunch = keys(t, (0, 0), (.45, -.55), (.58, -.6), (hit + .03, 1), (.95, .8), (1.4, 0)); feet = stance(rig)
    w, Rf = rig.foot(-1, .10 - .34 * up, .46 * up, -14 * up, -.05, -12); feet[-1] = (w, Rf, Vector((-.45, -1, .35)))
    return {"move": (.075 * up, -.02 - .03 * crunch, -.060 - .085 * max(crunch, 0) + .022 * up - .018 * jolt), "Pelvis": (6 + 9 * crunch, -5 * up, 0), "Spine": (5 + 10 * crunch, 4 * up, 0), "Spine1": (4 + 9 * crunch, 3 * up, 0), "Spine2": (2 + 7 * crunch + 3 * jolt, 0, 0), "Neck": (-4 - 4 * crunch, 0, 0),
            "Head": (-8 - 17 * crunch + 6 * jolt, 7, 0), "MJaw": (keys(t, (0, 0), (.5, 0), (hit, 1), (1.1, .8), (1.4, 0)) * 16, 0, 0), "L Clavicle": (0, 8 - 10 * up, 8), "R Clavicle": (0, -8 + 10 * up, -8), "feet": feet, "hands": showman_arms(rig, bob=.012 * jolt), "toe": True}


def short(rig, f, n=45):
    c = 2 * math.pi * f / n; b = lambda k, a: math.sin(k * c + a); j = lambda a: .6 * b(11, a) + .4 * b(8, a * 2.1 + 1); surge = .5 + .5 * b(2, 0); feet = {}
    for s in (1, -1): w, Rf = rig.foot(s, -.06 if s > 0 else .10, 0, max(0, 7 * j(s)) , s * .07, s * 16); feet[s] = (w, Rf, Vector((s * (.35 + .12 * j(2 + s)), -1, .1)))
    return {"move": (.028 * b(1, .4) + .008 * j(0), .03 + .010 * j(1), -.105 - .030 * surge + .008 * j(2)), "Pelvis": (-5 + 2 * j(.3), 4 * b(1, 1) + 1.5 * j(3), 3 * j(4)), "Spine": (-6 - 5 * surge + 3 * j(.5), 2 * j(1.3), 3 * b(1, 2)), "Spine1": (-6 - 5 * surge + 2.5 * j(2.2), 2 * j(5), 0), "Spine2": (-5 - 4 * surge + 3 * j(3.1), 0, 3 * j(.9)),
            "Neck": (-6 - 8 * surge + 4 * j(1.7), 5 * b(1, .2), 0), "Head": (-10 - 10 * surge + 6 * j(2.9), 12 * b(1, .8) + 5 * j(.2), 9 * j(1.1)), "MJaw": (12 + 8 * j(4.4), 0, 0), "L Clavicle": (0, -10 + 4 * j(.1), 6), "R Clavicle": (0, 10 + 4 * j(1.9), -6), "feet": feet, "hands": showman_arms(rig, bob=.008 * j(3.7)), "toe": True}


def guard_torso(look=0.0):
    return {"Pelvis": (8, 0, 0), "Spine": (10, 0, 0), "Spine1": (9, 0, 0), "Spine2": (8, 0, 0), "Neck": (2, 0, 0), "Head": (-20, 0, look)}


def torch(rig, yaw, dy=0.0, dz=0.0, tilt=7):
    a = rad(yaw); Rz = Matrix.Rotation(a, 3, "Z"); o = Vector((.235, -.085, 0)); g = Rz @ Vector((0, -.17, 0)) + o + Vector((0, dy - .03, 1.00 + dz)); w, Rh = rig.hold(1, g, Rz @ Vector((.12, -.30, -1)), Rz @ Vector((0, -math.cos(rad(tilt)), -math.sin(rad(tilt))))); return (w, Rh, Vector((.75, .8, -.05)))


def patrol(rig, f, n=64):
    p = f / n; c = 2 * math.pi * p; g = 2 * c; feet = {}; duty = .62; travel = 1.2 * (n / 2) / FPS * duty; yaw = 32 * math.sin(c)
    for s in (1, -1):
        y, l, a = step((2 * p + (0 if s > 0 else .5)) % 1, duty, -.39, -.39 + travel, .038, 24, -7); w, Rf = rig.foot(s, y, l, a, 0, s * 9); feet[s] = (w, Rf, Vector((s * .15, -1, .1)))
    o = guard_torso(); o.update({"move": (.022 * math.sin(g + .35), -.03, -.055 + .010 * math.cos(2 * g + 2.6)), "Pelvis": (8, 2.5 * math.sin(g + .3), 4 * math.cos(g)), "Spine1": (9, 0, yaw * .16 - 2 * math.cos(g)), "Spine2": (8, 0, yaw * .18 - 2 * math.cos(g)), "Neck": (2, 0, yaw * .18), "Head": (-20 + 2 * math.sin(2 * c), 0, yaw * .34)})
    sw = math.cos(g); w, Rh = rig.hold(-1, Vector((-.255, .015 - .10 * sw, .845 + .012 * abs(sw))), Vector((-.05, .10 - .25 * sw, -1)), Vector((.25, -1, 0))); o.update(feet=feet, hands={1: torch(rig, yaw, dz=.008 * math.cos(2 * g)), -1: (w, Rh, Vector((-.5, 1, 0)))}, toe=True); return o


def whistle(rig, f, n=66):
    """The whistle hangs on his chest, meets his mouth at 0.7 s, breath at 0.9 s, he blows until 1.5 s and lowers it."""
    t = f / FPS; up = keys(t, (0, 0), (.22, .12), (.70, 1), (1.55, 1), (2.15, 0)); blow = keys(t, (0, 0), (.72, 0), (.95, -.9), (1.08, 1), (1.50, .85), (1.7, 0), (2.2, 0)); shake = blow * math.sin(t * 2 * math.pi * 9) if t > 1.05 and t < 1.52 else 0; feet = {}
    for s in (1, -1): w, Rf = rig.foot(s, -.07 if s > 0 else .08, 0, 0, s * .02, s * 12); feet[s] = (w, Rf, Vector((s * .2, -1, .1)))
    o = {"move": (0, -.02, -.045 + .006 * up), "Pelvis": (8 - 3 * up, 0, 0), "Spine": (10 - 6 * up - 3 * blow * (blow < 0), 0, 0), "Spine1": (9 - 7 * up + 5 * blow, 0, 0), "Spine2": (8 - 7 * up + 6 * blow, 0, 0), "Neck": (2 + 2 * up, 0, 0), "Head": (-20 + 13 * up - 3 * blow + .8 * shake, 0, 0), "R Clavicle": (0, 6 * up, 0), "feet": feet, "toe": True}
    _, D, H = rig.solve(o, []); hd = B + "Head"; mouth = H[hd] + D[hd] @ (rig.mouth - rig.h[hd]); down = Vector((-.255, -.02, .845)); q = down.lerp(mouth + Vector((-.012, -.050, -.012)), up) + Vector((-.10, -.13, 0)) * math.sin(math.pi * up) * .8
    a = Vector((-.05, .0, -1)).lerp(Vector((.80, .28, .55)), up).normalized(); b = Vector((.25, -1, 0)).lerp(Vector((.45, .10, -.85)) if False else Vector((-.35, .92, .10)) * -1, up); w, Rh = rig.hold(-1, q, a, b)
    o["hands"] = {1: torch(rig, 10 * up, dz=-.02 * up, tilt=7 + 14 * up), -1: (w, Rh, Vector((-1, .55 - .4 * up, -.35 * up)))}; return o


def dying(rig, f, n=84):
    """Knees give way, he holds on to the shaft with the right hand, looks up once, then falls forward between the shafts."""
    t = f / FPS; V = Vector; k = lambda *kv: keys(t, *kv); hit = 2.3; drop = 0 if t <= 1.75 else 1 if t >= hit else ((t - 1.75) / (hit - 1.75)) ** 2.1; jolt = 0 if t < hit else math.exp(-(t - hit) * 9) * math.sin((t - hit) * 22); feet = {}
    kneel = k((0, 0), (.10, 0), (.62, 1)); land = 0 if t < .62 else math.exp(-(t - .62) * 8) * math.sin((t - .62) * 20); sway = math.sin(t * 3.4) * kneel * (1 - drop)
    for s in (1, -1):
        y0 = -.06 if s > 0 else .10; w, Rf = rig.foot(s, y0, .015 * kneel, 58 * kneel + 26 * drop, s * .05 * (1 - .3 * drop), s * 12 * (1 - drop)); w = w.lerp(V((s * .15, y0 + .13, .085)), kneel * .5 + drop * .5); w.y -= (.09 if s > 0 else .26) * drop; feet[s] = (w, Rf, V((s * .20, -1, -.5 * kneel)))
    o = {"move": (.02 * sway, -.02 - .335 * kneel - .40 * drop, -.060 - .365 * kneel - .245 * drop + .020 * land + .022 * max(jolt, 0)), "Pelvis": (6 + 6 * kneel + 73 * drop, 2 * sway, 0), "Spine": (5 + 9 * kneel - 12 * drop + 4 * land, 3 * sway, 0), "Spine1": (4 + 8 * kneel - 11 * drop + 4 * land, 0, 0), "Spine2": (2 + 6 * kneel - 7 * drop, 0, -4 * kneel * (1 - drop)),
         "Neck": (-4 + k((0, 0), (.62, 14), (1.05, -8), (1.5, -10), (1.75, 14), (hit, -6)), 0, 10 * drop), "Head": (-8 + k((0, 0), (.62, 16), (1.05, -22), (1.5, -24), (1.75, 18), (hit, -6)) - 6 * jolt, 7, 38 * drop), "MJaw": (k((0, 0), (.4, 14), (1.1, 6), (1.5, 18), (2.8, 10)), 0, 0), "L Clavicle": (0, 8, 8 * (1 - drop)), "R Clavicle": (0, -8, -8 * (1 - drop)), "feet": feet, "toe": True}
    down, fwd = V((.05, .10, -1)), V((0, -1, 0)); free = k((0, 0), (.30, 0), (.75, 1)); reach = k((0, 0), (1.85, 0), (2.36, 1)); a = V((SHAFT.x, .10, SHAFT.z)).lerp(V((.30, -.52, .50)), free).lerp(V((.33, -1.58, .070)), reach)
    L = rig.hold(1, a, down.lerp(V((-.1, -.35, -1)), free).lerp(V((-.1, -1, -.12)), reach), fwd.lerp(V((-1, .15, .1)), reach)); gone = k((0, 0), (1.80, 0), (2.28, 1)); m = V((-SHAFT.x, .10 - .30 * kneel, SHAFT.z)); m = m.lerp(V((-.40, -1.08, .075)), gone); R_ = rig.hold(-1, m, V((-.05, .10, -1)).lerp(V((-.15, 1, -.10)), gone), fwd.lerp(V((.4, .1, -.9)), gone))
    o["hands"] = {1: (*L, V((.55, .9, .1)).lerp(V((1, .1, .35)), max(free * .5, reach))), -1: (*R_, V((-.55, .9, .1)).lerp(V((-1, 0, .5)), gone))}; return o


OPEN.append(dying)
CLIPS = {"Showman_Dying": ("Showman", dying, 84, False), "Showman_Haul": ("Showman", haul, 24, True), "Showman_Stomp": ("Showman", stomp, 42, False), "Showman_Short": ("Showman", short, 45, True), "Guard_Patrol": ("Guard", patrol, 64, True), "Guard_Whistle": ("Guard", whistle, 66, False)}


def load(who, variant=""):
    lib.reset_scene(); path = os.path.join(S.OUT, f"Special_{who}", f"MS_Special_{who}{variant}.fbx"); new = lib.import_model(path); bpy.context.view_layer.update(); arm = next(o for o in new if o.type == "ARMATURE")
    ms = sorted((o for o in new if o.type == "MESH"), key=lambda o: o.name); info = json.load(open(os.path.join(S.WORK, who + "_grip.json"))); GRIP.clear()
    for s in (1, -1):
        g = info.get(str(s)) or {"center": [info["1"]["center"][0] * s, *info["1"]["center"][1:]], "axis": [info["1"]["axis"][0] * s, *info["1"]["axis"][1:]]}; GRIP[s] = {k: Vector(v) for k, v in g.items()}
    rig = Rig(arm); rig.fix(); rig.mouth = Vector(info["mouth"]); return arm, ms, rig


def pose_of(rig, fn, f, n, reach):
    o = fn(rig, f, n)
    if o.pop("toe", False):                                                                 # toes stay flat while the heel is up
        for s, k in ((1, "L Toe0"), (-1, "R Toe0")): p = o["feet"][s][1].to_euler("XYZ").x; o[k] = (-math.degrees(p) * .85 if p > 0 else 0, 0, 0)
    return rig.solve(o, reach)


def apply(rig, P, frame_=None, last={}):
    A = rig.arm.matrix_world.inverted(); rl = {b.name: b.matrix_local for b in rig.arm.data.bones}
    for n in rig.order:
        p = rig.parent[n]; L = A @ P[n]; base = rl[n].inverted() @ (L if not p else rl[p] @ (A @ P[p]).inverted() @ L); pb = rig.arm.pose.bones[n]; pb.rotation_mode = "QUATERNION"; q = base.to_quaternion()
        if n in last and q.dot(last[n]) < 0: q.negate()
        last[n] = q.copy(); pb.location, pb.rotation_quaternion, pb.scale = base.translation, q, (1, 1, 1)
        if frame_ is not None: pb.keyframe_insert("location", frame=frame_); pb.keyframe_insert("rotation_quaternion", frame=frame_)


def export(*which):
    os.makedirs(OUT, exist_ok=True); rep, bad = {}, []; path = os.path.join(OUT, "special_clips.json")
    if os.path.exists(path): rep = json.load(open(path, encoding="utf-8"))
    for name in which or CLIPS:
        who, fn, n, loop = CLIPS[name]; arm, ms, rig = load(who); reach = []; W = arm.matrix_world.copy(); arm.animation_data_create(); arm.animation_data.action = bpy.data.actions.new(name); before = {b.name: (W @ b.matrix_local) for b in arm.data.bones}; want = []; sole = []
        for f in range(n + 1):
            P, D, H = pose_of(rig, fn, f, n, reach); apply(rig, P, f); want.append({k: H[k].copy() for k in H})
        for pb in arm.pose.bones:
            pb.location, pb.rotation_quaternion = (0, 0, 0), (1, 0, 0, 0); pb.keyframe_insert("location", frame=-1); pb.keyframe_insert("rotation_quaternion", frame=-1)
        sc = bpy.context.scene; sc.render.fps = FPS; sc.frame_start, sc.frame_end = 0, n; sc.frame_set(-1); arm.parent = None; arm.matrix_world = Matrix.Identity(4)
        for o in ms: bpy.data.objects.remove(o)
        bpy.context.view_layer.update(); file = os.path.join(OUT, f"A_Special_{name}.fbx"); body_build.export_fbx(file, [arm], animation=True)
        # read back
        lib.reset_scene(); bpy.context.scene.render.fps = FPS; bpy.ops.import_scene.fbx(filepath=file); a2 = next(o for o in bpy.data.objects if o.type == "ARMATURE"); e = []; act = a2.animation_data.action; r = act.frame_range; first = int(round(r[0]))
        if int(round(r[1] - r[0])) != n: e.append(f"số khung {r[1] - r[0]}")
        if {b.name for b in a2.data.bones} != set(before): e.append("xương khác")
        M = a2.matrix_world; drift = max((M @ a2.data.bones[k].matrix_local).translation.xzy[0] * 0 + ((M @ a2.data.bones[k].matrix_local).translation - before[k].translation).length for k in before); dr = max(abs(x - y) for k in before for q1, q2 in zip((M @ a2.data.bones[k].matrix_local).to_3x3().normalized(), before[k].to_3x3().normalized()) for x, y in zip(q1, q2))
        if drift > 1e-3 or dr > 1e-3: e.append(f"tư thế nghỉ lệch {drift:.4f} {dr:.4f}")
        worst, track = 0, []
        for f in range(n + 1):
            bpy.context.scene.frame_set(first + f); g = {k: (a2.matrix_world @ a2.pose.bones[k].matrix).translation.copy() for k in before}; track.append(g); worst = max(worst, max((g[k] - want[f][k]).length for k in g if k in want[f]))
        if worst > 2e-3: e.append(f"đọc lại lệch {worst * 1000:.1f} mm")
        gap = max((track[0][k] - track[-1][k]).length for k in before) * 1000
        if gap > 1 and fn not in OPEN: e.append(f"đầu cuối lệch {gap:.1f} mm")
        jump = max((track[i + 1][k] - track[i][k]).length for i in range(n) for k in before) * FPS
        d = dict(fbx=os.path.basename(file), frames=n + 1, seconds=round(n / FPS, 3), loop=loop, reachMax=round(max(reach), 3), loopGap_mm=round(gap, 2), fastestJoint_mps=round(jump, 2), headHeight_m=[round(fnm(g[B + "Head"].z for g in track), 3) for fnm in (min, max)])
        if fn in (haul, patrol):
            v = []
            for i in range(n):
                k = min((B + "L Foot", B + "R Foot"), key=lambda q: track[i][q].z + track[i + 1][q].z); v.append((track[i + 1][k].y - track[i][k].y) * FPS)
            d["groundSpeed_mps"] = round(float(np.median(v)), 3)
        if max(reach) > 1.03: e.append(f"với quá tay chân {max(reach):.3f} " + str([(i // 4, i % 4, round(x, 2)) for i, x in enumerate(reach) if x > 1.03][:40:3]))
        rep[name] = d; bad += [f"{name}: {x}" for x in e]; print("CHECK", name, d, e or "DAT", flush=True)
    json.dump(rep, open(path, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    if bad: print("LOI", bad); raise SystemExit(1)


def preview(*which):
    """Six moments of every clip side by side."""
    for name in which or CLIPS:
        who, fn, n, loop = CLIPS[name]; folder = os.path.join(S.OUT, f"Special_{who}"); frames = [round(n * i / 6) for i in range(6)] if loop else [round(n * i / 5) for i in range(6)]
        if name.endswith("Stomp"): frames = [0, 9, 15, 21, 24, 33]
        if name.endswith("Dying"): frames = [0, 12, 22, 42, 60, 84]
        if name.endswith("Whistle"): frames = [0, 10, 15, 21, 36, 54]
        sc, bg, cam = S.stage(); meshes = []; keep = None; gmat = None
        for i, f in enumerate(frames):
            path = os.path.join(folder, f"MS_Special_{who}{'_Whistle' if name.endswith('Whistle') else ''}.fbx"); new = lib.import_model(path); bpy.context.view_layer.update(); arm = next(o for o in new if o.type == "ARMATURE")
            info = json.load(open(os.path.join(S.WORK, who + "_grip.json")))
            for s in (1, -1): GRIP[s] = {k: Vector((info["1"][k][0] * s, *info["1"][k][1:])) for k in ("center", "axis")}
            rig = Rig(arm); rig.fix(); rig.mouth = Vector(info["mouth"]); P, _, _ = pose_of(rig, fn, f, n, []); apply(rig, P, None, {}); gmat = gmat or S.shade("m", folder, f"Special_{who}")
            for o in new:
                if o.type == "MESH": o.hide_render = not o.name.split(".")[0].endswith("LOD0"); o.data.materials.clear(); o.data.materials.append(gmat)
            arm.matrix_world = T(((i - 2.5) * 1.35, 0, 0)) @ S.R(rad(-38), 4, "Z") @ arm.matrix_world
        bg.inputs[0].default_value = (.45, .55, .7, 1); bg.inputs[1].default_value = .3; S.light("AREA", (-3, -5, 4), (0, 0, 1), 700, 3, (1, .95, .88)); S.light("AREA", (4, 3, 3), (0, 0, 1.2), 300, 2, (.7, .82, 1))
        S.shot(sc, cam, f"Clip_{name}.png", (0, -9, 1.5), (0, 0, .92), 15.5, 2000, 560)


def hitched():
    """The boss between the shafts at his game size: overview, the fists on the shafts, 40 m at night, the fall."""
    folder = os.path.join(S.OUT, "Special_Showman"); sc, bg, cam = S.stage(); C.place(); C.place("CB", T((4.2, 0, 0))); m = S.shade("b", folder, "Special_Showman"); info = json.load(open(os.path.join(S.WORK, "Showman_grip.json")))
    for x, fn, f, n in ((0, haul, 3, 24), (4.2, dying, 84, 84)):
        new = lib.import_model(os.path.join(folder, "MS_Special_Showman.fbx")); bpy.context.view_layer.update(); arm = next(o for o in new if o.type == "ARMATURE")
        for s in (1, -1): GRIP[s] = {k: Vector(info[str(s)][k]) for k in ("center", "axis")}
        rig = Rig(arm); rig.fix(); P, _, _ = pose_of(rig, fn, f, n, []); apply(rig, P, None, {}); arm.matrix_world = T((x, C.SHAFT["boss"], 0)) @ Matrix.Scale(1.35, 4) @ arm.matrix_world
        for o in new:
            if o.type == "MESH": o.hide_render = not o.name.split(".")[0].endswith("LOD0"); o.data.materials.clear(); o.data.materials.append(m)
    bg.inputs[0].default_value = (.45, .55, .7, 1); bg.inputs[1].default_value = .22; ls = [S.light("AREA", (-3.5, -6, 4.5), (0, -1, 1.5), 800, 2.4, (1, .95, .88)), S.light("AREA", (6, 4, 4), (2, 0, 1.5), 420, 2, (.7, .82, 1)), S.light("AREA", (6, -7, 3), (4, -2.5, .5), 260, 2)]
    S.shot(sc, cam, "Hitch_near.png", (4.6, -9.2, 2.6), (1.9, -.9, 1.6), 38, 1600, 1000); S.shot(sc, cam, "Hitch_grip.png", (1.9, -3.6, 1.9), (.35, -2.0, 1.25), 40, 800, 800)
    for l in ls: bpy.data.objects.remove(l)
    bg.inputs[0].default_value = (.35, .5, .85, 1); bg.inputs[1].default_value = .10; S.light("SPOT", (.2, -42, 1.5), (0, 0, 1.6), 14000, spot=14); S.shot(sc, cam, "Hitch_far.png", (0, -42, 1.65), (.9, 0, 1.8), 60, 1920, 1080, (320, 320))


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]; {"export": export, "preview": preview, "hitched": hitched}[a[0]](*a[1:])
