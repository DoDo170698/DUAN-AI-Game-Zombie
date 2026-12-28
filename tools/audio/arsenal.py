"""Tiếng của tám vũ khí và chín trang bị nhặt được. Dựng từ nguồn đã có trong sổ: súng TPA-101, nạp đạn TPA-104,
kim khí, vung, va của Gravity Sound và Wikimedia. Lửa, kính, pháo, lon nước: tổng hợp.

    python -I tools/audio/arsenal.py [chuỗi trong tên]...     vào .tmp/audio-work/arsenal/clips
    python -I tools/audio/arsenal.py --report

Súng liên thanh: mỗi người chỉ có 4 giọng, nên phát thứ năm cắt phát đầu. Clip phải tắt trước lúc đó: 0,32 giây ở 750
phát/phút (Carbine), 0,36 giây ở 660 (Lmg). Tiếng nạp đạn khớp hoạt ảnh: tháo 17-34%, lắp 42-62%, vỗ 66%, kéo khóa 78-90%.
"""
import functools
import sys
import zlib
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build                                                               # noqa: E402
import street                                                              # noqa: E402
from build import GUNS, RELOAD, cloth, decay, noise, oga, ping, t, wmc, wood   # noqa: E402
from dsp import PROJECT, SR, band, band_loop, fade, level, loop, mix, onset, reverb, save, speed, trim, wrap   # noqa: E402
from special import resonate, sparks, wander                               # noqa: E402

OUT = PROJECT / ".tmp/audio-work/arsenal/clips"
CLIPS = []
decoded = functools.cache(build.load)                                      # một nguồn dùng cho nhiều clip: chỉ giải mã một lần
build.load = lambda path, start=0.0, end=None, mono=True: decoded(path, 0.0, None, mono)[int(start * SR):None if end is None else int(end * SR)].copy()


def clip(name, count=1):
    def register(f):
        for i in range(count):
            CLIPS.append((name + (f"_{i + 1:02d}" if count > 1 else ""), f, i))
        return f
    return register


def unit(x):
    return x / (np.abs(x).max() + 1e-9)


def shape(x, *points):
    """Nhân với đường gấp khúc (giây, độ lớn)."""
    at, gain = zip(*points)
    return x * np.interp(np.arange(len(x)) / SR, at, gain)


def shot(path, at, seconds=.5, factor=1.0):
    """Một phát thu thật, cắt đúng lúc nổ, đỉnh bằng 1."""
    return unit(speed(onset(oga(GUNS + path, max(0, at - .03), at + seconds * factor)), factor))


def thump(seconds, high, low, tau, slide=.04):
    """Cú đẩy trầm: cao độ rơi từ high xuống low."""
    x = t(seconds)
    return np.sin(2 * np.pi * (low * x + (high - low) * slide * (1 - np.exp(-x / slide)))) * decay(seconds, tau)


def burst(rng, seconds, low, high, tau):
    return unit(band(noise(rng, seconds), low, high) * decay(seconds, tau))


def swell(rng, seconds, low, high, top, power=2.0):
    """Luồng gió: nhiễu lên tới giây `top` rồi xuống."""
    x = t(seconds)
    curve = np.where(x < top, np.sin(np.pi / 2 * x / top), np.cos(np.pi / 2 * np.clip((x - top) / (seconds - top), 0, 1)))
    return unit(band(noise(rng, seconds), low, high) * curve ** power)


def clasp(a, b, factor=1.0, low=None):
    x = speed(wmc("rusty-metal-door-clasp.ogg", a, b), factor)
    return unit(fade(band(x, low) if low else x, .002, .4 * (b - a)))


def foley(which, factor=1.0):
    """Các mảnh máy móc dùng chung cho khóa nòng và băng đạn."""
    if which == "out":
        x = trim(oga(RELOAD, .10, .46), -35)
    elif which == "seat":
        x = oga(RELOAD, 1.02, 1.17)
    elif which == "bolt":
        x = oga(RELOAD, 1.19, 1.50)
    elif which == "tin":
        x = wmc("putting-down-thin-metal-object.ogg", .16, .6)
    elif which == "pole":
        x = wmc("metal-pole-hit-3-gravity-sound.wav", .41, .8)
    elif which == "clack":
        x = wmc("springlocked-cellar-door.ogg", 4.18, 4.42)
    elif which == "grab":
        x = trim(wmc("item-equip-1-gravity-sound.mp3"), -35)
    elif which == "handle":
        x = fade(band(trim(wmc("item-equip-2-gravity-sound.mp3"), -35), 320)[:int(.36 * SR)], .05, .2)
    elif which == "rattle":
        x = trim(wmc("dropping-item-gravity-sound.wav"), -35)
    elif which == "click":
        x = wmc("lock-3-gravity-sound.wav", .12, .2)
    else:
        x = wmc("lock-gravity-sound.wav", .03, .14)
    return unit(speed(fade(x, .0015, .012), factor))


def far(rng, path, at, low, high, seconds, wet, length, target, factor=1.0):
    """Cùng khẩu súng thu từ xa, mất tiếng cao, thêm vang phố."""
    x = reverb(band(shot(path, at, 1.5, factor), low, high), rng, seconds, wet, low * 1.5, high * .85)
    return level(fade(x[:int(length * SR)], .001, length * .55), target)


# ================================================================ súng

AR, PPSH, AK = [.70, 5.64], [.96, 4.38, 8.24, 11.42, 15.09], [.61, 3.25, 6.02, 9.15]


@clip("Weapons/SFX_Carbine_Fire", 5)
def carbine(rng, i):
    """Nòng ngắn: cao, khô và gắt hơn súng trường, rỗng ở quãng giữa, lò xo báng rung nhẹ."""
    f = 1.14 * [1, 1.03, .98, 1.015, .99][i]
    body, tail = shot("AR-15/D_32P.wav", AR[i % 2], .45, f), shot("AR-15/D_24P.wav", [.55, 3.91][i % 2], .45, 1.05 * f)
    crack = shot("PPSh/P_30P.wav", PPSH[i], .3, 1.2)
    spring = ping(.2, [(3150 * rng.uniform(.98, 1.02), 1), (4870, .5), (7230, .3)], .035)
    gun = mix((band(body, 150, 12000), 0, 0), (band(tail, 190, 5200), .001, -9))
    gun = gun - .62 * band(gun, 850, 1750, 1)
    x = mix((gun, 0, 0), (unit(band(crack, 3400, 11500)), 0, -5), (burst(rng, .02, 4500, 13000, .003), .0003, -8), (unit(spring), .02, -24))
    return level(fade(shape(x[:int(.34 * SR)], (0, 1), (.06, 1), (.14, .75), (.28, .25), (.34, .02)), .0004, .08), -11, -2.6)


@clip("Weapons/SFX_Carbine_FireFar", 3)
def carbine_far(rng, i):
    return far(rng, "AR-15/D_24P.wav", [.55, 3.91, .55][i], 260, 4200, .7, -8, .5, -15, [1.18, 1.22, 1.3][i])


@clip("Weapons/SFX_Lmg_Fire", 5)
def lmg(rng, i):
    """Nặng và trầm hơn súng trường; băng tròn lắc theo từng phát."""
    f = [.87, .89, .85, .88, .86][i]
    body, tail = shot("AK-47/C_28P.wav", AK[i % 4], .5, f), shot("AK-47/C_31P.wav", [.34, 4.42][i % 2], .5, f)
    drum = sum(np.pad(ping(.05, [(a, 1), (a * 1.61, .6), (a * 2.7, .3)], .009), (int(at * SR), int((.1 - at) * SR)))
               for a, at in ((1720 * rng.uniform(.95, 1.05), rng.uniform(.03, .04)), (2140 * rng.uniform(.95, 1.05), rng.uniform(.052, .066))))
    x = mix((np.tanh(2.6 * band(body, 70, 9000)), 0, 0), (band(tail, 90, 3200), .002, -7), (thump(.3, 128, 74, .04), .001, -8), (unit(drum), 0, -21))
    return level(fade(shape(x[:int(.42 * SR)], (0, 1), (.07, 1), (.2, .5), (.36, .07), (.42, 0)), .0004, .1), -8.8, -1.5)


@clip("Weapons/SFX_Lmg_FireFar", 3)
def lmg_far(rng, i):
    return far(rng, "AK-47/C_31P.wav", [.34, 4.42, .34][i], 60, 1700, 1.0, -7, .7, -13.5, [.88, .86, .83][i])


@clip("Weapons/SFX_Sniper_Fire", 3)
def sniper(rng, i):
    """Một tiếng toác xé tai, khối trầm theo sau, hai dãy nhà dội lại rồi vang xa dần."""
    crack = shot("Mosin Nagant/M_21P.wav", [1.03, 5.01, 9.15][i], .9, .97)
    body = shot("Tikka/W_29P.wav", [.57, 5.66, .57][i], .9, [.95, .93, .9][i])
    tail = shot("Tikka/W_24P.wav", [.76, 5.38, 5.38][i], 2.2, [1, 1, .94][i])
    snap = shape(burst(rng, .14, 1700, 11000, .02), (0, .5), (.0015, 1), (.14, .5))
    near = np.tanh(2.4 * mix((band(crack, 160, 13000), 0, 0), (band(body, 70), 0, -10), (thump(.45, 112, 56, .07), .002, -13), (snap, 0, -6)))
    street = [(band(near, 200, 3600), at, gain) for at, gain in ((.118, -13), (.205, -17), (.37, -21))]
    x = reverb(mix((near, 0, 0), (band(tail, 120, 6500), .01, -3), *street), rng, 2.4, -13, 190, 3600, .08)
    return level(fade(x[:int(2.1 * SR)], .0004, 1.0), -6.5, -2.2)


@clip("Weapons/SFX_Sniper_FireFar", 3)
def sniper_far(rng, i):
    path, at = [("Tikka/W_24P.wav", .76), ("Mosin Nagant/M_26P.wav", 1.14), ("Tikka/W_24P.wav", 5.38)][i]
    return far(rng, path, at, 55, 2400, 2.6, -5, 2.4, -11.5, .94)


@clip("Weapons/SFX_Sniper_Bolt", 2)
def sniper_bolt(rng, i):
    """Phát ra 0,17 giây sau tiếng nổ, khớp tay kéo: nhấc khóa, chạm đáy ở 0,13, đóng ở 0,39, gạt xuống."""
    f = [1, 1.05][i]
    back, forth = speed(clasp(6.88, 7.06, 1.1, 300), f), speed(clasp(10.66, 10.84, 1.05, 300), f)
    slide = burst(rng, .1, 1500, 6500, .05)
    x = mix((foley("click", 1.1 * f), 0, -7), (unit(slide[::-1]), .03, -21), (back, .055, 0), (unit(slide[::-1]), .285, -20), (forth, .32, 1),
            (foley("seat", 1.12 * f), .375, -6), (foley("lock", .95 * f), .455, -7))
    return level(fade(x[:int(.62 * SR)], .001, .08), -14)


@clip("Weapons/SFX_Sawed_Fire", 3)
def sawed(rng, i):
    """Nòng cưa ngắn: thuốc súng cháy ngoài nòng nên to, toác, nhiều hơi hơn shotgun."""
    path, at = [("Mossberg/N_30P.wav", 1.70), ("CD/H_21P.wav", .46), ("Mossberg/N_30P.wav", 4.96)][i]
    near = shot(path, at, .9, [1, 1.04, .97][i])
    tail = shot("Mossberg/N_26P.wav", [.79, 4.57, 7.95][i], 1.4)
    spit = shape(burst(rng, .3, 900, 9500, .045), (0, .2), (.004, 1), (.3, .6))
    x = mix((np.tanh(2.4 * band(near, 70)), 0, 0), (band(tail, 110, 7500), .004, -8), (thump(.4, 110, 52, .07), .001, -4), (spit, .001, -9))
    return level(fade(x[:int(1.05 * SR)], .0004, .6), -6, -2.8)


@clip("Weapons/SFX_Sawed_FireFar", 3)
def sawed_far(rng, i):
    return far(rng, "Mossberg/N_26P.wav", [.79, 4.57, 7.95][i], 75, 3000, 1.7, -6, 1.5, -12.5, [1, 1.03, .98][i])


@clip("Weapons/SFX_Launcher_Fire", 3)
def launcher(rng, i):
    """"Bụp" rỗng của một ống to: ít thuốc, ít tiếng cao, lòng ống ngân một nhịp."""
    f = [1, 1.05, .96][i]
    puff = burst(rng, .3, 70, 2200, .03)
    tube = resonate(np.pad(puff, (0, int(.25 * SR))), [(176 * f, 6, 1), (352 * f, 8, .8), (528 * f, 9, .5), (890 * f, 11, .22)])
    body = band(shot("Model 12/K_22P.wav", .70, .5, .62), 55, 950)
    x = mix((unit(tube), 0, 0), (thump(.3, 205, 84, .05, .025), 0, 0), (unit(body), 0, -7), (burst(rng, .05, 1200, 5000, .008), 0, -17), (foley("lock", 1.1), .012, -22))
    return level(fade(reverb(x, rng, 1.0, -13, 120, 1800, .04)[:int(.95 * SR)], .0006, .55), -11)


@clip("Weapons/SFX_Launcher_FireFar", 2)
def launcher_far(rng, i):
    x = mix((launcher(rng, i), 0, 0))
    return level(fade(reverb(band(x, 80, 900), rng, 1.4, -5, 110, 800, .05)[:int(1.2 * SR)], .001, .7), -17)


@clip("Weapons/SFX_Crossbow_Fire", 3)
def crossbow(rng, i):
    """Nhíp xe bật, dây phanh rung, mũi tên lướt đi. Không có thuốc súng nên chỉ người đứng gần mới nghe."""
    f, x = 118 * [1, 1.07, .94][i], t(.4)
    cable = sum(np.sin(2 * np.pi * f * k * np.sqrt(1 + .0016 * k * k) * x * (1 + .015 * np.exp(-x / .03)) + k) / k ** .45 * np.exp(-x / (.05 / k ** .35)) for k in range(1, 19))
    leaf = ping(.3, [(486 * rng.uniform(.97, 1.03), 1), (1290, .7), (2480, .45), (3910, .25)], .032)
    stock = mix((burst(rng, .08, 240, 1800, .009), 0, 0), (wood(312, .016, .12), 0, -4))
    arrow = swell(rng, .24, 1700, 6500, .05)
    x = mix((unit(cable), .001, -2), (unit(leaf), 0, -7), (unit(stock), 0, 0), (burst(rng, .012, 2500, 9000, .002), 0, -7), (arrow, .012, -15))
    return level(fade(x[:int(.34 * SR)], .0005, .16), -21)


@clip("Weapons/SFX_Revolver_Fire", 3)
def revolver(rng, i):
    """Đanh và to hơn súng lục: đạn cỡ lớn, nòng dài, đuôi dày."""
    body = shot("Marlin 336/I_22P.wav", [.74, 7.00, .74][i], .8, [1.1, 1.13, 1.06][i])
    bark = shot("Smith & Wesson 642/V_27P.wav", [.81, 6.21, 6.21][i], .7, [.92, .94, .9][i])
    crack = shot("Walther PPQ/X_39P.wav", [1.41, 6.44, 10.66][i], .4, .96)
    tail = shot("Smith & Wesson 642/V_22P.wav", [.67, 5.50, .67][i], .9, .95)
    near = np.tanh(3.2 * mix((band(bark, 130), 0, 0), (band(body, 120, 7000), 0, -3), (thump(.2, 170, 96, .03), .001, -9)))
    x = mix((near, 0, 0), (unit(band(crack, 2400, 12000)), 0, -5), (band(tail, 150, 6500), .003, -6), (ping(.25, [(2720, 1), (4180, .5)], .06), .004, -29))
    return level(fade(x[:int(.8 * SR)], .0004, .45), -7.5, -1.5)


@clip("Weapons/SFX_Revolver_FireFar", 3)
def revolver_far(rng, i):
    path, at = [("Smith & Wesson 642/V_22P.wav", .67), ("Marlin 336/I_17P.wav", .60), ("Smith & Wesson 642/V_22P.wav", 5.50)][i]
    return far(rng, path, at, 85, 1900, 1.4, -7, 1.1, -14, [.84, .96, .8][i])


@clip("Weapons/SFX_Weapon_SilencedFire", 5)
def silenced(rng, i):
    """"Phụt": khí xì qua ống tiêu âm rồi khóa nòng gõ. Không vang, không có tiếng xa."""
    gas = shape(burst(rng, .18, 260, 2300, .026), (0, .25), (.002, 1), (.18, .8))
    body = band(shot("1911/A_42P.wav", [.94, 5.00][i % 2], .16, .9), 90, 650)
    action = band(oga(RELOAD, 1.215, 1.275), 900)
    x = mix((gas, 0, 0), (unit(body), 0, -5), (unit(speed(fade(action, .001, .02), [1.2, 1.28, 1.15, 1.24, 1.32][i])), .026, -14))
    return level(fade(x[:int(.2 * SR)], .0006, .07), -20.5)


# ================================================================ nạp đạn

@clip("Weapons/SFX_Carbine_Reload")
def carbine_reload(rng, i):                                                # reloadSeconds = 1.9
    """Thả băng, lắp băng, vỗ chốt: khóa nòng tự bật về, chỉ một tiếng gọn."""
    x = mix((foley("click", 1.15), .26, -8), (foley("out", 1.2), .30, -2), (unit(cloth(rng, .4, 2)), .55, -22), (foley("handle", 1.2), .80, -14),
            (foley("seat", 1.1), 1.10, 0), (foley("grab", 1.3), 1.24, -9), (foley("bolt", 1.35), 1.40, 1), (foley("lock", 1.2), 1.62, -13))
    return level(fade(x[:int(1.86 * SR)], .002, .1), -15.5)


@clip("Weapons/SFX_Sniper_Reload")
def sniper_reload(rng, i):                                                 # reloadSeconds = 2.8
    """Hộp đạn ngắn, khóa nòng kéo tay: chậm và nặng hơn súng trường."""
    x = mix((foley("click", .9), .44, -7), (foley("out", .92), .50, -3), (unit(cloth(rng, .5, 2)), .95, -21), (foley("handle", 1), 1.2, -13),
            (foley("seat", .85), 1.66, -1), (foley("pole", 1.6), 1.84, -15), (foley("click", 1.0), 2.17, -8),
            (clasp(6.88, 7.06, 1.05, 300), 2.26, -1), (clasp(10.66, 10.84, 1.0, 300), 2.44, 0), (foley("lock", .95), 2.60, -8))
    return level(fade(x[:int(2.76 * SR)], .002, .1), -15.5)


@clip("Weapons/SFX_Lmg_Reload")
def lmg_reload(rng, i):                                                    # reloadSeconds = 4.6
    """Băng tròn trăm viên: tháo ra lục cục, hộp mới nặng, đạn bên trong lắc, rồi giật khóa nòng."""
    links = lambda at, gain, f: (foley("rattle", f), at, gain)
    x = mix((foley("clack", 1.1), .70, -5), (foley("out", .8), .80, -3), links(1.02, -13, .8), (thump(.2, 120, 70, .04), 1.42, -12), (foley("handle", .8), 1.45, -13),
            (unit(cloth(rng, .7, 3)), 1.35, -20), links(1.95, -11, .72), links(2.24, -14, .85), (clasp(2.24, 2.62, 1.0, 180), 2.42, -7),
            (foley("seat", .7), 2.78, 0), (foley("clack", .85), 3.02, -2), (thump(.2, 105, 62, .04), 3.065, -8),
            (clasp(9.06, 9.28, .95, 200), 3.60, -2), (foley("bolt", .8), 3.80, 1), (foley("pole", 1.1), 3.98, -18))
    return level(fade(x[:int(4.5 * SR)], .002, .14), -14.5)


@clip("Weapons/SFX_Launcher_Reload")
def launcher_reload(rng, i):                                               # reloadSeconds = 2.1
    """Bẻ nòng, vỏ cũ tuột ra, viên to trượt vào ống, gập lại đánh cộp."""
    tube = lambda f, seconds=.2: unit(resonate(np.pad(burst(rng, .05, 90, 1800, .01), (0, int(seconds * SR))), [(f, 9, 1), (f * 2.02, 11, .6), (f * 3.05, 12, .3)]))
    slide = resonate(swell(rng, .24, 300, 2600, .17), [(330, 4, 1), (720, 5, .8), (1240, 6, .4)])
    x = mix((foley("lock", .85), .26, -4), (clasp(4.2, 4.36, .9, 200), .34, -3), (tube(196), .50, -10), (foley("tin", .7), .62, -15), (unit(cloth(rng, .3, 2)), .72, -21),
            (unit(slide), .98, -11), (tube(214), 1.20, -5), (foley("seat", .8), 1.21, -7), (foley("clack", .82), 1.35, 1), (thump(.16, 160, 88, .03), 1.40, -5))
    return level(fade(x[:int(2.0 * SR)], .002, .12), -15)


@clip("Weapons/SFX_Crossbow_Reload")
def crossbow_reload(rng, i):                                               # reloadSeconds = 1.35
    """Mũi tên trượt vào rãnh gỗ, nhíp xe bị kéo cong kêu cót két, lẫy cắn dây ở 1,02 giây."""
    creak = resonate(shape(sparks(rng, .42, lambda u: 60 + 260 * u, 500, 4200, .003), (0, .3), (.4, 1)), [(620, 9, 1), (1180, 11, .8), (2350, 12, .5)])
    rail = swell(rng, .2, 900, 5200, .13)
    x = mix((foley("handle", 1.3), .16, -12), (rail, .50, -14), (wood(410, .02), .68, -10), (unit(creak), .62, -6), (unit(wood(168, .03, .14)), 1.02, -5),
            (foley("lock", 1.0), 1.02, 0), (foley("click", 1.2), 1.05, -4))
    return level(fade(x[:int(1.3 * SR)], .002, .08), -18)


@clip("Weapons/SFX_Revolver_Reload")
def revolver_reload(rng, i):                                               # reloadSeconds = 2.4
    """Bật ổ quay, đẩy sáu vỏ đồng rơi leng keng, tra đạn, ổ quay đập vào khung."""
    x = [(foley("click", 1.0), .36, -5), (foley("lock", 1.05), .46, -4), (foley("seat", 1.3), .66, -7)]
    for k in range(6):
        brass = 3300 * rng.uniform(.9, 1.25)
        for hop, gain in ((0, 0), (rng.uniform(.06, .1), -7), (rng.uniform(.13, .19), -13)):
            x.append((ping(.12, [(brass, 1), (brass * 1.51, .6), (brass * 2.3, .3)], .016), .78 + .03 * k + rng.uniform(0, .02) + hop, -15 + gain))
    for k in range(3):
        x.append((foley("click", 1.35 + .05 * k), 1.12 + .1 * k + rng.uniform(0, .02), -13))
    ratchet = [(ping(.03, [(2900, 1), (4300, .5)], .004), 1.74 + .035 * k, -18 - 1.5 * k) for k in range(7)]
    x += [(foley("handle", 1.2), 1.0, -16), (foley("clack", 1.35), 1.57, 0), (foley("seat", 1.0), 1.575, -3), *ratchet]
    x = mix(*x)
    return level(fade(x[:int(2.3 * SR)], .002, .12), -16)


# ================================================================ rìu

@clip("Weapons/SFX_Axe_Swing", 4)
def axe_swing(rng, i):
    """Đầu rìu nặng cắt gió: trầm và chậm hơn mã tấu, vẫn nổi ngay vì nhát bổ đúng lúc sự kiện tới."""
    x = trim(wmc(["swipe-gravity-sound.mp3", "swipe-3-gravity-sound.mp3", "swipe-2-gravity-sound.mp3"][i % 3]), -22)
    x = band(speed(x, [.80, .76, .84, .72][i]), 150, 4800)
    x = x[max(0, int(np.convolve(x ** 2, np.ones(720), 'same').argmax()) - int(.06 * SR)):]
    return level(fade(mix((unit(x), 0, 0), (swell(rng, .42, 80, 420, .08), 0, -5))[:int(.5 * SR)], .004, .16), -18)


@clip("Weapons/SFX_Axe_Hit", 4)
def axe_hit(rng, i):
    """Bổ ngập: khối nặng dội xuống, xương vỡ, thịt ướt. Lưỡi rìu không rung vì đã lún."""
    wet = trim(wmc(["watermelon-hit-gravity-sound.wav", "watermelon-smack-2-gravity-sound.wav", "watermelon-hit-2-gravity-sound.wav", "watermelon-smack-gravity-sound.wav"][i]), -30)
    body = trim(wmc(["hard-punch-gut-gravity-sound.mp3", "hard-punch-flesh-gravity-sound.mp3"][i % 2]), -25)
    bone = mix(*[(burst(rng, .03, 900, 6500, .0035), .004 + k * rng.uniform(.009, .017), -3 * k) for k in range(4)])
    x = mix((burst(rng, .05, 700, 6000, .008), 0, -3), (unit(speed(body, .74)), .001, 0), (thump(.2, 135, 62, .045), .001, -2), (unit(bone), 0, -6), (unit(speed(band(wet, 250), .9)), .006, -2))
    return level(fade(x[:int(.46 * SR)], .0005, .18), -12)


# ================================================================ đạn đặc biệt, mũi tên, lửa bén vào người

def grit(rng, count, start, spread, low=-26, high=-14):
    """Vụn rơi xuống nền."""
    return [(burst(rng, .02, rng.uniform(1300, 3800), 10500, .003), start + rng.exponential(spread), rng.uniform(low, high)) for _ in range(count)]


@clip("Impacts/SFX_Round_Blast", 4)
def round_blast(rng, i):
    """Đạn nổ: một cú "bốp" nhỏ, nặng hơn viên đạn nhưng xa mới bằng lựu đạn."""
    x = mix((burst(rng, .2, 380, 8000, .010), 0, 0), (thump(.22, 230, 88, .036, .025), 0, 0), (burst(rng, .4, 90, 1100, .06), .002, -5), *grit(rng, 9, .03, .07))
    return level(fade(np.tanh(1.4 * x)[:int(.42 * SR)], .0004, .2), -15)


@clip("Impacts/SFX_Round_Fire", 3)
def round_fire(rng, i):
    """Đạn cháy: "xèo" một tiếng."""
    hiss = shape(burst(rng, .45, 2400, 9500, .11), (0, .5), (.012, 1), (.45, .5))
    x = mix((hiss, 0, 0), (swell(rng, .22, 220, 1500, .03), 0, -5), (unit(sparks(rng, .42, lambda u: 150 * (1 - u) + 20)), 0, -6))
    return level(fade(x[:int(.42 * SR)], .001, .2), -21)


@clip("Impacts/SFX_Arrow_Hit", 3)
def arrow_hit(rng, i):
    """Mũi tên cắm: "phập", thân tên rung vài nhịp."""
    f, x = [148, 163, 139][i], t(.34)
    shaft = np.sin(2 * np.pi * f * x) * np.exp(-x / .07) * (.55 + .45 * np.sin(2 * np.pi * 27 * x)) + .4 * np.sin(2 * np.pi * f * 2.76 * x) * np.exp(-x / .03)
    x = mix((burst(rng, .05, 900, 7500, .004), 0, 0), (unit(wood(430 * rng.uniform(.93, 1.07), .016)), 0, -2), (unit(shaft), .003, -9), *grit(rng, 4, .02, .05, -30, -20))
    return level(fade(x[:int(.34 * SR)], .0004, .15), -17)


@clip("Impacts/SFX_Zombie_Ignite", 3)
def ignite(rng, i):
    """Lửa bén vào quần áo: "phừng" ngắn."""
    x = mix((swell(rng, .55, 90, 700, .07, 1.5), 0, 0), (swell(rng, .5, 700, 5200, .05), .004, -6), (unit(sparks(rng, .55, lambda u: 90 * (1 - u) + 12, 1800, 8000)), .03, -10))
    return level(fade(x[:int(.6 * SR)], .006, .3), -18)


# ================================================================ ném

@clip("Weapons/SFX_Grenade_Throw", 2)
def grenade_throw(rng, i):
    """Giật chốt, rồi vung tay ở 0,1 giây như trên hình."""
    arm = unit(band(speed(trim(wmc(["swipe-2-gravity-sound.mp3", "swipe-3-gravity-sound.mp3"][i]), -26), .92), 220, 6000))
    pin = ping(.25, [(5230 * [1, .94][i], 1), (7910, .6), (10400, .25)], .03)
    x = mix((foley("click", 1.25), 0, -1), (unit(pin), .012, -11), (foley("tin", 1.7), .05, -10), (arm, .07, -5), (unit(cloth(rng, .3, 2)), .05, -14))
    return level(fade(x[:int(.55 * SR)], .001, .16), -19)


@clip("Weapons/SFX_Molotov_Throw", 2)
def molotov_throw(rng, i):
    """Giẻ đang cháy phần phật khi chai bay đi, xăng sóng sánh."""
    arm = unit(band(speed(trim(wmc(["swipe-3-gravity-sound.mp3", "swipe-2-gravity-sound.mp3"][i]), -26), .88), 200, 5200))
    flame = swell(rng, .55, 160, 1900, .22, 1.2) * (1 + .7 * np.sin(2 * np.pi * (19 * t(.55) + 11 * t(.55) ** 2)))
    slosh = resonate(swell(rng, .22, 250, 1600, .07), [(540, 7, 1), (910, 8, .7)])
    bottle = ping(.12, [(1980, 1), (3320, .5), (5150, .3)], .022)
    x = mix((arm, .06, 0), (unit(flame), .03, -4), (unit(slosh), .01, -11), (unit(bottle), 0, -15))
    return level(fade(x[:int(.62 * SR)], .002, .2), -19)


@clip("Weapons/SFX_Firecracker_Throw", 2)
def cracker_throw(rng, i):
    """Ngòi bén xì xì, dây pháo giấy sột soạt bay đi."""
    arm = unit(band(speed(trim(wmc(["swipe-2-gravity-sound.mp3", "swipe-gravity-sound.mp3"][i]), -26), 1), 260, 7000))
    fuse = band(noise(rng, .6), 3800, 12000) * (.5 + .5 * wander(rng, .6, 40, 0, 1)[:int(.6 * SR)]) + .8 * sparks(rng, .6, 160, 3000, 11000)
    paper = shape(sparks(rng, .4, 420, 1200, 6500, .0016), (0, 1), (.12, .5), (.4, 0))
    x = mix((shape(unit(fuse), (0, .7), (.1, 1), (.6, .3)), 0, -1), (arm, .06, -2), (unit(paper), 0, -7))
    return level(fade(x[:int(.6 * SR)], .002, .2), -20)


# ================================================================ rơi, cháy, nổ

@clip("World/SFX_Grenade_Land", 3)
def grenade_land(rng, i):
    """Đầu gang, cán gỗ: nảy ba nhịp rồi lăn."""
    head = lambda f: unit(mix((ping(.14, [(f, 1), (f * 2.31, .6), (f * 3.9, .3)], .016), 0, 0), (burst(rng, .03, 300, 5000, .004), 0, -2), (thump(.1, 190, 110, .018), 0, -4)))
    stick = lambda f: unit(wood(f, .022, .12))
    f, x, at = 690 * [1, 1.08, .93][i], [], 0.0
    for gap, gain in zip((0, rng.uniform(.15, .19), rng.uniform(.11, .14), rng.uniform(.07, .09)), (0, -5, -9, -13)):
        at += gap
        x += [(head(f * rng.uniform(.96, 1.04)), at, gain), (stick(520 * rng.uniform(.9, 1.1)), at + rng.uniform(.012, .03), gain - 5)]
    ticks = [(stick(rng.uniform(430, 640)), at + .06 + .055 * k + rng.uniform(0, .015), -17 - 1.6 * k) for k in range(6)]
    roll = shape(band(noise(rng, .5), 260, 1700), (0, 0), (.06, 1), (.5, 0))
    return level(fade(mix(*x, *ticks, (unit(roll), at + .03, -21))[:int(.95 * SR)], .0005, .2), -17)


@clip("World/SFX_Molotov_Break", 2)
def molotov_break(rng, i):
    """Chai vỡ, xăng loang rồi bùng lên một tiếng "phụp" trầm."""
    shards = []
    for k in range(46):
        f = rng.uniform(2300, 8600)
        at = min(.9, rng.exponential(.10)) if k > 7 else rng.uniform(0, .012)
        shards.append((ping(.1, [(f, 1), (f * 1.47, .5), (f * 2.13, .25)], rng.uniform(.006, .022)), at, rng.uniform(-14, -4) - 9 * at))
    whoomph = swell(rng, 1.5, 38, 330, .13, 1.4)
    blaze_ = swell(rng, 1.5, 330, 3800, .17, 1.8)
    x = mix((burst(rng, .08, 1700, 11500, .007), 0, 0), (thump(.12, 260, 140, .02), 0, -8), *shards, (whoomph, .07, 1), (blaze_, .08, -9),
            (unit(sparks(rng, 1.4, lambda u: 110 * (1 - u) + 15, 1800, 8500)), .1, -13))
    return level(fade(x[:int(1.5 * SR)], .0005, .8), -11, -2)


@clip("World/SFX_Molotov_Fire_Loop")
def fire(rng, i):
    """Vũng xăng cháy: lưỡi lửa phần phật, củi vụn lách tách."""
    s, over = 6, 1.2
    n = int((s + over) * SR)
    tongues = band(noise(rng, s + over), 190, 1500)[:n] * wander(rng, s + over, 9, .15, 1)[:n] ** 1.6
    roar = band(noise(rng, s + over), 42, 230)[:n] * wander(rng, s + over, 5, .4, 1)[:n]
    air = band(noise(rng, s + over), 2300, 8500)[:n] * wander(rng, s + over, 7, .3, 1)[:n]
    snaps = sparks(rng, s + over, 26, 1500, 8500, .0022)[:n]
    rms = lambda y: y / np.sqrt((y ** 2).mean())
    x = .8 * rms(roar) + .85 * rms(tongues) + .2 * rms(air) + .45 * rms(snaps)
    return level(loop(x, s, over), -20)


# Tăng tốc 1,5-2,3 lần thì một phát súng lục nghe ra đúng một viên pháo tép.
def cracker(rng, bank, big=False):
    f = rng.uniform(.62, .78) if big else rng.uniform(1.45, 2.3)
    x = np.tanh(2.2 * band(speed(bank[rng.integers(len(bank))], f)[:int((.4 if big else .11) * SR)], 90 if big else 380))
    low = thump(.3, 130, 66, .06) if big else burst(rng, .05, 260, 1100, .006)
    return fade(unit(mix((unit(x), 0, 0), (burst(rng, .03, 2200, 14000, .0035), 0, -3), (low, 0, -1 if big else -9))), .0003, .15 if big else .04)


def bank_of_shots():
    return [shot("Walther PPQ/X_39P.wav", at, .4) for at in (1.41, 6.44, 10.66)] + [shot("Smith & Wesson 642/V_27P.wav", at, .4) for at in (.81, 6.21)]


def alley(x, rng):
    """Hai bức tường ngõ dội lại, rồi vang ngắn."""
    return reverb(mix((x, 0, 0), (band(x, 250, 5200), .031, -10), (band(x, 250, 4200), .057, -13)), rng, .9, -13, 260, 4200, .04)


@clip("World/SFX_Firecracker_Loop")
def crackers(rng, i):
    """Dây pháo Tết: nổ giòn, dồn, lúc khít lúc thưa, chừng 15 viên mỗi giây, thỉnh thoảng một viên pháo đùng."""
    s, bank, parts, at, k = 6, bank_of_shots(), [], 0.0, 0
    pace = wander(rng, s + .2, 2.2, .75, 1.4)
    while at < s - .03:
        big = k % 17 == 11
        parts.append((cracker(rng, bank, big), at, -1 if big else rng.uniform(-10, -2)))
        at += min(.15, rng.gamma(1.7, .0375) * pace[int(at * SR)]) if rng.random() > .14 else .004 + .012 * rng.random()     # hai viên gần như cùng lúc
        k += 1
    return level(band_loop(wrap(alley(mix(*parts), rng), s), 70), -12, -1.2)


@clip("World/SFX_Firecracker_End", 2)
def crackers_end(rng, i):
    """Đoạn chót dồn dập rồi viên to ở cuối dây. Viên to nổ ở 0,95 giây: phát clip sớm chừng ấy trước khi hết giờ."""
    bank, parts, at = bank_of_shots(), [], 0.0
    while at < .74:
        parts.append((cracker(rng, bank), at, rng.uniform(-8, -1)))
        at += min(.09, max(.006, rng.gamma(1.6, .026) * (1.15 - .7 * at)))
    parts += [(cracker(rng, bank, True), .80, -4), (cracker(rng, bank, True), .95, 2), (thump(.6, 96, 44, .11), .95, 0), (burst(rng, .5, 120, 2400, .07), .95, -5)]
    x = alley(mix(*parts), rng)
    paper = [(burst(rng, .02, 2500, 9000, .003), 1.2 + rng.exponential(.25), rng.uniform(-36, -28)) for _ in range(14)]
    return level(fade(mix((x, 0, 0), *paper)[:int(2.1 * SR)], .0004, .7), -9.5)


@clip("World/SFX_Explosion_Near", 3)
def explosion(rng, i):
    """Nổ ngoài phố: cú toác, khối trầm đẩy vào ngực, tắt nhanh, rồi đất đá rơi và dãy nhà vọng lại."""
    near, rumble = blast(rng, i)
    dirt = grit(rng, 60, .2, .32, -27, -13)
    stones = [(ping(.05, [(rng.uniform(900, 2600), 1), (rng.uniform(2700, 5200), .5)], .006), .3 + rng.exponential(.35), rng.uniform(-29, -18)) for _ in range(16)]
    x = mix((reverb(mix((near, 0, 0), (band(near, 90, 1900), .13, -13), (band(near, 80, 1200), .29, -18)), rng, 2.6, -15, 70, 2600, .07), 0, 0), (rumble, 0, -13), *dirt, *stones)
    return level(fade(x[:int(2.7 * SR)], .0004, 1.4), -5.5, -1.5)


def blast(rng, i):
    crack = shot(["Model 12/K_22P.wav", "Mossberg/N_30P.wav", "CD/H_21P.wav"][i], [.70, 1.70, .46][i], .8, [.66, .62, .7][i])
    deep = shot("Tikka/W_29P.wav", [.57, 5.66, .57][i], 1.0, [.55, .52, .58][i])
    snap = shape(burst(rng, .15, 900, 12000, .024), (0, .6), (.001, 1), (.15, .5))
    near = np.tanh(2.4 * mix((band(crack, 60), 0, 0), (deep, 0, -4), (thump(1.0, 124, 38, .15, .06), .001, -1), (snap, 0, -2), (burst(rng, .9, 170, 3600, .075), .001, -2)))
    rumble = shape(unit(band(noise(rng, 2.6), 26, 300)), (0, 0), (.12, 1), (.6, .5), (2.6, 0))
    return shape(near, (0, 1), (.14, 1), (.4, .4), (1.1, .12), (3, .08)), rumble


@clip("World/SFX_Explosion_Far", 3)
def explosion_far(rng, i):
    """Từ hai mươi mét trở ra: "đoành" trầm rồi lăn dài, không còn đất đá."""
    near, rumble = blast(rng, i)
    x = mix((band(near, 34, 1300), 0, 0), (band(near, 40, 800), .16, -9), (band(near, 40, 500), .36, -13), (rumble, 0, -12))
    return level(fade(reverb(x, rng, 3.2, -9, 45, 900, .1)[:int(3.2 * SR)], .001, 2.0), -10, -1.5)


# ================================================================ nhặt đồ

@clip("Survivors/SFX_Pickup_Rounds", 2)
def pick_rounds(rng, i):
    """Hộp thiếc đầy đạn: nắp kêu, đồng va lách cách."""
    brass = [(ping(.09, [(f, 1), (f * 1.52, .6), (f * 2.4, .3)], .011), rng.uniform(.02, .5), rng.uniform(-22, -12)) for f in rng.uniform(2700, 4600, 26)]
    lid = resonate(np.pad(burst(rng, .05, 200, 6000, .006), (0, int(.2 * SR))), [(540, 12, 1), (1270, 16, .8), (2130, 18, .5), (3480, 20, .3)])
    x = mix((foley("rattle", [.9, .82][i]), 0, -2), (unit(lid), .02, -3), *brass, (unit(lid), .40, -7), (foley("grab", 1), .10, -9))
    return level(fade(x[:int(.75 * SR)], .001, .2), -18)


@clip("Survivors/SFX_Pickup_Grenade")
def pick_grenade(rng, i):
    x = mix((foley("grab", .92), 0, -2), (unit(ping(.16, [(710, 1), (1640, .6), (2780, .3)], .02)), .05, -4), (unit(wood(470, .025)), .09, -5),
            (unit(ping(.2, [(5230, 1), (7910, .5)], .03)), .17, -17), (unit(cloth(rng, .4, 2)), .14, -13), (foley("click", .9), .33, -8))
    return level(fade(x[:int(.6 * SR)], .001, .16), -19)


@clip("Survivors/SFX_Pickup_Bottle")
def pick_bottle(rng, i):
    """Chai bia đựng xăng: kính chạm, nước sóng sánh."""
    glass = lambda f: unit(mix((ping(.3, [(f, 1), (f * 1.58, .55), (f * 2.71, .35), (f * 3.9, .15)], .05), 0, 0), (burst(rng, .01, 3000, 11000, .0015), 0, -6)))
    slosh = lambda f, s: unit(resonate(swell(rng, s, 220, 1700, s * .4), [(f, 9, 1), (f * 1.7, 10, .6), (f * 2.6, 10, .3)]))
    x = mix((glass(1870), .01, 0), (foley("grab", 1.1), 0, -8), (glass(2050), .16, -7), (slosh(430, .22), .08, -7), (slosh(520, .2), .30, -9), (slosh(390, .22), .48, -12), (unit(cloth(rng, .4, 2)), .2, -18))
    return level(fade(x[:int(.8 * SR)], .001, .2), -19)


@clip("Survivors/SFX_Pickup_Firecracker")
def pick_cracker(rng, i):
    """Dây pháo giấy đỏ: sột soạt, các viên gõ vào nhau."""
    paper = shape(sparks(rng, .7, lambda u: 700 * (1 - u) ** 1.5 + 60, 1300, 8500, .0018), (0, 0), (.02, 1), (.2, .5), (.3, .9), (.7, .1))
    beads = [(unit(wood(rng.uniform(900, 1700), .006, .04)), .02 + .6 * (k / 16) ** 1.2 + rng.uniform(0, .02), rng.uniform(-18, -10)) for k in range(16)]
    x = mix((unit(paper), 0, 0), *beads, (unit(band(trim(wmc("patch-up-gravity-sound.mp3"), -35), 900)), .06, -5))
    return level(fade(x[:int(.7 * SR)], .002, .2), -20)


@clip("Survivors/SFX_Pickup_Vest")
def pick_vest(rng, i):
    """Áo giáp: tấm thép trong vải bạt nặng, khóa kéo, rồi miếng dán siết lại."""
    zip_ = t(.34)
    teeth = np.sin(2 * np.pi * (130 * zip_ + 190 * zip_ ** 2)) > .25
    zipper = resonate(noise(rng, .34) * teeth, [(2600, 3, 1), (4300, 3, .9), (6800, 3, .5)]) * np.sin(np.pi * np.clip(zip_ / .34, 0, 1)) ** .4
    velcro = shape(sparks(rng, .26, lambda u: 500 + 2200 * u, 1100, 9000, .0012), (0, .4), (.2, 1), (.26, 0))
    canvas = band(cloth(rng, .9, 5), 220, 4200)
    x = mix((thump(.2, 120, 66, .04), .01, -4), (unit(canvas), 0, -3), (foley("pole", .8), .05, -20), (unit(zipper), .42, -3), (unit(velcro), .92, -2),
            (thump(.12, 150, 90, .025), 1.17, -8), (unit(cloth(rng, .3, 2)), 1.14, -9))
    return level(fade(x[:int(1.4 * SR)], .002, .16), -18)


@clip("Survivors/SFX_Pickup_Drink")
def pick_drink(rng, i):
    """Lon nước tăng lực: bật nắp, xì ga, nuốt ba ngụm, thở ra."""
    tab = mix((burst(rng, .03, 1500, 9000, .003), 0, 0), (unit(ping(.12, [(1830, 1), (3120, .7), (4970, .4)], .014)), 0, -3), (burst(rng, .04, 700, 5000, .006), .055, -1), (unit(ping(.1, [(2260, 1), (3870, .5)], .012)), .056, -6))
    gas = shape(burst(rng, .55, 3200, 12000, .13), (0, 0), (.02, 1), (.55, .5))
    x = [(tab, .04, 0), (gas, .095, 0), (unit(sparks(rng, .5, 260, 4500, 12000, .001)), .16, -17)]
    for k in range(3):
        n = t(.17)
        pitch = np.cumsum(np.interp(n, [0, .05, .12, .17], [310, 190, 340, 420])) / SR
        glug = np.sin(2 * np.pi * pitch) * np.sin(np.pi * n / .17) ** 1.5 + .35 * np.sin(4 * np.pi * pitch) * np.sin(np.pi * n / .17) ** 3
        x += [(unit(glug), .66 + .27 * k + rng.uniform(-.01, .01), -8 - k), (swell(rng, .1, 500, 2600, .03), .64 + .27 * k, -17), (unit(wood(210, .012, .05)), .8 + .27 * k, -13)]
    x.append((unit(build.breath(rng, .38, False)), 1.5, -13))
    return level(fade(mix(*x)[:int(1.9 * SR)], .001, .12), -19)


@clip("Survivors/SFX_Pickup_Silencer")
def pick_silencer(rng, i):
    """Vặn ống tiêu âm vào ren nòng: ba vòng, siết chặt."""
    turn = lambda a, f: shape(clasp(a, a + .26, f, 900), (0, .1), (.09, 1), (.26, .15))
    x = mix((foley("grab", 1.05), 0, -4), (unit(ping(.18, [(1320, 1), (2890, .6), (4650, .35)], .03)), .06, -9), (turn(13.5, 1.05), .24, -3), (turn(13.85, 1.15), .50, -4), (turn(14.1, 1.28), .74, -5),
            (foley("lock", .9), .98, 0), (foley("click", .9), .985, -4))
    return level(fade(x[:int(1.15 * SR)], .002, .1), -19)


def main():
    if sys.argv[1:] == ["--report"]:
        street.OUT = OUT
        sys.exit(1 if street.report() else 0)
    for name, make, i in CLIPS:
        if sys.argv[1:] and not any(w in name for w in sys.argv[1:]):
            continue
        build.used.clear()
        save(OUT / (name + ".wav"), make(np.random.default_rng(zlib.crc32(name.encode())), i))
        print(name, "|", "; ".join(sorted(set(build.used))), flush=True)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
