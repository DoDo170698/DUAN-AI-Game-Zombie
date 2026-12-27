"""Tiếng "Mưa Lớn": bốn nền theo chỗ đứng, ống máng, mép hiên, bước chân đường ướt. Tổng hợp cả, trừ thân bước chân dựng từ TPA-114 (CC0).

    python -I tools/audio/rain.py [chuỗi trong tên]     vào .tmp/audio-work/rain/clips
    python -I tools/audio/rain.py --report              kiểm tệp, bốn nền khác nhau bao nhiêu, và thoại, còi, loa còn hơn mưa bao nhiêu dB

Vòng lặp làm bằng tích chập vòng tròn, nên không có điểm nối để nghe ra.
"""
import sys
import zlib
from pathlib import Path

import numpy as np
from scipy.io import wavfile

sys.path.insert(0, str(Path(__file__).resolve().parent))
import street                                                              # noqa: E402
from build import noise, t                                                 # noqa: E402
from dsp import PROJECT, SR, band, band_loop, db, fade, level, loop, mix, save   # noqa: E402
from street import drag, stone                                             # noqa: E402

OUT = PROJECT / ".tmp/audio-work/rain/clips"
CLIPS = []


def clip(name, count=1):
    def register(f):
        for i in range(count):
            CLIPS.append((name + (f"_{i + 1:02d}" if count > 1 else ""), f, i))
        return f
    return register


def swell(rng, s, depth):
    """Mưa nặng nhẹ theo gió, số chu kỳ nguyên."""
    x = t(s) / s
    return 1 + depth * sum(np.sin(2 * np.pi * (k * x + rng.uniform())) / k ** .5 for k in (1, 2, 3, 5, 8)) / 2.5


def shower(rng, s, per_second, kernels, spread=1.0):
    """Hạt mưa: mỗi kiểu hạt là một chuỗi xung thưa chập vòng với tiếng của nó. Độ to mỗi hạt rất khác nhau."""
    n = int(s * SR)
    out = np.zeros((n, 2))
    for kernel in kernels:
        hits = rng.poisson(per_second * s / len(kernels))
        train = np.zeros((n, 2))
        at, place, loud = rng.integers(0, n, hits), rng.uniform(-1, 1, hits) * spread, rng.lognormal(0, .55, hits) * rng.choice([-1, 1], hits)
        np.add.at(train, (at, 0), loud * np.cos((place + 1) * np.pi / 4))
        np.add.at(train, (at, 1), loud * np.sin((place + 1) * np.pi / 4))
        k = np.fft.rfft(kernel, n)[:, None]
        out += np.fft.irfft(np.fft.rfft(train, axis=0) * k, n, axis=0)
    return out / out.std()


def hiss(rng, s, low, high):
    x = np.stack([loop(band(noise(rng, s + 2), low, high), s, 1.5) for _ in range(2)], 1)
    return x / x.std()


def drop_on(rng, modes, tau, click, seconds=.12):
    """Một hạt đập lên một tấm: vài âm riêng tắt nhanh và một cú gõ."""
    x = t(seconds)
    y = sum(rng.uniform(.4, 1) * np.sin(2 * np.pi * f * x + rng.uniform(0, 6)) * np.exp(-x / (tau * rng.uniform(.6, 1.4) * (modes[0] / f) ** .4)) for f in modes)
    y = y + click * rng.standard_normal(len(x)) * np.exp(-x / .0012)
    return y * (1 - np.exp(-x / .0002)) / np.sqrt((y ** 2).sum())


def tin_drops(rng, count=28):
    return [drop_on(rng, sorted(rng.uniform(520, 5200, 5)), .011, .5) for _ in range(count)]


def tarp_drops(rng, count=20):
    """Bạt căng: trầm, bụp, không ngân."""
    return [drop_on(rng, sorted(rng.uniform(140, 780, 3)), .010, .9, .08) for _ in range(count)]


def street_drops(rng, count=24):
    return [drop_on(rng, sorted(rng.uniform(1800, 8500, 4)), .0016, 1.6, .03) for _ in range(count)]


def plops(rng, count=16):
    """Giọt rơi vào nước đọng: bọt vang lên cao dần."""
    out = []
    for _ in range(count):
        x, f = t(.07), rng.uniform(650, 2100)
        y = np.sin(2 * np.pi * (f * x + f * 3 * x ** 2)) * np.exp(-x / rng.uniform(.007, .016))
        out.append(fade(y, .0008, .01) / np.sqrt((y ** 2).sum()))
    return out


@clip("Ambience/AMB_Rain_Open_Loop")
def rain_open(rng, i):
    s = 44
    x = hiss(rng, s, 900, 9500) * .75 + hiss(rng, s, 220, 900) * .3 + shower(rng, s, 1300, street_drops(rng)) * .55 + shower(rng, s, 45, plops(rng)) * .16 + hiss(rng, s, 45, 160) * .3
    return level(x * swell(rng, s, .16)[:, None], -23)


@clip("Ambience/AMB_Rain_Tin_Loop")
def rain_tin(rng, i):
    """Mái tôn: từng hạt nghe ra tiếng tôn, cả mái rền ở giữa dải; trên nền mưa ngoài kia."""
    s = 40
    drops = shower(rng, s, 520, tin_drops(rng)) + .45 * shower(rng, s, 26, [drop_on(rng, sorted(rng.uniform(300, 1500, 6)), .032, .3, .3) for _ in range(12)])
    # Sóng tôn dội đi dội lại trong khoảng 9 mili giây.
    comb = drops + .5 * np.roll(drops, int(.0087 * SR), 0) + .3 * np.roll(drops, int(.0149 * SR), 0)
    x = comb / comb.std() + hiss(rng, s, 380, 2600) * .42 + hiss(rng, s, 1500, 8000) * .16
    return level(band_loop(x, 180, 9000) * swell(rng, s, .22)[:, None], -20)


@clip("Ambience/AMB_Rain_Tarp_Loop")
def rain_tarp(rng, i):
    """Bạt nhựa, dù: lụp bụp trầm ngay trên đầu, rào rào ở ngoài."""
    s = 38
    x = shower(rng, s, 230, tarp_drops(rng)) + .4 * shower(rng, s, 500, street_drops(rng)) + hiss(rng, s, 900, 7000) * .32 + hiss(rng, s, 120, 420) * .3
    return level(x * swell(rng, s, .2)[:, None], -21.5)


@clip("Ambience/AMB_Rain_Inside_Loop")
def rain_inside(rng, i):
    """Trong tiệm đóng cửa: mái tôn ở tầng trên, qua trần; ngoài đường chỉ còn rì rào."""
    s = 42
    x = band_loop(shower(rng, s, 420, tin_drops(rng)), 110, 1100) * 2.2 + hiss(rng, s, 90, 600) * .7 + hiss(rng, s, 1500, 5000) * .06
    return level(x * swell(rng, s, .2)[:, None], -25)


@clip("World/SFX_Rain_Gutter_Loop")
def gutter(rng, i):
    """Ống máng xối thẳng xuống nền."""
    s = 14
    gush = hiss(rng, s, 350, 4500)[:, 0] * (1 + .35 * loop(band(noise(rng, s + 1), None, 9), s, .8) * 9)
    x = gush + shower(rng, s, 260, plops(rng, 24)).mean(1) * 1.3 + hiss(rng, s, 120, 400)[:, 0] * .5
    return level(x, -22)


@clip("World/SFX_Rain_Eave_Loop")
def eave(rng, i):
    """Nước nhỏ thành hàng từ mép hiên."""
    s = 18
    x = shower(rng, s, 17, plops(rng, 20)).mean(1) + shower(rng, s, 34, street_drops(rng)).mean(1) * .55
    return level(x + hiss(rng, s, 1200, 7000)[:, 0] * .12, -24)


def damp(rng, step, wide):
    """Đường ướt: vẫn là bê tông, thêm lớp nước mỏng bị ép ra và một tiếng rít nhỏ lúc nhấc chân."""
    n = .3
    x = t(n)
    press = band(noise(rng, n), 1400, 9500) * (1 - np.exp(-x / .004)) * np.exp(-x / .032)
    lift = band(noise(rng, n), 2400, 8000) * np.exp(-((x - rng.uniform(.13, .17)) / .022) ** 2)
    return mix((step, 0, 0), (press / np.abs(press).max(), .003, wide), (lift / np.abs(lift).max(), 0, wide - 9))


@clip("Survivors/SFX_Footstep_Wet", 6)
def step(rng, i):
    return level(fade(damp(rng, band(stone(i), 120, 8000), -3)[:int(.36 * SR)], .002, .08), -23.5)


@clip("Zombies/SFX_Zombie_Footstep_Wet", 4)
def dead_step(rng, i):
    x = damp(rng, band(street.speed(stone(i + 1), .74), 60, 3800), -5)
    return level(fade(mix((x, 0, 0), (drag(rng, .3, 500, 4200), .06, -11))[:int(.48 * SR)], .003, .12), -25.5)


# ================================================================ kiểm

def report():
    street.OUT = OUT
    bad = street.report()

    def wav(path):
        x = wavfile.read(path)[1] / 32768
        return x if x.ndim == 1 else x.mean(1)

    def bands(x):
        f = np.fft.rfftfreq(4096, 1 / SR)
        n = len(x) // 4096 * 4096
        p = (np.abs(np.fft.rfft(x[:n].reshape(-1, 4096) * np.hanning(4096))) ** 2).mean(0) / (4096 * np.hanning(4096) @ np.hanning(4096)) * 2
        e = 100 * 2 ** (np.arange(0, 21) / 3)
        return np.array([10 * np.log10(p[(f >= a) & (f < b)].sum() + 1e-14) for a, b in zip(e[:-1], e[1:])])

    beds = {n: bands(wav(OUT / f"Ambience/AMB_Rain_{n}_Loop.wav")) for n in ("Open", "Tin", "Tarp", "Inside")}
    print("\nChênh phổ giữa các chỗ đứng, sau khi bỏ độ to (dB mỗi dải 1/3 bát độ)")
    names = list(beds)
    for a in names:
        print(f"{a:8}", "  ".join(f"{b} {np.abs((beds[a] - beds[a].mean()) - (beds[b] - beds[b].mean())).mean():.1f}" for b in names if b != a))
    # Tai nghe ra tiếng cần nghe nếu vài dải của nó nổi khỏi mưa. Lấy năm dải nổi nhất từ 400 tới 5000 Hz.
    audio = PROJECT / ".tmp/ws/run/Assets/GameZombie/Audio"
    ambience = {"Open": .85, "Tin": .7, "Tarp": .85, "Inside": .8}
    heard = {"thoại hét, 15 m": (audio / "Voice/S3/VO_S3_HordeComing_01.wav", .62), "thoại nói, 5 m": (audio / "Voice/S2/VO_S2_LowAmmo_01.wav", .95),
             "bộ đàm": (audio / "Voice/Radio/VO_Radio_RadioWait_01.wav", .8), "còi Ông Gác, 25 m": (audio / "World/SFX_Guard_Whistle.wav", None),
             "Kẹo Kéo rú, 20 m": (audio / "Specials/SFX_KeoKeo_Screech.wav", None), "zombie vồ, 3 m": (audio / "Zombies/SFX_Zombie_Attack_01.wav", None)}
    print("\nTiếng cần nghe hơn mưa bao nhiêu dB (năm dải nổi nhất từ 400 tới 5000 Hz; hệ số nhóm Ambience 0,56, chưa tính hạ nền)")
    for what, (path, gain) in heard.items():
        path = path if path.exists() else PROJECT / "Assets/GameZombie/Audio" / path.relative_to(audio)
        if not path.exists():
            found = sorted((PROJECT / "Assets/GameZombie/Audio").rglob(path.stem.split("_0")[0] + "*.wav"))
            if not found:
                print(f"{what:22} không thấy tệp {path.name}")
                continue
            path = found[0]
        x = bands(wav(path)) + 20 * np.log10(gain or .45)
        print(f"{what:22}", "  ".join(f"{n} {np.sort((x - beds[n] - 20 * np.log10(.56 * ambience[n]))[6:17])[-5:].mean():+.0f}" for n in names))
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
