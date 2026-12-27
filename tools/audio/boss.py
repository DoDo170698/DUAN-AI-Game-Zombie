"""Bộ tiếng M3 lát 3-4: trùm Bầu Sô, Ông Gác, vòng điện, vung, dấu. Tổng hợp hoàn toàn, nhạc tự soạn, cùng seed cho ra cùng tệp.

    python -I tools/audio/boss.py [chuỗi]   dựng tất cả, hoặc các clip có tên chứa chuỗi này
    python -I tools/audio/boss.py --report  mức tại tai theo khoảng cách, độ khác nhau giữa các tiếng, các tổ hợp lớp nhạc
    python -I tools/audio/boss.py --demo    bản trộn 60 giây: ba lớp, hai lớp, một lớp, hết nhạc; in số đo từng đoạn

Ghi .tmp/audio-work/boss/clips/ (cùng cây con với Assets/GameZombie/Audio/). TABLE là đề xuất cho AudioBuilder.
Nhạc: 144 nhịp/phút, 24 ô 4/4 = 40 s đúng, bằng độ dài các stem trong trận; ba ô ở đây bằng hai ô của chúng.
"""
import sys
import zlib
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import levels  # noqa: E402
import special  # noqa: E402
from build import decay, noise, ping, t, wood  # noqa: E402
from dsp import PROJECT, SR, band, band_loop, db, fade, level, mix, pan, reverb, rms, save, wrap  # noqa: E402
from music import Track, clap_stick, drum, low_string, tom, zither  # noqa: E402
from special import attenuation, organ, plastic, resonate, spectrum, tick, wander, wav  # noqa: E402

ROOT = PROJECT / ".tmp/audio-work/boss"
OUT = ROOT / "clips"
CLIPS = []
# clip -> (nhóm AudioBus, minDistance, maxDistance, âm lượng, ưu tiên, khoảng cách phải nghe ra; None = 2D)
TABLE = {
    "Specials/SFX_Showman_Step": ("Zombies", 14, 90, 1.0, 20, 40),
    "Specials/SFX_Showman_WaveWindup": ("Zombies", 14, 70, 1.0, 2, 20),
    "Specials/SFX_Showman_Wave": ("Zombies", 14, 90, 1.0, 4, 30),
    "Specials/SFX_Showman_Short": ("Zombies", 14, 90, 0.9, 10, 40),
    "Specials/SFX_Showman_SpeakerBreak": ("Zombies", 16, 120, 1.0, 6, 40),
    "Specials/SFX_Showman_Death": ("Zombies", 18, 140, 1.0, 1, 50),
    "Specials/SFX_Guard_Step_Loop": ("Zombies", 14, 75, 1.0, 45, 30),
    "Specials/SFX_Guard_Whistle": ("Zombies", 16, 110, 0.9, 7, 40),
    "Specials/SFX_Guard_WhistleCut": ("Zombies", 10, 60, 0.9, 20, 25),
    "World/SFX_Circle_On": ("World", 8, 60, 0.9, 30, 25),
    "World/SFX_Circle_Off": ("World", 8, 60, 0.8, 50, 20),
    "World/SFX_Circle_Burn": ("World", 12, 90, 1.0, 15, 40),
    "World/SFX_Lid_Ring": ("World", 8, 60, 0.9, 50, 25),
    "UI/SFX_UI_Mark": ("UI", 0, 0, 1.0, 20, None),
}


def clip(name, count=1):
    def register(f):
        for i in range(count):
            CLIPS.append((name + (f"_{i + 1:02d}" if count > 1 else ""), f, i))
        return f
    return register


def sweep(start, end, seconds, curve=1.0):
    """Pha của một âm trượt."""
    return 2 * np.pi * np.cumsum(start + (end - start) * np.linspace(0, 1, int(seconds * SR)) ** curve) / SR


def arcs(rng, seconds, rate, low=600, high=8000):
    """Tia điện: các tiếng nổ lách tách rời nhau, dày theo `rate` (số lần mỗi giây, có thể là mảng)."""
    n = int(seconds * SR)
    hits = (rng.random(n) < np.broadcast_to(rate, n) / SR) * rng.uniform(.3, 1, n) * rng.choice([-1, 1], n)
    tail = noise(rng, .02) * decay(.02, .0025)
    return band(np.convolve(hits, tail)[:n], low, high)


def mains(seconds, base=50, count=12):
    """Ù lưới điện: hài của 50 Hz, mỗi hài một độ lớn; nghe ra trên loa nhỏ nhờ các hài 200-600 Hz."""
    x = t(seconds)
    return sum(np.sin(2 * np.pi * base * k * x + k * k) / k ** .7 for k in range(1, count + 1)) / 4


# ================================================================ nhạc trùm

BEAT = 60 / 144
BAR = 4 * BEAT
BARS = 24
SONG = BARS * BAR
D2 = 73.42
ROOTS = (0, 0, 3, 1, 0, 0, -2, 0,   0, 0, 3, 5, 1, 1, -2, 0,   5, 5, 3, 3, 1, 1, -2, -2)   # nửa cung so với Rê, mỗi ô một gốc


def pitch(semitone, octave=0):
    return D2 * 2 ** (octave + semitone / 12)


class Stage(Track):
    def __init__(self):
        super().__init__(SONG)

    def at(self, x, bar, beat, gain, where=0.0):
        self.add(x, bar * BAR + beat * BEAT, gain, where)


def through_speaker(stage, rng, low, high, drive, target, wet=-18, presence=0.0):
    """Loa sân khấu bị vặn quá tay: méo chung, dải riêng của từng thùng, vang sân trống. Giữ vòng lặp."""
    x = wrap(reverb(stage.x, rng, 1.1, wet, 200, 3000, .025), SONG)
    x = x / np.sqrt((x ** 2).mean())
    x = x + presence * band_loop(x, 250, None)                              # phần loa nhỏ còn phát được
    x = np.tanh(drive * band_loop(x, max(20, low * .6), None)) / drive
    return level(band_loop(x, low, high), target, -2)


# Câu trầm: bước mỗi móc đơn trong hai ô, nửa cung so với gốc ô; None nghỉ.
RIFF = (0, None, 0, 12, None, 10, 7, None, 0, None, 0, 6, None, 7, 3, 1)


@clip("Music/MUS_Boss_L1")
def boss_floor(rng, i):
    """Thùng trầm: trống, phách và câu trầm có nét riêng. Phải đứng một mình được: nó là lớp cuối cùng."""
    s = Stage()
    for bar, root in enumerate(ROOTS):
        for beat, hit in ((0, 1), (1.5, .75), (2, .9), (3.5, .7)):
            s.at(drum(rng, 47 if hit > .8 else 56, .2, hit), bar, beat, 1 + 8 * (hit - 1))
        for beat in (1, 3):
            s.at(tom(rng, 118), bar, beat, -4, .15)
            s.at(band(noise(rng, .14), 500, 4200) * decay(.14, .035), bar, beat, -8, -.1)
        for k in range(8):
            s.at(clap_stick(rng, 1050 if k % 3 else 1380), bar, k / 2, -13 if k % 3 else -8, .4 * (-1) ** k)
        for k in range(8):
            step = RIFF[bar % 2 * 8 + k]
            if step is not None:
                s.at(low_string(pitch(root + step), .30, 1.2), bar, k / 2, -1 if k in (0, 3) else -4)
        if bar % 8 == 7:
            for k in range(8):
                s.at(tom(rng, 210 - 14 * k), bar, 2 + k / 4, -6 + .7 * k, -.6 + .17 * k)
    return through_speaker(s, rng, 38, 3200, 1.6, -15, presence=3.5)


@clip("Music/MUS_Boss_L2")
def boss_brass(rng, i):
    """Thùng giữa: hợp âm chọc phách yếu và một câu kèn trầm đáp lại câu trầm."""
    s = Stage()
    for bar, root in enumerate(ROOTS):
        for beat in (.5, 1.5, 2.5, 3.25):
            for semi, where in ((0, -.5), (7, 0), (10 if root in (0, 5) else 12, .5)):
                s.at(organ(pitch(root + semi, 2), .15), bar, beat, -9, where)
        if bar % 4 in (1, 3):
            for k, (semi, beats) in enumerate(((7, 1), (6, .5), (3, 1), (1, 1.5))):
                start = (0, 1, 1.5, 2.5)[k]
                x = low_string(pitch(semi + (root if bar % 4 == 1 else 0), 1), beats * BEAT + .25, 1.6)
                s.at(np.tanh(3 * x), bar, start, -4, -.25)
    return through_speaker(s, rng, 230, 2700, 1.5, -18)


# Câu hát của Bầu Sô, móc đơn, nửa cung so với Rê: tám ô rồi biến khúc. "-" ngân.
CALL = [
    (12, "-", 15, 12, None, 10, 7, None), (6, "-", 7, "-", None, 3, 1, 0), (None, 15, "-", 17, 15, "-", 10, None), (13, "-", 12, 10, "-", 7, None, 7),
    (12, "-", 15, 12, None, 10, 7, None), (6, "-", 7, "-", None, 10, 12, 15), (17, 15, "-", 10, 13, "-", 10, 5), (12, "-", "-", "-", None, 0, 12, None),
]
ANSWER = [
    (17, "-", "-", 15, 17, None, 12, None), (20, "-", 17, 15, "-", 12, None, 12), (15, "-", "-", 13, 15, None, 10, None), (18, "-", 15, 13, "-", 10, None, 10),
    (13, 12, 13, 17, "-", 13, None, 12), (13, 12, 13, 20, "-", 17, None, 13), (10, "-", 13, 17, "-", 15, 13, 10), (9, "-", 10, "-", 11, "-", 6, "-"),
]


@clip("Music/MUS_Boss_L3")
def boss_tune(rng, i):
    """Thùng cao: câu hát hội chợ méo, tiếng luyến và chuông chạy. Mất nó đầu tiên thì hội tàn ngay."""
    s = Stage()
    for bar, line in enumerate(CALL + CALL + ANSWER):
        k = 0
        while k < 8:
            if isinstance(line[k], int):
                hold = 1
                while k + hold < 8 and line[k + hold] == "-":
                    hold += 1
                f = pitch(line[k], 2)
                s.at(organ(f, hold * BEAT / 2 * .93), bar, k / 2, -3, -.15)
                s.at(organ(f * 1.006, hold * BEAT / 2 * .9), bar, k / 2, -9, .35)
                if bar // 8 == 1 and hold > 1:                        # lượt hai: bè luyến phía trên
                    s.at(zither(f * 2 ** (10 / 12), f * 2, 1.2, .1, .5), bar, k / 2, -9, .5)
                k += hold
            else:
                k += 1
        for k in range(16):
            semi = ROOTS[bar] + (0, 7, 12, 15)[(k * 3 + bar) % 4]
            s.at(ping(.09, [(pitch(semi, 4), 1), (pitch(semi, 4) * 2.7, .3)], .02), bar, k / 4, -19, .7 * np.sin(k + bar))
    return through_speaker(s, rng, 520, 6000, 1.6, -18)


# ================================================================ Bầu Sô

@clip("Specials/SFX_Showman_Step", 3)
def showman_step(rng, i):
    """Dậm nặng, rồi xe loa bị giật theo: bánh sắt nghiến, thùng loa va nhau."""
    f = [1, .93, 1.06][i]
    thump = np.sin(2 * np.pi * (52 * f * t(.45) + 2.2 * (1 - np.exp(-t(.45) / .025)))) * decay(.45, .11)
    slap = band(noise(rng, .12), 140, 1400) * decay(.12, .025)
    grind = resonate(band(noise(rng, .55), 200, 3000) * (.4 + .6 * np.abs(np.sin(sweep(16, 7, .55)))), [(430 * f, 8, 1), (910 * f, 10, .8), (1730, 12, .4)]) * np.sin(np.pi * np.linspace(0, 1, int(.55 * SR)) ** .7)
    boxes = mix((ping(.25, [(170 * f, 1), (265 * f, .8), (415 * f, .5)], .05), 0, 0), (ping(.2, [(196 * f, 1), (330 * f, .6)], .04), .085, -4))
    out = mix((np.tanh(2 * thump), 0, 0), (slap, 0, 4), (grind, .16, 3), (boxes, .30, 0))
    return level(fade(reverb(out, rng, .7, -16, 90, 2500), .0005, .2), -12)


WINDUP = 0.7


@clip("Specials/SFX_Showman_WaveWindup")
def wave_windup(rng, i):
    """Màng loa hút vào: ù trượt lên, phành phạch nhanh dần, ngừng một chớp đúng 0,7 s. Sóng nổ ngay sau đó."""
    u = np.linspace(0, 1, int(WINDUP * SR))
    rise = np.tanh(2.5 * (np.sin(sweep(55, 170, WINDUP, 1.8)) + .7 * np.sin(sweep(110, 340, WINDUP, 1.8)))) * u ** .6
    flap = np.maximum(0, np.sin(sweep(9, 38, WINDUP, 1.5))) ** 5 * band(noise(rng, WINDUP), 250, 2200) * (.3 + u)
    warn = np.sin(sweep(420, 980, WINDUP, 1.4)) * u ** 2                     # phần nghe ra được giữa tiếng súng
    return level(fade(mix((rise, 0, 0), (flap, 0, 8), (warn, 0, 0)), .01, .012), -13)


@clip("Specials/SFX_Showman_Wave", 2)
def wave(rng, i):
    """Sóng trầm: một khối dưới 120 Hz, mép vỡ 200-900 Hz cho loa nhỏ, rồi bụi và tôn rung."""
    f = [1, 1.09][i]
    x = t(1.1)
    boom = np.tanh(3 * np.sin(2 * np.pi * (38 * f * x + 3.2 * (1 - np.exp(-x / .05)))) * decay(1.1, .28))
    edge = band(noise(rng, .5), 180, 950) * decay(.5, .07)
    sheet = resonate(noise(rng, 1.1), [(310, 20, 1), (640, 25, .7), (1180, 25, .4)]) * np.exp(-x / .3) * (.6 + .4 * np.sin(2 * np.pi * 27 * x))
    return level(fade(reverb(mix((boom, 0, 0), (edge, 0, 7), (sheet, .05, -3)), rng, 1.2, -15, 60, 1800), .0005, .4), -10)


SHORTED = 8.0


@clip("Specials/SFX_Showman_Short")
def shorted(rng, i):
    """Chập dàn loa, đúng 8 s: nổ mở đầu, giật điện thưa dần; từ giây 6,3 ù điện dâng lại báo nó sắp dậy."""
    n = int(SHORTED * SR)
    x = t(SHORTED)
    bang = mix((band(noise(rng, .4), 100, 5000) * decay(.4, .05), 0, 4), (ping(.4, [(140, 1), (223, .7), (610, .4)], .08), 0, 0))
    calm = np.exp(-x / 2.6)
    zap = arcs(rng, SHORTED, 30 + 170 * calm)
    throb = np.maximum(0, np.sin(2 * np.pi * np.cumsum(11 * calm + 2.2) / SR)) ** 2
    buzz = np.tanh(3 * mains(SHORTED)) * throb * (.15 + .85 * calm)
    groan = np.tanh(2 * np.sin(sweep(150, 48, 2.2, .6))) * np.linspace(1, 0, int(2.2 * SR)) ** .7
    back = np.clip((x - 6.3) / 1.7, 0, 1)
    wake = np.tanh(3 * np.sin(2 * np.pi * np.cumsum(60 + 120 * back ** 2) / SR)) * back ** 1.3
    out = mix((bang, 0, 0), (zap / np.abs(zap).max(), 0, -3), (band(buzz, 90, 3000), 0, -4), (groan, .05, -6), (wake, 0, -5))[:n]
    return level(fade(out, .0005, .02), -12)


@clip("Specials/SFX_Showman_SpeakerBreak", 3)
def speaker_break(rng, i):
    """Thùng loa vỡ: gỗ dán nứt, màng thủng, một tiếng hú tụt nhanh; khoảng 3-4 kHz để trống."""
    f = [1, .9, 1.1][i]
    blast = band(noise(rng, .35), 80, 6000) * decay(.35, .045)
    box = ping(.6, [(92 * f, 1), (149 * f, .9), (248 * f, .7), (402 * f, .4)], .12)
    cracks = [(plastic(rng.uniform(420, 1300), .02, .12), .02 + abs(rng.normal(0, .07)), rng.uniform(-10, -3)) for _ in range(12)]
    debris = [(wood(rng.uniform(260, 900), .02, .12), .25 + .09 * k + rng.uniform(0, .05), -10 - 2 * k) for k in range(8)]
    howl = np.tanh(2 * np.sin(sweep(1500 * f, 130, 1.0, .5))) * np.linspace(1, 0, SR) ** 1.5
    spit = arcs(rng, 1.4, 60 * np.linspace(1, 0, int(1.4 * SR)), 500, 2600)
    out = mix((blast, 0, 5), (box, 0, 2), (howl, .03, -8), (spit / np.abs(spit).max(), .1, -10), *cracks, *debris)
    return level(fade(reverb(out, rng, 1.0, -15, 100, 2600), .0005, .4), -11)


@clip("Specials/SFX_Showman_Death")
def showman_death(rng, i):
    """Dàn loa tắt hẳn, 5,5 s: tiếng rống qua loa tụt xuống, ba thùng đổ lần lượt, thân ngã, rồi điện nhả. Sau đó phải im."""
    x = t(2.6)
    voice = np.tanh(3 * sum(np.sin(k * sweep(175, 42, 2.6, .7) + .8 * np.sin(2 * np.pi * 7 * x)) / k for k in range(1, 7)))
    voice = resonate(voice, [(460, 5, 1), (900, 7, .7), (1900, 9, .3)]) * np.linspace(1, 0, len(x)) ** .6
    parts = [(voice, 0, 3)]
    for k, at in enumerate((.9, 1.55, 2.3)):
        f = 1 - .1 * k
        parts += [(ping(.7, [(98 * f, 1), (161 * f, .8), (270 * f, .6), (560 * f, .3)], .13), at, 1), (band(noise(rng, .3), 120, 3500) * decay(.3, .04), at, 1)]
    body = np.sin(2 * np.pi * (41 * t(.9) + 2.5 * (1 - np.exp(-t(.9) / .04)))) * decay(.9, .22)
    hum = mains(2.2) * np.linspace(1, 0, int(2.2 * SR)) ** 2
    crackle = arcs(rng, 2.4, 45 * np.linspace(1, 0, int(2.4 * SR)) ** 2)
    parts += [(np.tanh(2.5 * body), 3.0, 4), (hum, 3.0, -8), (crackle / np.abs(crackle).max(), 2.9, -10)]
    return level(fade(reverb(mix(*parts), rng, 1.6, -13, 80, 2600)[:int(5.5 * SR)], .001, 1.0), -11)


# ================================================================ Ông Gác

def slipper(rng, f=1.0):
    """Dép tổ ong: gót quệt rồi đế vỗ."""
    drag = band(noise(rng, .13), 500, 3200) * np.sin(np.pi * np.linspace(0, 1, int(.13 * SR))) ** 1.5
    slap = mix((band(noise(rng, .07), 250, 2400) * decay(.07, .012), 0, 0), (plastic(330 * f, .015, .08), 0, -4))
    return mix((drag, 0, -9), (slap, .10, 0))


def keys(rng, count):
    """Chùm chìa: vài thanh thép nhỏ chạm nhau, sáng và ngắn."""
    return mix(*[(ping(.16, [(f, 1), (f * 1.53, .7), (f * 2.31, .4)], .028), rng.uniform(0, .14), rng.uniform(-8, 0))
                 for f in rng.uniform(2300, 4300, count)])


@clip("Specials/SFX_Guard_Step_Loop")
def guard_steps(rng, i):
    """Đi tuần 1,4 m/s: sáu bước trong 3,9 s, hơi lê một chân, chìa khóa va theo mỗi bước."""
    seconds = 3.9
    parts = [(np.zeros(int(seconds * SR)), 0, 0)]
    for k in range(6):
        at = .02 + k * .65 + (.05 if k % 2 else 0)
        parts += [(slipper(rng, .9 if k % 2 else 1.05), at, -2 * (k % 2)), (keys(rng, 5 if k % 2 else 3), at + .12, -8 + 2 * (k % 2))]
    return level(wrap(reverb(mix(*parts), rng, .35, -18, 300, 5000), seconds), -14)


def long_whistle(rng, seconds):
    """Một hơi dài quanh 1,3 kHz: dưới tiếng rít Kẹo Kéo (1,6 kHz, trượt xuống) và còi người chơi (2,4 kHz, hơi ngắn); bi rung chậm và sâu."""
    u = np.linspace(0, 1, int(seconds * SR))
    f = 1230 * (.86 + .14 * (1 - np.exp(-u * seconds / .06))) * (1 + .06 * u)
    ball = np.sin(sweep(15, 24, seconds))
    phase = 2 * np.pi * np.cumsum(f * (1 + .03 * ball)) / SR
    tone = np.sin(phase) + .6 * np.sin(phase * 1.122) + .15 * np.sin(2 * phase)
    air = band(noise(rng, seconds), 700, 3200) * .3
    return np.tanh(1.6 * (tone * (.42 + .58 * ball) + air)) * (.7 + .3 * u)


@clip("Specials/SFX_Guard_Whistle")
def guard_whistle(rng, i):
    """1,5 s bằng thời gian người chơi có để ngắt; vang kéo thêm nửa giây."""
    return level(fade(reverb(fade(long_whistle(rng, 1.5), .012, .04), rng, .6, -17, 400, 2600), .002, .25), -12, -4)


@clip("Specials/SFX_Guard_WhistleCut")
def whistle_cut(rng, i):
    """Còi tắc giữa hơi: tiếng rít gãy xuống, bi còi lạch cạch, hơi ọc ra."""
    x = t(.16)
    broken = np.sin(sweep(1350, 550, .16, 1.6)) * (1 - x / .16) ** .6
    puff = band(noise(rng, .30), 300, 1800) * np.sin(np.pi * np.linspace(0, 1, int(.30 * SR)) ** .5) ** 2
    balls = [(tick(rng, 1500 - 90 * k), .13 + .045 * k, -7 - 3 * k) for k in range(5)]
    return level(fade(mix((broken, 0, 0), (puff, .10, -5), *balls), .001, .06), -15)


# ================================================================ vòng điện

def breaker(rng):
    """Cầu dao gạt."""
    return mix((ping(.22, [(210, 1), (388, .8), (705, .5), (1540, .3)], .035), 0, 0), (band(noise(rng, .05), 500, 5000) * decay(.05, .006), 0, 0),
               (ping(.18, [(260, 1), (470, .7)], .03), .07, -4))


@clip("World/SFX_Circle_On")
def circle_on(rng, i):
    """Gạt, đèn sân khấu đánh lửa, ù điện dâng lên một quãng năm: tiếng đi lên nghĩa là có điện."""
    u = np.linspace(0, 1, int(1.3 * SR))
    hum = np.tanh(2 * (np.sin(sweep(100, 150, 1.3, .4)) + .6 * np.sin(sweep(200, 300, 1.3, .4)) + .4 * np.sin(sweep(400, 600, 1.3, .4)))) * np.minimum(1, u * 4) * (1 - u) ** .8
    spark = arcs(rng, .5, 150 * np.linspace(1, 0, int(.5 * SR)))
    return level(fade(reverb(mix((breaker(rng), 0, 2), (hum, .12, -3), (spark / np.abs(spark).max(), .12, -5)), rng, .6, -17, 150, 3500), .0005, .25), -14)


@clip("World/SFX_Circle_Off")
def circle_off(rng, i):
    """Rơ le nhả, ù tụt xuống, bóng nguội kêu tách: tiếng đi xuống nghĩa là hết điện."""
    u = np.linspace(0, 1, int(1.0 * SR))
    hum = np.tanh(2 * (np.sin(sweep(150, 60, 1.0, .7)) + .6 * np.sin(sweep(300, 120, 1.0, .7)) + .4 * np.sin(sweep(600, 240, 1.0, .7)))) * (1 - u) ** 1.2
    cool = [(tick(rng, rng.uniform(1700, 2600)), .75 + .16 * k + rng.uniform(0, .05), -17 - 2 * k) for k in range(4)]
    return level(fade(reverb(mix((breaker(rng), 0, -3), (hum, .03, 0), *cool), rng, .5, -18, 150, 3000), .0005, .15), -16)


@clip("World/SFX_Circle_Burn")
def circle_burn(rng, i):
    """Cầu dao cháy: nổ hồ quang, phụt lửa, xèo dài rồi tắt. Không có ù dâng, để không nhầm với lúc bật."""
    x = t(2.6)
    pop = mix((band(noise(rng, .5), 90, 7000) * decay(.5, .05), 0, 4), (ping(.5, [(120, 1), (197, .7), (455, .5)], .09), 0, 1))
    arc = np.tanh(4 * mains(.9, 100, 14)) * (wander(rng, .9, 40, 0, 1) > .4) * np.linspace(1, 0, int(.9 * SR)) ** .7
    fizz = band(noise(rng, 2.6), 900, 6500) * (.35 + .65 * wander(rng, 2.6, 25, 0, 1)) * np.exp(-x / .8)
    spit = arcs(rng, 2.6, 70 * np.exp(-x / .9))
    return level(fade(reverb(mix((pop, 0, 0), (band(arc, 100, 5000), .04, -2), (fizz, .05, -9), (spit / np.abs(spit).max(), .1, -6)), rng, .8, -16, 120, 4000), .0005, .5), -12)


# ================================================================ vung và dấu

@clip("World/SFX_Lid_Ring")
def lid_ring(rng, i):
    """Vung nhôm rơi rồi quay tít trên nền tới khi nằm yên: 3 s, bằng thời gian nó gọi zombie."""
    modes = [(640, 1), (1013, .8), (1530, .6), (2210, .4), (2790, .2)]
    parts = [(ping(1.4, modes, .32), 0, 0), (band(noise(rng, .05), 600, 7000) * decay(.05, .005), 0, 0), (ping(.8, modes, .2), .22, -4), (ping(.6, modes, .15), .36, -7)]
    at, gap, k = .50, .15, 0
    while at < 2.85:                                                          # đồng xu quay: nhịp gõ nhanh dần tới lúc tắt
        parts.append((ping(.22, [(f * (1 + .012 * (-1) ** k), a) for f, a in modes], .05), at, -8 - 3.5 * (at - .5) + rng.uniform(-1, 1)))
        at, gap, k = at + gap, max(.028, gap * .955), k + 1
    parts.append((plastic(420, .03, .15), 2.86, -9))
    return level(fade(reverb(mix(*parts), rng, .5, -18, 300, 5000)[:3 * SR], .0005, .1), -14)


@clip("UI/SFX_UI_Mark")
def mark(rng, i):
    """Hai tiếng gõ gỗ đi lên, cùng chất với bộ giao diện; ngắn vì bấm được mỗi nửa giây."""
    return level(fade(mix((wood(587, .02, .1), 0, 0), (wood(880, .03, .14), .06, 1)), .001, .03), -22)


# ================================================================ kiểm

LAYERS = ("L1", "L2", "L3")
MUSIC_VOLUME = 0.6                       # âm lượng của ba tiếng nhạc trong AudioBuilder: ba lớp cùng lúc hơn nhạc bầy khoảng 3 dB
MUSIC_GAIN = 20 * np.log10(levels.GAINS[levels.BUSES.index("music")] * MUSIC_VOLUME)
FADE = 0.35


def layer(name):
    return wav(OUT / f"Music/MUS_Boss_{name}.wav")


def share(x):
    """Phần năng lượng (%) ở dưới 250 Hz, 250-2000 Hz, trên 2 kHz."""
    mono = x if x.ndim == 1 else x.mean(1)
    p = np.abs(np.fft.rfft(mono)) ** 2
    f = np.fft.rfftfreq(len(mono), 1 / SR)
    parts = np.array([p[f < 250].sum(), p[(f >= 250) & (f < 2000)].sum(), p[f >= 2000].sum()])
    return 100 * parts / parts.sum()


def steady(x):
    """RMS trung vị 50 ms, dBFS; và khoảng im dài nhất (thấp hơn trung vị 20 dB), giây."""
    w = levels.windows(x)
    quiet = w < np.median(w) * db(-20)
    run = longest = 0
    for q in quiet:
        run = run + 1 if q else 0
        longest = max(longest, run)
    return levels.to_db(np.median(w)), longest / 100


def report():
    special.OUT, special.TABLE = OUT, TABLE
    special.COMPARE = special.COMPARE + ["Survivors/SFX_Whistle_01", "Specials/SFX_KeoKeo_Screech", "Specials/SFX_Mannequin_Step_01", "Specials/SFX_Helmet_Drop"]
    special.report()
    print("\nPhần năng lượng: dưới 250 Hz, 250-2000 Hz, trên 2 kHz; và RMS 50 ms lớn nhất của riêng phần trên 250 Hz, dBFS")
    for path in sorted(OUT.rglob("SFX_*.wav")):
        x = wav(path)
        a, b, c = share(x)
        print(f"{path.stem:32}{a:5.0f}%{b:5.0f}%{c:5.0f}%{levels.to_db(levels.windows(band(x, 250, None)).max()):8.1f}")
    print("\nNhạc trùm tại tai (nhóm Music, âm lượng tổng 80), và độ khác phổ giữa các lớp")
    x = {n: layer(n) for n in LAYERS}
    print(f"{'lớp còn lại':14}{'RMS':>7}{'đỉnh tệp':>10}{'im dài nhất':>13}{'<250 Hz':>9}{'250-2k':>8}{'>2k':>6}  RMS trên 250 Hz")
    for combo in (("L1", "L2", "L3"), ("L1", "L2"), ("L1",), ("L2",), ("L3",), ("L1", "L3"), ("L2", "L3")):
        total = sum(x[n] for n in combo)
        loud, gap = steady(total)
        a, b, c = share(total)
        print(f"{'+'.join(combo):14}{loud + MUSIC_GAIN + levels.MASTER:7.1f}{levels.to_db(np.abs(total).max()):10.1f}{gap:12.2f}s{a:8.0f}%{b:7.0f}%{c:5.0f}%{steady(band_loop(total, 250, None))[0] + MUSIC_GAIN + levels.MASTER:9.1f}")
    s = {n: spectrum(x[n].mean(1)) for n in LAYERS}
    print("; ".join(f"{a}/{b} {np.abs(s[a] - s[b]).mean():.1f} dB" for a, b in (("L1", "L2"), ("L1", "L3"), ("L2", "L3"))))


def demo():
    """Mỗi đoạn 15 s = 9 ô. Loa vỡ ở 15, 30, 45 s; trùm ngã ở 45 s. Trùm cách 12 m, nền sân bến và bầy thường ở 25 m."""
    n = 60 * SR
    clock = np.arange(n) / SR
    out = np.zeros((n, 2))
    for name, end in (("L3", 15), ("L2", 30), ("L1", 45)):
        x = np.resize(layer(name), (n, 2))
        out += x * (np.clip((end + FADE - clock) / FADE, 0, 1) * db(MUSIC_GAIN))[:, None]
    old = PROJECT / "Assets/GameZombie/Audio"
    air = np.resize(wav(old / "Ambience/AMB_Station_Night_Loop.wav") * .6 * .56, (n, 2))
    herd = np.resize(wav(old / "Zombies/SFX_Zombie_CrowdNear_Loop.wav") * .7 * .9 * .5 * attenuation(25, 6, 45), n)
    def here(name, at):
        bus, near, far, volume, *_ = TABLE["Specials/" + name.rstrip("0123456789").rstrip("_")]
        return wav(OUT / f"Specials/{name}.wav") * volume * levels.GAINS[levels.BUSES.index("dead")] * attenuation(12, near, far), at, 0
    events = [here("SFX_Showman_SpeakerBreak_01", 15), here("SFX_Showman_SpeakerBreak_02", 30), here("SFX_Showman_SpeakerBreak_03", 45), here("SFX_Showman_Death", 45.3)]
    full = (mix((out, 0, 0), (air, 0, 0), (np.stack([herd, herd], 1), 0, 0), *events)[:n]) * db(levels.MASTER)
    save(ROOT / "boss-demo-60s.wav", full)
    print("boss-demo-60s.wav, mức như trong game ở âm lượng tổng 80")
    print(f"{'đoạn':>8}  {'lớp':10}{'RMS trung vị':>13}{'đỉnh':>7}{'im dài nhất':>13}{'<250 Hz':>9}{'250-2k':>8}{'>2k':>6}")
    for a, b, label in ((0, 15, "L1+L2+L3"), (17, 30, "L1+L2"), (32, 45, "L1"), (51, 60, "không nhạc")):
        part = full[a * SR:b * SR]
        loud, gap = steady(part)
        low, mid, high = share(part)
        print(f"{a:3}-{b:2} s  {label:10}{loud:13.1f}{levels.to_db(np.abs(part).max()):7.1f}{gap:12.2f}s{low:8.0f}%{mid:7.0f}%{high:5.0f}%")


def main():
    wanted = sys.argv[1:]
    if wanted in (["--report"], ["--demo"]):
        return report() if wanted[0] == "--report" else demo()
    for name, build, i in CLIPS:
        if wanted and not any(w in name for w in wanted):
            continue
        save(OUT / (name + ".wav"), build(np.random.default_rng(zlib.crc32(name.encode())), i))
        print(name, flush=True)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
