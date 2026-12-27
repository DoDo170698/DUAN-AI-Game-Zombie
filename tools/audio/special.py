"""Bộ tiếng M3 lát 1: zombie đặc biệt, còi, thẻ. Tổng hợp hoàn toàn, không mẫu thu; nhạc tự soạn. Cùng seed cho ra cùng tệp.

    python -I tools/audio/special.py [chuỗi]   dựng tất cả, hoặc các clip có tên chứa chuỗi này
    python -I tools/audio/special.py --report  mức tại tai theo khoảng cách và độ khác nhau giữa các tiếng
    python -I tools/audio/special.py --preview bản nghe thử: từng tiếng ở xa và ở gần, trên nền ngõ và bầy zombie

Ghi .tmp/audio/special/clips/ (cùng cây con với Assets/GameZombie/Audio/). TABLE là đề xuất cho AudioBuilder.
"""
import sys
import zlib
from pathlib import Path

import numpy as np
from scipy import signal
from scipy.io import wavfile

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build import bell, breath, decay, noise, ping, t, wood  # noqa: E402
from dsp import PROJECT, SR, band, band_loop, db, fade, level, mix, reverb, save, wrap  # noqa: E402

ROOT = PROJECT / ".tmp/audio/special"
OUT = ROOT / "clips"
CLIPS = []
COMPARE = ["Zombies/SFX_Zombie_Idle_01", "Zombies/SFX_Zombie_Alert_01", "Zombies/SFX_Zombie_CrowdNear_Loop", "Zombies/SFX_Zombie_Footstep_01",
           "Impacts/SFX_Impact_Metal_01", "Impacts/SFX_Impact_Head_01", "World/SFX_Rescue_Siren_Loop", "World/SFX_Lid_Ring", "Ambience/SFX_Amb_NeonBuzz_Loop"]
# clip -> (nhóm AudioBus, minDistance, maxDistance, âm lượng, ưu tiên, khoảng cách phải nghe ra; None = 2D)
TABLE = {
    "Specials/SFX_Helmet_Breath_Loop": ("Zombies", 12, 70, 1.0, 45, 40),
    "Specials/SFX_Helmet_Hit": ("Impacts", 6, 60, 1.0, 60, 30),
    "Specials/SFX_Helmet_Drop": ("World", 5, 45, 0.9, 70, 20),
    "Specials/SFX_KeoKeo_Music_Loop": ("Zombies", 14, 95, 0.8, 30, 50),
    "Specials/SFX_KeoKeo_Screech": ("Zombies", 10, 80, 0.9, 8, 40),
    "Specials/SFX_KeoKeo_SpeakerDie": ("Zombies", 8, 50, 0.8, 60, 25),
    "Specials/SFX_Mannequin_Step": ("Zombies", 10, 65, 1.0, 45, 40),
    "Specials/SFX_Mannequin_Crack": ("Impacts", 6, 60, 1.0, 40, 30),
    "Specials/SFX_Mannequin_Windup": ("Zombies", 8, 50, 1.0, 5, 20),
    "Survivors/SFX_Whistle": ("Voices", 6, 60, 0.8, 25, 28),
    "World/SFX_Card_Locker": ("World", 3, 20, 0.8, 60, 8),
    "Specials/SFX_Cable_Hum_Loop": ("Zombies", 9, 55, 0.8, 48, 28),
    "Specials/SFX_Cable_Charge": ("Zombies", 14, 75, 1.0, 4, 25),
    "Specials/SFX_Cable_Fizzle": ("Zombies", 8, 45, 0.8, 50, 12),
    "Specials/SFX_Cable_Shock": ("Zombies", 12, 80, 1.0, 12, 30),
    "Specials/SFX_Cable_Jump": ("Zombies", 8, 60, 0.9, 25, 20),
    "Specials/SFX_Cable_Dying": ("Zombies", 12, 60, 1.0, 5, 15),
    "Specials/SFX_Cable_Burst": ("Zombies", 14, 90, 1.0, 10, 30),
    "Specials/SFX_Porter_Step": ("Zombies", 9, 50, 1.0, 46, 25),
    "Specials/SFX_Porter_Windup": ("Zombies", 10, 50, 1.0, 5, 12),
    "Specials/SFX_Porter_Sweep": ("Zombies", 10, 50, 1.0, 15, 12),
    "Specials/SFX_Basket_Hit": ("Impacts", 6, 60, 1.0, 60, 25),
    "Specials/SFX_Basket_Break": ("Impacts", 8, 65, 1.0, 35, 30),
    "Specials/SFX_Porter_Hit": ("Impacts", 6, 45, 1.0, 30, 15),
    "Specials/SFX_Cable_Shocked": ("Voices", 0, 0, 0.8, 15, None),
    "World/SFX_Alarm_Gong": ("World", 22, 220, 1.0, 6, 60),
    "World/SFX_Lure_Music": ("World", 12, 90, 0.8, 14, 35),
    "UI/SFX_UI_CardDeal": ("UI", 0, 0, 1.0, 20, None),
    "UI/SFX_UI_CardPick": ("UI", 0, 0, 1.0, 20, None),
    "UI/SFX_UI_CardTeam": ("UI", 0, 0, 1.0, 20, None),
}


def clip(name, count=1):
    def register(f):
        for i in range(count):
            CLIPS.append((name + (f"_{i + 1:02d}" if count > 1 else ""), f, i))
        return f
    return register


def resonate(x, peaks):
    """Khoang rỗng: cộng các dải hẹp (tần số, Q, độ lớn)."""
    return sum(a * signal.lfilter(*signal.iirpeak(f, q, fs=SR), x) for f, q, a in peaks)


def wander(rng, seconds, rate, low, high):
    """Đường ngẫu nhiên mượt."""
    n = int(seconds * SR)
    return np.interp(np.arange(n), np.linspace(0, n, int(seconds * rate) + 2), rng.uniform(low, high, int(seconds * rate) + 2))


def done(x, attack, release, target, ceiling=-1.0):
    """Chuẩn mức rồi mới vuốt hai đầu: `level` trừ trung bình, vuốt trước nó thì đầu và cuối clip còn một bậc nghe thành tiếng tạch."""
    return fade(level(band(x, 28), target, ceiling), attack, release)


# ================================================================ Nón Bảo Hiểm

SHELL = [(330, 9, 1.0), (760, 12, 0.8), (1240, 14, 0.45)]


@clip("Specials/SFX_Helmet_Breath_Loop")
def helmet_breath(rng, i):
    """Hai hơi thở chậm qua khoang mũ: đục, có nhịp, không có tiếng gầm; khàn trong cổ ở hơi ra."""
    parts = [(np.zeros(5 * SR), 0, 0)]
    for start, pull, push in ((0.15, 0.85, 1.15), (2.70, 0.75, 1.20)):
        inhale = breath(rng, pull, True)
        out = breath(rng, push, False)
        x = t(push)
        pitch = 74 + 6 * np.sin(2 * np.pi * 1.7 * x) + wander(rng, push, 12, -4, 4)
        rattle = np.maximum(0, np.sin(2 * np.pi * np.cumsum(pitch) / SR)) ** 6 * np.sin(np.pi * x / push) ** 1.2
        parts += [(inhale / np.abs(inhale).max(), start, -3), (out / np.abs(out).max(), start + pull + 0.12, 0),
                  (rattle * (1 + 0.5 * noise(rng, push)), start + pull + 0.12, -3)]
    dry = mix(*parts)[:5 * SR]
    # Vách mũ cách miệng vài cm: hai tiếng dội rất ngắn, rồi khoang nhựa.
    for ms, gain in ((0.9, 0.7), (1.7, 0.5)):
        dry = dry + gain * np.concatenate([np.zeros(int(ms * SR / 1000)), dry])[:len(dry)]
    wet = resonate(dry, SHELL) + 0.12 * dry
    return level(band_loop(wet, 130, 2600), -15, -3)


@clip("Specials/SFX_Helmet_Hit", 3)
def helmet_hit(rng, i):
    """"Cốp": vỏ nhựa dày rỗng. Trầm và cụt, để không lẫn với tiếng "keng" kim loại hay tiếng thịt."""
    f = [1.0, 0.92, 1.09][i]
    body = ping(0.30, [(395 * f, 1), (810 * f, .75), (1390 * f, .4), (2150 * f, .15)], 0.045)
    tap = band(noise(rng, 0.04), 1500, 7000) * decay(0.04, 0.0025)
    thump = np.sin(2 * np.pi * (150 * t(.12) + 1.5 * (1 - np.exp(-t(.12) / .01)))) * decay(.12, .025)
    x = mix((body, 0.0005, 0), (tap, 0, -3), (thump, 0, -3))
    return level(fade(reverb(np.tanh(1.5 * x), rng, 0.25, -14, 250, 2500, 0.003), 0.0005, 0.1), -13)


@clip("Specials/SFX_Helmet_Drop")
def helmet_drop(rng, i):
    """Rơi, nảy bốn lần, rồi lăn lắc trên bê tông tới khi đứng yên."""
    parts, at, gain, gap = [], 0.0, 0.0, 0.34
    for k in range(5):
        f = rng.uniform(0.9, 1.12)
        knock = ping(0.22, [(360 * f, 1), (770 * f, .7), (1320 * f, .4)], 0.035) + 0
        grit = band(noise(rng, 0.05), 900, 6000) * decay(0.05, 0.005)
        parts += [(knock, at, gain), (grit, at, gain - 5)]
        at, gain, gap = at + gap, gain - 4, gap * 0.62
    seconds = 1.7
    x = t(seconds)
    turn = 2 * np.pi * np.cumsum(np.linspace(3.2, 8.5, len(x))) / SR        # lắc nhanh dần khi nằm xuống
    roll = band(noise(rng, seconds), 250, 2400) * (0.15 + np.maximum(0, np.sin(turn)) ** 3) * np.linspace(1, 0, len(x)) ** 1.3
    parts.append((resonate(roll, SHELL) + 0.2 * roll, 0.75, -4))
    return level(fade(reverb(mix(*parts), rng, 0.5, -17, 200, 3500), 0.0005, 0.3), -16)


# ================================================================ Kẹo Kéo

BPM, BARS = 120, 12
BEAT = 60 / BPM
SONG = BARS * 4 * BEAT
# Giai điệu tự soạn, Sol trưởng ngũ cung (0 = Sol4); mỗi ô là một móc đơn, None nghỉ, "-" ngân.
TUNE = [
    [4, None, 7, 4, 2, 0, None, 2], [4, "-", 2, None, -3, 0, 2, None], [0, None, 4, 7, 9, 7, 4, None], [2, "-", "-", None, 2, 4, 2, None],
    [4, None, 7, 4, 2, 0, None, 2], [4, "-", 7, None, 9, 12, 9, None], [7, None, 4, 2, 4, None, 0, -3], [0, "-", "-", None, 0, None, 0, None],
    [12, "-", 9, None, 7, 9, None, 4], [9, "-", 7, None, 4, 7, None, 2], [4, 2, None, 0, 2, 4, None, 7], [2, "-", 4, 2, -1, None, 2, None],
]
CHORDS = [(-12, 4, 7), (-15, 4, 7), (-12, 4, 7), (-17, 2, 6), (-12, 4, 7), (-19, 5, 9), (-17, 2, 6), (-12, 4, 7), (-19, 5, 9), (-15, 4, 7), (-10, 5, 9), (-17, 2, 6)]


def note(semitone):
    return 392.0 * 2 ** (semitone / 12)


def organ(f, seconds):
    """Đàn điện tử rẻ tiền: sóng chữ nhật hẹp, rung nhẹ."""
    x = t(seconds)
    phase = 2 * np.pi * f * x + 0.10 * np.sin(2 * np.pi * 6 * x)
    tone = sum(np.sin(k * phase) / k * (1 if k % 2 else 0.5) for k in range(1, 8) if k * f < 9000)
    return fade(tone, 0.006, 0.04)


def carousel(rng):
    n = int(SONG * SR)
    parts = [(np.zeros(n), 0, 0)]
    for b in range(BARS):
        at = b * 4 * BEAT
        bass, *chord = CHORDS[b]
        for beat in range(4):
            root = note(bass + (0 if beat % 2 == 0 else 7) - (12 if bass > -13 else 0))
            parts.append((np.tanh(2 * organ(root, 0.30)), at + beat * BEAT, -5))
            for c in chord:                                                   # hợp âm rơi vào phách yếu
                parts.append((organ(note(c - 12), 0.14), at + (beat + .5) * BEAT, -14))
            kick = np.sin(2 * np.pi * (58 * t(.16) + 2.5 * (1 - np.exp(-t(.16) / .02)))) * decay(.16, .05)
            parts.append((kick, at + beat * BEAT, 0))
            if beat % 2:
                parts.append((band(noise(rng, .12), 900, 6000) * decay(.12, .03), at + beat * BEAT, -7))
            for half in (0, .5):
                parts.append((band(noise(rng, .04), 3000) * decay(.04, .008), at + (beat + half) * BEAT, -14))
        for step in (0, 3, 6):                                                # chuông bò theo nhịp 3-3-2
            parts.append((np.tanh(2 * ping(.12, [(560, 1), (845, .8)], .03)), at + step * BEAT / 2, -13))
        k = 0
        while k < 8:
            if isinstance(TUNE[b][k], int):
                hold = 1
                while k + hold < 8 and TUNE[b][k + hold] == "-":
                    hold += 1
                parts.append((organ(note(TUNE[b][k]), hold * BEAT / 2 * 0.92), at + k * BEAT / 2, -2))
                k += hold
            else:
                k += 1
    return wrap(mix(*parts), SONG)


def old_speaker(x, rng):
    """Băng nhão, màng loa rách, loa nhựa; giữ vòng lặp vì mọi biến điệu có chu kỳ là ước của độ dài."""
    n = len(x)
    k = np.arange(n)
    seconds = n / SR
    cycle = lambda times, phase=0.0: np.sin(2 * np.pi * times * k / n + phase)
    drift = 0.0032 * SR * cycle(round(0.7 * seconds)) / 2 + 0.00025 * SR * cycle(round(5 * seconds), 1.0)
    at = (k + drift) % n
    x = np.interp(at, np.arange(n + 1), np.append(x, x[0]))
    x = np.tanh(2.6 * band_loop(x, 330, 3600) / np.sqrt((x ** 2).mean()) * 0.6)
    envelope = band_loop(np.abs(x), None, 25, 1)
    tear = band(np.tile(noise(rng, seconds), 2), 1400, 4200)[n:] * np.maximum(0, x) * 1.0       # màng rách: rè theo tiếng
    hum = sum(np.sin(2 * np.pi * 100 * h * k / SR) / h for h in (1, 2, 3, 5, 7)) * 0.10
    hiss = band_loop(noise(rng, seconds), 700, 4500) * 0.035
    drop = np.ones(n)
    for start in rng.uniform(1, seconds - 1, 5):                               # dây lỏng: hụt tiếng chớp nhoáng
        a = int(start * SR)
        m = int(rng.uniform(.03, .08) * SR)
        drop[a:a + m] = 0.15
    drop = np.convolve(np.pad(drop, 120, mode="edge"), np.ones(241) / 241, "valid")
    dirty = (x + tear * (0.4 + envelope)) * drop + hum + hiss
    return band_loop(dirty, 300, 4000, 3)


@clip("Specials/SFX_KeoKeo_Music_Loop")
def keo_keo(rng, i):
    return level(old_speaker(carousel(rng), rng), -13, -3)


@clip("Specials/SFX_KeoKeo_Screech")
def screech(rng, i):
    """Hú rít 1,2 s. Âm cơ bản 1,4-2,2 kHz, hài lẻ từ 4,2 kHz trở lên, khoảng 3-4 kHz bị khoét; đỉnh dưới -6 dBFS."""
    seconds = 1.2
    x = t(seconds)
    f = 1420 + 760 * np.exp(-x / 0.35) + 45 * np.sin(2 * np.pi * 23 * x) + wander(rng, seconds, 30, -25, 25)
    howl = np.tanh(2.2 * np.sin(2 * np.pi * np.cumsum(f) / SR)) * np.minimum(1, x / 0.05) * np.exp(-np.maximum(0, x - .5) / .28)
    pop = band(noise(rng, .15), 100, 2500) * decay(.15, .02)
    spit = band(noise(rng, seconds), 700, 2600) * (wander(rng, seconds, 60, 0, 1) > .6) * np.exp(-x / .5)
    out = band(mix((howl, 0, 0), (pop, 0, 4), (spit, 0, -8)), 120, 7000)
    out = signal.sosfilt(signal.butter(2, [2900, 4100], "bandstop", fs=SR, output="sos"), out)
    return level(fade(out, 0.002, 0.1), -13, -7)[:int(seconds * SR)]


@clip("Specials/SFX_KeoKeo_SpeakerDie")
def speaker_die(rng, i):
    """Loa hỏng: đoạn nhạc chậm dần như hết pin, chìm vào rè đứt quãng rồi tắt."""
    seconds = 3.2
    song = old_speaker(carousel(rng), rng)
    n = int(seconds * SR)
    rate = np.linspace(0.9, 0.18, n)
    tail = np.interp(np.cumsum(rate) + 8 * SR, np.arange(len(song)), song)
    x = np.linspace(0, 1, n)
    gate = np.convolve((wander(rng, seconds, 22, 0, 1) > 0.25 + 0.6 * x).astype(float), np.ones(200) / 200, "same")
    static = band(noise(rng, seconds), 500, 3800) * (0.3 + 0.7 * gate) * 0.35
    out = tail / np.abs(tail).max() * (1 - x) ** 1.2 * (0.25 + 0.75 * gate) + static * np.exp(-2.5 * x)
    return level(fade(out, 0.004, 0.4), -17)


# ================================================================ Ma-nơ-canh

def plastic(f, tau=0.014, seconds=0.09):
    """Nhựa cứng rỗng: âm riêng gần nhau, tắt rất nhanh; sáng và khô hơn mũ."""
    return ping(seconds, [(f, 1), (f * 1.47, .8), (f * 2.09, .6), (f * 3.3, .3)], tau)


def tick(rng, f, gain=1.0):
    return mix((plastic(f), 0, 0), (band(noise(rng, .012), 2500, 9000) * decay(.012, .0015), 0, -6)) * gain


@clip("Specials/SFX_Mannequin_Step", 4)
def mannequin_step(rng, i):
    """Lạch... cạch: khớp hông trượt, chân nhựa gõ nền, khớp gối dội lại. Nhịp mỗi biến thể một khác."""
    joint, foot, back = [(0, .16, .27), (0, .21, .30), (0, .13, .29), (0, .19, .25)][i]
    base = [1.0, .94, 1.07, .9][i]
    parts = [(tick(rng, 1500 * base), joint, -5), (tick(rng, 1320 * base), joint + .035, -9),
             (plastic(690 * base, .022, .12), foot, 1), (tick(rng, 980 * base), foot + .002, -2), (tick(rng, 1680 * base), back, -9)]
    return level(fade(reverb(mix(*parts), rng, .3, -17, 400, 5000, .006), .0005, .1), -14)


@clip("Specials/SFX_Mannequin_Crack", 2)
def crack(rng, i):
    """"Rắc": loạt nứt dồn, một cú gãy lớn, mảnh vụn rơi."""
    parts = []
    for k in range(9):
        parts.append((tick(rng, rng.uniform(1100, 3200)), abs(rng.normal(0, .022)), rng.uniform(-9, -2)))
    parts += [(band(noise(rng, .09), 700, 8000) * decay(.09, .012), 0, 3), (plastic(520 + 60 * i, .03, .2), 0, 3)]
    for k in range(7):
        parts.append((tick(rng, rng.uniform(1900, 3600)), .14 + .06 * k + rng.uniform(0, .03), -13 - 1.8 * k))
    return level(fade(reverb(mix(*parts), rng, .3, -16, 400, 6000, .005), .0005, .12), -13)


@clip("Specials/SFX_Mannequin_Windup")
def windup(rng, i):
    """Báo trước đòn vồ: khớp vặn bánh cóc nhanh dần, cao dần, gãy "cốc" đúng 0,42 s; vồ ở 0,5 s."""
    snap, steps = 0.42, 11
    at = snap * (1 - (1 - np.arange(steps) / steps) ** 1.7)
    parts = [(tick(rng, 820 * 2 ** (k / 9)), a, -9 + 0.5 * k) for k, a in enumerate(at)]
    x = t(snap)
    groan = np.sign(np.sin(2 * np.pi * np.cumsum(np.linspace(38, 120, len(x))) / SR)) * np.linspace(.2, 1, len(x))
    parts += [(resonate(groan, [(700, 6, 1), (1500, 8, .7)]), 0, -9), (plastic(470, .04, .2), snap, 4), (tick(rng, 1250), snap, 1),
              (band(noise(rng, .05), 800, 7000) * decay(.05, .006), snap, 1)]
    return level(fade(mix(*parts), .0005, .1), -13)


# ================================================================ Câu Điện

def sparks(rng, seconds, rate, low=2600, high=9000, tau=.0025):
    """Tia lửa lách tách: xung rời, độ lớn lệch nhiều. rate là số hoặc hàm của vị trí 0-1 (tia mỗi giây)."""
    n = int(seconds * SR)
    u = np.arange(n) / n
    hits = (rng.random(n) < np.vectorize(rate)(u) / SR) if callable(rate) else (rng.random(n) < rate / SR)
    x = signal.fftconvolve(hits * rng.lognormal(0, .8, n), decay(.03, tau))[:n] * rng.standard_normal(n)
    return band(x, low, high)


def saw(f):
    """Dòng điện rò: sóng giàu bội âm có tần số chạy theo f (mảng Hz), xoáy giữa hai nửa chu kỳ như hồ quang."""
    phase = np.cumsum(f) / SR
    u = phase % 1
    return np.where(u < .5, 1, -1) * np.exp(-6 * (u % .5)) - 0


def peak(x):
    return x / (np.abs(x).max() + 1e-9)


# Mỗi cơn rè: dài, rồi nghỉ (giây). Tổng đúng bằng vòng lặp; không cơn nào giống cơn kế.
SURGES = [(.60, .30), (.95, .45), (.35, .12), (.40, .50), (1.05, .35), (.50, .15), (.30, .10), (.45, .60), (.85, .30), (.38, .30)]


@clip("Specials/SFX_Cable_Hum_Loop")
def cable_hum(rng, i):
    """Điện rò từng cơn: rè dồn lên, "tạch" rồi hụt xuống. Đèn neon thì ù đều nên không lẫn. Chừa 650-2300 Hz cho bước chân Ma-nơ-canh."""
    seconds = round(sum(map(sum, SURGES)), 2)
    n = int(seconds * SR)
    k = np.arange(n)
    surge, snaps, at = np.zeros(n), np.zeros(n), 0.0
    for length, rest in SURGES:
        a, m = int(at * SR), int(length * SR)
        u = np.arange(m) / m
        surge[a:a + m] = u ** .8 * (1 - (.10 + .25 * u) * (.5 + .5 * np.sin(2 * np.pi * np.cumsum(11 + 9 * u) / SR)))
        drop = int(.035 * SR)
        surge[a + m:a + m + drop] = surge[a + m - 1] * np.linspace(1, 0, drop)
        snap = mix((peak(sparks(rng, .16, 420, 2400, 9000) * decay(.16, .05)), 0, 0), (peak(band(noise(rng, .02), 2400, 9000) * decay(.02, .0015)), 0, 1),
                   (np.sin(2 * np.pi * 190 * t(.05)) * decay(.05, .011), 0, -5))
        snaps[a + m:a + m + len(snap)] += snap[:n - a - m] * (.55 + .45 * length)
        at += length + rest
    mains = 2 * np.pi * 100 * k / SR
    buzz = sum(g * np.sin(h * mains + h * h) for h, g in ((1, .50), (2, .30), (3, 1), (4, .38), (5, .85), (6, .42)))
    spit = band_loop(noise(rng, seconds)[:n] * np.maximum(0, np.sin(mains)) ** 3, 2500, 7500)           # hồ quang cháy theo từng nửa chu kỳ điện
    low = buzz / np.sqrt((buzz ** 2).mean()) * (.34 + .66 * surge)
    high = spit / np.sqrt((spit ** 2).mean()) * (.05 + .55 * surge ** 1.5)
    return level(band_loop(low, 80, 640, 3) + high + .95 * band_loop(snaps, 120, 9500), -15.5, -5)


@clip("Specials/SFX_Cable_Charge")
def cable_charge(rng, i):
    """Nạp 1,2 s: tiếng rú leo hơn hai quãng tám, nhịp rung dồn dần, tia dày dần. Kết thúc đúng lúc phóng, không có đoạn hụt."""
    seconds = 1.2
    x = t(seconds)
    u = x / seconds
    f = 190 * 2 ** (2.3 * u ** 1.25)
    tone = np.tanh(1.6 * band(saw(f), 180, 6000)) + .6 * np.sin(2 * np.pi * np.cumsum(f * 3) / SR)
    beat = np.sin(2 * np.pi * np.cumsum(9 + 34 * u ** 2) / SR)
    body = tone * (.62 + .38 * beat) * (.30 + .70 * u ** .8)
    arc = sparks(rng, seconds, lambda v: 30 + 700 * v ** 2, 1800, 9000) * (.3 + u)
    start = band(noise(rng, .06), 900, 6000) * decay(.06, .01)                            # "tạch" ở đầu: nghe ra ngay chứ không chờ nó leo
    return done(mix((peak(body), 0, 0), (peak(arc), 0, -5), (peak(start), 0, -4)), .001, .012, -11.5, -2)


@clip("Specials/SFX_Cable_Fizzle")
def cable_fizzle(rng, i):
    """Bị đẩy lúc nạp: điện tụt xuống, xì ra rồi tắt."""
    seconds = .5
    u = t(seconds) / seconds
    fall = band(saw(620 * 2 ** (-3.2 * u)), 90, 3500) * (1 - u) ** 1.6
    return done(mix((peak(fall), 0, 0), (peak(sparks(rng, seconds, lambda v: 500 * (1 - v) ** 2) * (1 - u)), 0, -5)), .001, .1, -17)


def arc_hit(rng, seconds, crack, base, tau, thump):
    """Một cú phóng: nổ đanh, hồ quang rít theo 100 Hz tắt dần, cú đập trầm."""
    x = t(seconds)
    snap = band(noise(rng, .05), crack, 11000) * decay(.05, .004)
    n = len(x)
    ragged = np.repeat(rng.uniform(.35, 1, n // 480 + 1), 480)[:n]                         # hồ quang bám rồi tuột mỗi 10 ms
    ragged = np.convolve(ragged, np.ones(96) / 96, "same")
    buzz = band(saw(np.full(n, base) * (1 + .5 * np.exp(-x / .02))), 150, 7000) * (1 + .7 * noise(rng, seconds)) * ragged * np.exp(-x / tau)
    blow = np.sin(2 * np.pi * (thump * x + 2 * (1 - np.exp(-x / .012)))) * np.exp(-x / .06)
    return mix((peak(snap), 0, 0), (peak(buzz), .001, 0), (blow, 0, -2), (peak(sparks(rng, seconds, 260) * np.exp(-x / (tau * 1.4))), .02, -8))


@clip("Specials/SFX_Cable_Shock", 2)
def cable_shock(rng, i):
    x = arc_hit(rng, .75, 1500, [100, 112][i], .16, 68)
    return done(reverb(x, rng, .7, -14, 200, 5000, .012), .0004, .35, -10, -1.5)


@clip("Specials/SFX_Cable_Jump", 3)
def cable_jump(rng, i):
    """Nhảy sang người kế: ngắn, sáng, mỗi lần một cao độ."""
    x = arc_hit(rng, .32, 2300, [150, 178, 200][i], .07, 120)
    return done(x, .0004, .12, -13, -2)


@clip("Specials/SFX_Cable_Shocked", 2)
def cable_shocked(rng, i):
    """Chính mình bị giật, 2D: rung trong đầu, tối, giật cục 14 lần/s rồi ù; không có đỉnh chói."""
    seconds = .8
    x = t(seconds)
    jerk = np.maximum(0, np.sin(2 * np.pi * [14, 16][i] * x)) ** .5 * np.exp(-x / .22) + .15 * np.exp(-x / .3)
    skull = resonate(band(saw(np.full(len(x), 100.0)), 90, 2400), [(230, 4, 1), (610, 5, .6), (1450, 5, .35)]) * jerk
    ring = np.sin(2 * np.pi * 1900 * x) * np.minimum(1, x / .1) * np.exp(-x / .25)
    return done(mix((peak(skull), 0, 0), (peak(band(noise(rng, .05), 600, 5000) * decay(.05, .006)), 0, -4), (ring, .05, -27)), .001, .25, -14, -3)


@clip("Specials/SFX_Cable_Dying")
def cable_dying(rng, i):
    """Hết máu, đứng giật 0,6 s: rè đứt quãng dồn lại, mỗi cơn cao hơn cơn trước. Cú nổ là tiếng riêng, tới ngay sau."""
    seconds = .6
    parts, at, gap, k = [(np.zeros(int(seconds * SR)), 0, 0)], 0.0, .135, 0
    while at < seconds - .02:
        s = min(gap * .78, seconds - at)
        jolt = band(saw(np.full(int(s * SR), 120 * 2 ** (k * .32))), 150, 6500) * (1 + .5 * noise(rng, s)[:int(s * SR)])
        parts += [(fade(peak(jolt), .001, .006), at, -5 + .7 * k), (peak(sparks(rng, .03, 900) + 1e-6), at, -7)]
        at, gap, k = at + gap, max(.045, gap * .84), k + 1
    return done(mix(*parts)[:int(seconds * SR)], .0005, .01, -12, -2)


@clip("Specials/SFX_Cable_Burst", 2)
def cable_burst(rng, i):
    """Phóng lần cuối, bán kính 3 m: to và trầm hơn cú thường, rồi điện tắt hẳn."""
    x = arc_hit(rng, 1.1, 1100, [82, 90][i], .24, 46)
    down = band(saw(300 * 2 ** (-4 * t(.8) / .8)), 60, 2500) * (1 - t(.8) / .8) ** 1.5
    return done(reverb(mix((x, 0, 0), (peak(down), .16, -8)), rng, 1.0, -12, 120, 4000, .015), .0004, .5, -8.5, -1.5)


# ================================================================ Gánh

def bamboo_creak(rng, seconds, low, high, drag=26):
    """Đòn tre oằn: ma sát trượt-dính (xung thưa) đi qua thân tre rỗng."""
    n = int(seconds * SR)
    u = np.arange(n) / n
    bend = low + (high - low) * np.sin(np.pi * u ** .8)
    phase = np.cumsum(drag + bend * .22 + wander(rng, seconds, 45, -9, 9)) / SR
    slips = np.diff(np.floor(phase), prepend=0) * (1 + .4 * rng.standard_normal(n))
    grain = signal.fftconvolve(slips, decay(.01, .0012))[:n]
    tube = resonate(grain, [(high * 1.5, 14, 1), (high * 2.55, 16, .7), (high * 4.1, 14, .35)])
    return peak(tube) * np.sin(np.pi * u) ** .6


def bamboo_knock(f, tau=.03, seconds=.16):
    """Ống tre rỗng: âm mắt tre đục hơn nhựa, trầm hơn mũ."""
    return ping(seconds, [(f, 1), (f * 2.76, .45), (f * 5.1, .12)], tau)


def wicker(rng, seconds, tau, count):
    """Nan mây gãy, cọ: nhiều tiếng tách khô nhỏ."""
    parts = [(np.zeros(int(seconds * SR)), 0, 0)]
    for _ in range(count):
        at = min(rng.exponential(tau), seconds - .03)
        parts.append((band(noise(rng, .025), 900, 5200) * decay(.025, rng.uniform(.0015, .004)), at, rng.uniform(-10, 0) - 8 * at / tau / 3))
    return mix(*parts)[:int(seconds * SR)]


@clip("Specials/SFX_Porter_Step", 4)
def porter_step(rng, i):
    """Một bước gánh: "kẽo" lúc đòn oằn xuống, "kẹt" ngắn hơn lúc bật lên, thúng cọ quai. Bốn bước hơi khác cao độ."""
    f = [1, 1.07, .94, 1.12][i]
    first, second = bamboo_creak(rng, .24, 210 * f, 300 * f), bamboo_creak(rng, .13, 300 * f, 410 * f, 34)
    foot = band(noise(rng, .08), 80, 700) * decay(.08, .018)
    return done(reverb(mix((first, 0, 0), (second, .27, -2), (peak(foot), .02, -9), (peak(wicker(rng, .12, .05, 6)), .20, -13)), rng, .25, -18, 250, 3000, .005), .002, .08, -14, -2.5)


@clip("Specials/SFX_Basket_Hit", 3)
def basket_hit(rng, i):
    """Đạn vào thúng: "phập" qua nan mây vào rau củ; khô, không vang kim loại, để biết là chưa trúng người."""
    snap = wicker(rng, .14, .018, 14)
    thud = ping(.12, [([205, 188, 226][i], 1), (430, .4)], .022)
    leaf = band(noise(rng, .13), 1800, 7000) * decay(.13, .03)
    pop = band(noise(rng, .02), 700, 6000) * decay(.02, .002)
    return done(mix((peak(pop), 0, 0), (thud, .001, 0), (peak(snap), .002, -2), (peak(leaf), .006, -12)), .0004, .05, -13, -2)


@clip("Specials/SFX_Basket_Break", 3)
def basket_break(rng, i):
    """Vỡ thúng: nan bung loạt lớn, đáy thúng nện đất, bảy tám củ lăn lộp độp quanh đó."""
    parts = [(peak(wicker(rng, .5, .07, 60)), 0, 2), (bamboo_knock([230, 205, 255][i], .05, .3), .004, 0), (peak(band(noise(rng, .2), 90, 900) * decay(.2, .03)), .01, 1)]
    at = .24
    for k in range(8):
        f = rng.uniform(130, 270)
        lump = mix((ping(.09, [(f, 1), (f * 1.9, .35)], .02), 0, 0), (peak(band(noise(rng, .03), 300, 2200) * decay(.03, .004)), 0, -8))
        parts.append((lump, at, -4 - 1.5 * k + rng.uniform(-2, 1)))
        at += rng.uniform(.045, .14)
    parts.append((peak(band(noise(rng, .7), 1500, 6000) * np.hanning(int(.7 * SR))), .15, -20))       # lá rau rơi xào xạc
    return done(reverb(mix(*parts), rng, .35, -17, 200, 4000, .006), .0004, .15, -12, -1.5)


@clip("Specials/SFX_Porter_Windup")
def porter_windup(rng, i):
    """Gồng 0,7 s: đòn tre vặn cao dần, quai thúng căng, hơi hít nén; im 40 ms ngay trước cú quét."""
    strain, n = .66, int(.66 * SR)
    u = np.arange(n) / n
    phase = np.cumsum(18 + 120 * u ** 1.6) / SR
    slips = np.diff(np.floor(phase), prepend=0)
    grain = signal.fftconvolve(slips, decay(.012, .0015))[:n]
    low, high = resonate(grain, [(330, 9, 1), (760, 11, .8)]), resonate(grain, [(560, 9, 1), (1290, 11, .9)])
    twist = (peak(low) * (1 - u) + peak(high) * u) * (.35 + .65 * u)
    pull = breath(rng, strain, True)
    knock = bamboo_knock(250, .03)
    return done(mix((knock, 0, -2), (twist, 0, 0), (peak(pull) * (.4 + .6 * u[:len(pull)]), 0, -9), (peak(wicker(rng, .6, .4, 14)), .05, -12)), .0005, .02, -12.5, -2)


@clip("Specials/SFX_Porter_Sweep", 2)
def porter_sweep(rng, i):
    """Quét một vòng: hai thúng nặng xé gió, đầu này rồi đầu kia; mạnh nhất ngay ở đầu vì người trúng đúng lúc đó."""
    n = int(.75 * SR)
    x = np.arange(n) / SR
    out = np.zeros(n)
    for at, width, gain, f in ((.07, .055, 1, [420, 380][i]), (.30, .08, .55, [330, 300][i])):
        out += gain * np.exp(-((x - at) / width) ** 2) * resonate(noise(rng, .75), [(f, 1.1, 1), (f * 2.4, 1.2, .5)])
    return done(mix((peak(out), 0, 0), (bamboo_creak(rng, .3, 220, 330), .05, -12)), .002, .15, -12.5, -2)


@clip("Specials/SFX_Porter_Hit", 2)
def porter_hit(rng, i):
    """Thúng nặng nện vào người: đục, trầm, tre cộc theo, không có tiếng xương hay máu."""
    body = np.sin(2 * np.pi * ([88, 78][i] * t(.25) + 1.8 * (1 - np.exp(-t(.25) / .012)))) * decay(.25, .055)
    cloth = band(noise(rng, .1), 200, 2600) * decay(.1, .014)
    return done(mix((body, 0, 0), (peak(cloth), 0, 0), (bamboo_knock([310, 280][i], .04, .22), .002, -3), (peak(wicker(rng, .2, .04, 12)), .004, -7)), .0004, .08, -11, -1.5)


# ================================================================ còi của người chơi

@clip("Survivors/SFX_Whistle", 3)
def whistle(rng, i):
    """Còi bi nhựa kiểu bảo vệ: hai âm sát nhau rung bi 30-40 lần/s, một hơi ngắn. Âm cơ bản dưới 2,7 kHz."""
    seconds = [.55, .72, .62][i]
    blows = [[(0, 1)], [(0, .30), (.42, .58)], [(0, 1)]][i]                    # phần của clip: một hơi, hai hơi, một hơi vút
    x, out = t(seconds), np.zeros(int(seconds * SR))
    for a, b in blows if i == 1 else [(0, 1)]:
        a, b = (a, b if a == 0 else 1.0)
        m = (x >= a * seconds) & (x < b * seconds)
        u = np.linspace(0, 1, m.sum())
        rise = 1 - np.exp(-u * m.sum() / SR / .025)
        f = [2380, 2440, 2300][i] * (.90 + .10 * rise) * (1 + ([0, 0, .07][i]) * u)
        ball = np.sin(2 * np.pi * np.cumsum(np.full(m.sum(), [34, 38, 31][i] * (1 + .1 * rng.uniform(-1, 1)))) / SR)
        phase = 2 * np.pi * np.cumsum(f * (1 + .018 * ball)) / SR
        tone = np.sin(phase) + .55 * np.sin(phase * 1.068) + .10 * np.sin(2 * phase)
        air = band(rng.standard_normal(m.sum()), 1500, 6000) * .22
        out[m] = fade((tone * (.62 + .38 * ball) + air) * rise, .004, .05)
    return level(fade(reverb(out, rng, .5, -20, 500, 5000), .002, .12), -14, -4)


# ================================================================ thẻ

def paper(rng, seconds=.11, bright=1.0):
    """Lá thẻ cứng quệt mép: nhiễu quét từ trầm lên sáng rồi "phập" xuống mặt bàn."""
    x = noise(rng, seconds)
    u = np.linspace(0, 1, len(x))
    swish = (band(x, 700, 2200) * (1 - u) + band(x, 2200 * bright, 7000) * u) * np.sin(np.pi * u ** 1.4) ** 2
    return mix((swish, 0, 0), (band(noise(rng, .03), 300, 2600) * decay(.03, .006), seconds * .85, 2))


GONG = [(426, .34), (690, .26), (1174, 1.0), (1712, .34), (2300, .48), (3190, .10), (3860, .10)]


def gong_stroke(rng, force):
    """Que sắt gõ vào vành xe treo: mỗi âm riêng là một cặp lệch vài phần nghìn nên ngân rung; mỗi cú trúng một chỗ khác."""
    seconds = 1.9
    x, out = t(seconds), np.zeros(int(seconds * SR))
    for k, (f, a) in enumerate(GONG):
        a = a * db(rng.uniform(-3, 2)) * (1 if f < 2000 else force)                         # gõ mạnh thì sáng hơn
        ring = np.exp(-x / (.62 * (GONG[0][0] / f) ** .55))
        out += a * ring * (np.sin(2 * np.pi * f * x + k) + .6 * np.sin(2 * np.pi * f * (1.0035 + .0008 * k) * x + 2 * k))
    iron = band(noise(rng, .03), 1800, 7000) * decay(.03, .0022)
    return mix((out, 0, 0), (iron, 0, -1), (ping(.12, [(168, 1), (251, .6)], .03), 0, -6))


@clip("World/SFX_Alarm_Gong", 2)
def alarm_gong(rng, i):
    """Thẻ Kẻng Báo: một hồi kẻng khu phố. Ba cú đầu rời nhau để ngoái lại kịp, rồi dồn; ngân hết trong 5 s, trước tiếng gầm của bầy."""
    gaps = [[.48, .44, .39, .34, .29, .245, .21, .18, .16, .145, .135, .13, .13, .13, .13],
            [.21, .47, .21, .43, .20, .36, .19, .28, .175, .16, .145, .135, .13, .13, .13]][i]
    at = np.concatenate([[0], np.cumsum(gaps)]) + np.r_[0, rng.uniform(-.008, .008, len(gaps))]
    parts = []
    for k, start in enumerate(at):
        force = 1 if k < 3 else .62 + .38 * (k / (len(at) - 1)) ** 1.5
        parts.append((gong_stroke(rng, force), start, 20 * np.log10(force) - (3 if i == 1 and k % 2 and k < 8 else 0)))
    dry = mix(*parts)
    street = band(dry, 250, 3000)                                                           # vách nhà ống hai bên hẻm dội lại
    out = reverb(mix((dry, 0, 0), (street, .095, -13), (street, .215, -18)), rng, 1.3, -17, 300, 4000, .03)
    return done(out[:int(5 * SR)], .0004, .9, -13, -2)


LURE, LURE_BPM = 12.0, 138
# Điệu loa kéo tự soạn, Rê thứ, móc kép, nửa cung so với Rê5: nhảy quãng và lệch phách, không theo điệu Sol trưởng đi đều của Kẹo Kéo.
LURE_TUNE = [
    [-5, None, 0, 3, None, 0, None, 5, None, None, 3, None, 0, None, -2, None], [-5, None, -2, None, 3, None, None, -2, 0, None, None, None, 7, None, 5, None],
    [3, None, 5, 7, None, 5, None, 10, None, None, 7, None, 5, None, 3, None], [0, None, -2, None, 5, None, None, 3, 0, None, None, None, -5, None, -2, None],
    [12, None, 10, 12, None, 7, None, 10, None, None, 7, None, 5, None, 3, None], [5, None, 3, None, 7, None, None, 5, 3, None, None, None, 0, 0, 0, 0],
    [-5, None, 0, 3, None, 0, None, 5, None, None, 3, None, 0, None, -2, None],
]
LURE_ROOTS = (0, 0, -4, -2, 0, -4, 0)


def donk(f, seconds=.17):
    """Trầm nẩy phách yếu của nhạc sàn: gõ gỗ điện tử, âm trên tắt trước."""
    x = t(seconds)
    return fade(np.sin(2 * np.pi * f * x + 3.2 * np.exp(-x / .022) * np.sin(2 * np.pi * f * 2 * x)) * np.exp(-x / .07), .001, .02)


def reed(f, seconds, start=None):
    """Kèn điện tử: hai răng cưa lệch nhau, luyến nhanh từ nốt trước."""
    x = t(seconds)
    f = f + ((start or f * .94) - f) * np.exp(-x / .012)
    return fade(band(sum(signal.sawtooth(2 * np.pi * np.cumsum(f * d) / SR) for d in (.994, 1.007)), 300, 5200), .003, .02)


def lure_song(rng):
    beat = 60 / LURE_BPM
    parts, last = [(np.zeros(int(len(LURE_TUNE) * 4 * beat * SR)), 0, 0)], None
    for b, line in enumerate(LURE_TUNE):
        bar = b * 4 * beat
        root = 146.83 * 2 ** (LURE_ROOTS[b] / 12)
        for q in range(4):
            kick = np.sin(2 * np.pi * (52 * t(.2) + 2.4 * (1 - np.exp(-t(.2) / .016)))) * decay(.2, .07)
            parts += [(kick, bar + q * beat, 2), (donk(root), bar + (q + .5) * beat, -2), (donk(root * 2, .09), bar + (q + .75) * beat, -12)]
            if q % 2:
                for lag in (0, .011, .022):                                                 # vỗ tay: ba chớp sát nhau
                    parts.append((band(noise(rng, .10), 900, 5200) * decay(.10, .008 if lag < .02 else .035), bar + q * beat + lag, -6))
            parts.append((band(noise(rng, .09), 4500) * decay(.09, .03), bar + (q + .5) * beat, -13))
        for k, semi in enumerate(line):
            if semi is None:
                continue
            f = 587.33 * 2 ** (semi / 12)
            free = next((n for n in range(1, 16 - k) if line[k + n] is not None), 16 - k)
            parts.append((reed(f, min(free, 2.4) * beat / 4 * .92, last), bar + k * beat / 4, -6))
            last = f
    return mix(*parts)


def pull_speaker(x, rng):
    """Loa kéo vặn hết cỡ: thùng to ù trầm, loa nén chói vừa, màng rách rè theo từng cú trống. Khác loa nhựa của Kẹo Kéo ở phần trầm."""
    x = band(x, 85, 7000)
    x = np.tanh(1.9 * x / np.sqrt((x ** 2).mean()) * .62)
    push = np.maximum(0, band(x, None, 170)) ** 1.4
    torn = band(noise(rng, len(x) / SR)[:len(x)] * push, 260, 2100) * 3.4
    torn += band(np.sign(np.sin(2 * np.pi * 87 * np.arange(len(x)) / SR)) * push, 300, 2600) * .55
    box = resonate(x, [(132, 1.8, .35), (2900, 1.5, .55), (1500, .9, -.55)])                    # khoét quanh 1,5 kHz: chừa chỗ cho bước chân Ma-nơ-canh
    return x + box + torn


@clip("World/SFX_Lure_Music")
def lure_music(rng, i):
    """Thẻ Loa Mồi, đúng 12 s như thời gian hút zombie: gạt công tắc, loa "bụp", nhạc sàn rè; giây cuối nhão rồi tắt để biết là hết mồi."""
    drop, stop = .38, 1.15
    n = int((LURE - drop) * SR)
    rate = np.ones(n)
    m = int(stop * SR)
    rate[-m:] = np.linspace(1, 0, m) ** .75                                                 # tụt điện: băng chậm dần tới đứng
    song = pull_speaker(lure_song(rng), rng)
    at = np.cumsum(rate) - 1
    assert at[-1] < len(song)
    song = np.interp(at, np.arange(len(song)), song)
    song[-m:] *= np.linspace(1, .55, m)
    x = t(LURE)
    hum = sum(np.sin(2 * np.pi * 100 * h * x) / h for h in (1, 2, 3, 5)) * np.minimum(1, x / .15) * .05
    hiss = band(noise(rng, LURE), 1200, 6000) * .02
    bump = np.sin(2 * np.pi * (62 * t(.3) + 1.2 * (1 - np.exp(-t(.3) / .03)))) * decay(.3, .06)
    switch = mix((plastic(1500, .008, .05), 0, 0), (band(noise(rng, .02), 1500, 7000) * decay(.02, .002), 0, 0), (plastic(980, .010, .06), .035, -3))
    out = mix((peak(song), drop, 0), (hum + hiss, 0, 0), (switch, 0, -8), (bump, .09, -3), (band(noise(rng, .05), 300, 3000) * decay(.05, .006), .09, -9), (bump, LURE - .06, -9))
    return done(reverb(out, rng, .35, -19, 250, 3500, .012), .0005, .2, -13, -2.5)


@clip("World/SFX_Card_Locker")
def locker(rng, i):
    """Tủ tôn: chốt bật, cánh cửa rít ngắn, chạm khung."""
    latch = ping(.2, [(1180, 1), (1930, .7), (2870, .4)], .03)
    x = t(.45)
    creak = np.sin(2 * np.pi * np.cumsum(210 + 90 * np.sin(np.pi * x / .45) + wander(rng, .45, 40, -14, 14)) / SR)
    creak = resonate(np.sign(creak), [(640, 7, 1), (1350, 9, .7), (2300, 9, .3)]) * np.sin(np.pi * x / .45) ** 1.5
    thud = ping(.5, [(118, 1), (187, .8), (302, .6), (466, .4), (911, .25)], .11)
    out = mix((latch, 0, 0), (wood(420, .02), .005, -4), (latch, .07, -7), (creak, .14, -13), (thud, .58, -1), (band(noise(rng, .06), 400, 4000) * decay(.06, .01), .58, -6))
    return level(fade(reverb(out, rng, .5, -16, 200, 4000), .0005, .2), -17)


@clip("UI/SFX_UI_CardDeal")
def deal(rng, i):
    """Ba lá lật cách nhau 0,14 s; tiếng gõ gỗ đi lên theo thang của bộ giao diện (Rê, Fa, Sol)."""
    parts = []
    for k, f in enumerate((587, 698, 784)):
        parts += [(paper(rng, bright=1 + .15 * k), .14 * k, 0), (wood(f, .03), .14 * k + .09, -7)]
    return level(fade(mix(*parts), .001, .03), -22)


@clip("UI/SFX_UI_CardPick")
def pick(rng, i):
    return level(fade(reverb(mix((paper(rng, .08, 1.3), 0, -2), (wood(587, .04, .25), .06, 0), (bell(880, .16, .5), .07, -5)), rng, .5, -18), .001, .08), -20)


@clip("UI/SFX_UI_CardTeam")
def team_card(rng, i):
    """Cả đội chốt: dấu đóng xuống bàn rồi quãng năm sáng; dài và dày hơn thẻ cá nhân."""
    stamp = mix((np.sin(2 * np.pi * 82 * t(.4)) * decay(.4, .09), 0, 0), (wood(294, .06, .3), 0, 0), (paper(rng, .05), 0, -6))
    chime = mix((bell(440, .3), 0, 0), (bell(587, .35), .10, 0), (bell(880, .4, 1.1), .20, -3))
    return level(fade(reverb(mix((stamp, 0, 0), (chime, .09, -3)), rng, 1.1, -14), .001, .15), -18)


# ================================================================ kiểm

def spectrum(x):
    """Phổ công suất theo dải 1/3 bát độ, 100 Hz - 8 kHz, dB, trừ trung bình."""
    f, p = signal.welch(x, SR, nperseg=4096)
    edges = 100 * 2 ** (np.arange(0, 20) / 3)
    v = np.array([10 * np.log10(p[(f >= a) & (f < b)].mean() + 1e-14) for a, b in zip(edges[:-1], edges[1:])])
    v = np.maximum(v, v.max() - 35)
    return v - v.mean()


def pulses(x):
    """Độ mấp mô: tỉ số đỉnh/trung vị của bao 20 ms, dB. Cao = từng cú gõ, thấp = kéo dài."""
    w = int(.02 * SR)
    e = np.sqrt(np.convolve(x ** 2, np.ones(w) / w, "valid")[::w // 2] + 1e-9)
    return 20 * np.log10(e.max() / np.median(e))


def attenuation(distance, near, far):
    return min(1.0, near / distance) * min(1.0, max(0.0, (1 - distance / far) / 0.25))


def wav(path):
    return wavfile.read(path)[1].astype(float) / 32768


def variants(name):
    stem = name.split("/")[1]                                                 # đúng tên, hoặc tên + _NN: "Wave" không được ăn cả "WaveWindup"
    return [wav(p) for p in sorted((OUT / name).parent.glob(stem + "*.wav")) if p.stem == stem or p.stem[len(stem):].strip("_").isdigit()]


def report():
    import levels
    gains = dict(zip(("Guns", "Impacts", "Zombies", "Voices", "Foley", "World", "Ambience", "Music", "UI"), levels.GAINS))
    bed = levels.power_sum(levels.level("AlleyNight"), levels.level("MusicExplore", .65), levels.level("AirCon", 1, 3))[0] + levels.CALIBRATION
    crowd = levels.level("CrowdNear", .5, 25)[0]
    print(f"nền {bed:.1f} dB, 14 zombie thường cách 25 m {crowd:.1f} dB (RMS 50 ms, âm lượng tổng 80)\n")
    print(f"{'clip':38}{'tại nguồn':>10}{'cần nghe':>10}{'ở đó':>8}{'/nền':>7}{'/bầy':>7}")
    for name, (bus, near, far, volume, _, reach) in TABLE.items():
        loud = np.mean([levels.to_db(np.percentile(levels.windows(x), 75) if name.endswith("_Loop") else levels.windows(x).max()) for x in variants(name)])
        here = loud + levels.to_db(volume * gains[bus]) + levels.MASTER
        if reach is None:
            print(f"{name:38}{here:10.1f}{'2D':>10}{'':8}{here - bed:+7.1f}")
            continue
        there = here + levels.to_db(attenuation(reach, near, far))
        print(f"{name:38}{here:10.1f}{reach:8} m{there:8.1f}{there - bed:+7.1f}{there - crowd:+7.1f}")
    old = PROJECT / "Assets/GameZombie/Audio"
    probes = {n.split("/")[1][4:]: np.concatenate(variants(n)) for n in TABLE if n.startswith("Specials") or any(w in n for w in ("Whistle", "Gong", "Lure"))}
    for n in COMPARE:
        path = old / (n + ".wav")
        probes["* " + n.split("/")[1][4:]] = wav(path if path.exists() else ROOT / "clips" / (n + ".wav"))
    print("\nKhác nhau về phổ (dB trung bình mỗi dải 1/3 bát độ; dưới 4 là dễ lẫn). * = tiếng đã có trong game. Cột cuối: độ mấp mô, dB")
    names = list(probes)
    spectra = [spectrum(probes[n]) for n in names]
    for a, n in enumerate(names):
        if n.startswith("*"):
            continue
        other = sorted((np.abs(spectra[a] - spectra[b]).mean(), names[b]) for b in range(len(names)) if b != a)
        print(f"{n:26}{'; '.join(f'{m} {d:.1f}' for d, m in other[:3]):90}{pulses(probes[n]):5.0f}")


def preview():
    """Mono: nền ngõ + bầy ở 25 m; mỗi tiếng phát ở khoảng cách phải nghe ra, rồi ở 6 m."""
    old = PROJECT / "Assets/GameZombie/Audio"
    gains = {"Zombies": .9, "Impacts": .75, "World": .85, "Voices": 1.0, "UI": .8}
    bed = wav(old / "Ambience/AMB_Alley_Night_Loop.wav").mean(1) * .6 * .56
    herd = wav(old / "Zombies/SFX_Zombie_CrowdNear_Loop.wav") * .7 * .9 * .5 * attenuation(25, 6, 45)
    parts, at = [], 1.0
    for name, (bus, near, far, volume, _, reach) in TABLE.items():
        for distance in (reach, 6) if reach else (None,):
            print(f"{int(at) // 60}:{int(at) % 60:02d}  {name.split('/')[1]}  {'2D' if distance is None else f'{distance} m'}")
            for x in variants(name):
                x = x[:7 * SR] if name.endswith("_Loop") else x
                parts.append((fade(x, .001, .05) * volume * gains[bus] * (1 if distance is None else attenuation(distance, near, far)), at, 0))
                at += len(x) / SR + .5
            at += .7
    n = int((at + 1) * SR)
    out = mix(*parts, (np.resize(bed, n), 0, 0), (np.resize(herd, n), 0, 0))
    out *= min(2.0, .8 / np.abs(out).max())
    save(ROOT / "special-preview.wav", out)


def main():
    wanted = sys.argv[1:]
    if wanted in (["--report"], ["--preview"]):
        return report() if wanted[0] == "--report" else preview()
    assert {n.rstrip("0123456789").rstrip("_") if n[-2:].isdigit() else n for n, _, _ in CLIPS} == set(TABLE)
    for name, build, i in CLIPS:
        if wanted and not any(w in name for w in wanted):
            continue
        save(OUT / (name + ".wav"), build(np.random.default_rng(zlib.crc32(name.encode())), i))
        print(name, flush=True)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
