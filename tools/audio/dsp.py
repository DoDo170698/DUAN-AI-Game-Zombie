"""Hàm xử lý tín hiệu dùng chung cho tools/audio. Mọi tín hiệu là float64, dạng (n,) hoặc (n, 2), 48 kHz."""
import subprocess
from pathlib import Path

import numpy as np
from scipy import signal
from scipy.io import wavfile

SR = 48000
PROJECT = Path(__file__).resolve().parents[2]
FFMPEG = PROJECT / ".tools/ffmpeg/bin/ffmpeg.exe"


def db(value):
    return 10 ** (value / 20)


def load(path, start=0.0, end=None, mono=True):
    """Giải mã bằng ffmpeg sang 48 kHz; trả về đoạn [start, end) giây."""
    args = [str(FFMPEG), "-v", "error", "-threads", "1", "-i", str(path), "-ac", "1" if mono else "2",
            "-ar", str(SR), "-f", "f32le", "-"]
    raw = subprocess.run(args, capture_output=True, check=True).stdout
    x = np.frombuffer(raw, "<f4").astype(float)
    if not mono:
        x = x.reshape(-1, 2)
    return x[int(start * SR):None if end is None else int(end * SR)].copy()


def fade(x, attack=0.002, release=0.02):
    x = x.copy()
    a, r = min(len(x), int(attack * SR)), min(len(x), int(release * SR))
    shape = (-1,) + (1,) * (x.ndim - 1)
    if a:
        x[:a] *= (0.5 - 0.5 * np.cos(np.linspace(0, np.pi, a))).reshape(shape)
    if r:
        x[-r:] *= (0.5 + 0.5 * np.cos(np.linspace(0, np.pi, r))).reshape(shape)
    return x


def band(x, low=None, high=None, order=2):
    if low and high:
        sos = signal.butter(order, [low, high], "band", fs=SR, output="sos")
    elif low:
        sos = signal.butter(order, low, "high", fs=SR, output="sos")
    else:
        sos = signal.butter(order, high, "low", fs=SR, output="sos")
    return signal.sosfilt(sos, x, axis=0)


def band_loop(x, low=None, high=None, order=2):
    """Lọc một vòng lặp mà không tạo nhịp quá độ ở điểm nối: lọc hai vòng, lấy vòng sau."""
    return band(np.concatenate([x, x]), low, high, order)[len(x):]


def speed(x, factor):
    """Đổi cao độ và độ dài cùng lúc (như băng từ). factor < 1: trầm và dài hơn."""
    n = int(len(x) / factor)
    at = np.arange(n) * factor
    if x.ndim == 1:
        return np.interp(at, np.arange(len(x)), x)
    return np.stack([np.interp(at, np.arange(len(x)), x[:, c]) for c in range(x.shape[1])], 1)


def trim(x, threshold=-45, pre=0.003, post=0.03):
    level = np.abs(x) if x.ndim == 1 else np.abs(x).max(1)
    over = np.flatnonzero(level > level.max() * db(threshold))
    return x[max(0, over[0] - int(pre * SR)):over[-1] + int(post * SR)]


def onset(x, threshold=-30, pre=0.001):
    """Chỉ bỏ phần trước cú đánh, giữ nguyên đuôi tự nhiên."""
    level_ = np.abs(x)
    return x[max(0, int(np.argmax(level_ > level_.max() * db(threshold))) - int(pre * SR)):]


def whole_periods(x, low, high):
    """Độ dài (giây) trong [low, high] mà tín hiệu giống chính nó nhất: vòng lặp khớp chu kỳ."""
    hop = SR // 100
    frames = np.stack([x[k:k + 2048] for k in range(0, len(x) - 2048, hop)]) * np.hanning(2048)
    s = np.log(np.abs(np.fft.rfft(frames))[:, 8:340] + 1e-3)
    s -= s.mean(0)
    n = len(s)
    lags = range(int(low * 100), min(int(high * 100), n - 150))
    return max(lags, key=lambda k: (s[:150] * s[k:k + 150]).sum()) / 100


def mix(*parts):
    """parts: (tín hiệu, giây bắt đầu, dB)."""
    n = max(int(at * SR) + len(x) for x, at, _ in parts)
    stereo = any(x.ndim == 2 for x, _, _ in parts)
    out = np.zeros((n, 2) if stereo else n)
    for x, at, gain in parts:
        if stereo and x.ndim == 1:
            x = np.stack([x, x], 1)
        i = int(at * SR)
        out[i:i + len(x)] += x * db(gain)
    return out


def pan(x, position):
    angle = (position + 1) * np.pi / 4
    return np.stack([x * np.cos(angle), x * np.sin(angle)], 1)


def reverb(x, rng, seconds=1.2, wet=-14, low=200, high=5000, predelay=0.02):
    """Vang nhiễu suy giảm; giữ mono/stereo của đầu vào."""
    n = int(seconds * SR)
    def tail(y):
        impulse = band(rng.standard_normal(n), low, high) * np.exp(-6.9 * np.arange(n) / n)
        impulse /= np.sqrt((impulse ** 2).sum())
        return signal.fftconvolve(y, np.concatenate([np.zeros(int(predelay * SR)), impulse]))
    w = tail(x) if x.ndim == 1 else np.stack([tail(x[:, 0]), tail(x[:, 1])], 1)
    out = w * db(wet)
    out[:len(x)] += x
    return out


def loop(x, seconds, overlap):
    """Cắt `seconds` giây và ghép chéo đuôi vào đầu, đẳng công suất: điểm nối liền mạch."""
    n, o = int(round(seconds * SR)), int(overlap * SR)
    assert len(x) >= n + o, f"nguồn ngắn: {len(x) / SR:.2f}s < {seconds + overlap:.2f}s"
    out = x[:n].copy()
    t = np.linspace(0, np.pi / 2, o)
    if x.ndim == 2:
        t = t[:, None]
    out[:o] = x[:o] * np.sin(t) + x[n:n + o] * np.cos(t)
    return out


def wrap(x, seconds):
    """Gập đuôi vượt quá độ dài vòng lặp về đầu (cho nhạc và vang tổng hợp)."""
    n = int(round(seconds * SR))
    out = np.zeros((n,) + x.shape[1:])
    for i in range(0, len(x), n):
        part = x[i:i + n]
        out[:len(part)] += part
    return out


def rms(x):
    """RMS lớn nhất theo cửa sổ 50 ms, dBFS: gần với độ to nghe được của âm ngắn."""
    mono = x if x.ndim == 1 else np.sqrt((x ** 2).mean(1))
    w = min(len(mono), int(0.05 * SR))
    if len(mono) > 10 * SR:                       # tích chập trực tiếp mất nhiều phút với một vòng nền dài
        total = np.concatenate([[0], np.cumsum(mono ** 2)])
        power = (total[w:] - total[:-w]).max() / w
    else:
        power = np.convolve(mono ** 2, np.ones(w) / w, "valid").max()
    return 10 * np.log10(power + 1e-12)


def level(x, target, ceiling=-1.0):
    """Chuẩn hoá RMS ngắn hạn về `target` dBFS; đỉnh vượt trần thì nén mềm."""
    x = x - x.mean(0)
    x = x * db(target - rms(x))
    top, knee = db(ceiling), db(ceiling) * 0.6
    a = np.abs(x)
    soft = knee + (top - knee) * np.tanh((a - knee) / (top - knee))
    return np.where(a > knee, np.sign(x) * soft, x)


def save(path, x):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    assert np.isfinite(x).all() and np.abs(x).max() <= 1.0, path.name
    dither = np.random.default_rng(1).triangular(-1, 0, 1, x.shape)
    wavfile.write(path, SR, np.round(np.clip(x * 32767 + dither, -32768, 32767)).astype(np.int16))
