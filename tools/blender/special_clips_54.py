"""Clips of Câu Điện and Gánh, on the machinery of special_clips.py (same export, same read-back checks):
  tools\\blender.cmd -b ... --python tools/blender/special_clips_54.py -- export|strip [clip ...]
  ... -- sheet Cable|Porter        (approval pictures; also special_54.py -- preview)"""
import json, math, os, sys
import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import special_clips as K  # noqa: E402
import special_54 as M  # noqa: E402
from special_clips import B, FPS, GRIP, S, T, ease, keys, lib, rad, rot, step  # noqa: E402

V = Vector


class Rig(K.Rig):
    """Feet pivot where this body's own toes and heels are; a pose may turn the whole body by 'yaw'."""

    def foot(self, s, y, lift, pitch, x=0.0, yaw=0.0):
        k = B + ("L " if s > 0 else "R "); a, toe = self.h[k + "Foot"], self.h[k + "Toe0"]; q = V((a.x, toe.y + .013, .012)) if pitch > 0 else V((a.x, a.y + .05, 0)); Rf = rot(pitch, 0, yaw); return q + Rf @ (a - q) + V((x, y, lift)), Rf

    def solve(self, pose, reach):
        P, D, H = super().solve(pose, reach); yaw = pose.get("yaw", 0.0)
        if yaw:
            r = rot(0, 0, yaw); P = {n: r.to_4x4() @ m for n, m in P.items()}; D = {n: r @ m for n, m in D.items()}; H = {n: r @ h for n, h in H.items()}
        return P, D, H


K.Rig = Rig; _load = K.load


def tune(rig, who):
    info = json.load(open(os.path.join(S.WORK, who + "_grip.json")))
    for s in (1, -1): GRIP[s] = {k: V(info[str(s)][k]) for k in ("center", "axis")}; rig.grip[s] = (rig.grip[s][0], V(info[str(s)]["finger"]))
    rig.fix(); rig.mouth = V(info["mouth"]); return rig


def load(who, variant=""): arm, ms, rig = _load(who, variant); return arm, ms, tune(rig, who) if who in ("Cable", "Porter") else rig


K.load = load


# --- Câu Điện --------------------------------------------------------------------------------
def cable_pose(rig, t, sp=0.0, th=0.0, amp=0.0, arch=0.0, tip=0.0):
    """sp: arms spread, th: arms thrown forward, arch: back bent backwards, tip: on his toes, amp: trembling."""
    j = lambda a, f=11: amp * (.65 * math.sin(2 * math.pi * f * t + a) + .35 * math.sin(2 * math.pi * (f * .62) * t + a * 2.3 + 1)); feet, hands = {}, {}
    for s in (1, -1):
        w, Rf = rig.foot(s, (-.06 if s > 0 else .09) - (.06 if s > 0 else -.06) * th, 0, 26 * tip + max(0, 5 * j(s)) * (1 - tip), s * (.03 + .05 * sp), s * 12); feet[s] = (w, Rf, V((s * .3, -1, .1)))
        g = V((s * .36, -.13, .90)).lerp(V((s * .640, -.16, 1.33)), sp).lerp(V((s * .135, -.585, 1.23)), th) + V((.012 * j(s * 2), .010 * j(s * 3 + 1), .016 * j(s * 1.3 + 2)))
        d = V((s * .12, -.15, -1)).lerp(V((s, -.12, .02)), sp).lerp(V((s * .05, -.35, -1)), th); a = V((0, -1, -.12)).lerp(V((-s * .12, -1, .30)), sp).lerp(V((-s * .10, -1, .10)), th)
        w, Rh = rig.hold(s, g, d.normalized(), a.normalized()); hands[s] = (w, Rh, V((s * .55, .75, -.35)).lerp(V((s * .1, .8, -.7)), sp).lerp(V((s * .8, .2, -.6)), th))
    return {"move": (.010 * j(.3), -.02 + .05 * arch - .06 * th + .006 * j(1.1), -.055 - .035 * sp * (1 - tip) + .058 * tip - .02 * th + .007 * j(2.4)), "Pelvis": (7 - 9 * arch + 5 * th + 1.5 * j(.7), 1.5 * j(1.9), 2 * j(.2)), "Spine": (9 - 13 * arch + 8 * th + 2 * j(2.6), 1.5 * j(3.3), 0), "Spine1": (8 - 12 * arch + 8 * th + 2 * j(4.1), 0, 1.5 * j(.9)), "Spine2": (6 - 9 * arch + 5 * th, 0, 2 * j(5.2)),
            "Neck": (-4 - 6 * arch + 4 * j(1.4), 3 * j(2.2), 0), "Head": (-13 - 13 * arch + 4 * th + 6 * j(3.7), 7 * j(.6), 6 * j(2.9)), "MJaw": (4 + 13 * max(arch, th) + 4 * j(1), 0, 0), "L Clavicle": (0, -9 * sp * (1 - th), 8 * th), "R Clavicle": (0, 9 * sp * (1 - th), -8 * th), "feet": feet, "hands": hands, "toe": True}


def charge(rig, f, n=36):
    t = f / FPS; k = keys(t, (0, 0), (.45, .85), (1.2, 1)); return cable_pose(rig, t, sp=k, amp=.95 * keys(t, (0, 0), (.25, .30), (1.2, 1)), arch=k)


def discharge(rig, f, n=18):
    t = f / FPS; th = keys(t, (0, 0), (.10, 1), (.28, 1), (.60, 0)); back = keys(t, (0, 1), (.10, 1), (.28, .35), (.60, 0)); return cable_pose(rig, t + 1.2, sp=back, th=th, amp=.95 * keys(t, (0, 1), (.12, .6), (.3, .5), (.6, 0)), arch=keys(t, (0, 1), (.10, 0), (.6, 0)))


def cable_dying(rig, f, n=18):
    t = f / FPS; k = keys(t, (0, 0), (.13, 1), (.6, 1)); return cable_pose(rig, t, sp=.62 * k + .10 * k * math.sin(2 * math.pi * 5 * t), amp=1.75 * k, arch=1.12 * k, tip=k)


# --- Gánh ------------------------------------------------------------------------------------
def contact(rig, D, H): k = B + "Spine2"; return H[k] + D[k] @ (M.CONTACT - rig.h[k])


def loose(rig, o, s, wrist, pole, bend=(0, 0, 0)):
    """An arm nobody thinks about: the hand simply goes on from the forearm, so the sleeve is not wrung."""
    k = B + ("L " if s > 0 else "R "); _, _, H = rig.solve({q: v for q, v in o.items() if q not in ("yaw", "toe", "hands", "pole")}, []); limb = {}
    rig.two(limb, H[k + "UpperArm"], k + "UpperArm", k + "Forearm", k + "Hand", wrist, Matrix.Identity(3), pole, []); return wrist, limb[k + "Forearm"][0] @ rot(*bend), pole


def hold_pole(rig, o, yaw, left=None, right=.30):
    """Right hand over the pole in front of the shoulder; left: free hand target, or a number = that far along the pole."""
    _, D, H = rig.solve({k: v for k, v in o.items() if k not in ("yaw", "toe")}, []); c = contact(rig, D, H); a = rot(0, 0, yaw) @ M.ALONG; q = lambda s: c + a * s - V((0, 0, .062 * (s / (M.ARM_ + .075)) ** 2 - .004))
    w, Rh = rig.hold(-1, q(right), (V((.05, -.10, 1)) + a * .10).normalized(), -a); o["hands"] = {-1: (w, Rh, V((-.75, .15, -1)))}
    if isinstance(left, (int, float)): w, Rh = rig.hold(1, q(left), (V((-.35, -.35, 1))).normalized(), a); o["hands"][1] = (w, Rh, V((.55, -.35, -1)))
    elif left: o["hands"][1] = left
    o["pole"] = (c, yaw); return o


def trot(rig, p, v, n, duty=.50, lift=.075):
    travel = v * n / FPS * duty; feet = {}
    for s in (1, -1): y, l, a = step((p + (0 if s > 0 else .5)) % 1, duty, -travel / 2 - .015, travel / 2 - .015, lift, 30, -7); w, Rf = rig.foot(s, y, l, a, -s * .022, s * 7); feet[s] = (w, Rf, V((s * .14, -1, .1)))
    return feet


SPEED = 2.6


def carry(rig, f, n=14):
    """The quick short trot of someone with a loaded pole: the load dips twice in every cycle."""
    p = f / n; c = 2 * math.pi * p; dip = math.cos(2 * c + .5); sw = math.cos(c)
    o = {"move": (.016 * math.sin(c + .35), -.035, -.088 + .024 * dip), "Pelvis": (8, 4 * math.sin(c + .3), 7 * sw), "Spine": (7 + 1.5 * dip, 2 - 2 * math.sin(c), -4 * sw), "Spine1": (6, 2 - 2 * math.sin(c), -3 * sw), "Spine2": (3, 0, -2 * sw), "Neck": (-4, -3, sw), "Head": (-13 - 1.5 * dip, -4, sw), "R Clavicle": (0, 6 + 2 * dip, 0), "feet": trot(rig, p, SPEED, n), "toe": True}
    return hold_pole(rig, o, 0, loose(rig, o, 1, V((.395 + .02 * abs(sw), -.10 - .15 * sw, .945 + .030 * abs(sw))), V((.35, 1, -.15)), (-14 - 10 * sw, 0, -8)))


def porter_pose(rig, twist, crouch, amp=0.0, t=0.0, lifts=(0, 0), wide=1.0, up=0.0):
    j = lambda a: amp * math.sin(2 * math.pi * 9 * t + a); feet = {}
    for i, s in enumerate((1, -1)): w, Rf = rig.foot(s, (-.10 if s > 0 else .12) * (.5 + .5 * wide), lifts[i], 0, s * .085 * wide, s * 16); feet[s] = (w, Rf, V((s * .5, -1, .1)))
    o = {"move": (0, -.02, -.045 - .115 * crouch + .004 * j(0)), "Pelvis": (6 + 6 * crouch, 0, twist * .24), "Spine": (6 + 5 * crouch, 0, twist * .28), "Spine1": (5 + 4 * crouch + j(1), 0, twist * .28), "Spine2": (3 + 2 * crouch, 0, twist * .20), "Neck": (-4 - 4 * crouch, 0, -twist * .25), "Head": (-11 - 7 * crouch + 1.5 * j(2), 0, -twist * .45 + 2 * j(3)), "MJaw": (13 * crouch, 0, 0), "feet": feet, "toe": True}
    return hold_pole(rig, o, twist, .13, .335)


WIND = 30.0


def brace(rig, f, n=21): t = f / FPS; k = keys(t, (0, 0), (.42, 1), (.7, 1)); return porter_pose(rig, WIND * k, k, .9 * keys(t, (0, 0), (.4, 0), (.7, 1)), t, wide=.25 + .75 * k)


def sweep(rig, f, n=36):
    """One full turn to her right in half a second, then she staggers upright."""
    t = f / FPS; q = max(0, min(1, (t - .03) / .60)); yaw = -360 * (1 - (1 - q) ** 1.7) if q < 1 else -360; tw = keys(t, (0, WIND), (.14, -14), (.50, -10), (.95, 6), (1.2, 0)); run = 1 if .03 < t < .60 else 0
    o = porter_pose(rig, tw, keys(t, (0, 1), (.25, .55), (.62, .75), (1.2, 0)), .9 * keys(t, (0, 1), (.1, 0), (1.2, 0)), .7 + t, (.045 * run * max(0, math.sin(t * 2 * math.pi / .19)), .045 * run * max(0, -math.sin(t * 2 * math.pi / .19))), keys(t, (0, 1), (.7, 1), (1.2, .25))); o["yaw"] = yaw; return o


def empty(rig, f, n=14):
    """Both baskets gone: same trot, both arms reaching."""
    p = f / n; c = 2 * math.pi * p; sw = math.cos(c); o = {"move": (.018 * math.sin(c + .35), -.05, -.085 + .018 * math.cos(2 * c + .5)), "Pelvis": (10, 4 * math.sin(c + .3), 8 * sw), "Spine": (10, 0, -5 * sw), "Spine1": (9, 0, -4 * sw), "Spine2": (6, 0, -3 * sw), "Neck": (-8, 0, 2 * sw), "Head": (-17, 7, 2 * sw), "MJaw": (12, 0, 0), "feet": trot(rig, p, SPEED, n), "hands": {}, "toe": True}
    for s in (1, -1): w, Rh = rig.hold(s, V((s * (.17 + .03 * sw * s), -.665 - .040 * sw * s, 1.20 + .04 * math.sin(c + s) + (.07 if s < 0 else 0))), V((s * .05, -1, -.10)).normalized(), V((s * -.55, .10, 1)).normalized()); o["hands"][s] = (w, Rh, V((s * .55, .15, -.9)))
    return o


NEW = {"Cable_Charge": ("Cable", charge, 36, False), "Cable_Discharge": ("Cable", discharge, 18, False), "Cable_Dying": ("Cable", cable_dying, 18, False), "Porter_Carry": ("Porter", carry, 14, True), "Porter_Brace": ("Porter", brace, 21, False), "Porter_Sweep": ("Porter", sweep, 36, False), "Porter_Empty": ("Porter", empty, 14, True)}
K.CLIPS.update(NEW); K.OPEN += [charge, discharge, cable_dying, brace, sweep]; K.haul, K.patrol = carry, empty                 # the two whose ground speed is measured


def export(*which):
    K.export(*(which or NEW)); path = os.path.join(K.OUT, "special_clips.json"); rep = json.load(open(path, encoding="utf-8")); arm, ms, rig = load("Porter")
    for name in which or NEW:
        if name.startswith("Porter") and name != "Porter_Empty":
            _, fn, n, _ = NEW[name]; q = []
            for f in range(n + 1):
                o = fn(rig, f, n); c, tw = o["pole"]; y = o.get("yaw", 0.0); c = rot(0, 0, y) @ c; q.append(dict(frame=f, shoulder=M.u(c), poleYaw=round(35 - tw - y, 2)))
            rep[name]["pole"] = q; rep[name]["poleNote"] = "hệ Unity, từ gốc nhân vật: shoulder = điểm tựa của đòn; poleYaw = độ quay quanh y so với hướng thân (dương là sang phải)"
        if name == "Porter_Sweep": rep[name]["note"] = "clip đã tự xoay thân 360 độ sang phải trong 0,03-0,63 s; mô phỏng không xoay gốc thêm"
        print("POLE", name, rep[name].get("pole", [{}])[0], rep[name].get("pole", [{}])[-1])
    json.dump(rep, open(path, "w", encoding="utf-8"), indent=1, ensure_ascii=False); carry_file(rep)


def carry_file(clips):
    """Everything the simulation and the graphics need to hang the load on her, in one place."""
    folder = os.path.join(S.OUT, "Special_Porter"); r = lambda q: [round(x, 4) for x in q]
    if "pole" not in clips.get("Porter_Carry", {}): return
    body, props = (json.load(open(os.path.join(folder, f), encoding="utf-8")) for f in ("special_porter.json", "special_porter_props.json")); L = props["layout"]; q = clips["Porter_Carry"]["pole"][:-1]; c = [sum(k["shoulder"][i] for k in q) / len(q) for i in range(3)]; a = rad(L["poleYawDegrees"]); out = {}
    for side, s in (("front", 1), ("back", -1)):
        h = [c[0] + s * M.ARM_ * math.sin(a), c[1] + L["hangFront"][1], c[2] + s * M.ARM_ * math.cos(a)]; t = [h[i] + L["basketHitCenter"][i] for i in range(3)]; out[side] = dict(hang=r(h), hitCenter=r(t), hitRadius=L["basketHitRadius"], distanceFromRoot=round(math.hypot(t[0], t[2]), 3), angleFromForward=round(math.degrees(math.atan2(t[0], t[2])), 1))
    y = [k["shoulder"][1] for k in q]
    d = dict(axes="Unity, mét: +z hướng đi, +x bên phải của nó, +y lên; gốc = gốc nhân vật trên mặt đất", poleYawDegrees=L["poleYawDegrees"], poleYawNote=L["poleYawNote"], basketsInCarry=out, basketsNote="trung bình một chu kỳ Porter_Carry; dùng cho hộp trúng của mô phỏng", bobMetres=round(max(y) - min(y), 3), bobPerSecond=round(2 * FPS / NEW["Porter_Carry"][2], 2),
             shoulder=body["anchors"]["points"]["poleOnShoulder"], gripRight=body["anchors"]["points"]["poleGripR"], hangFromPole=dict(front=L["hangFront"], back=L["hangBack"]), basketFromHang=dict(hitCenter=L["basketHitCenter"], hitRadius=L["basketHitRadius"], bottom=L["basketBottom"], breakBurst=L["breakBurst"]), pieces=L["pieces"], piecesPerBreak=L["piecesPerBreak"],
             swing=dict(lengthMetres=M.DROP, note="con lắc dài 0,72 m, chu kỳ khoảng 1,7 s; khi quét cho văng ra ngoài khoảng 35 độ"), poleByFrame={k: v["pole"] for k, v in clips.items() if k.startswith("Porter") and "pole" in v}, fps=FPS)
    json.dump(d, open(os.path.join(folder, "special_porter_carry.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False); print("CHECK carry", json.dumps(out), "bob", d["bobMetres"])


# --- pictures --------------------------------------------------------------------------------
_mats = {}


def mat(folder, stem, glow):
    if stem not in _mats: _mats[stem] = S.shade(stem, folder, stem, glow)
    return _mats[stem]


def prop(name, mw, lod=0):
    lod = min(lod, 2)
    folder = os.path.join(S.OUT, "Special_Porter"); old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(folder, f"MS_Special_Porter_{name}.fbx"), use_anim=False)
    for o in set(bpy.data.objects) - old: o.hide_render = not o.name.split(".")[0].endswith(f"LOD{lod}"); o.data.materials.clear(); o.data.materials.append(mat(folder, "Special_Porter_Props", 1)); o.matrix_world = mw @ o.matrix_world


def actor(who, clip, f, root, lod=0, glow=3.0, broken=(), drop=(), swing=0.0):
    folder = os.path.join(S.OUT, f"Special_{who}"); new = lib.import_model(os.path.join(folder, f"MS_Special_{who}.fbx")); bpy.context.view_layer.update(); arm = next(o for o in new if o.type == "ARMATURE"); rig = tune(Rig(arm), who); _, fn, n, _ = NEW[clip]; o = fn(rig, f, n); pole, yaw = o.get("pole"), o.get("yaw", 0.0); P, _, _ = K.pose_of(rig, lambda *_: o, f, n, []); K.apply(rig, P, None, {})
    for q in new:
        if q.type == "MESH": q.hide_render = not q.name.split(".")[0].endswith(f"LOD{lod}"); q.data.materials.clear(); q.data.materials.append(mat(folder, f"Special_{who}", glow))
    arm.matrix_world = root @ arm.matrix_world
    if pole:
        c, tw = pole; m = root @ rot(0, 0, yaw).to_4x4() @ T(c) @ Matrix.Rotation(rad(tw - 35), 4, "Z"); prop("Pole", m, lod); end = -.062 * (M.ARM_ / (M.ARM_ + .075)) ** 2 - .018
        for side, y in (("Front", -M.ARM_), ("Back", M.ARM_)):
            if side not in drop: prop(f"Basket_{side}" + ("_Broken" if side in broken else ""), m @ T((0, y, end)) @ Matrix.Rotation(rad(swing if side == "Front" else -swing), 4, "X"), lod)
    return arm


MAIN = {"Cable": ("Cable_Charge", 33), "Porter": ("Porter_Carry", 3)}


def clear():
    for o in list(bpy.data.objects):
        if o.type in ("MESH", "ARMATURE", "EMPTY") and o.name != "g": bpy.data.objects.remove(o)


def sheet(who):
    """Front, side, back, 25 m at night; then the broken pole or the far LODs."""
    clip, f = MAIN[who]; sc, bg, cam = S.stage(); _mats.clear(); bg.inputs[0].default_value = (.45, .55, .7, 1); bg.inputs[1].default_value = .22; I = Matrix.Identity(4); actor(who, clip, f, I)
    ls = [S.light("AREA", (-2.6, -3.4, 3.2), (0, 0, 1), 300, 1.6, (1, .95, .88)), S.light("AREA", (3.0, 2.2, 2.8), (0, 0, 1.2), 200, 1.2, (.7, .82, 1)), S.light("AREA", (3.2, -2.0, 1.6), (0, 0, 1), 60, 1.6)]
    r = 3.6 if who == "Cable" else 4.4
    for k, p in (("front", (.10 * r, -r, 1.55)), ("side", (r, -.15 * r, 1.45)), ("back", (-.45 * r, .9 * r, 1.65))): S.shot(sc, cam, f"{who}_{k}.png", p, (0, 0, 1.0), 38, 1000, 1000)
    S.shot(sc, cam, f"{who}_face.png", (.5, -1.55, 1.72), (0, -.1, 1.42), 38, 800, 800)
    for l in ls: bpy.data.objects.remove(l)
    old = {"Cable": "Male_Adult_01", "Porter": "Female_Adult_05"}[who]; S.put(os.path.join(S.ZOMBIE, old, f"MS_{old}.fbx"), os.path.join(S.ZOMBIE, old), old, "walk", -2.3)
    bg.inputs[0].default_value = (.35, .5, .85, 1); bg.inputs[1].default_value = .10; S.light("SPOT", (.2, -25, 1.5), (0, 0, 1), 9000, spot=16); S.shot(sc, cam, f"{who}_far.png", (0, -25, 1.65), (-.6, 0, 1), 60, 1920, 1080, (320, 160)); print("CHECK sheet", who)


def lods(who):
    """The four levels side by side, near and at the size they are used."""
    clip, f = MAIN[who]; sc, bg, cam = S.stage(); _mats.clear(); gap = 1.7 if who == "Cable" else 2.6
    for i in range(4): actor(who, clip, f, T(((i - 1.5) * gap, 0, 0)) @ S.R(rad(-15), 4, "Z"), lod=i if who == "Cable" else i)
    bg.inputs[0].default_value = (.45, .55, .7, 1); bg.inputs[1].default_value = .3; S.light("AREA", (-3, -5, 4), (0, 0, 1), 900, 3, (1, .95, .88)); S.light("AREA", (4, 3, 3), (0, 0, 1.2), 300, 2, (.7, .82, 1)); d = 12.0; w = 4 * gap + .3
    S.shot(sc, cam, f"{who}_lods.png", (0, -d, 1.8), (0, 0, 1.0), 2 * math.degrees(math.atan(w * .36 / 2 / d)), 1800, 648); print("CHECK lods", who)


FRAMES = {"Cable_Charge": (0, 8, 16, 24, 30, 36), "Cable_Discharge": (0, 2, 4, 9, 13, 18), "Cable_Dying": (0, 3, 6, 10, 14, 18), "Porter_Carry": (0, 2, 4, 7, 9, 11), "Porter_Brace": (0, 5, 9, 13, 17, 21), "Porter_Sweep": (0, 4, 7, 11, 18, 36), "Porter_Empty": (0, 2, 4, 7, 9, 11)}


def strip(*which):
    for name in which or NEW:
        who = NEW[name][0]; sc, bg, cam = S.stage(); _mats.clear(); gap = 1.45 if who == "Cable" or name.endswith("Empty") else 2.7
        for i, f in enumerate(FRAMES[name]): actor(who, name, f, T(((i - 2.5) * gap, 0, 0)) @ S.R(rad(-38 if gap < 2 else -20), 4, "Z"), swing=35 if name.endswith("Sweep") and 2 < f < 18 else 0)
        bg.inputs[0].default_value = (.45, .55, .7, 1); bg.inputs[1].default_value = .3; S.light("AREA", (-3, -5, 4), (0, 0, 1), 900, 3, (1, .95, .88)); S.light("AREA", (4, 3, 3), (0, 0, 1.2), 300, 2, (.7, .82, 1)); w = 6 * gap + .5; d = 14.0
        S.shot(sc, cam, f"Clip_{name}.png", (0, -d, 2.2), (0, 0, .98), 2 * math.degrees(math.atan(w * .28 / 2 / d * (1 if gap < 2 else .85))), 1900, int(1900 * .28 * (1 if gap < 2 else .85)))


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]; {"export": export, "strip": strip, "sheet": sheet, "lods": lods}[a[0]](*a[1:])
