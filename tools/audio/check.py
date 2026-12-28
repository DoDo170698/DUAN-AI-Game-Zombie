"""Kiểm kỹ thuật các tệp đã dựng. Mã thoát 1 nếu có lỗi.

    python -I tools/audio/check.py [thư mục]     mặc định .tmp/asset-staging/processed/audio
"""
import re
import sys
from pathlib import Path

import numpy as np
from scipy.io import wavfile

PROJECT = Path(__file__).resolve().parents[2]
NAME = re.compile(r"^(SFX|MUS|AMB)(_[A-Z][A-Za-z0-9]*)+(_\d\d)?\.wav$")
MAX_SECONDS = {"SFX_Shotgun_ShellInsert": 0.45, "SFX_Rifle_Reload": 2.2, "SFX_Pistol_Reload": 1.5,
               "SFX_Shotgun_ReloadStart": 0.41, "SFX_Weapon_Switch": 0.5, "SFX_Survivor_Heartbeat": 0.9,
               "SFX_Carbine_Reload": 1.9, "SFX_Sniper_Reload": 2.8, "SFX_Lmg_Reload": 4.6, "SFX_Launcher_Reload": 2.1, "SFX_Crossbow_Reload": 1.35,
               "SFX_Revolver_Reload": 2.4}


def dbfs(v):
    return 20 * np.log10(max(v, 1e-9))


def check(path):
    rate, raw = wavfile.read(path)
    errors = []
    if raw.dtype != np.int16 or rate != 48000:
        return [f"định dạng {raw.dtype} {rate} Hz"], None
    x = raw / 32768
    stereo = x.ndim == 2
    mono = np.abs(x).max(1) if stereo else np.abs(x)
    seconds = len(x) / rate
    if not NAME.match(path.name):
        errors.append("tên sai quy ước")
    if stereo != path.name.startswith(("MUS_", "AMB_")):
        errors.append("phải mono" if stereo else "phải stereo")
    peak = mono.max()
    if dbfs(peak) > -0.9:
        errors.append(f"đỉnh {dbfs(peak):.1f} dBFS")
    if abs(x.mean()) > 0.003:
        errors.append("lệch một chiều")
    w = rate // 20
    windows = [np.sqrt((x[i:i + w] ** 2).mean()) for i in range(0, max(1, len(x) - w), w // 2)]
    if path.stem.endswith("_Loop") or path.stem.startswith("MUS_Boss_"):      # ba lớp nhạc trùm cũng lặp
        # Điểm nối phải nằm trong mức nhảy mẫu bình thường của chính tệp, và mức hai phía không lệch.
        step = np.abs(np.diff(x, axis=0)).max()
        seam = np.abs(x[0] - x[-1]).max()
        if seam > max(step, 0.002):
            errors.append(f"nối vòng nhảy {seam:.4f} > {step:.4f}")
        half = rate // 4
        a, b = (np.sqrt((x[s] ** 2).mean()) for s in (slice(0, half), slice(-half, None)))
        inner = [np.sqrt((x[i:i + half] ** 2).mean()) for i in range(0, len(x) - half, half)]
        inner = 20 * np.log10(np.array(inner) + 1e-6)
        jump = abs(dbfs(a) - dbfs(b))
        if jump > max(3.0, np.abs(np.diff(inner)).max() + 0.5):
            errors.append(f"nối vòng lệch mức {jump:.1f} dB")
    else:
        if mono[0] > 0.01 or mono[-1] > 0.01:
            errors.append("đầu hoặc cuối không về 0")
        first = np.argmax(mono > peak * 0.1) / rate
        if first > 0.03 and any(k in path.name for k in ("Fire", "Hit", "Impact", "Click", "DryFire", "Footstep")):
            errors.append(f"trễ đầu {first * 1000:.0f} ms")
    key = re.sub(r"_\d\d$", "", path.stem)
    if seconds > MAX_SECONDS.get(key, 60):
        errors.append(f"dài {seconds:.2f}s, tối đa {MAX_SECONDS[key]}s")
    return errors, (seconds, dbfs(peak), dbfs(max(windows)))


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    root = Path(sys.argv[1]) if len(sys.argv) > 1 else PROJECT / ".tmp/asset-staging/processed/audio"
    files, bad = sorted(root.rglob("*.wav")), 0
    for path in files:
        errors, stats = check(path)
        bad += bool(errors)
        info = "" if stats is None else f"{stats[0]:6.2f}s  đỉnh {stats[1]:6.1f}  rms50 {stats[2]:6.1f}"
        print(f"{path.relative_to(root).as_posix():48} {info}  {'; '.join(errors) or 'đạt'}")
    size = sum(p.stat().st_size for p in files) / 1e6
    print(f"{len(files)} tệp, {size:.1f} MB, {bad} tệp lỗi")
    return 1 if bad or not files else 0


if __name__ == "__main__":
    sys.exit(main())
