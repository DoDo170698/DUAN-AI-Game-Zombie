"""Dựng bộ SFX và AMB cho M1. Tái tạo được: cùng nguồn và cùng seed cho ra cùng tệp.

    python -I tools/audio/build.py            dựng tất cả
    python -I tools/audio/build.py Rifle Gate chỉ các clip có tên chứa chuỗi này

Đọc .tmp/asset-staging/, ghi .tmp/asset-staging/processed/audio/ (cùng cây con với Assets/GameZombie/Audio/).
Ghi thêm .tmp/audio-work/provenance.json: clip -> các tệp nguồn, để sinh sổ giấy phép.
Cần numpy, scipy và .tools/ffmpeg. Nhạc nằm ở music.py.
"""
import functools
import json
import sys
import zlib
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from dsp import (PROJECT, SR, band, band_loop, db, fade, level, load, loop, mix, onset, pan, reverb,  # noqa: E402
                 save, speed, trim, whole_periods, wrap)

STAGING = PROJECT / ".tmp/asset-staging"
OUT = STAGING / "processed/audio"
PROVENANCE = PROJECT / ".tmp/audio-work/provenance.json"
OGA = STAGING / "extracted/opengameart"
WMC = STAGING / "downloads/wikimedia-commons"
GUNS = "the-free-firearm-sound-library/Prepared SFX Library/"

used = []       # nguồn của clip đang dựng
CLIPS = []      # (đường dẫn, hàm)


def oga(path, start=0.0, end=None, mono=True):
    used.append("opengameart/" + path.split("/")[0])
    return load(OGA / path, start, end, mono)


def wmc(path, start=0.0, end=None, mono=True):
    used.append("wikimedia-commons/" + path)
    return load(WMC / path, start, end, mono)


def clip(name, count=1):
    """Đăng ký hàm dựng f(rng, i). count > 1 thì thêm _01, _02…"""
    def register(f):
        for i in range(count):
            CLIPS.append((name + (f"_{i + 1:02d}" if count > 1 else ""), f, i))
        return f
    return register


def noise(rng, seconds):
    return rng.standard_normal(int(seconds * SR))


def t(seconds):
    return np.arange(int(seconds * SR)) / SR


def decay(seconds, tau):
    return np.exp(-t(seconds) / tau)


def ping(seconds, partials, tau):
    """Tiếng kim loại: tổng các âm riêng lệch bội, âm cao tắt nhanh hơn."""
    x = t(seconds)
    return sum(a * np.sin(2 * np.pi * f * x + k) * np.exp(-x / (tau * (partials[0][0] / f) ** 0.6))
               for k, (f, a) in enumerate(partials))


# ================================================================ vũ khí

def gunshot(near, tail, tail_gain, length, release):
    return fade(mix((near, 0, 0), (tail, 0, tail_gain))[:int(length * SR)], 0.0005, release)


RIFLE = [0.575, 5.515]


@clip("Weapons/SFX_Rifle_Fire", 4)
def rifle(rng, i):
    near = fade(onset(oga(GUNS + "AR-15/D_32P.wav", RIFLE[i % 2], RIFLE[i % 2] + 0.8)), 0, 0.3)
    tail = onset(oga(GUNS + "AR-15/D_24P.wav", [0.4, 3.77][i // 2], [1.75, 5.1][i // 2]))
    shot = gunshot(near, band(tail, 120, 6000), -9, 0.75, 0.45)
    return level(speed(shot, [1.0, 1.015, 0.985, 1.03][i]), -9)


@clip("Weapons/SFX_Rifle_FireFar", 2)
def rifle_far(rng, i):
    x = trim(oga(GUNS + "AR-15/D_24P.wav", [0.4, 3.77][i], [1.75, 5.1][i]), -35, 0.001)
    return level(fade(reverb(band(x, 90, 2600), rng, 1.6, -8, 150, 2200), 0.001, 0.8), -14)


@clip("Weapons/SFX_Pistol_Fire", 3)
def pistol(rng, i):
    a = [1.26, 6.30, 10.52][i]
    near = fade(onset(oga(GUNS + "Walther PPQ/X_39P.wav", a, a + 0.6)), 0, 0.3)
    tail = onset(oga(GUNS + "Walther PPQ/X_31P.wav", [0.94, 5.1][i % 2], [1.6, 5.75][i % 2]))
    return level(gunshot(near, band(tail, 150, 7000), -8, 0.6, 0.35), -10)


@clip("Weapons/SFX_Pistol_FireFar", 2)
def pistol_far(rng, i):
    x = trim(oga(GUNS + "Walther PPQ/X_31P.wav", [0.94, 5.1][i], [1.6, 5.75][i]), -35, 0.001)
    return level(fade(reverb(band(x, 120, 2800), rng, 1.3, -8, 180, 2400), 0.001, 0.6), -15)


@clip("Weapons/SFX_Shotgun_Fire", 3)
def shotgun(rng, i):
    path, a = [("Nova/O_21P.wav", 0.29), ("Nova/O_21P.wav", 3.32), ("Model 12/K_22P.wav", 0.70)][i]
    near = fade(onset(oga(GUNS + path, a, a + 0.9)), 0, 0.4)
    tail = onset(oga(GUNS + "Model 12/K_17P.wav", 0.76, 2.4))
    boom = np.sin(2 * np.pi * (52 * t(0.6) + 0.9 * (1 - np.exp(-t(0.6) / 0.05)))) * decay(0.6, 0.09)
    shot = mix((near, 0, 0), (band(tail, 80, 5000), 0, -6), (boom * np.abs(near).max(), 0.002, -7))
    return level(fade(shot[:int(1.2 * SR)], 0.0005, 0.7), -7)


@clip("Weapons/SFX_Shotgun_FireFar", 2)
def shotgun_far(rng, i):
    x = trim(oga(GUNS + "Model 12/K_17P.wav", [0.76, 6.91][i], [2.4, 8.55][i]), -35, 0.001)
    return level(fade(reverb(band(x, 60, 2200), rng, 1.9, -7, 100, 1800), 0.001, 0.9), -13)


SHOTGUN_FOLEY = "shotgun-reload-sound-effects/ShotgunSounds/"


@clip("Weapons/SFX_Shotgun_Pump")
def pump(rng, i):
    return level(fade(trim(oga(SHOTGUN_FOLEY + "Rack.mp3", 0.45), -35)), -14)


@clip("Weapons/SFX_Shotgun_ShellInsert", 4)
def shell(rng, i):
    a, b = [(1.87, 2.58), (2.94, 3.78), (4.00, 4.84), (5.06, 5.89)][i]
    x = trim(oga(SHOTGUN_FOLEY + "5 Shell Reload.mp3", a, b), -30)
    return level(fade(x[:int(0.43 * SR)], 0.002, 0.08), -17)          # reloadPerShellSeconds = 0.45


RELOAD = "gun-reload-sounds/assaultriflereload1_0.wav"


@clip("Weapons/SFX_Shotgun_ReloadStart")
def shell_start(rng, i):
    x = trim(oga(RELOAD, 0.10, 0.46), -35)
    return level(fade(speed(x, 0.85)[:int(0.4 * SR)], 0.002, 0.06), -19)


@clip("Weapons/SFX_Rifle_Reload")
def rifle_reload(rng, i):                                             # reloadSeconds = 2.2
    out, whole = oga(RELOAD, 0.10, 0.46), oga(RELOAD, 0.90, 1.55)
    magazine = wmc("mechanical-sound-gravity-sound.wav")
    x = mix((out, 0.18, 0), (trim(magazine)[:int(0.5 * SR)] * 0.5, 0.95, -6), (whole, 1.40, 0))
    return level(fade(x[:int(2.15 * SR)], 0.002, 0.1), -15)


@clip("Weapons/SFX_Pistol_Reload")
def pistol_reload(rng, i):                                            # reloadSeconds = 1.5
    out, whole = oga(RELOAD, 0.10, 0.46), oga(RELOAD, 0.90, 1.55)
    x = mix((speed(out, 1.25), 0.10, 0), (speed(band(whole, 250), 1.3), 0.90, -2))
    return level(fade(x[:int(1.45 * SR)], 0.002, 0.08), -17)


@clip("Weapons/SFX_Weapon_DryFire", 2)
def dry(rng, i):
    x = onset(band(wmc(["lock-gravity-sound.wav", "lock-3-gravity-sound.wav"][i]), 400), -8)
    return level(fade(speed(x, 1.2)[:int(0.16 * SR)], 0.001, 0.05), -20)


@clip("Weapons/SFX_Weapon_Switch", 2)
def switch(rng, i):
    x = trim(wmc(["item-equip-1-gravity-sound.mp3", "item-equip-2-gravity-sound.mp3"][i]), -35)
    return level(fade(x[:int(0.45 * SR)], 0.003, 0.1), -20)


@clip("Weapons/SFX_Weapon_Shove", 3)
def shove(rng, i):
    x = wmc(["swipe-gravity-sound.mp3", "swipe-2-gravity-sound.mp3", "swipe-3-gravity-sound.mp3"][i])
    return level(fade(speed(trim(x, -30), 0.85), 0.004, 0.08), -18)


@clip("Weapons/SFX_Weapon_ShoveHit", 3)
def shove_hit(rng, i):
    x = trim(wmc(["punch-gut-gravity-sound.mp3", "hard-punch-gut-gravity-sound.mp3",
                  "hard-punch-flesh-gravity-sound.mp3"][i]), -30)
    return level(fade(band(speed(x, 0.8), 45, 4500), 0.001, 0.1), -13)


@clip("Weapons/SFX_Casing", 4)
def casing(rng, i):
    x = trim(wmc("putting-down-thin-metal-object.ogg", 0, 0.7), -30)
    x = band(speed(x, [1.9, 2.15, 2.4, 1.7][i]), 1800)
    base = rng.uniform(4200, 5600)
    out = mix((x / np.abs(x).max(), 0, 0))
    at, gain = 0.0, -8
    for _ in range(4):                                                # vỏ đạn nảy, thưa dần rồi dày lên
        bounce = ping(0.12, [(base, 1), (base * 1.52, .6), (base * 2.31, .3)], 0.02)
        out = mix((out, 0, 0), (bounce, at, gain))
        at += rng.uniform(0.05, 0.11)
        gain -= 4
    return level(fade(out, 0.0005, 0.05), -24)


# ================================================================ va chạm

@clip("Impacts/SFX_Impact_Concrete", 4)
def concrete(rng, i):
    crack = band(noise(rng, 0.25), 900, 9000) * decay(0.25, 0.008)
    thud = band(noise(rng, 0.25), 90, 420) * decay(0.25, 0.03)
    out = mix((crack, 0, 0), (thud, 0, 6))
    for _ in range(14):                                               # vụn vữa rơi
        at = 0.03 + rng.exponential(0.09)
        grit = band(noise(rng, 0.02), rng.uniform(1500, 4000), 11000) * decay(0.02, 0.003)
        out = mix((out, 0, 0), (grit, min(at, 0.4), rng.uniform(-22, -12)))
    return level(fade(speed(out, rng.uniform(0.9, 1.1)), 0.0003, 0.05), -17)


@clip("Impacts/SFX_Impact_Metal", 3)
def metal(rng, i):
    files = ["metal-pole-hit-2-gravity-sound.wav", "metal-pole-hit-3-gravity-sound.wav", "kick-bin-gravity-sound.wav"]
    x = trim(wmc(files[i]), -35)
    crack = band(noise(rng, 0.05), 2000, 10000) * decay(0.05, 0.004)
    return level(fade(mix((x / np.abs(x).max(), 0, 0), (crack, 0, -10))[:int(0.7 * SR)], 0.0005, 0.25), -17)


@clip("Impacts/SFX_Impact_Flesh", 4)
def flesh(rng, i):
    files = ["punch-flesh-gravity-sound.mp3", "hard-punch-flesh-gravity-sound.mp3"]
    body = trim(wmc(files[i % 2]), -25)
    wet = trim(wmc(["watermelon-smack-gravity-sound.wav", "watermelon-smack-2-gravity-sound.wav"][i // 2]), -30)
    out = mix((body / np.abs(body).max(), 0, 0), (band(wet, 500) / np.abs(wet).max(), 0.004, -4))
    return level(fade(speed(out, [1.0, 0.92, 1.1, 1.04][i])[:int(0.35 * SR)], 0.0005, 0.12), -15)


@clip("Impacts/SFX_Impact_Head", 3)
def head(rng, i):
    names = ["watermelon-hit", "watermelon-hit-2", "watermelon-smack"]
    x = trim(wmc(names[i] + "-gravity-sound.wav"), -30)
    crack = band(noise(rng, 0.06), 1200, 7000) * decay(0.06, 0.006)
    return level(fade(mix((x / np.abs(x).max(), 0.002, 0), (crack, 0, -7))[:int(0.4 * SR)], 0.0005, 0.2), -13)


# ================================================================ zombie

GHOUL = "hungry-ghoul/hungry-ghoul_0.ogg"
GROWL, GROWL2 = "monster-growls.ogg", "monster-growls-2.ogg"


def voice(rng, x, factor, low=90, high=7000):
    """Giọng zombie: hạ cao độ, thêm khàn (điều biên nhiễu chậm)."""
    x = speed(trim(x, -35), factor)
    rasp = 1 + 0.35 * band(noise(rng, len(x) / SR + 0.01), 25, 70)[:len(x)] * 4
    return band(x * rasp, low, high)


IDLE = [(oga, "undead-moans/undead-1.ogg", 0.60, 2.27, 0.95), (oga, "undead-moans/undead-2.ogg", 0.40, 1.86, 0.92),
        (oga, "undead-moans/undead-3.ogg", 0.20, 2.09, 1.0), (oga, "undead-moans/undead-4.ogg", 0.05, 1.45, 0.88),
        (oga, GHOUL, 5.27, 7.72, 0.9), (oga, GHOUL, 15.0, 17.45, 0.94),
        (wmc, GROWL, 11.9, 14.4, 0.86), (wmc, GROWL, 16.0, 18.9, 0.92)]


@clip("Zombies/SFX_Zombie_Idle", 8)
def zombie_idle(rng, i):
    get, path, a, b, factor = IDLE[i]
    return level(fade(voice(rng, get(path, a, b), factor), 0.03, 0.2), -20)


ALERT = [(wmc, GROWL, 22.45, 24.4, 0.95), (wmc, GROWL, 30.7, 33.05, 1.0), (wmc, GROWL2, 19.65, 21.9, 0.95),
         (oga, GHOUL, 21.65, 22.75, 1.0)]


@clip("Zombies/SFX_Zombie_Alert", 4)
def zombie_alert(rng, i):
    get, path, a, b, factor = ALERT[i]
    return level(fade(voice(rng, get(path, a, b), factor)[:int(1.9 * SR)], 0.01, 0.25), -15)


ATTACK = [(GROWL, 5.27, 6.36), (GROWL, 6.68, 7.5), (GROWL, 35.4, 36.6), (GROWL, 9.43, 10.37), (GROWL2, 17.4, 18.65)]


@clip("Zombies/SFX_Zombie_Attack", 5)
def zombie_attack(rng, i):                                            # attackWindupSeconds = 0.45: phần đầu phải rõ
    path, a, b = ATTACK[i]
    x = voice(rng, wmc(path, a, b), 1.12)
    swipe = trim(wmc("swipe-2-gravity-sound.mp3"), -30)
    x = mix((x / np.abs(x).max(), 0, 0), (swipe / np.abs(swipe).max(), 0.38, -9))
    return level(fade(x[:int(1.0 * SR)], 0.004, 0.2), -13)


@clip("Zombies/SFX_Zombie_Pain", 4)
def zombie_pain(rng, i):
    get, path, a, b = [(oga, GHOUL, 23.15, 24.4), (wmc, GROWL, 8.08, 9.3), (wmc, GROWL2, 4.6, 5.7),
                       (oga, GHOUL, 24.78, 25.95)][i]
    return level(fade(voice(rng, get(path, a, b), 1.1)[:int(0.5 * SR)], 0.004, 0.15), -17)


@clip("Zombies/SFX_Zombie_Death", 5)
def zombie_death(rng, i):
    get, path, a, b, factor = [(oga, GHOUL, 8.33, 10.9, .95), (wmc, GROWL, 37.7, 39.66, .85), (wmc, GROWL, 44.7, 46.4, .8),
                               (oga, GHOUL, 28.25, 30.0, .9), (wmc, GROWL2, 9.9, 11.55, .85)][i]
    x = voice(rng, get(path, a, b), factor)[:int(1.5 * SR)]
    return level(fade(x * np.linspace(1, 0.5, len(x)), 0.005, 0.7), -16)


@clip("Zombies/SFX_Zombie_BodyFall", 3)
def body_fall(rng, i):
    files = ["dropping-rolled-up-water-hose-gravity-sound.wav", "jump-landing-gravity-sound.mp3",
             "hard-punch-gut-gravity-sound.mp3"]
    x = band(speed(trim(wmc(files[i]), -30), [0.7, 0.75, 0.6][i]), 45, 3500)
    cloth = band(noise(rng, 0.35), 300, 2500) * decay(0.35, 0.08)
    return level(fade(mix((x / np.abs(x).max(), 0, 0), (cloth / 4, 0.03, -16))[:int(0.7 * SR)], 0.002, 0.2), -18)


@clip("Zombies/SFX_Zombie_Footstep", 5)
def zombie_step(rng, i):
    path = "sandle-on-brick-3-gravity-sound.wav"
    a = find_steps(path, 5)[i]
    x = trim(band(speed(wmc(path, a, a + 0.55), 0.85), 70, 5000), -20)
    return level(fade(x[:int(0.45 * SR)], 0.004, 0.12), -26)


@functools.cache
def find_steps(path, count, gap=0.35):
    """Tìm các bước chân mạnh nhất, cách nhau ít nhất `gap` giây."""
    x = load(WMC / path)
    env = np.convolve(np.abs(x), np.ones(480) / 480, "same")
    found = []
    for k in np.argsort(env)[::-1][::200]:
        s = k / SR
        if 0.1 < s < len(x) / SR - 0.6 and all(abs(s - f) > gap for f in found):
            found.append(s)
        if len(found) == count:
            break
    return sorted(max(0, s - 0.08) for s in found)


def moan_pool(rng):
    pool = [voice(rng, get(path, a, b), f) for get, path, a, b, f in IDLE + ALERT[:3]]
    return [x / (np.sqrt((x ** 2).mean()) + 1e-9) for x in pool]


def crowd(rng, seconds, voices, stereo=False):
    """Đám đông: nhiều giọng chồng nhau; đuôi gập về đầu nên vòng lặp liền."""
    pool = moan_pool(rng)
    out = np.zeros((int((seconds + 6) * SR), 2) if stereo else int((seconds + 6) * SR))
    for k in range(voices):
        x = speed(pool[k % len(pool)], rng.uniform(0.72, 1.2))
        x = fade(x, 0.15, 0.4)
        i = int((k + rng.uniform(0, 1)) / voices * seconds * SR)
        x = x[:len(out) - i] * db(rng.uniform(-9, 0))
        out[i:i + len(x)] += pan(x, rng.uniform(-0.8, 0.8)) if stereo else x
    return wrap(out, seconds)


@clip("Zombies/SFX_Zombie_CrowdNear_Loop")
def crowd_near(rng, i):
    return level(band_loop(crowd(rng, 12, 60), 90, 6000), -20)


@clip("Zombies/SFX_Zombie_CrowdFar_Loop")
def crowd_far(rng, i):
    x = crowd(rng, 14, 90)
    return level(band_loop(wrap(reverb(x, rng, 2.2, -2, 150, 1500), 14), 100, 1300), -22)


@clip("Zombies/SFX_Zombie_HordeHowl", 3)
def howl(rng, i):                                                     # hordeWarningSeconds = 3
    scream = wmc("nick121087-demonic-woman-scream-cc0-freesound.mp3", 0, 3.0)
    lead = speed(scream, [0.5, 0.58, 0.45][i])[:int(3.6 * SR)]
    pool = moan_pool(rng)
    out = mix((fade(lead / np.abs(lead).max(), 0.12, 1.4), 0, 0))
    for k in range(16):
        x = speed(pool[rng.integers(len(pool))], rng.uniform(0.75, 1.35))
        out = mix((out, 0, 0), (fade(x, 0.2, 0.6) / 8, rng.uniform(0.2, 1.8), rng.uniform(-8, 0)))
    out = band(out, 140, 3200)
    out = reverb(out[:int(4.0 * SR)], rng, 3.0, 0, 180, 2200, 0.06)
    return level(fade(out[:int(5.5 * SR)], 0.05, 2.5), -13)


# ================================================================ người sống sót

STONE = [f"fantozzis-footsteps-grasssand-stone/Fantozzi-footsteps/flac/Fantozzi-Stone{s}.flac"
         for s in ("L1", "R1", "L2", "R2", "L3", "R3")]


@clip("Survivors/SFX_Footstep_Concrete", 6)
def step(rng, i):
    return level(fade(trim(oga(STONE[i]), -40), 0.002, 0.06), -24)


@clip("Survivors/SFX_Survivor_Land")
def land(rng, i):
    x = trim(wmc("jump-landing-gravity-sound.mp3"), -30)
    return level(fade(x[:int(0.45 * SR)], 0.002, 0.12), -19)


HURT = [(0.41, 0.99), (1.47, 2.36), (2.66, 3.43), (3.81, 4.49), (13.45, 14.58), (24.58, 25.66)]


@clip("Survivors/SFX_Survivor_Hurt", 6)
def hurt(rng, i):
    a, b = HURT[i]
    return level(fade(band(trim(wmc("male-pain-grunts.ogg", a, b), -30), 90), 0.003, 0.12), -16)


@clip("Survivors/SFX_Survivor_Downed", 2)
def downed(rng, i):
    a, b = [(21.04, 23.28), (9.78, 12.0)][i]
    x = wmc("male-pain-grunts.ogg", a, b)
    return level(fade(reverb(band(trim(x, -35), 90), rng, 0.7, -16), 0.003, 0.3), -13)


@clip("Survivors/SFX_Survivor_Death", 2)
def death(rng, i):
    a, b = [(18.54, 19.63), (25.79, 27.30)][i]
    x = speed(trim(wmc("male-pain-grunts.ogg", a, b), -35), 0.92)
    return level(fade(reverb(band(x, 80), rng, 0.8, -15), 0.003, 0.5), -14)


def breath(rng, seconds, inhale):
    """Hơi thở tổng hợp: nhiễu qua hai formant, hít sáng dần, thở ra tối dần."""
    x = noise(rng, seconds)
    n = len(x)
    curve = np.sin(np.pi * np.linspace(0, 1, n) ** (0.75 if inhale else 0.5)) ** 1.3
    low, high = band(x, 500, 1300), band(x, 1700, 4200)
    tilt = np.linspace(0.35, 1, n) if inhale else np.linspace(0.8, 0.2, n)
    return (low + high * tilt) * curve


@clip("Survivors/SFX_Survivor_BreathHurt", 3)
def breath_hurt(rng, i):
    parts, at = [], 0.0
    for k in range(3):
        a, b = rng.uniform(0.30, 0.38), rng.uniform(0.34, 0.45)
        parts += [(breath(rng, a, True), at, -2 - 2 * k), (breath(rng, b, False), at + a + 0.03, -2 * k)]
        at += a + b + 0.10
    return level(fade(mix(*parts), 0.01, 0.1), -24)


@clip("Survivors/SFX_Survivor_Revived")
def revived(rng, i):
    return level(fade(mix((breath(rng, 0.75, True), 0, 0), (breath(rng, 0.9, False), 0.85, -7)), 0.01, 0.2), -17)


@clip("Survivors/SFX_Survivor_Heartbeat", 2)
def heart(rng, i):                                                    # heartbeatInterval = 0.9
    def thump(f, tau):
        x = t(0.22)
        return np.sin(2 * np.pi * (f * x + 1.2 * (1 - np.exp(-x / 0.02)))) * np.exp(-x / tau)
    x = mix((thump(46 + 3 * i, 0.055), 0, 0), (thump(58 + 3 * i, 0.04), 0.24, -5))
    return level(fade(np.tanh(1.6 * x), 0.004, 0.06), -14)


@clip("Survivors/SFX_Survivor_DownedDrone_Loop")
def drone(rng, i):
    x = t(8)
    hum = sum(np.sin(2 * np.pi * f * x + p) * a for f, a, p in
              ((55, 1, 0), (55.25, .8, 1), (82.5, .5, 2), (110.125, .25, 3)))
    ring = 0.05 * np.sin(2 * np.pi * 3100 * x) * (0.6 + 0.4 * np.sin(2 * np.pi * 0.25 * x))
    wind = loop(band(noise(rng, 9.5), 200, 600), 8, 1.2) * 0.6
    return level(hum + ring + wind, -22)


def cloth(rng, seconds, pulls):
    out = np.zeros(int((seconds + 1) * SR))
    for k in range(pulls):
        n = rng.uniform(0.18, 0.42)
        x = band(noise(rng, n), rng.uniform(700, 1500), rng.uniform(4000, 7500))
        x *= np.sin(np.pi * np.linspace(0, 1, len(x)) ** 0.7) ** 2
        x *= 1 + 0.6 * np.sign(np.sin(2 * np.pi * rng.uniform(45, 90) * t(n)[:len(x)])) * rng.uniform(0, 1)
        i = int((k + rng.uniform(0, .5)) / pulls * seconds * SR)
        out[i:i + len(x)] += x * db(rng.uniform(-8, 0))
    return wrap(out, seconds)


@clip("Survivors/SFX_Survivor_Heal_Loop")
def heal(rng, i):
    return level(cloth(rng, 4, 9), -27)


@clip("Survivors/SFX_Survivor_Revive_Loop")
def revive(rng, i):
    return level(band_loop(cloth(rng, 4, 6), 200, 3500), -27)


@clip("Survivors/SFX_Survivor_Healed")
def healed(rng, i):
    return level(fade(trim(wmc("patch-up-gravity-sound.mp3"), -35), 0.003, 0.1), -19)


@clip("Survivors/SFX_Pickup_Medkit")
def medkit(rng, i):
    a, b = trim(wmc("pill-bottle-shake-once-gravity-sound.wav"), -35), trim(wmc("patch-up-gravity-sound.mp3"), -35)
    return level(fade(mix((a / np.abs(a).max(), 0, 0), (b / np.abs(b).max(), 0.10, -7))[:int(0.8 * SR)], 0.002, 0.2), -19)


@clip("Survivors/SFX_Pickup_Ammo")
def ammo(rng, i):
    a = trim(wmc("dropping-item-gravity-sound.wav"), -35)
    b = trim(oga(RELOAD, 0.10, 0.46), -35)
    return level(fade(mix((a / np.abs(a).max(), 0, 0), (b / np.abs(b).max(), 0.09, -3)), 0.002, 0.08), -18)


# ================================================================ thế giới

@clip("World/SFX_Gate_Switch")
def gate_switch(rng, i):
    x = trim(wmc("rusty-metal-door-clasp.ogg", 4.44, 5.55), -30)
    clunk = np.sin(2 * np.pi * 95 * t(0.25)) * decay(0.25, 0.04)
    return level(fade(mix((x / np.abs(x).max(), 0, 0), (clunk, 0.02, -5)), 0.002, 0.15), -15)


@clip("World/SFX_Gate_Start")
def gate_start(rng, i):
    x = wmc("springlocked-cellar-door.ogg", 3.95, 4.75)
    return level(fade(reverb(onset(x, -18, 0.004), rng, 1.2, -13, 120, 4000), 0.002, 0.4), -12)


@clip("World/SFX_Gate_Move_Loop")
def gate_move(rng, i):
    slats = loop(wmc("garage-door-closing.ogg", 2.62, 6.2), 3.0, 0.5)
    motor = sum(np.sin(2 * np.pi * f * t(3)) * a for f, a in ((50, 1), (100, .7), (150, .25), (300, .12)))
    return level(mix((slats / np.abs(slats).max(), 0, 0), (motor / 2, 0, -17)), -15)


@clip("World/SFX_Gate_Stop")
def gate_stop(rng, i):
    x = wmc("garage-door-closing.ogg", 7.5, 8.1)
    return level(fade(reverb(trim(x, -35), rng, 1.6, -11, 100, 3500), 0.001, 0.6), -11)


def radio_noise(rng, seconds):
    x = band(noise(rng, seconds), 500, 2800)
    wobble = 0.7 + 0.3 * np.interp(np.arange(len(x)), np.linspace(0, len(x), int(seconds * 9) + 2),
                                   rng.uniform(-1, 1, int(seconds * 9) + 2))
    return x * wobble


@clip("World/SFX_Radio_Key")
def radio_key(rng, i):
    click = band(noise(rng, 0.012), 1000, 6000) * decay(0.012, 0.002)
    return level(fade(mix((click * 3, 0, 0), (fade(radio_noise(rng, 0.28), 0.01, 0.03), 0.02, -6),
                          (click * 2, 0.31, -3)), 0.0005, 0.02), -19)


@clip("World/SFX_Radio_Call")
def radio_call(rng, i):                                               # RescueCalled: bộ đàm bắt được sóng
    parts = [(fade(radio_noise(rng, 2.6), 0.02, 0.1), 0, -9)]
    for k, f in enumerate((740, 740, 988)):
        tone = np.tanh(2 * np.sin(2 * np.pi * f * t(0.22)))
        parts.append((fade(band(tone, 400, 2600), 0.005, 0.03), 0.55 + 0.34 * k, -7))
    return level(np.tanh(2 * mix(*parts)) * 0.7, -17)


@clip("World/SFX_Radio_Static_Loop")
def radio_static(rng, i):
    return level(loop(radio_noise(rng, 7), 6, 0.6), -30)


@clip("World/SFX_Rescue_Siren_Loop")
def siren(rng, i):
    x = wmc("wws-firetruckfordf600-19588211sirens.ogg", 9.0, 27.0)
    return level(band_loop(loop(x, whole_periods(x, 11, 16), 0.12), 150, 6000), -14)


BUS, DOOR = "wws-citybusmansg220engine.ogg", "wws-citybusmansg220dooropeningclosing.ogg"


@clip("World/SFX_Bus_Idle_Loop")
def bus_idle(rng, i):
    return level(band_loop(loop(steadiest(wmc(BUS), 7.5), 6, 1.2), 30, 6000), -18)


def steadiest(x, seconds):
    """Đoạn có mức ổn định nhất, dùng cho vòng lặp động cơ."""
    hop = SR // 4
    env = np.array([np.sqrt((x[k:k + hop] ** 2).mean()) for k in range(0, len(x) - hop, hop)])
    env = 20 * np.log10(env + 1e-6)
    w = int(seconds * 4)
    score = [env[k:k + w].std() + 0.4 * max(0, np.median(env) - env[k:k + w].mean()) for k in range(len(env) - w)]
    k = int(np.argmin(score))
    return x[k * hop:k * hop + int(seconds * SR) + 1]


@clip("World/SFX_Bus_Arrive")
def bus_arrive(rng, i):
    idle = loop(steadiest(wmc(BUS), 7.5), 6, 1.2)
    x = np.tile(idle, 2)[:int(8 * SR)]
    at = np.cumsum(np.interp(np.linspace(0, 1, len(x)), [0, .55, .8, 1], [1.5, 1.35, 1.0, 1.0]))
    x = np.interp(at, np.arange(len(x)), x, right=0)[:int(6.2 * SR)]
    near = np.linspace(0, 1, len(x)) ** 1.6
    x = band(x, None, 900) * (1 - near) * 0.6 + x * near
    brake = band(noise(rng, 1.1), 2200, 7000) * np.sin(np.pi * np.linspace(0, 1, int(1.1 * SR))) ** 2
    hiss = band(noise(rng, 0.7), 1500, 9000) * decay(0.7, 0.16)
    peak = np.abs(x).max()
    return level(fade(mix((x, 0, 0), (brake * peak / 3, 4.1, -17), (hiss * peak / 3, 5.3, -6)), 0.4, 0.35), -13)


@clip("World/SFX_Bus_Door")
def bus_door(rng, i):
    return level(fade(trim(wmc(DOOR, 0.2, 4.0), -35), 0.005, 0.3), -15)


@clip("World/SFX_Bus_Horn")
def bus_horn(rng, i):
    x = wmc("wws-citybusmansg220horn.ogg", 9.92, 11.9)
    return level(fade(reverb(trim(x, -30), rng, 1.8, -13, 200, 3500), 0.004, 0.6), -11)


@clip("World/SFX_Bus_Depart")
def bus_depart(rng, i):
    idle = loop(steadiest(wmc(BUS), 7.5), 6, 1.2)
    x = np.tile(idle, 3)
    at = np.cumsum(np.interp(np.linspace(0, 1, int(7 * SR)), [0, .12, .45, .5, 1], [1, 1.25, 1.7, 1.35, 1.75]))
    x = np.interp(at, np.arange(len(x)), x, right=0)
    far = np.linspace(0, 1, len(x)) ** 1.3
    x = x * (1 - far) + band(x, None, 700) * far * 0.35
    return level(fade(x, 0.15, 2.5), -14)


# ================================================================ môi trường

def crickets(rng, seconds, stereo=True):
    """Dế đêm tổng hợp: vài con, mỗi con một tần số, nhịp và vị trí."""
    out = np.zeros((int(seconds * SR), 2))
    x = t(seconds)
    for k in range(6):
        f = rng.uniform(3900, 5300)
        cycles = max(1, round(rng.uniform(0.9, 2.1) * seconds))       # số nhịp nguyên: lặp liền mạch
        phase = (x * cycles / seconds + rng.uniform()) % 1
        pulses = np.clip(np.sin(2 * np.pi * phase * rng.integers(9, 15)), 0, 1) ** 1.5
        gate = (phase < rng.uniform(0.3, 0.55)) * np.sin(np.pi * np.clip(phase / 0.5, 0, 1)) ** 0.5
        out += pan(np.sin(2 * np.pi * round(f * seconds) / seconds * x) * pulses * gate * db(rng.uniform(-14, 0)),
                   rng.uniform(-0.9, 0.9))
    return band_loop(out, 2500, 9000)


def bed(rng, seconds, low, high, movement=0.35, channels=2):
    """Nền gió hoặc ầm ì, thở chậm theo số chu kỳ nguyên."""
    x = np.stack([band(noise(rng, seconds + 3), low, high) for _ in range(channels)], 1)
    x = loop(x, seconds, 2.5)
    s = t(seconds)[:, None] / seconds
    move = sum(np.sin(2 * np.pi * (k * s + rng.uniform())) / k for k in (1, 2, 3, 5))
    x = x / x.std() * (1 + movement * move / 2)
    return x if channels == 2 else x[:, 0]


def scatter(rng, seconds, make, count, wet=-6, room=1.8):
    """Rải âm lẻ quanh người nghe; đuôi gập về đầu."""
    out = np.zeros((int((seconds + 6) * SR), 2))
    for k in range(count):
        x = make(rng, k)
        i = int((k + rng.uniform(0.1, 0.9)) / count * seconds * SR)
        out[i:i + len(x)] += pan(x / (np.abs(x).max() + 1e-9), rng.uniform(-0.9, 0.9))
    return wrap(reverb(out, rng, room, wet, 200, 3000), seconds)


def drip(rng, k):
    f = rng.uniform(900, 2100)
    x = t(0.12)
    return np.sin(2 * np.pi * (f * x + f * 1.6 * x ** 2)) * np.exp(-x / 0.018)


def creak(rng, k):
    pick = [(16.84, 18.6), (12.5, 14.98), (20.49, 22.19)][k % 3]
    return fade(speed(wmc("rusty-metal-door-clasp.ogg", *pick), rng.uniform(0.5, 0.75)), 0.08, 0.5)


def mains(seconds, partials=((100, 1), (200, .5), (300, .35), (500, .15), (700, .1))):
    return sum(a * np.sin(2 * np.pi * f * t(seconds) + f) for f, a in partials)


def layer(*parts):
    """Cộng các lớp cùng độ dài: (tín hiệu, dB), mỗi lớp chuẩn hoá theo RMS trước."""
    out = 0
    for x, gain in parts:
        x = np.stack([x, x], 1) if x.ndim == 1 else x
        out = out + x / np.sqrt((x ** 2).mean()) * db(gain)
    return out


def cicadas(seconds):
    x = band(wmc("cicada-20200619.wav", 5, 5 + seconds + 4.5), 2500, 9000)
    x = loop(x, seconds, 4)
    return np.stack([x, np.roll(x, int(seconds * SR * 0.37))], 1)


@clip("Ambience/AMB_Alley_Night_Loop")
def alley(rng, i):
    s = 40
    return level(layer((bed(rng, s, 40, 220), 0), (bed(rng, s, 300, 1400, .6), -11), (crickets(rng, s), -14),
                       (scatter(rng, s, drip, 22, -8, 1.0), -20), (cicadas(s), -26)), -27)


@clip("Ambience/AMB_Market_Night_Loop")
def market(rng, i):
    s = 44
    def tarp(rng, k):                                                 # bạt sạp phập phồng
        x = band(noise(rng, 0.5), 120, 1100)
        return x * np.sin(np.pi * np.linspace(0, 1, len(x))) ** 2 * (1 + np.sin(2 * np.pi * 17 * t(0.5)))
    return level(layer((bed(rng, s, 45, 260), 0), (bed(rng, s, 350, 1800, .7), -10),
                       (scatter(rng, s, tarp, 13, -10, 1.6), -10), (scatter(rng, s, creak, 5, -2, 2.6), -14),
                       (scatter(rng, s, drip, 26, -4, 2.2), -20), (crickets(rng, s), -24)), -27)


@clip("Ambience/AMB_Interior_Dark_Loop")
def interior(rng, i):
    s = 30
    return level(layer((bed(rng, s, 35, 160, .2), 0), (bed(rng, s, 250, 700, .3), -16), (mains(s), -20),
                       (scatter(rng, s, drip, 14, 0, 1.4), -16)), -29)


@clip("Ambience/AMB_Station_Night_Loop")
def station(rng, i):
    s = 48
    return level(layer((bed(rng, s, 35, 200, .5), 0), (bed(rng, s, 400, 2200, .8), -9), (crickets(rng, s), -18),
                       (scatter(rng, s, creak, 4, 0, 3.0), -15), (cicadas(s), -28)), -27)


@clip("Ambience/SFX_Amb_AirCon_Loop")
def aircon(rng, i):
    x = steadiest(wmc("air-conditioner-hum-2-gravity-sound.wav"), 12)
    return level(loop(x, 10, 1.8), -26)


@clip("Ambience/SFX_Amb_NeonBuzz_Loop")
def neon(rng, i):
    flicker = 1 - 0.7 * (np.interp(t(6), np.linspace(0, 6, 90), np.r_[0, rng.uniform(0, 1, 88), 0]) > 0.86)
    x = np.tanh(3 * mains(6)) * flicker + 0.12 * loop(band(noise(rng, 7), 3000, 9000), 6, 0.5) * flicker
    return level(band_loop(x, 90, 8000), -28)


@clip("Ambience/SFX_Amb_ThunderFar", 3)
def thunder(rng, i):
    a = find_thunder(3)[i]
    x = wmc("distant-storm-in-the-city-5.flac", a, a + 9)
    return level(fade(band(x, 25, 900), 0.8, 3.5), -22)


@functools.cache
def find_thunder(count):
    x = band(load(WMC / "distant-storm-in-the-city-5.flac"), 25, 200)
    env = np.sqrt(np.convolve(x ** 2, np.ones(SR) / SR, "same"))
    found = []
    for k in np.argsort(env)[::-1][::2000]:
        s = k / SR
        if 3 < s < len(x) / SR - 8 and all(abs(s - f) > 10 for f in found):
            found.append(s)
        if len(found) == count:
            break
    return sorted(s - 2.5 for s in found)


@clip("Ambience/SFX_Amb_MetalCreak", 3)
def metal_creak(rng, i):
    return level(fade(reverb(trim(creak(rng, i), -35), rng, 2.2, -6, 150, 2500), 0.05, 1.0), -24)


# ================================================================ giao diện (toàn bộ tự tổng hợp)

def wood(f, tau=0.03, seconds=0.16):
    """Tiếng gõ gỗ, gợi mõ tre: hai âm riêng và một cú gõ ngắn."""
    x = t(seconds)
    return (np.sin(2 * np.pi * f * x) + 0.45 * np.sin(2 * np.pi * f * 2.72 * x) * np.exp(-x / 0.008)) * np.exp(-x / tau)


def bell(f, tau=0.25, seconds=0.9):
    x = t(seconds)
    return sum(a * np.sin(2 * np.pi * f * r * x) * np.exp(-x / (tau / r ** .7))
               for r, a in ((1, 1), (2.01, .35), (3.9, .12)))


def ui(name, target, build):
    CLIPS.append(("UI/" + name, lambda rng, i: level(fade(build(rng), 0.001, 0.03), target), 0))


ui("SFX_UI_Hover", -32, lambda r: wood(1150, 0.012, 0.06))
ui("SFX_UI_Click", -23, lambda r: wood(760, 0.025))
ui("SFX_UI_Back", -24, lambda r: wood(520, 0.03))
ui("SFX_UI_Toggle", -25, lambda r: mix((wood(620, .02), 0, 0), (wood(880, .02), .055, -1)))
ui("SFX_UI_Start", -17, lambda r: reverb(mix((wood(392, .05, .3), 0, 0), (wood(587, .06, .3), .11, 0),
                                             (np.sin(2 * np.pi * 62 * t(.7)) * decay(.7, .18), .11, 3)), r, 1.4, -12))
ui("SFX_UI_VolumeTest", -20, lambda r: mix((bell(587, .15, .5), 0, 0), (wood(587), 0, -6)))
ui("SFX_UI_Reject", -23, lambda r: mix((wood(300, .04), 0, 0), (wood(260, .05), .1, 0)))
ui("SFX_UI_Notice", -25, lambda r: mix((bell(880, .12, .4), 0, 0)))
ui("SFX_UI_NoticeDanger", -18, lambda r: mix(*[(np.tanh(2.5 * bell(f, .16, .4)), at, 0)
                                             for f, at in ((622, 0), (440, .14), (622, .32), (440, .46))]))
ui("SFX_UI_Objective", -20, lambda r: reverb(mix((bell(440, .3), 0, 0), (bell(587, .4), .14, 0), (wood(440), 0, -6)),
                                             r, 1.2, -13))
ui("SFX_UI_CountdownTick", -24, lambda r: wood(980, .018, .08))
ui("SFX_Hit_Body", -21, lambda r: mix((band(noise(r, .06), 250, 1500) * decay(.06, .010), 0, 0),
                                      (np.sin(2 * np.pi * 170 * t(.06)) * decay(.06, .015), 0, 0)))
ui("SFX_Hit_Head", -17, lambda r: mix((ping(.22, [(2350, 1), (3710, .6), (5630, .35)], .05), 0, 0),
                                      (band(noise(r, .03), 1500, 8000) * decay(.03, .004), 0, -4)))
ui("SFX_Hit_Kill", -16, lambda r: mix((np.sin(2 * np.pi * (75 * t(.3) + 2.2 * (1 - np.exp(-t(.3) / .03)))) * decay(.3, .07), 0, 0),
                                      (ping(.25, [(1480, 1), (2230, .6)], .06), .035, -9),
                                      (band(noise(r, .08), 400, 3000) * decay(.08, .012), 0, -5)))


def main():
    wanted = sys.argv[1:]
    provenance = json.loads(PROVENANCE.read_text(encoding="utf-8")) if PROVENANCE.exists() else {}
    names = [c[0] for c in CLIPS]
    assert len(set(names)) == len(names), "trùng tên clip"
    for name, build, i in CLIPS:
        if wanted and not any(w in name for w in wanted):
            continue
        used.clear()
        rng = np.random.default_rng(zlib.crc32(name.encode()))
        save(OUT / (name + ".wav"), build(rng, i))
        provenance[name + ".wav"] = sorted(set(used))
        print(name, flush=True)
    PROVENANCE.write_text(json.dumps(provenance, ensure_ascii=False, indent=1, sort_keys=True), encoding="utf-8")


if __name__ == "__main__":
    main()
