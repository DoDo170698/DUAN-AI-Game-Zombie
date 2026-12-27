"""Soạn và tổng hợp nhạc thích ứng cho M1: bản gốc, không mẫu thu, không giai điệu có sẵn.

    python -I tools/audio/music.py

Các stem cùng 96 BPM, 16 nhịp 4/4 = 40 s đúng, cùng điểm đầu: phát đồng bộ rồi chỉ đổi âm lượng.
Thang âm: Rê ngũ cung Rê–Fa–Sol–La–Đô. Trống trầm gợi trống cái, gõ gợi phách tre, tiếng luyến gợi đàn dây một dây.
"""
import sys
from pathlib import Path

import numpy as np
from scipy import signal

sys.path.insert(0, str(Path(__file__).resolve().parent))
from dsp import PROJECT, SR, band, db, fade, level, mix, pan, reverb, save, wrap  # noqa: E402

OUT = PROJECT / ".tmp/asset-staging/processed/audio/Music"
BEAT = 60 / 96
BAR = 4 * BEAT
LENGTH = 16 * BAR
D2, F2, G2, A2, C3 = 73.42, 87.31, 98.00, 110.00, 130.81


def t(seconds):
    return np.arange(int(seconds * SR)) / SR


class Track:
    """Khung stereo dài hơn vòng lặp 8 s; đuôi được gập về đầu khi xuất."""

    def __init__(self, seconds=LENGTH):
        self.seconds = seconds
        self.x = np.zeros((int((seconds + 8) * SR), 2))

    def add(self, x, at, gain=0.0, where=0.0):
        i = int(round((at % self.seconds) * SR))
        self.x[i:i + len(x)] += pan(x, where) * db(gain)

    def bars(self, x, bar, beat=0.0, gain=0.0, where=0.0):
        self.add(x, bar * BAR + beat * BEAT, gain, where)


def drum(rng, f=52, tau=0.28, hit=1.0):
    x = t(1.1)
    body = np.sin(2 * np.pi * (f * x + 1.6 * f / 50 * (1 - np.exp(-x / 0.035)))) * np.exp(-x / tau)
    skin = band(rng.standard_normal(len(x)), 180, 1400) * np.exp(-x / 0.022) * 0.5 * hit
    return fade(np.tanh(1.5 * (body + skin)), 0.001, 0.1)


def tom(rng, f):
    x = t(0.45)
    return fade(np.sin(2 * np.pi * (f * x + 1.1 * (1 - np.exp(-x / 0.02)))) * np.exp(-x / 0.10)
                + band(rng.standard_normal(len(x)), 400, 3000) * np.exp(-x / 0.01) * 0.35, 0.001, 0.05)


def clap_stick(rng, f=1250):
    x = t(0.12)
    return fade((np.sin(2 * np.pi * f * x) + .5 * np.sin(2 * np.pi * f * 2.6 * x)) * np.exp(-x / 0.014)
                + band(rng.standard_normal(len(x)), 2000, 8000) * np.exp(-x / 0.004) * .4, 0.0005, 0.02)


def saws(f, seconds, detune=(-7, 0, 6)):
    x = t(seconds)
    return sum(signal.sawtooth(2 * np.pi * f * 2 ** (c / 1200) * x + k) for k, c in enumerate(detune)) / len(detune)


def low_string(f, seconds, accent=1.0):
    """Dây trầm ngắt: cắt tần cao đóng nhanh theo hai lớp."""
    x = saws(f, seconds)
    dark, bright = band(x, 40, 420), band(x, 40, 1700)
    e = np.exp(-t(seconds) / 0.09)
    return fade(dark * np.exp(-t(seconds) / 0.22) + bright * e * 0.7 * accent, 0.006, 0.04)


def swell(f, seconds, high, detune=(-9, -4, 0, 5, 11)):
    x = band(saws(f, seconds, detune), 50, high)
    return x * np.sin(np.pi * np.linspace(0, 1, len(x)) ** 1.4) ** 1.5


def zither(start, end, seconds, glide=0.35, vibrato=0.35):
    """Dây gảy luyến từ cao độ này sang cao độ kia, rung chậm dần."""
    x = t(seconds)
    semis = 12 * np.log2(end / start) / (1 + np.exp(-(x - glide) / 0.05))
    semis += vibrato * np.sin(2 * np.pi * 5.1 * x) * np.clip((x - glide) / 0.6, 0, 1)
    phase = 2 * np.pi * np.cumsum(start * 2 ** (semis / 12)) / SR
    return fade(sum(a * np.sin(n * phase) * np.exp(-x * n ** .8 / (seconds * .33))
                    for n, a in ((1, 1), (2, .5), (3, .28), (4, .12), (5, .07))), 0.002, 0.2)


def finish(track, rng, target, wet=-13, room=2.4, seconds=None):
    x = reverb(track.x, rng, room, wet, 180, 3800, 0.03)
    return level(wrap(x, seconds or track.seconds), target)


def drone(track, rng, roots, gain, high=320):
    for k, f in enumerate(roots):
        bars = 16 // len(roots)
        x = swell(f, bars * BAR + 3, high)
        track.bars(x, k * bars, 0, gain, -0.3)
        track.bars(swell(f * 1.5, bars * BAR + 3, high * 1.3), k * bars, 0, gain - 8, 0.3)


def explore(rng):
    """Bình thường: thưa, nhiều khoảng trống để nghe được zombie."""
    m = Track()
    drone(m, rng, (D2, D2, F2, C3 / 2), -8)
    for bar, beat, a, b in ((1, 2, C3 * 2, D2 * 4), (4, 0, A2 * 2, G2 * 2), (6, 2.5, F2 * 4, D2 * 4),
                            (9, 1, G2 * 2, A2 * 2), (12, 2, D2 * 4, C3 * 2), (14, 0, F2 * 2, D2 * 2)):
        m.bars(zither(a, b, 3.6), bar, beat, -16, rng.uniform(-.5, .5))
    for bar in (0, 5, 8, 13):
        m.bars(drum(rng, 44, .4, .3), bar, 0, -13)
    return finish(m, rng, -24, -9, 3.0)


def tension(rng):
    """Tăng dần theo teamIntensity: nhịp gõ đều và nhịp tim trống."""
    m = Track()
    for bar in range(16):
        for beat in (0, 0.5):
            m.bars(drum(rng, 48, .16, .25), bar, beat, -7 - 5 * (beat > 0))
        for k in range(8):
            if rng.random() < 0.62:
                m.bars(clap_stick(rng, 1150 + 90 * (k % 3)), bar, k / 2, rng.uniform(-22, -16), rng.uniform(-.7, .7))
        if bar % 4 == 3:
            m.bars(swell(A2 * 2 * 2 ** (1 / 12), BAR, 1500), bar, 0, -19, .4)
            m.bars(swell(A2 * 2, BAR, 1500), bar, 0, -19, -.4)
    return finish(m, rng, -23)


HORDE = (1, 0, .5, .8, 0, .7, .4, 0, 1, 0, .6, 0, .8, .5, .7, .9)


def horde_drums(rng):
    m = Track()
    for bar in range(16):
        for k, hit in enumerate(HORDE):
            if hit and not (bar % 8 == 7 and k > 11):
                m.bars(drum(rng, 50 if hit > .7 else 62, .2, hit), bar, k / 4, -4 + 9 * (hit - 1))
            if k % 2 == 0 or hit > .6:
                m.bars(clap_stick(rng, 1400), bar, k / 4, -20 + 5 * hit, .35 * (-1) ** k)
        for k in range(3):
            m.bars(tom(rng, (150, 125, 105)[k]), bar, 3 + k / 3, -8, (-.5, 0, .5)[k])
        if bar % 8 == 7:
            for k in range(8):
                m.bars(tom(rng, 175 - 9 * k), bar, 3 + k / 8, -9 + k * .7, -.6 + .17 * k)
    return finish(m, rng, -17, -17, 1.4)


OSTINATO = (D2, D2, F2, D2, G2, D2, F2, C3 / 2)


def horde_strings(rng):
    m = Track()
    for bar in range(16):
        up = (1, 1, F2 / D2, G2 / D2)[bar // 4]
        for k in range(16):
            f = OSTINATO[k // 2 % 8] * up
            m.bars(low_string(f, .26, 1.0 if k % 4 == 0 else .55), bar, k / 4, -7 if k % 4 == 0 else -11, -.2)
        if bar % 2:
            m.bars(swell(D2 * 4 * up, BAR, 2200), bar, 0, -17, .5)
            m.bars(swell(D2 * 4 * up * 2 ** (1 / 12), BAR, 2200), bar, 0, -19, -.5)
    return finish(m, rng, -20, -15, 1.8)


def holdout(rng):
    """Chỉ thêm khi cố thủ: dây cao và tiếng luyến khẩn, chồng lên hai lớp bầy."""
    m = Track()
    for bar in range(0, 16, 2):
        root = (D2, D2, F2, G2, D2, A2, F2, C3)[bar // 2] * 4
        for r, where in ((1, -.5), (1.5, 0), (2, .5)):
            m.bars(swell(root * r, 2 * BAR + .5, 3200), bar, 0, -14, where)
        m.bars(zither(root * 1.5, root * 2, 1.7, .18, .5), bar, 1.5, -12, .2)
        m.bars(zither(root * 2, root * 1.5, 1.7, .18, .5), bar, 5.5, -13, -.2)
    return finish(m, rng, -21, -11, 2.2)


def menu(rng):
    m = Track()
    drone(m, rng, (D2, F2, G2, D2), -9, 420)
    notes = ((0, 2, A2 * 2, D2 * 4, 4), (2, 1, F2 * 4, D2 * 4, 3.5), (4, 0, C3 * 2, A2 * 2, 4.5),
             (6, 2, G2 * 2, F2 * 2, 4), (8, 1, A2 * 2, C3 * 2, 4), (10, 0, G2 * 4, F2 * 4, 3.5),
             (11, 2, D2 * 4, C3 * 2, 4), (13, 1, F2 * 2, G2 * 2, 3.5), (14, 2, F2 * 2, D2 * 2, 5))
    for bar, beat, a, b, n in notes:
        m.bars(zither(a, b, n, .4, .3), bar, beat, -10, rng.uniform(-.3, .3))
    for bar in range(0, 16, 4):
        m.bars(drum(rng, 42, .5, .2), bar, 0, -10)
        m.bars(clap_stick(rng, 900), bar + 2, 2, -20, .4)
    return finish(m, rng, -22, -8, 3.4)


def stinger(rng, seconds, build, target):
    m = Track(seconds)
    build(m)
    x = reverb(m.x, rng, 2.6, -11, 150, 4000)[:int(seconds * SR)]
    return level(fade(x, 0.003, min(1.5, seconds / 2)), target)


def sting_horde(rng):
    def f(m):
        for k in range(10):                                           # trống dồn, dứt đúng lúc bầy ra (3 s)
            m.add(drum(rng, 46 + k, .18, .5 + k / 20), 3 - 3 * (1 - k / 10) ** 1.5, -12 + k, 0)
        m.add(drum(rng, 40, .6, 1), 3.0, 2)
        for semi in (0, 1, 6):
            m.add(swell(D2 * 2 * 2 ** (semi / 12), 3.4, 1800), 0, -13, semi / 6 - .5)
    return stinger(rng, 5, f, -13)


def sting_rescue(rng):
    def f(m):
        m.add(drum(rng, 44, .5, .8), 0, 0)
        for k, n in enumerate((D2 * 2, A2 * 2, D2 * 4, F2 * 4)):
            m.add(zither(n * 2 ** (-2 / 12), n, 2.8, .1, .3), .18 * k, -7, -.4 + .25 * k)
            m.add(swell(n, 4, 2200), 0, -15, .4 - .25 * k)
    return stinger(rng, 5, f, -15)


def victory(rng):
    def f(m):
        for k, n in enumerate((D2 * 2, F2 * 2, G2 * 2, A2 * 2, C3 * 2, D2 * 4)):
            m.add(zither(n * 2 ** (-2 / 12), n, 3.4, .08, .3), k * BEAT, -7, -.4 + .16 * k)
        for at, chord in ((0, (D2, A2, D2 * 2)), (4 * BEAT, (F2, C3, F2 * 2)), (8 * BEAT, (D2, A2, D2 * 4))):
            for r, n in enumerate(chord):
                m.add(swell(n * 2, 6 * BEAT, 1600), at, -11, .4 * (r - 1))
            m.add(drum(rng, 45, .5, .6), at, -3)
    return stinger(rng, 11, f, -16)


def defeat(rng):
    def f(m):
        for k, (a, b) in enumerate(((A2 * 2, G2 * 2), (F2 * 2, D2 * 2), (C3, A2))):
            m.add(zither(a, b, 4.5, .7, .4), k * 2.2, -7, (-.3, .3, 0)[k])
        for semi in (0, 1):
            m.add(swell(D2 * 2 ** (semi / 12), 9, 500), 0, -7 - 4 * semi, .5 * semi)
        for at in (0, 2.2, 4.4, 7.5):
            m.add(drum(rng, 40, .6, .3), at, -4)
    return stinger(rng, 11, f, -17)


PIECES = {"MUS_Explore_Loop": explore, "MUS_Tension_Loop": tension, "MUS_HordeDrums_Loop": horde_drums,
          "MUS_HordeStrings_Loop": horde_strings, "MUS_Holdout_Loop": holdout, "MUS_Menu_Loop": menu,
          "MUS_Stinger_Horde": sting_horde, "MUS_Stinger_Rescue": sting_rescue,
          "MUS_Victory": victory, "MUS_Defeat": defeat}

if __name__ == "__main__":
    for index, (name, piece) in enumerate(PIECES.items()):
        x = piece(np.random.default_rng(1000 + index))
        assert not name.endswith("_Loop") or len(x) == round(LENGTH * SR)
        save(OUT / (name + ".wav"), x)
        print(name, round(len(x) / SR, 2), "s", flush=True)
