"""Mức nghe được của từng tiếng tại tai người chơi, tính từ clip và hằng số trong mã (không cần mở game).

    python -I tools/audio/levels.py            các cặp phải nghe rõ, kèm giới hạn; thoát 1 nếu lệch
    python -I tools/audio/levels.py --all      thêm mọi tiếng

Mức = RMS 50 ms cao nhất của clip (nền và nhạc: trung vị), dBFS, sau âm lượng tổng mặc định 80. "K" là cùng số đo qua
bộ lọc K của ITU-R BS.1770, gần với tai nghe hơn: tiếng trầm bớt nặng.
Đọc AudioBuilder.cs (âm lượng), AudioMix.cs (hệ số nhóm), SurvivorAudio.cs (bước chân). Chưa tính tiếng chồng nhau.
"""
import re
import sys
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import lfilter

sys.path.insert(0, str(Path(__file__).resolve().parent))
from dsp import PROJECT, SR  # noqa: E402

SCRIPTS = PROJECT / "Assets/GameZombie/Scripts"
AUDIO = PROJECT / "Assets/GameZombie/Audio"
MASTER = 20 * np.log10(0.8 ** 2)
BUSES = ["guns", "hits", "dead", "voices", "foley", "world", "air", "music", "ui"]
# QA đo trong game ngày 2026-12-26: nền −36,5 dB, mô hình với hằng số lúc đó cho −38,6. Phần dư là đồng đội và zombie xa.
CALIBRATION = 2.1
WINDOW = int(0.05 * SR)


def to_db(x):
    return 20 * np.log10(max(x, 1e-6))


def k_weight(x):
    """Hai bộ lọc của BS.1770 ở 48 kHz."""
    x = lfilter([1.53512485958697, -2.69169618940638, 1.19839281085285], [1, -1.69065929318241, 0.73248077421585], x, axis=0)
    return lfilter([1, -2, 1], [1, -1.99004745483398, 0.99007225036621], x, axis=0)


def windows(x):
    x = np.pad(x, [(0, max(0, WINDOW - len(x)))] + [(0, 0)] * (x.ndim - 1))
    power = x ** 2 if x.ndim == 1 else (x ** 2).mean(1)
    total = np.concatenate([[0], np.cumsum(power)])
    return np.sqrt(np.maximum(0, total[WINDOW::480] - total[:-WINDOW:480]) / WINDOW)


def read(path):
    return path.read_text(encoding="utf-8-sig")


GAINS = [float(v) for v in re.search(r"BaseGain = \{(.+?)\}", read(SCRIPTS / "Client/Audio/AudioMix.cs"))[1].replace("f", "").split(",")]


def table():
    rows = {}
    for m in re.finditer(r'R\(AudioCue\.(\w+), "(.+?)", (\w+), \w+, ([\d.]+)f, ([\d.]+)f, ([\d.]+)f', read(SCRIPTS / "Editor/AudioBuilder.cs")):
        rows[m[1]] = (m[2], m[3], float(m[4]), float(m[5]), float(m[6]) * GAINS[BUSES.index(m[3])])
    return rows


ROWS = table()


def level(cue, scale=1.0, distance=None):
    """(RMS, K-RMS) dBFS. distance theo mét: đường suy giảm của AudioPool.Rolloff. Các mức nhạc phải khớp MusicDirector.Levels."""
    clip, _, near, far, volume = ROWS[cue]
    folder, name = clip.split("/")
    values = []
    for path in sorted((AUDIO / folder).glob(name + "*.wav")):
        if not re.fullmatch(re.escape(name) + r"(_\d\d)?", path.stem):
            continue
        rate, x = wavfile.read(path)
        assert rate == SR and x.dtype == np.int16, path
        x = x / 32768
        steady = path.stem.endswith("_Loop")
        values.append([to_db(np.median(w) if steady else w.max()) for w in (windows(x), windows(k_weight(x)))])
    gain = min(1.0, volume * scale)      # Unity cắt AudioSource.volume ở 1
    if distance is not None:
        gain *= min(1.0, near / distance) * min(1.0, max(0.0, (1 - distance / far) / 0.25))
    return np.mean(values, 0) + to_db(gain) + MASTER


def power_sum(*levels):
    return 10 * np.log10(sum(10 ** (np.array(l) / 10) for l in levels))


def main():
    steps = re.search(r"s\.Crouching \? ([\d.]+)f : sprinting \? ([\d.]+)f : ([\d.]+)f", read(SCRIPTS / "Client/Audio/SurvivorAudio.cs"))
    crouch, run, walk = (float(v) for v in steps.groups())
    beds = {c: level(c) for c in ("AlleyNight", "MarketNight", "InteriorDark", "StationNight")}
    quiet, busy = level("MusicExplore", 0.65), power_sum(level("MusicExplore", 0.57), level("MusicTension", 0.8))
    # Nền người chơi thật sự nghe lúc yên: không gian + nhạc + một cục nóng cách 3 m.
    bed = power_sum(beds["AlleyNight"], quiet, level("AirCon", 1, 3)) + CALIBRATION
    horde = power_sum(level("MusicExplore", 0.2), level("MusicTension", 0.5), level("MusicHordeDrums", 1.0), level("MusicHordeStrings", 0.8))
    guns = {c: level(c) for c in ("RifleFire", "PistolFire", "ShotgunFire")}
    gun = guns["RifleFire"]
    ducked = level("StingerHorde") - 6
    print(f"{'':44}{'RMS':>7}{'K':>7}   (cột RMS quyết định)")
    for name, l in [*beds.items(), ("NỀN = ngõ + nhạc khi yên + cục nóng 3 m", bed), *guns.items(), ("nhạc khi yên", quiet), ("nhạc tích lũy", busy), ("nhạc cao trào", horde)]:
        print(f"{name:44}{l[0]:7.1f}{l[1]:7.1f}")
    print()
    pairs = [
        ("Bước chạy mình / nền", level("Footstep", run), bed, 6, 9), ("Bước đi mình / nền", level("Footstep", walk), bed, 3, 5),
        ("Bước cúi mình / nền", level("Footstep", crouch), bed, -9, 0),
        ("Súng trường / bước chạy mình", gun, level("Footstep", run), 10, 99),
        ("Zombie đánh 2 m / bước chạy mình", level("ZombieAttack", 1, 2), level("Footstep", run), 6, 99),
        ("Zombie rên 3 m / bước chạy mình", level("ZombieIdle", 1, 3), level("Footstep", run), -4, 99),
        ("Bước chạy mình / bước zombie 2 m", level("Footstep", run), level("ZombieStep", 1, 2), 0, 99),
        ("Thay đạn súng trường / nền", level("RifleReload"), bed, 9, 99), ("Thay đạn súng lục / nền", level("PistolReload"), bed, 9, 99),
        ("Nhét đạn shotgun / nền", level("ShotgunShell"), bed, 9, 99),
        ("Súng trường / thay đạn súng trường", gun, level("RifleReload"), 6, 99),
        ("Gầm bầy 40 m / nhạc báo đợt", level("HordeHowl", 1, 40), ducked, 3, 99),
        ("Trúng thân / súng trường", level("HitBody"), gun, -13, -4), ("Trúng đầu / súng trường", level("HitHead"), gun, -13, -4),
        ("Hạ gục / súng trường", level("HitKill"), gun, -13, -4),
        ("Đau của mình / súng trường", level("Hurt"), gun, -9, 0), ("Đau của mình / shotgun", level("Hurt"), guns["ShotgunFire"], -11, 0),
        ("Đau của mình, nhân vật nữ / súng trường", level("BreathHurt", 1.6), gun, -13, 0),
        ("Nhạc khi yên / không gian ngõ", quiet, beds["AlleyNight"], -4, 3),
        ("Súng ngắm / súng trường", level("SniperFire"), gun, 2, 6), ("Súng máy / súng trường", level("LmgFire"), gun, 0, 3),
        ("Cưa nòng / shotgun", level("SawedFire"), guns["ShotgunFire"], 1, 4), ("Ổ quay / súng lục", level("RevolverFire"), guns["PistolFire"], 2, 6),
        ("Giảm thanh / súng trường", level("SilencedFire"), gun, -14, -8), ("Nỏ / súng trường", level("CrossbowFire"), gun, -15, -8),
        ("Nổ lớn / súng ngắm", level("Explosion"), level("SniperFire"), 1, 5), ("Đạn nổ 15 m / súng trường", level("RoundBlast", 1, 15), gun, -13, -4),
        ("Lửa 5 m / nền", level("MolotovFire", 1, 5), bed, 4, 12), ("Thay băng súng máy / nền", level("LmgReload"), bed, 9, 99),
    ]
    wrong = 0
    for name, a, b, low, high in pairs:
        plain, k = a - b
        bad = not low <= round(plain, 1) <= high
        wrong += bad
        print(f"{name:44}{plain:+7.1f}{k:+7.1f}   cần {low:+d}{' trở lên' if high == 99 else f' tới {high:+d}'}{'   LỆCH' if bad else ''}")
    if "--all" in sys.argv:
        print()
        for cue in ROWS:
            l = level(cue)
            print(f"{cue:44}{l[0]:7.1f}{l[1]:7.1f}")
    print(f"\n{wrong} cặp lệch")
    return 1 if wrong else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
