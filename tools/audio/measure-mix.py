"""Đo bản trộn ghi bằng -gz-record-mix.

    python -I tools/audio/measure-mix.py <tệp.wav> [--since HH:MM:SS] [--rate 48000]

In LUFS tích hợp, dải động, true peak, LUFS ngắn hạn (3 s) cao nhất và thấp nhất, số lần chạm trần limiter, rồi mức
từng giây. --since là giờ trong dòng log "Recording the mix since ..."; có nó thì cột giờ khớp với log.
Tệp còn dở (game bị tắt ngang, phần đầu WAV để trống) vẫn đọc được, coi là 16-bit stereo ở --rate.
"""
import argparse
import datetime
import re
import subprocess
import sys
import wave
from pathlib import Path

import numpy as np

FFMPEG = next((Path(__file__).resolve().parents[2] / ".tools/ffmpeg").rglob("ffmpeg.exe"))
CEILING = 0.955             # Limiter.Ceiling trong MasterLimiter.cs
SAME_HIT = 0.12             # chạm cách nhau ít hơn thời gian nhả của limiter là một lần
HEADER = 44


def to_db(x):
    return 20 * np.log10(np.maximum(x, 1e-6))


def loudness(source):
    """[(giây, tức thời, ngắn hạn)], tích hợp, dải động, true peak."""
    out = subprocess.run([str(FFMPEG), "-hide_banner", "-nostats", "-threads", "1", *source, "-af", "ebur128=peak=true:framelog=info", "-f", "null", "-"],
                         capture_output=True, check=True).stderr.decode("utf-8", "replace")
    frames = [tuple(map(float, m)) for m in re.findall(r"t:\s*([\d.]+)\s+TARGET.*?M:\s*(-?[\d.]+|nan|-inf)\s+S:\s*(-?[\d.]+|nan|-inf)", out)]
    summary = out[out.rindex("Summary:"):]
    number = lambda key: float(re.search(key + r":\s*(-?[\d.]+|-inf|nan)", summary)[1])
    return frames, number("I"), number("LRA"), number("Peak")


def main():
    parser = argparse.ArgumentParser(description="Đo bản trộn cuối")
    parser.add_argument("file", type=Path)
    parser.add_argument("--since", type=lambda s: datetime.datetime.strptime(s.split(".")[0], "%H:%M:%S"))
    parser.add_argument("--rate", type=int, default=48000)
    args = parser.parse_args()

    with open(args.file, "rb") as f:
        complete = f.read(4) == b"RIFF"
    if complete:
        with wave.open(str(args.file)) as w:
            rate, channels, width = w.getframerate(), w.getnchannels(), w.getsampwidth()
        if width != 2:
            sys.exit("Chỉ đọc WAV 16-bit.")
        source = ["-i", str(args.file)]
    else:
        rate, channels = args.rate, 2
        source = ["-f", "s16le", "-ar", str(rate), "-ch_layout", "stereo", "-skip_initial_bytes", str(HEADER), "-i", str(args.file)]
        print("Cảnh báo: phần đầu WAV chưa ghi (game bị tắt ngang); đọc như 16-bit stereo", rate, "Hz.")
    count = (args.file.stat().st_size - HEADER) // 2 // channels
    if count < rate // 2:
        sys.exit("Tệp ngắn hơn 0,5 giây.")
    samples = np.memmap(args.file, "<i2", "r", HEADER, (count, channels))

    limit = round(CEILING * 32767) - 1
    rows, hits, last = [], [], -1e9
    for start in range(0, count, rate):
        block = np.abs(samples[start:start + rate].astype(np.int32))
        peaks = block.max(1)
        before = len(hits)
        for at in np.flatnonzero(peaks >= limit) + start:
            if at - last > SAME_HIT * rate:
                hits.append(at)
            last = at
        rows.append((to_db(peaks.max() / 32768), to_db(np.sqrt(np.mean(np.square(block / 32768)))), len(hits) - before))

    frames, integrated, spread, peak = loudness(source)
    short = [(s, t) for t, _, s in frames if t >= 3 and np.isfinite(s) and s > -100]
    clock = lambda second: (args.since + datetime.timedelta(seconds=second)).strftime("%H:%M:%S") if args.since else f"{int(second) // 60:02d}:{int(second) % 60:02d}"
    print(f"Tệp                  {args.file.name}, {count / rate:.1f} s, {rate} Hz, {channels} kênh")
    print(f"LUFS tích hợp        {integrated:.1f}")
    print(f"Dải động LRA         {spread:.1f} LU")
    print(f"True peak            {peak:.1f} dBTP")
    if short:
        print("LUFS ngắn hạn        cao nhất {:.1f} lúc {}, thấp nhất {:.1f} lúc {}".format(max(short)[0], clock(max(short)[1]), min(short)[0], clock(min(short)[1])))
    print(f"Chạm trần limiter    {len(hits)} lần ({len(hits) / (count / rate / 60):.1f} lần/phút), trần {to_db(CEILING):.1f} dBFS")
    print(f"\n{'lúc':>8} {'đỉnh':>7} {'RMS':>7} {'M max':>7} {'S':>7}  chạm trần")
    for second, (top, rms, touched) in enumerate(rows):
        inside = [f for f in frames if second < f[0] <= second + 1] if len(frames) < 600 else frames[second * 10:second * 10 + 10]
        m, s = (max(f[1] for f in inside), inside[-1][2]) if inside else (float("nan"), float("nan"))
        print(f"{clock(second):>8} {top:7.1f} {rms:7.1f} {m:7.1f} {s:7.1f}  {touched or ''}")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
