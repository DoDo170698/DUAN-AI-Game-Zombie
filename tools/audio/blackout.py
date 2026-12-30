"""Tiếng của đường Cúp Điện (bản 0.7): nền đêm không còn đèn quạt tủ lạnh, trạm điện nổ ở xa, máy phát chạy xăng ở góc sân.
Tổng hợp hoàn toàn, trừ lớp ve sầu lấy từ TPA-148 (CC0). Cùng seed cho ra cùng tệp.

    python -I tools/audio/blackout.py [chuỗi trong tên]     vào .tmp/audio-work/blackout/clips (cùng cây con với Assets/GameZombie/Audio/)
"""
import sys
import zlib
from pathlib import Path

import numpy as np
from scipy import signal

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build import bed, cicadas, crickets, decay, drip, layer, noise, scatter, t   # noqa: E402
from dsp import PROJECT, SR, band, band_loop, db, fade, level, mix, reverb, save  # noqa: E402
from street import city, rustle, tarp                                             # noqa: E402

OUT = PROJECT / ".tmp/audio-work/blackout/clips"
CLIPS = []


def clip(name, count=1):
    def register(f):
        for i in range(count):
            CLIPS.append((name + (f"_{i + 1:02d}" if count > 1 else ""), f, i))
        return f
    return register


def resonate(x, peaks):
    """Cộng các dải vang (tần số, độ hẹp, dB)."""
    return sum(signal.lfilter(*signal.iirpeak(f, q, fs=SR), x) * db(gain) for f, q, gain in peaks)


@clip("Ambience/AMB_Blackout_Night_Loop")
def night(rng, i):
    """Phố mất điện: gió, dế ở gần hơn, bạt và giấy; không ù, không quạt. Khẽ hơn các nền khác 2 dB, vì thế nghe ra là im."""
    s = 48
    return level(layer((bed(rng, s, 40, 210, .45), 0), (bed(rng, s, 320, 1500, .8), -12), (city(rng, s), -13), (crickets(rng, s), -12),
                       (scatter(rng, s, tarp, 13, -9, 1.6), -14), (scatter(rng, s, rustle, 8, -9, 1.6), -21), (scatter(rng, s, drip, 17, -4, 1.6), -22),
                       (np.tile(cicadas(s // 2), (2, 1)), -25)), -29)


@clip("Ambience/SFX_Amb_TransformerFar", 3)
def transformer(rng, i):
    """Hồ quang rẹt một cái, rồi nổ đục, rồi lép bép tắt dần. Cách vài trăm mét: chỉ còn phần trầm và tiếng dội qua mái nhà."""
    seconds, bang = 1.9, [.17, .21, .14][i]
    x = t(seconds)
    arc = np.sign(np.sin(2 * np.pi * 100 * x + .4)) * (.4 + .6 * np.abs(noise(rng, seconds)))
    gate = np.interp(x, np.linspace(0, seconds, 120), (rng.uniform(size=120) > .35).astype(float))
    before = band(arc, 260, 2600) * gate * (x < bang) * np.minimum(1, x / .02)
    crack = band(noise(rng, .5), 70, 1400) * decay(.5, .055)
    boom = np.sin(2 * np.pi * (46 * t(.9) + 2.2 * (1 - np.exp(-t(.9) / .05)))) * decay(.9, .2)
    spit = np.zeros(int(seconds * SR))
    for at in bang + .08 + np.cumsum(rng.exponential(.06, 14)):
        k = int(at * SR)
        if k + 1200 < len(spit):
            spit[k:k + 1200] += band(noise(rng, .025), 500, 3000) * decay(.025, .005) * rng.uniform(.3, 1)
    peak = lambda y: y / np.abs(y).max()
    near = mix((peak(before), 0, -9), (peak(crack), bang, 0), (peak(boom), bang, 1), (peak(spit), 0, -13))
    far = band(reverb(near, rng, 2.3, 0, 60, 1300, .07), 45, 1700)
    return level(fade(far[:int(3.6 * SR)], .004, 1.6), -21)


@clip("Ambience/SFX_Amb_Generator_Loop")
def generator(rng, i):
    """Máy phát chạy xăng một xi lanh: 25 lần nổ mỗi giây, ga lên xuống nhẹ, ống xả ngắn, nắp máy rung."""
    s, turns = 10, 250
    x = t(s)
    phase = turns / s * x + .5 * np.sin(2 * np.pi * 3 / s * x) + .22 * np.sin(2 * np.pi * 7 / s * x + 1)
    stroke = np.floor(phase).astype(int) % turns
    force = 1 + .16 * rng.standard_normal(turns)
    pulse = np.exp(-(phase % 1) * 7) * force[stroke]
    twice = np.concatenate([pulse, pulse])
    exhaust = resonate(twice - twice.mean(), [(96, 1.4, 0), (228, 2.0, -3), (560, 2.4, -9), (1250, 3, -16)])[len(x):]
    air = band_loop(noise(rng, s) * (.25 + np.exp(-((phase + .35) % 1) * 5)), 500, 3800)
    lid = band_loop(np.exp(-((phase * 2) % 1) * 22) * noise(rng, s), 1500, 5200)
    unit = lambda y: y / y.std()
    return level(band_loop(unit(exhaust) + unit(air) * db(-17) + unit(lid) * db(-21), 45, 6000), -24)


def main():
    wanted = sys.argv[1:]
    for name, build, i in CLIPS:
        if wanted and not any(w in name for w in wanted):
            continue
        save(OUT / (name + ".wav"), build(np.random.default_rng(zlib.crc32(name.encode())), i))
        print(name, flush=True)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
