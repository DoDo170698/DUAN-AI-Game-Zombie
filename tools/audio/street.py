"""Tiếng chân theo mặt nền và nền phố đêm từng khu, cho bản 5.1. Bước chân dựng từ đá của Fantozzi (TPA-114, CC0), ve sầu từ TPA-148 (CC0),
tiếng kim loại rít từ TPA-173 (từ bỏ quyền); còn lại tổng hợp.

    python -I tools/audio/street.py [chuỗi trong tên]     vào .tmp/audio-work/street/clips
    python -I tools/audio/street.py --report              kiểm đỉnh thật, độ to, đầu cuối tệp, điểm nối và sự lặp lại
"""
import sys
import zlib
from pathlib import Path

import numpy as np
from scipy import signal
from scipy.io import wavfile

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build import STONE, bed, creak, crickets, cicadas, decay, drip, layer, mains, noise, oga, ping, scatter, t   # noqa: E402
from dsp import PROJECT, SR, band, band_loop, db, fade, level, loop, mix, pan, reverb, save, speed, trim, wrap   # noqa: E402

OUT = PROJECT / ".tmp/audio-work/street/clips"
CLIPS = []


def clip(name, count=1):
    def register(f):
        for i in range(count):
            CLIPS.append((name + (f"_{i + 1:02d}" if count > 1 else ""), f, i))
        return f
    return register


# ================================================================ bước chân

def stone(i):
    x = trim(oga(STONE[i % len(STONE)]), -40)
    return x / np.abs(x).max()


def drag(rng, seconds, low, high):
    """Lê chân: nhiễu dâng rồi tắt, gồ ghề."""
    x = band(noise(rng, seconds), low, high)
    rough = 1 + .7 * np.interp(np.arange(len(x)), np.linspace(0, len(x), 26), rng.uniform(-1, 1, 26))
    x = x * rough * np.sin(np.pi * np.linspace(0, 1, len(x)) ** .7) ** 1.5
    return x / np.abs(x).max()


def tile(rng, step):
    """Gạch men: gót đanh, sáng, vang phòng nhỏ."""
    f = rng.uniform(.94, 1.06)
    click = ping(.09, [(1870 * f, 1), (2930 * f, .7), (4410 * f, .4)], .011)
    return reverb(mix((band(step, 420, 12000), 0, 0), (click, .001, -4)), rng, .38, -13, 600, 7000, .006)


def plate(rng, step):
    """Tôn, nắp sắt: thân trầm, tấm rung, có miếng va lại."""
    f = rng.uniform(.9, 1.12)
    ring = ping(.42, [(173 * f, 1), (291 * f, .8), (468 * f, .55), (797 * f, .4), (1370 * f, .25), (2260 * f, .16)], .1)
    loose = ping(.12, [(1130 * f, 1), (1990 * f, .6), (3120 * f, .4)], .02)
    return mix((band(step, 90, 9000), 0, 0), (ring, .002, -6), (loose, rng.uniform(.035, .06), -9), (loose, rng.uniform(.08, .12), -16))


def wet(rng, step):
    """Vũng nước nông: chân đập, màng nước bắn, bọt vỡ."""
    n = .34
    x = t(n)
    splash = band(noise(rng, n), 700, 9000) * (1 - np.exp(-x / .006)) * np.exp(-x / .055)
    slosh = band(noise(rng, n), 200, 1400) * np.sin(np.pi * np.clip(x / .3, 0, 1)) ** 2
    parts = [(band(step, 80, 1200), 0, -6), (splash / np.abs(splash).max(), .004, 0), (slosh / np.abs(slosh).max(), .02, -6)]
    for _ in range(rng.integers(7, 12)):
        y, f = t(.05), rng.uniform(550, 2300)
        parts.append((fade(np.sin(2 * np.pi * (f * y + f * 2.2 * y ** 2)) * np.exp(-y / rng.uniform(.006, .016)), .001, .01), rng.uniform(.02, .24), rng.uniform(-22, -11)))
    return mix(*parts)


GROUND = {"Tile": tile, "Metal": plate, "Water": wet}


def own_step(ground):
    return lambda rng, i: level(fade(GROUND[ground](rng, stone(i))[:int(.42 * SR)], .002, .09), -24)


def dead_step(ground):
    """Chân trần, nặng, lê: chậm hơn và có kéo."""
    def make(rng, i):
        x = GROUND[ground](rng, band(speed(stone(i + 1), .74), 60, 4200))
        scrape = drag(rng, .3, *{"Tile": (900, 5200), "Metal": (500, 3600), "Water": (250, 2600)}[ground])
        return level(fade(mix((x, 0, 0), (scrape, .07, -13))[:int(.5 * SR)], .003, .13), -26)
    return make


for ground in GROUND:
    clip("Survivors/SFX_Footstep_" + ground, 6)(own_step(ground))
    clip("Zombies/SFX_Zombie_Footstep_" + ground, 4)(dead_step(ground))


# ================================================================ nền từng khu, chỉ những gì không ai nhớ mặt: tiếng lẻ phát riêng theo vị trí

def city(rng, s):
    """Thành phố ở rất xa: ầm trầm, có xe lướt qua không rõ hình."""
    x = bed(rng, s, 55, 320, .5)
    for _ in range(7):
        f, n = rng.uniform(70, 130), rng.uniform(9, 15)
        y = band(noise(rng, n), f, f * 5) * np.sin(np.pi * np.linspace(0, 1, int(n * SR))) ** 2
        x += wrap(np.concatenate([np.zeros((int(rng.uniform(0, s) * SR), 2)), pan(y / y.std() * .35, rng.uniform(-.8, .8))]), s)[:len(x)]
    return x


def buzz(rng, s, base=100):
    """Tăng phô, bảng hiệu: tiếng điện, chập chờn không đều."""
    n = int(s * 3)
    rough = np.interp(t(s), np.linspace(0, s, n + 1), np.r_[1, np.where(rng.uniform(size=n - 1) > .9, .35, 1), 1])
    return band_loop(np.tanh(2.2 * mains(s)) * rough, base, 5000)


def fans(rng, s, count):
    """Quạt máy sau vách: mỗi chiếc một tốc độ, quay qua quay lại."""
    out = np.zeros((int(s * SR), 2))
    x = t(s)
    for _ in range(count):
        blades, turn = round(rng.uniform(48, 74) * s) / s, max(1, round(s / rng.uniform(7, 11))) / s
        air = loop(band(noise(rng, s + 2), 160, 1100), s, 1.5)
        y = air / air.std() * (1 + .45 * np.sin(2 * np.pi * blades * x)) * (1 + .3 * np.sin(2 * np.pi * (turn * x + rng.uniform())))
        out += pan(y + .5 * np.sin(2 * np.pi * 100 * x), rng.uniform(-.9, .9)) * db(rng.uniform(-7, 0))
    return band_loop(out, 70, 1500)


def tarp(rng, k):
    n = rng.uniform(.35, .8)
    x = band(noise(rng, n), 120, 1100)
    return x * np.sin(np.pi * np.linspace(0, 1, len(x))) ** 2 * (1 + np.sin(2 * np.pi * rng.uniform(12, 20) * t(n)))


def rustle(rng, k):
    """Bao ni lông, giấy lăn trên đường."""
    n = rng.uniform(.5, 1.4)
    x = band(noise(rng, n), 1800, 8000)
    crackle = np.interp(np.arange(len(x)), np.linspace(0, len(x), int(n * 60)), rng.uniform(0, 1, int(n * 60)) ** 4)
    return x * crackle * np.sin(np.pi * np.linspace(0, 1, len(x)))


@clip("Ambience/AMB_Alley_Night_Loop")
def alley(rng, i):
    s = 64
    return level(layer((bed(rng, s, 40, 220), 0), (bed(rng, s, 300, 1400, .6), -12), (city(rng, s), -7), (crickets(rng, s), -15),
                       (fans(rng, s, 2), -15), (scatter(rng, s, drip, 31, -8, 1.0), -21), (np.tile(cicadas(s // 2), (2, 1)), -27)), -27)


@clip("Ambience/AMB_Market_Night_Loop")
def market(rng, i):
    s = 68
    return level(layer((bed(rng, s, 45, 260), 0), (bed(rng, s, 350, 1800, .7), -10), (scatter(rng, s, tarp, 23, -10, 1.6), -10),
                       (scatter(rng, s, creak, 7, -2, 2.6), -17), (scatter(rng, s, drip, 37, -4, 2.2), -20), (scatter(rng, s, rustle, 9, -9, 1.6), -23),
                       (buzz(rng, s), -30), (crickets(rng, s), -25)), -27)


@clip("Ambience/AMB_Boarding_Night_Loop")
def boarding(rng, i):
    s = 66
    return level(layer((bed(rng, s, 40, 200, .25), 0), (fans(rng, s, 5), -5), (buzz(rng, s), -25), (city(rng, s), -11), (crickets(rng, s), -20),
                       (scatter(rng, s, drip, 43, -3, 1.3), -18), (scatter(rng, s, tarp, 9, -8, 1.2), -19)), -27)


@clip("Ambience/AMB_FoodStreet_Night_Loop")
def food_street(rng, i):
    s = 70
    return level(layer((bed(rng, s, 40, 240, .5), 0), (bed(rng, s, 400, 2000, .8), -10), (city(rng, s), -4), (buzz(rng, s), -22),
                       (scatter(rng, s, tarp, 21, -9, 1.8), -13), (scatter(rng, s, rustle, 15, -9, 1.6), -20), (crickets(rng, s), -25)), -27)


@clip("Ambience/AMB_Station_Night_Loop")
def station(rng, i):
    s = 72
    return level(layer((bed(rng, s, 35, 200, .5), 0), (bed(rng, s, 400, 2200, .8), -9), (city(rng, s), -8), (crickets(rng, s), -18),
                       (scatter(rng, s, creak, 6, 0, 3.0), -17), (scatter(rng, s, rustle, 9, -7, 2.4), -23), (np.tile(cicadas(s // 2), (2, 1)), -28)), -27)


# ================================================================ tiếng lẻ

def resonate(x, peaks):
    """Cộng các dải vang (tần số, độ hẹp, dB): miệng, ống xả."""
    out = 0
    for f, q, gain in peaks:
        b, a = signal.iirpeak(f, q, fs=SR)
        out = out + signal.lfilter(b, a, x) * db(gain)
    return out


def bark(rng, pitch, seconds):
    x = np.linspace(0, 1, int(seconds * SR))
    f = pitch * (1 + .55 * np.sin(np.pi * x ** .6)) * (1 - .25 * x)
    phase = np.cumsum(f) / SR
    y = 2 * (phase % 1) - 1 + .5 * rng.standard_normal(len(x))
    y = resonate(np.tanh(1.5 * y), [(pitch * 2.1, 2.5, 0), (pitch * 3.9, 3.5, -4), (2900, 3, -13)])
    return fade(y * np.exp(-((x - .22) / .33) ** 2), .01, .03)


@clip("Ambience/SFX_Amb_DogFar", 4)
def dog(rng, i):
    pitch, at, parts = [330, 250, 420, 290][i], 0, []
    for _ in range([5, 3, 7, 4][i]):
        parts.append((bark(rng, pitch * rng.uniform(.93, 1.07), rng.uniform(.15, .23)), at, rng.uniform(-4, 0)))
        at += rng.choice([.33, .42, .9], p=[.45, .35, .2]) * rng.uniform(.9, 1.15)
    return level(fade(band(reverb(mix(*parts), rng, 1.9, -1, 200, 1900, .05), 180, 2100), .01, 1.1), -24)


@clip("Ambience/SFX_Amb_MotorbikeFar", 3)
def motorbike(rng, i):
    """Xe số một xi lanh, chạy ngang ở vài con phố xa, có sang số."""
    s = [11, 9, 13][i]
    x = np.linspace(0, 1, s * SR)
    revs = np.interp(x * s, [0, s * .3, s * .3 + .35, s * .62, s * .62 + .35, s], np.array([31, 47, 33, 46, 35, 41]) * rng.uniform(.92, 1.1))
    revs = revs * 2 ** ((.5 - x) * .12)                                                 # đi qua thì trầm xuống
    phase = np.cumsum(revs * (1 + .012 * np.repeat(rng.standard_normal(s * 40 + 1), SR // 40)[:len(x)])) / SR
    pulse = np.exp(-(phase % 1) * 9) * (1 + .25 * (np.floor(phase) % 2))
    y = resonate(pulse - pulse.mean() + .06 * rng.standard_normal(len(x)), [(150, 1.6, 0), (320, 2.2, -4), (690, 2.5, -11)])
    near = np.sin(np.pi * x) ** 1.6
    dull = band(y, 90, 420)
    y = (dull + (band(y, 90, 1300) - dull) * near) * near
    return level(fade(reverb(y, rng, 2.4, -3, 120, 900, .06)[:int((s + 1.5) * SR)], .4, 1.4), -25)


@clip("Ambience/SFX_Amb_Gecko", 2)
def gecko(rng, i):
    """Tắc kè: vài tiếng khục lấy hơi rồi "tắc… kè" chậm dần."""
    def croak(f, seconds, rattle):
        x = t(seconds)
        y = np.sign(np.sin(2 * np.pi * rattle * x)) * .5 + .5
        y = resonate(y * np.sin(2 * np.pi * f * x * (1 - .5 * x)) + .15 * noise(rng, seconds), [(f, 5, 0), (f * 2.1, 5, -7), (f * 3.3, 5, -13)])
        return fade(y * np.sin(np.pi * np.linspace(0, 1, len(x)) ** .6), .006, .03)
    parts, at = [], 0
    for k in range(5):
        parts.append((croak(430, .06, 60), at, -18 + 2 * k))
        at += .13
    at += .25
    for k in range([6, 5][i]):
        parts += [(croak(980, .07, 85), at, -.8 * k), (croak(690, .24, 62), at + .2, 1 - .8 * k)]
        at += .82 + .09 * k
    return level(fade(reverb(mix(*parts), rng, .9, -9, 300, 3500), .01, .5), -25)


@clip("Ambience/SFX_Amb_BrokenSpeaker", 3)
def broken_speaker(rng, i):
    """Loa hỏng tự lẹt xẹt: ù điện ngắt quãng, nổ lụp bụp, hú khẽ. Không có lời, để khỏi lẫn với loa khu phố."""
    s = [2.6, 1.7, 3.3][i]
    n = int(s * 14)
    gate = np.repeat((rng.uniform(size=n) > .55).astype(float), int(s * SR) // n + 1)[:int(s * SR)]
    gate = np.convolve(gate, np.ones(240) / 240, "same")
    crackle = signal.lfilter([1], [1, -.93], (rng.uniform(size=len(gate)) > .9985) * rng.standard_normal(len(gate)))
    whine = np.sin(2 * np.pi * (1320 + 30 * np.sin(2 * np.pi * 1.7 * t(s))) * t(s)) * np.linspace(0, 1, len(gate)) ** 3
    x = mix((np.tanh(3 * mains(s)) * gate, 0, -6), (np.tanh(crackle), 0, 0), (whine, 0, -24))
    return level(fade(reverb(band(np.tanh(1.6 * x), 420, 3400, 3), rng, 1.3, -10, 400, 3000), .004, .5), -25)


@clip("Ambience/SFX_Amb_Drip", 4)
def one_drip(rng, i):
    parts = [(drip(rng, 0), 0, 0)] + [(drip(rng, 0), rng.uniform(.03, .11), rng.uniform(-14, -7)) for _ in range(2)]
    return level(fade(reverb(mix(*parts), rng, .8, -8, 500, 5000, .012), .001, .3), -28)


@clip("Ambience/SFX_Amb_Shutter", 3)
def shutter(rng, i):
    """Gió lay cửa cuốn, mái tôn."""
    parts = []
    for _ in range([9, 6, 12][i]):
        f, at = rng.uniform(.85, 1.2), rng.beta(2, 3) * 1.3
        parts.append((ping(.3, [(236 * f, 1), (415 * f, .8), (742 * f, .6), (1290 * f, .35), (2380 * f, .2)], .05), at, rng.uniform(-14, 0)))
    return level(fade(reverb(mix(*parts), rng, 1.5, -7, 180, 3000), .003, .7), -25)


@clip("Ambience/SFX_Amb_Fan_Loop")
def fan(rng, i):
    """Quạt đứng để quên, có tiếng khô dầu mỗi lần đổi chiều."""
    s = 16
    tick = scatter(rng, s, lambda r, k: ping(.05, [(1450, 1), (2600, .5)], .006), 4, -14, .5)
    return level(layer((fans(rng, s, 1), 0), (tick, -20)).mean(1), -27)


# ================================================================ kiểm

def power(m, seconds):
    """Công suất trung bình trượt, dB. Tổng dồn, vì tích chập cả vòng 70 giây mất nhiều phút."""
    w, total = int(seconds * SR), np.r_[0, np.cumsum(m ** 2)]
    return 10 * np.log10((total[w:] - total[:-w]) / w + 1e-12)


def report():
    bad = size = 0
    print(f"{'tệp':44}{'giây':>6}{'đỉnh thật':>10}{'RMS 50ms':>9}{'đầu':>7}{'cuối':>7}  ghi chú")
    for path in sorted(OUT.rglob("*.wav")):
        x = wavfile.read(path)[1] / 32768
        size += path.stat().st_size
        m = x if x.ndim == 1 else x.mean(1)
        true = 20 * np.log10(np.abs(signal.resample_poly(x, 4, 1, axis=0)).max())
        head, tail, notes = np.abs(x[0]).max(), np.abs(x[-1]).max(), []
        if path.stem.endswith("_Loop"):
            jump = np.abs(x[0] - x[-1]).max() / np.percentile(np.abs(np.diff(x, axis=0)), 99.9)
            w = SR // 4
            seam = power(np.r_[m[-4 * SR:], m[:4 * SR]], .25)[::w]
            # Sự kiện nào nổi khỏi nền thì người nghe nhận ra vòng lặp.
            whole = power(m, .25)[::w]
            notes = [f"bước nhảy ở điểm nối {jump:.2f}", f"nối {np.ptp(seam):.1f} dB / cả vòng {np.ptp(whole):.1f} dB", f"nổi nhất {whole.max() - np.median(whole):.1f} dB"]
            wrong = jump > 1.2
        else:
            wrong = max(head, tail) > .003
        wrong |= true > -1
        bad += wrong
        print(f"{path.relative_to(OUT).as_posix():44}{len(x) / SR:6.2f}{true:10.1f}{power(np.sqrt((x ** 2).mean(1)) if x.ndim > 1 else x, .05).max():9.1f}{head:7.4f}{tail:7.4f}  {', '.join(notes)}{'  LỖI' if wrong else ''}")
    print(f"{size / 1e6:.1f} MB, {bad} lỗi")
    return bad


def main():
    if sys.argv[1:] == ["--report"]:
        sys.exit(1 if report() else 0)
    for name, make, i in CLIPS:
        if sys.argv[1:] and not any(w in name for w in sys.argv[1:]):
            continue
        save(OUT / (name + ".wav"), make(np.random.default_rng(zlib.crc32(name.encode())), i))
        print(name, flush=True)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
