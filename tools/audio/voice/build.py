"""Giọng nói trong game: đọc lines.json, cho máy đọc bằng Supertonic 3, hậu kỳ theo người nói, ghi WAV 48 kHz mono.

    source tools/audio/voice/env.sh
    $PY tools/audio/voice/build.py tts [chuỗi]     bản thô vào .tmp/voice/raw (bỏ qua câu đã có và không đổi)
    $PY tools/audio/voice/build.py mix [chuỗi]     hậu kỳ bản được chọn vào .tmp/voice/clips/<Speaker>/<id>.wav
    $PY tools/audio/voice/check.py                 máy nghe lại; câu hỏng được ghi vào .tmp/voice/takes.json
    $PY tools/audio/voice/build.py redo [tên,tên]  đọc thêm một lần các câu hỏng (của những dịp này) với hạt giống khác; rồi check, rồi mix

Mười giọng dựng sẵn không tên người. Cùng lines.json, cùng lần đọc thì ra cùng tệp.
"""
import json
import subprocess
import sys
import zlib
from pathlib import Path

import numpy as np
from scipy import signal

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from dsp import FFMPEG, PROJECT, SR, band, db, fade, mix, reverb, save  # noqa: E402

WORK = PROJECT / ".tmp/voice"
RAW, CLIPS, TAKES = WORK / "raw", WORK / "clips", WORK / "takes.json"
MODEL = PROJECT / ".tools/tts/models/supertonic-3"
STEPS = 12

# Người nói: giọng, nửa cung thêm vào, tốc độ khi (hét, gọi, nói, thầm).
CAST = {
    "S1": ("M3", 0.0, (1.25, 1.22, 1.15, 1.10)),
    "S2": ("F5", 0.0, (1.25, 1.22, 1.15, 1.10)),
    "S3": ("M1", 0.0, (1.27, 1.24, 1.17, 1.10)),
    "S4": ("M5", -0.7, (1.20, 1.15, 1.08, 1.05)),
    "S5": ("F2", 0.5, (1.30, 1.27, 1.22, 1.12)),
    "S6": ("M4", 1.5, (1.30, 1.27, 1.20, 1.12)),
    "Ward": ("F3", 0.0, (1.05,) * 4),
    "Radio": ("F4", 0.0, (1.15, 1.13, 1.08, 1.05)),
    "Showman": ("M2", 0.0, (1.08, 1.03, 1.00, 0.95)),
}
EFFORTS = ("hét", "gọi", "nói", "thầm")
LOUDNESS = {"hét": -16, "gọi": -18, "nói": -20, "thầm": -25}      # LUFS; trong trận câu hét phải hơn câu nói
FASTEST = 1.5
# Độ rè của loa phường, 06-loi-thoai.md mục 3.
WEAR = {1: .10, 2: .15, 3: .20, 4: .35, 5: .35, 6: .35, 7: .60, 8: .68, 9: .75, 10: .80, 11: .90, 12: .30}
# Câu Bầu Sô nhại giọng: nửa cung, có kéo theo khoang miệng không.
MIMICRY = {"VO_Showman_LureVoice_01": (6.0, True), "VO_Showman_LureVoice_02": (2.5, False), "VO_Showman_LureVoice_03": (-2.0, False), "VO_Showman_LureVoice_04": (4.0, True)}
TAIL = {"Ward": .45, "Radio": .22, "Showman": .50}                 # phần đuôi của loa, tính vào maxSeconds


def lines(part=""):
    return [x for x in json.loads((HERE / "lines.json").read_text(encoding="utf-8")) if part in x["id"]]


def effort(line):
    return line["tone"].split(",")[0].split(";")[0].strip()


def takes():
    return json.loads(TAKES.read_text(encoding="utf-8")) if TAKES.exists() else {}


def ears(x):
    """RMS trượt 10 ms."""
    w = int(.01 * SR)
    return np.sqrt(np.convolve(x ** 2, np.ones(w) / w, "same"))


def trim(x):
    """Bỏ im lặng hai đầu, chừa 15 ms trước tiếng đầu và 60 ms sau tiếng cuối."""
    e = ears(x)
    on = np.flatnonzero(e > e.max() * db(-32))
    return fade(x[max(0, on[0] - int(.015 * SR)):on[-1] + int(.06 * SR)], .006, .04)


# ---------------------------------------------------------------- máy đọc

def speak(wanted):
    from supertonic import TTS
    engine, styles = None, {}
    for line, take in wanted:
        name, who = line["id"], line["speaker"]
        voice = "M2" if name == "VO_Ward_Announce_11" else CAST[who][0]
        path = RAW / f"{name}__{take}.npz"
        speed = CAST[who][2][EFFORTS.index(effort(line))] * (.94 if take % 3 == 2 else 1)
        key = json.dumps([line["say"], voice, speed, STEPS, line["maxSeconds"]], ensure_ascii=False)
        if path.exists() and str(np.load(path)["key"]) == key:
            continue
        if engine is None:
            engine = TTS(model_dir=MODEL, auto_download=False, intra_op_num_threads=4)
        style = styles.setdefault(voice, engine.get_voice_style(voice))
        room = line["maxSeconds"] - TAIL.get(who, 0)
        for _ in range(3):
            np.random.seed(zlib.crc32(name.encode()) + 7919 * take)
            wave, seconds = engine.synthesize(line["say"], voice_style=style, lang="vi", total_steps=STEPS, speed=speed)
            x = trim(signal.resample_poly(wave[0][:int(seconds[0] * engine.sample_rate)].astype(float), 160, 147))
            if len(x) / SR <= room or speed >= FASTEST:
                break
            speed = min(FASTEST, speed * len(x) / SR / room * 1.03)
        path.parent.mkdir(parents=True, exist_ok=True)
        np.savez(path, x=x.astype(np.float32), key=key, speed=speed)
        print(f"{name} lần {take}  {voice} x{speed:.2f}  {len(x) / SR:.2f}/{line['maxSeconds']} s", flush=True)


# ---------------------------------------------------------------- hậu kỳ

def pitch(x, semitones, mouth=False):
    """Đổi cao độ, giữ độ dài; mouth: khoang miệng đổi theo, thành người khác."""
    if abs(semitones) < .05:
        return x
    f = f"rubberband=pitch={2 ** (semitones / 12):.5f}:pitchq=quality:formant={'shifted' if mouth else 'preserved'}:transients=smooth"
    out = subprocess.run([str(FFMPEG), "-v", "error", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-", "-af", f, "-f", "f32le", "-"],
                         input=np.pad(x, (0, SR // 10)).astype("<f4").tobytes(), capture_output=True, check=True).stdout
    return np.frombuffer(out, "<f4").astype(float)


def squeeze(x, threshold, ratio, attack=.004, release=.09):
    """Nén: phần vượt ngưỡng (dB dưới mức to nhất) chỉ còn 1/ratio."""
    e = ears(x)
    top = e.max() * db(-threshold)
    want = np.minimum(1, (top / np.maximum(e, 1e-9)) ** (1 - 1 / ratio))
    step = 48
    slow, g = want[::step].copy(), 1.0
    for i, w in enumerate(slow):
        g += (w - g) * (1 - np.exp(-step / SR / (attack if w < g else release)))
        slow[i] = g
    return x * np.interp(np.arange(len(x)), np.arange(len(slow)) * step, slow)


def shelf(x, f, gain):
    """Nâng (hạ) phần trên f."""
    return x + (db(gain) - 1) * band(x, f, None, 1)


def whispered(x, share, rng):
    """Thay một phần giọng bằng hơi: giữ hình phổ, bỏ dao động dây thanh."""
    _, _, z = signal.stft(x, SR, nperseg=1024, noverlap=768)
    shape = np.sqrt(signal.convolve2d(np.abs(z) ** 2, np.ones((9, 1)) / 9, "same"))
    _, air = signal.istft(shape * np.exp(2j * np.pi * rng.random(z.shape)), SR, nperseg=1024, noverlap=768)
    air = band(np.resize(air, len(x)), 500, None)
    air *= np.sqrt((x ** 2).mean() / (air ** 2).mean())
    return (1 - share) * band(x, 200, None) + share * 1.3 * air


def sigh(rng, seconds):
    """Hơi thở ra cuối câu."""
    n = int(seconds * SR)
    x = rng.standard_normal(n)
    return (band(x, 450, 1300) + .5 * band(x, 1700, 4000)) * np.sin(np.pi * np.linspace(0, 1, n) ** .45) ** 1.4


def person(x, line, rng):
    """Sát mặt, khô. Người máy đọc bình thản, nên sức hét làm bằng cao độ, độ sáng, nén và nhấn đầu câu."""
    how, who = effort(line), line["speaker"]
    x = pitch(x, CAST[who][1] + {"hét": 1.3, "gọi": .6, "nói": 0, "thầm": -.4}[how])
    x = band(x, 85, None)
    if how == "thầm":
        return shelf(squeeze(whispered(x, .5, rng), 12, 2), 3000, 2)
    urgent = {"hét": 1, "gọi": .6, "nói": 0}[how]
    clock = np.arange(len(x)) / SR
    x = x * db(3 * urgent * np.exp(-clock / .30))
    x = shelf(band(x, 85 + 70 * urgent, None), 1300, 4.5 * urgent)
    x = squeeze(x, 10, 1.6 + 1.6 * urgent)
    if urgent == 1:                                                       # cổ họng căng: méo rất nhẹ
        x = np.tanh(1.6 * x / np.abs(x).max())
    room = line["maxSeconds"] - len(x) / SR
    if any(w in line["tone"] for w in ("thở", "hụt hơi")) and room > .30:
        breath = sigh(rng, min(.45, room - .05))
        x = np.concatenate([x, breath / np.abs(breath).max() * np.abs(x).max() * db(-17)])
    return x


def ward(x, line, rng):
    """Loa nén trên cột: dải hẹp, họng loa cộng hưởng, vọng hai nhịp trong hẻm; rè tăng theo chặng."""
    number = int(line["id"][-2:])
    wear = WEAR[number]
    x = pitch(x, {10: -1.0, 11: 0}.get(number, 0))
    if wear > .3:                                                         # băng nhão
        clock = np.arange(len(x)) / SR
        sway = .0045 * wear * np.sin(2 * np.pi * .9 * clock) + .0010 * wear * np.sin(2 * np.pi * 6.3 * clock)
        x = np.interp(clock + sway, clock, x)
    x = squeeze(x, 14, 4)
    x = band(x / np.abs(x).max(), 300, 3400, 4)
    x = x + .8 * band(x, 850, 1250) + .5 * band(x, 1900, 2500)
    drive = 1.4 + 4 * wear
    x = np.tanh(drive * x / np.abs(x).max() + .25 * wear) / drive
    if wear > .5:                                                         # hụt tiếng, không quá 45 ms để chữ còn nghe ra
        gate = np.ones(len(x))
        for at in rng.integers(0, len(x), int(len(x) / SR * 3 * wear)):
            gate[at:at + int(rng.uniform(.015, .045) * SR)] = .15
        x = x * signal.lfilter([.01], [1, -.99], gate)
    n = len(x) + int(TAIL["Ward"] * SR)
    out = mix((x, 0, 0), (band(x, 350, 2400), .19, -11), (band(x, 400, 1700), .43, -17))[:n]
    level = np.sqrt((x ** 2).mean())
    hiss = band(rng.standard_normal(len(out)), 500, 3200) * level * db(-30 + 12 * wear)
    hum = sum(np.sin(2 * np.pi * 50 * k * np.arange(len(out)) / SR) / k for k in (3, 5, 7, 9)) * level * db(-30 + 8 * wear)
    if number == 11:
        clock = np.arange(len(out)) / SR
        out = out + np.sin(2 * np.pi * 1240 * clock + 2 * np.sin(2 * np.pi * .7 * clock)) * level * db(-17) * np.clip(np.sin(2 * np.pi * .23 * clock), 0, 1)
    return band(out + hiss + hum, 280, 3600, 2)


def radio(x, line, rng):
    """Bộ đàm: nén mạnh, dải hẹp, nhiễu nền, tiếng bấm nút đầu và cuối."""
    x = squeeze(x, 18, 5)
    x = np.tanh(2.2 * band(x / np.abs(x).max(), 380, 2900, 4))
    if line["bark"] == "RadioLost":
        x = x * np.linspace(1, .45, len(x))
    level = np.sqrt((x ** 2).mean())
    x = np.pad(x, (int(.06 * SR), int(.05 * SR)))
    lost = 10 if line["bark"] == "RadioLost" else 0
    x = x + band(rng.standard_normal(len(x)), 500, 2900) * level * db(-24 + np.linspace(0, lost, len(x)))
    n = int(.012 * SR)
    click = band(rng.standard_normal(n), 700, 3000) * np.exp(-np.arange(n) / n * 5)
    tail = band(rng.standard_normal(int(.10 * SR)), 600, 2900) * np.linspace(1, .3, int(.10 * SR))
    return mix((x, 0, 0), (click / np.abs(click).max() * level * 3, .004, 0), (tail * level * 1.6, len(x) / SR, 0))


def showman(x, line, rng):
    """Loa kéo karaoke: micro sát miệng, dội, vang, hú rít nhẹ. Rage thì vỡ tiếng."""
    how, bark = effort(line), line["bark"]
    shift, mouth = MIMICRY.get(line["id"], ({"hét": 1.0, "gọi": .4, "nói": -.4, "thầm": -.8}[how], False))
    x = pitch(x, shift, mouth)
    if how == "thầm":
        x = whispered(x, .35, rng)
    clock = np.arange(len(x)) / SR
    if line["id"] == "VO_Showman_Hurt_02":
        x = x * (1 - .5 * (np.sin(2 * np.pi * 17 * clock) > .2))          # run theo dòng điện
    if bark == "Death":
        x = x * np.linspace(1, .35, len(x))
    x = shelf(squeeze(x, 14, 3), 180, -2)
    drive = {"Rage": 5.0, "Hurt": 3.2, "Chorus": 2.4, "SpeakerDown": 2.2}.get(bark, 1.4)
    x = np.tanh(drive * x / np.abs(x).max()) / np.tanh(drive)
    if bark == "Rage":                                                    # màng loa rách
        x = .75 * x + .5 * band(np.sign(x) * np.abs(x) ** .3, 900, 4500) * (np.abs(x) > .25)
    n = len(x) + int(TAIL["Showman"] * SR)
    out = mix((x, 0, 0), (band(x, 250, 4500), .17, -13), (band(x, 300, 3500), .34, -19))
    out = reverb(out, rng, 1.3, -15, 200, 5000, .03)[:n]
    clock = np.arange(len(out)) / SR
    howl = np.sin(2 * np.pi * (1630 * clock + 1.5 * np.sin(2 * np.pi * .5 * clock)))
    follow = signal.lfilter([.0002], [1, -.9998], np.pad(np.abs(x), (0, len(out) - len(x))))
    out = out + howl * follow * db(-19 if bark == "Rage" else -29)
    return band(out, 110, 9000)


def finish(x, line):
    """Độ lớn theo sức nói, đỉnh -1,5 dBFS bằng giới hạn mềm."""
    import pyloudnorm
    x = x[:int(line["maxSeconds"] * SR)]
    x = fade(x - x.mean(), .004, .05 if line["speaker"][0] == "S" and line["speaker"] != "Showman" else .15)
    meter = pyloudnorm.Meter(SR, block_size=.2)
    target = LOUDNESS[effort(line)] if line["speaker"] in CAST and line["speaker"][1:].isdigit() else -17
    top = db(-1.5)
    for _ in range(4):
        x = x * db(np.clip(target - meter.integrated_loudness(x), -40, 40))
        a, knee = np.abs(x), top * .6
        x = np.where(a > knee, np.sign(x) * (knee + (top - knee) * np.tanh((a - knee) / (top - knee))), x)
    return x


def polish(line, take):
    x = np.load(RAW / f"{line['id']}__{take}.npz")["x"].astype(float)
    rng = np.random.default_rng(zlib.crc32(line["id"].encode()))
    return finish({"Ward": ward, "Radio": radio, "Showman": showman}.get(line["speaker"], person)(x, line, rng), line)


def main():
    what, part, chosen = sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else "", takes()
    if what == "redo":
        wanted = [x for x in lines() if chosen.get(x["id"], {}).get("redo") and (not part or x["bark"] in part.split(","))]
        speak([(x, next(t for t in range(99) if not (RAW / f"{x['id']}__{t}.npz").exists())) for x in wanted])
        return
    wanted = [(x, chosen.get(x["id"], {}).get("take", 0)) for x in lines(part)]
    if what == "tts":
        speak(wanted)
    for line, take in wanted if what == "mix" else ():
        save(CLIPS / line["speaker"] / (line["id"] + ".wav"), polish(line, take))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
