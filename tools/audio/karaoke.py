"""Ba bài hát của dàn loa karaoke trong Ngõ Nhỏ (bản 0.7). Giai điệu, hòa âm, lời "la" đều tự soạn; tổng hợp hoàn toàn, không mẫu thu.

    python -I tools/audio/karaoke.py                 vào .tmp/audio-work/karaoke/clips (cùng cây con với Assets/GameZombie/Audio/)

Mỗi tệp dài đúng một lần bật: ampli "bụp", năm nhịp hát, giây cuối loa cháy và tắt hẳn. Cả ba cùng 100 phách mỗi phút và cùng rơi phách đầu ở DROP,
vì đèn trong phòng nháy theo phách (KaraokeView trong game dùng hai số này).
"""
import sys
import zlib
from pathlib import Path

import numpy as np
from scipy import signal

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build import decay, noise, ping, t                                           # noqa: E402
from dsp import PROJECT, SR, band, db, fade, level, mix, reverb, save             # noqa: E402

OUT = PROJECT / ".tmp/audio-work/karaoke/clips"
SECONDS, DROP, BEAT, DYING = 12.0, .36, 60 / 100, 1.25
BAR = 4 * BEAT
# Độ cao tính bằng nửa cung từ nốt chủ; "-" ngân tiếp, None nghỉ. Hợp âm: (nốt trầm, các nốt trên).
AM, DM, G, E7 = (0, (0, 3, 7)), (5, (5, 8, 12)), (-2, (2, 5, 10)), (-5, (-1, 4, 7, 10))
SONGS = [
    # Bolero, La thứ: chậm rãi, luyến nhiều.
    dict(root=220.0, style="bolero", chords=[AM, DM, G, E7, AM],
         tune=[[None, 0, 3, 7, 7, "-", 8, 7], [5, "-", "-", 3, 5, 8, 7, 5], [2, "-", 5, 7, "-", 10, 8, 7], [8, 7, 4, "-", 2, 4, -1, "-"], [0, "-", "-", "-", 3, "-", 0, "-"]]),
    # Cha cha cha, Sol thứ: ngắt, nhún.
    dict(root=196.0, style="cha", chords=[AM, DM, G, E7, AM],
         tune=[[7, 7, None, 10, 7, None, 5, 3], [5, None, 8, 8, None, 7, 5, None], [10, "-", None, 7, 5, None, 2, 5], [4, None, 7, 4, None, 2, -1, None], [0, None, 0, 3, 0, "-", None, None]]),
    # Slow rock, Si giáng thứ: lên cao dần rồi vỡ giọng.
    dict(root=233.08, style="rock", chords=[AM, (-4, (-4, 0, 3)), DM, E7, AM],
         tune=[[0, "-", 2, 3, "-", "-", 7, "-"], [8, "-", 7, 3, "-", "-", None, 3], [5, "-", 8, 12, "-", 10, 8, "-"], [7, "-", 11, "-", 14, "-", 11, 7], [12, "-", "-", "-", "-", "-", 7, "-"]]),
]
VOWELS = {"a": [(780, 6, 1.0), (1230, 8, .55), (2850, 10, .28)], "o": [(480, 6, 1.0), (860, 8, .5), (2750, 10, .16)], "e": [(520, 6, 1.0), (1850, 9, .45), (2600, 10, .3)]}


def peak(x):
    return x / (np.abs(x).max() + 1e-9)


def sing(rng, f, seconds, start, vowel):
    """Giọng mẫu của đầu karaoke: dây thanh là răng cưa có rung và luyến, miệng là ba dải vang. Hơi chênh cho ra người say."""
    x = t(seconds)
    bend = (start / f - 1) * np.exp(-x / .035) if start else -.06 * np.exp(-x / .03)
    vibrato = .012 * np.sin(2 * np.pi * 5.4 * x + rng.uniform(0, 6)) * np.clip((x - .16) / .25, 0, 1)
    pitch = f * (1 + bend + vibrato + rng.uniform(-.006, .009))
    phase = np.cumsum(pitch) / SR
    throat = 2 * (phase % 1) - 1 + .10 * rng.standard_normal(len(x))
    throat = band(throat, 90, 5200)
    mouth = sum(a * signal.lfilter(*signal.iirpeak(formant, q, fs=SR), throat) for formant, q, a in VOWELS[vowel])
    lip = np.minimum(1, x / .035) * (1 - .22 * np.exp(-x / .06))                     # chữ "l" mở đầu mỗi nốt
    return fade((mouth + .12 * throat) * lip, .008, min(.07, seconds * .3))


def keys(f, seconds):
    """Đàn phím điện tử, bè đệm: hai sóng chữ nhật lệch nhau, có rung."""
    x = t(seconds)
    y = sum(signal.square(2 * np.pi * f * d * x, .42) for d in (.996, 1.004)) * (1 + .18 * np.sin(2 * np.pi * 6.2 * x))
    return fade(band(y, 180, 3400), .006, .05)


def pluck(f, seconds=.5):
    """Dây gảy: các bội âm tắt nhanh dần."""
    x = t(seconds)
    return fade(sum(np.sin(2 * np.pi * f * k * x + k) / k * np.exp(-x * (3 + 2.4 * k)) for k in range(1, 9) if f * k < 9000), .001, .05)


def bass(f, seconds):
    x = t(seconds)
    return fade(np.tanh(1.6 * (np.sin(2 * np.pi * f * x) + .4 * np.sin(4 * np.pi * f * x))) * np.exp(-x / .5), .004, .04)


def drums(rng):
    """Trống của máy đệm nhịp: (tên, tín hiệu)."""
    kick = np.sin(2 * np.pi * (50 * t(.24) + 2.6 * (1 - np.exp(-t(.24) / .018)))) * decay(.24, .075)
    snare = band(noise(rng, .2), 700, 6500) * decay(.2, .045) + .5 * np.sin(2 * np.pi * 190 * t(.2)) * decay(.2, .03)
    return dict(kick=peak(kick), snare=peak(snare), rim=peak(ping(.08, [(1720, 1), (2480, .6)], .012)), shaker=peak(band(noise(rng, .07), 4200) * decay(.07, .018)),
                bell=peak(np.tanh(2 * ping(.16, [(562, 1), (845, .8)], .035))), conga=peak(np.sin(2 * np.pi * (215 * t(.2) + .5 * (1 - np.exp(-t(.2) / .012)))) * decay(.2, .05)))


# (trống, phách tính bằng móc đơn, dB) trong một nhịp
BEATS = {
    "bolero": [("kick", 0, 0), ("rim", 2, -7), ("conga", 3, -6), ("kick", 4, -2), ("conga", 6, -4), ("conga", 7, -7)] + [("shaker", k, -15) for k in range(8)],
    "cha": [("kick", 0, 0), ("bell", 0, -10), ("bell", 2, -10), ("bell", 4, -10), ("bell", 6, -10), ("snare", 2, -8), ("snare", 6, -6), ("kick", 4, -1), ("conga", 6, -5), ("conga", 7, -4)]
           + [("shaker", k, -14) for k in range(8)],
    "rock": [("kick", 0, 0), ("snare", 4, -4), ("kick", 3, -5)] + [("shaker", k * 2 / 3, -15) for k in range(12)],
}


def perform(rng, song):
    kit, root, half = drums(rng), song["root"], BEAT / 2
    band_, voice, last = [(np.zeros(int((5 * BAR + 1) * SR)), 0, 0)], [(np.zeros(int((5 * BAR + 1) * SR)), 0, 0)], None
    for b, line in enumerate(song["tune"]):
        at = b * BAR
        low, chord = song["chords"][b]
        for name, k, gain in BEATS[song["style"]]:
            band_.append((kit[name], at + k * half, gain))
        for k in ([0, 3, 4, 6] if song["style"] == "bolero" else [0, 2, 4, 6] if song["style"] == "rock" else [0, 3, 4, 7]):
            band_.append((bass(root / 2 * 2 ** ((low + (7 if k in (3, 6) else 0)) / 12), half * 1.6), at + k * half, -5))
        if song["style"] == "rock":
            for k in range(12):
                band_.append((pluck(root * 2 ** (chord[[0, 1, 2, 1][k % 4] % len(chord)] / 12) * 2), at + k * BAR / 12, -12))
        else:
            for k in (2, 5) if song["style"] == "bolero" else (1, 3, 5):
                for c in chord:
                    band_.append((keys(root * 2 ** (c / 12), half * (1.5 if song["style"] == "bolero" else .5)), at + k * half, -21))
        k = 0
        while k < 8:
            if not isinstance(line[k], int):
                k += 1
                continue
            hold = 1
            while k + hold < 8 and line[k + hold] == "-":
                hold += 1
            f = root * 2 * 2 ** (line[k] / 12)
            voice.append((sing(rng, f, hold * half * .94, last, "aoe"[(b + k) % 3]), at + k * half, 0))
            last = f
            k += hold
    return mix(*band_), mix(*voice)


def echo(x, seconds=.31, back=.42, times=5):
    """Tiếng nhại của ampli karaoke, vặn quá tay."""
    parts = [(x, 0, 0)]
    for k in range(1, times + 1):
        parts.append((band(x, 250, 3200), k * seconds, 20 * np.log10(back) * k + 1))
    return mix(*parts)


def cabinet(x, rng):
    """Loa thùng treo tường, vặn hết cỡ: méo, ù ở thân gỗ, màng rè theo cú trống."""
    x = band(x, 95, 7200)
    x = np.tanh(1.5 * x / np.sqrt((x ** 2).mean()) * .6)
    push = np.maximum(0, band(x, None, 180)) ** 1.4
    torn = band(noise(rng, len(x) / SR + .01)[:len(x)] * push, 260, 2300) * 2.2
    box = sum(a * signal.lfilter(*signal.iirpeak(f, q, fs=SR), x) for f, q, a in ((148, 1.8, .3), (2500, 1.4, .5)))
    return x + torn + box


def play(rng, song):
    """Một lần bật loa, từ cú gạt công tắc đến khi cháy."""
    music, voice = perform(rng, song)
    voice = echo(peak(voice))
    both = mix((peak(music), 0, -2.5), (peak(voice), 0, 0))
    n, m = int((SECONDS - DROP) * SR), int(DYING * SR)
    # Tụt điện: chậm dần, gầm lên một lần rồi đứng.
    rate = np.ones(n)
    rate[-m:] = np.linspace(1, 0, m) ** .6 * (1 + .05 * np.sin(2 * np.pi * 9 * t(DYING)))
    at = np.cumsum(rate) - 1
    x = np.interp(at, np.arange(len(both)), both)
    x = cabinet(x, rng)
    burn = np.zeros(n)
    burn[-m:] = np.linspace(0, 1, m) ** 1.5
    x = peak(x) * (1 - .55 * burn) + peak(band(np.sign(np.sin(2 * np.pi * 100 * np.arange(n) / SR)) * noise(rng, n / SR + .01)[:n], 300, 4200)) * burn * .5
    whole = t(SECONDS)
    hum = sum(np.sin(2 * np.pi * 100 * h * whole) / h for h in (1, 2, 3, 5)) * np.minimum(1, whole / .12) * .045
    bump = np.sin(2 * np.pi * (58 * t(.35) + 1.4 * (1 - np.exp(-t(.35) / .03)))) * decay(.35, .07)
    pop = band(noise(rng, .09), 200, 5000) * decay(.09, .012)
    howl = np.sin(2 * np.pi * np.cumsum(1180 + 60 * np.sin(2 * np.pi * 3 * t(.3))) / SR) * np.sin(np.pi * np.linspace(0, 1, int(.3 * SR))) ** 2      # micro hú một tiếng ngắn
    out = mix((x, DROP, 0), (hum, 0, 0), (bump, .03, -3), (peak(pop), .03, -12), (howl, .1, -17), (peak(pop), SECONDS - .03, -2), (bump, SECONDS - .03, -3), (np.zeros(int(.6 * SR)), SECONDS, 0))
    out = reverb(out, rng, .5, -15, 220, 4200, .014)[:int((SECONDS + .6) * SR)]
    return fade(level(band(out, 40), -13, -2.5), .0005, .35)


def main():
    for i, song in enumerate(SONGS):
        name = f"World/SFX_Karaoke_Song_{i + 1:02d}"
        save(OUT / (name + ".wav"), play(np.random.default_rng(zlib.crc32(name.encode())), song))
        print(name, flush=True)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
