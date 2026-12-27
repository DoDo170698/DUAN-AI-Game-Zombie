"""Tiếng tiểu liên và mã tấu. Dựng từ nguồn đã có trong sổ: súng TPA-101, nạp đạn, vung và va của Gravity Sound.

    python -I tools/audio/found_guns.py [chuỗi trong tên]     vào .tmp/audio-work/guns2/clips
    python -I tools/audio/found_guns.py --report

Tiểu liên bắn 900 phát/phút: phát sau đè phát trước sau 67 ms và mỗi người chỉ có 4 giọng, nên mỗi clip phải tắt trong 0,27 giây.
"""
import sys
import zlib
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build                                                               # noqa: E402
import street                                                              # noqa: E402
from build import GUNS, RELOAD, decay, noise, oga, ping, wmc               # noqa: E402
from dsp import PROJECT, SR, band, fade, level, mix, onset, reverb, save, speed, trim   # noqa: E402

OUT = PROJECT / ".tmp/audio-work/guns2/clips"
CLIPS = []
NEAR, FAR = [.29, 3.48, 6.70], [.32, 2.23, 5.24]


def clip(name, count=1):
    def register(f):
        for i in range(count):
            CLIPS.append((name + (f"_{i + 1:02d}" if count > 1 else ""), f, i))
        return f
    return register


def unit(x):
    return x / np.abs(x).max()


@clip("Weapons/SFX_Smg_Fire", 6)
def smg(rng, i):
    """Một tiểu liên 9 mm thật (Carl Gustav M45, từng phát một), cắt gọn đuôi, thêm chút khóa nòng cho rõ nhịp."""
    a = NEAR[i % 3]
    near = unit(speed(onset(oga(GUNS + "Carl Gustav M45/G_31P.wav", a, a + .5)), [1, 1.02, .98, 1.03, .97, 1.01][i]))
    near = near * np.interp(np.arange(len(near)) / SR, [0, .05, .26, 9], [1, 1, .05, 0])
    bolt = band(noise(rng, .03), 1800, 7500) * decay(.03, .005) + .5 * ping(.03, [(2350 * rng.uniform(.96, 1.04), 1), (3710, .5)], .008)
    return level(fade(mix((band(near, 110, 11000), 0, 0), (unit(bolt), .026, -15))[:int(.27 * SR)], .0005, .08), -12.5, -2)


@clip("Weapons/SFX_Smg_FireFar", 3)
def smg_far(rng, i):
    a = FAR[i]
    x = onset(oga(GUNS + "Carl Gustav M45/G_20P.wav", a, a + .5))
    return level(fade(reverb(band(x, 130, 2700), rng, .5, -5, 180, 2400)[:int(.3 * SR)], .001, .16), -15.5)


@clip("Weapons/SFX_Smg_Reload")
def smg_reload(rng, i):                                                    # reloadSeconds = 1.8
    out, whole = oga(RELOAD, .10, .46), oga(RELOAD, .90, 1.55)
    magazine = trim(wmc("mechanical-sound-gravity-sound.wav"))[:int(.45 * SR)]
    x = mix((speed(out, 1.12), .12, 0), (speed(magazine, 1.15) * .5, .74, -6), (speed(band(whole, 180), 1.18), 1.14, -1))
    return level(fade(x[:int(1.75 * SR)], .002, .08), -16)


@clip("Weapons/SFX_Machete_Swing", 4)
def swing(rng, i):
    """Lưỡi mỏng cắt gió: cao hơn cú đẩy, nổi ngay vì nhát chạm đúng lúc sự kiện tới."""
    x = trim(wmc(["swipe-gravity-sound.mp3", "swipe-2-gravity-sound.mp3", "swipe-3-gravity-sound.mp3"][i % 3]), -22)
    x = band(speed(x, [1.12, 1.06, 1.18, 1.24][i]), 380, 8000)
    x = x[max(0, int(np.convolve(x ** 2, np.ones(480), 'same').argmax()) - int(.045 * SR)):]     # nặng nhất ở 45 ms
    hum = ping(.3, [(1240 * rng.uniform(.95, 1.05), 1), (2710, .4)], .07)
    return level(fade(mix((unit(x), 0, 0), (unit(hum), .01, -26))[:int(.38 * SR)], .004, .1), -19)


@clip("Weapons/SFX_Machete_Hit", 4)
def hit(rng, i):
    """Bổ vào người: tiếng chặt khô, thịt ướt, lưỡi rung rất ngắn vì bị giữ lại."""
    wet = trim(wmc(["watermelon-smack-gravity-sound.wav", "watermelon-smack-2-gravity-sound.wav"][i % 2]), -30)
    body = trim(wmc(["punch-flesh-gravity-sound.mp3", "hard-punch-flesh-gravity-sound.mp3"][i // 2]), -25)
    chop = band(noise(rng, .05), 900, 6500) * decay(.05, .007)
    blade = ping(.12, [(1830 * rng.uniform(.95, 1.05), 1), (3050, .5), (4720, .25)], .018)
    x = mix((unit(chop), 0, -3), (unit(speed(body, .9)), .002, -1), (unit(band(wet, 350)), .006, -3), (unit(blade), 0, -17))
    return level(fade(x[:int(.36 * SR)], .0005, .14), -13.5)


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
