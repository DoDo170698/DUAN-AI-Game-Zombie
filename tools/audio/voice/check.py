"""Máy nghe lại từng câu (Whisper large-v3-turbo, chỉ để kiểm, không vào game) và so với chữ trong lines.json.

    $PY tools/audio/voice/check.py [chuỗi]        nghe mọi lần đọc chưa nghe, chọn lần tốt nhất; ghi .tmp/voice/heard.json và takes.json
    $PY tools/audio/voice/check.py --alone [chuỗi]  nghe lại riêng từng câu chưa đạt
    $PY tools/audio/voice/check.py --report       bảng kết quả, độ dài, đỉnh, LUFS, khoảng cách giữa sáu giọng; không cần mô hình

Tỉ lệ đúng = 1 - số âm tiết sai, thừa, thiếu / số âm tiết. Bản sau hiệu ứng được nghe trước; loa phường và Bầu Sô méo chủ ý,
nên bản sau hiệu ứng hỏng thì nghe bản thô: thô đạt là máy đọc đúng chữ. Dưới 85 % thì đọc lại, tối đa ba lần, giữ lần tốt nhất.
Whisper hay viết "tui" thành "tôi", "nè" thành "này", nên các cặp đó tính là một; đừng dùng số này để nói máy đọc đúng chúng.
"""
import json
import re
import sys
import unicodedata
from pathlib import Path

import numpy as np
from scipy import signal
from scipy.io import wavfile

from build import CAST, CLIPS, RAW, TAKES, WORK, lines, polish, takes
from dsp import PROJECT, SR

HEARD = WORK / "heard.json"
PASS, MOST = .85, 4
DIGITS = "không một hai ba bốn năm sáu bảy tám chín mười".split()
# Hai cách viết của cùng một âm, không phải đọc sai.
SAME = {"dô": "vô", "y": "i", "ok": "ô kê", "alo": "a lô", "zô": "vô", "thiệc": "thiệt", "hôn": "hông", "nhe": "nghe", "ủa": "ủa", "micro": "mi cờ rô",
        "zậy": "vậy", "dậy": "vậy", "tuôi": "tui", "zombie": "dôm bi", "gảy": "gãy",
        "tui": "tôi", "nè": "này"}


def spelling(word):
    """Máy nghe chọn một trong nhiều cách viết của cùng một âm trong giọng Bắc: ch/tr, x/s, d/gi/r."""
    word = re.sub("^tr", "ch", re.sub("^s", "x", re.sub("^r", "d", word)))
    return "d" + word[2:] if word[:2] == "gi" and plain(word[2:3]) in tuple("aeou") else word


def syllables(text):
    words = re.findall(r"\w+", unicodedata.normalize("NFC", text.lower()))
    out = []
    for w in words:
        if w.isdigit() and int(w) <= 10:
            w = DIGITS[int(w)]
        out += [spelling(v) for v in SAME.get(w, w).split()]
    return out


def plain(word):
    return "".join(c for c in unicodedata.normalize("NFD", word.replace("đ", "d")) if not unicodedata.combining(c))


def distances(a, b):
    """Bảng số chỗ sửa giữa mọi phần đầu của a và của b."""
    d = [list(range(len(b) + 1))]
    for i, x in enumerate(a, 1):
        d.append([i])
        for j, y in enumerate(b, 1):
            d[i].append(min(d[i - 1][j] + 1, d[i][j - 1] + 1, d[i - 1][j - 1] + (x != y)))
    return d


def compare(said, heard):
    return max(0.0, 1 - distances(said, heard)[-1][-1] / len(said))


def split(said, heard):
    """Chia các âm nghe được về từng câu, sao cho tổng số chỗ sai ít nhất. Âm gần giống (khác dấu) kéo về đúng câu."""
    cost = [[0] + [10 ** 6] * len(heard)]
    back = []
    for words in said:
        row, came = [], []
        soft = [plain(w) for w in words]
        tables = [distances(words, heard[s:s + 3 * len(words) + 3])[-1] for s in range(len(heard) + 1)]
        softer = [distances(soft, [plain(w) for w in heard[s:s + 3 * len(words) + 3]])[-1] for s in range(len(heard) + 1)]
        for end in range(len(heard) + 1):
            options = [(cost[-1][s] + tables[s][end - s] + .5 * softer[s][end - s], s) for s in range(max(0, end - 3 * len(words) - 3), end + 1)]
            best = min(options)
            row.append(best[0])
            came.append(best[1])
        cost.append(row)
        back.append(came)
    end, out = len(heard), []
    for came in reversed(back):
        out.append(heard[came[end]:end])
        end = came[end]
    return out[::-1]


def clip(line):
    return CLIPS / line["speaker"] / (line["id"] + ".wav")


def listen(part, alone=False):
    """Nghe từng cụm câu của một người, cách nhau nửa giây, vì Whisper tốn như nhau cho 1 giây hay 30 giây. alone: từng câu một."""
    from faster_whisper import WhisperModel
    model = WhisperModel(str(PROJECT / ".tools/tts/models/whisper-turbo"), device="cpu", compute_type="int8", cpu_threads=6, local_files_only=True)

    def ears(items):
        """[(câu, tiếng)] -> [(câu, đúng, đúng không kể dấu, chữ nghe được)]"""
        while items:
            group, seconds = [], 0
            while items and (not group or not alone and items[0][0]["speaker"] == group[0][0]["speaker"] and seconds + len(items[0][1]) / SR + .5 < 27):
                group.append(items.pop(0))
                seconds += len(group[-1][1]) / SR + .5
            x = np.concatenate([np.pad(x, (0, SR // 2)) for _, x in group])
            x = np.pad(signal.resample_poly(x, 1, 3), 4800).astype(np.float32)
            parts, _ = model.transcribe(x, language="vi", beam_size=5, temperature=0, condition_on_previous_text=False, without_timestamps=True)
            said = [syllables(line["say"]) for line, _ in group]
            for (line, _), words, text in zip(group, said, split(said, syllables(" ".join(p.text for p in parts)))):
                yield line, compare(words, text), compare([plain(w) for w in words], [plain(w) for w in text]), " ".join(text)

    def judge(items):
        """[(câu, lần, tiếng)] -> ghi điểm của từng lần đọc."""
        for (line, take, _), (_, right, toneless, text) in zip(list(items), ears([(line, x) for line, _, x in items])):
            yield line, take, right, toneless, text

    heard = json.loads(HEARD.read_text(encoding="utf-8")) if HEARD.exists() else {}
    chosen, new = takes(), []
    for line in lines(part):
        state = chosen.setdefault(line["id"], {"take": 0, "tried": {}})
        for take in range(MOST):
            done = str(take) in state["tried"] and not (alone and max(state["tried"].values()) < PASS)
            if not done and (RAW / f"{line['id']}__{take}.npz").exists():
                new.append((line, take, polish(line, take)))

    def note(line, take, right, toneless, text):
        state, entry = chosen[line["id"]], heard.setdefault(line["id"], {})
        state["tried"][str(take)] = round(right, 3)
        best = max(state["tried"].values())
        if right >= best:
            state["take"] = take
            heard[line["id"]] = {"final": best, "toneless": round(toneless, 3), "heard": text}
        state["redo"] = best < PASS and len(state["tried"]) < MOST
        print(f"{line['id']} lần {take} {right:.0%}  {text}", flush=True)
        HEARD.write_text(json.dumps(heard, ensure_ascii=False, indent=1), encoding="utf-8")
        TAKES.write_text(json.dumps(chosen, ensure_ascii=False, indent=1), encoding="utf-8")

    # Người và bộ đàm phải nghe ra được sau hiệu ứng. Loa phường và Bầu Sô hỏng thì nghe bản thô.
    bare = []
    for line, take, right, toneless, text in judge(new):
        if right < PASS and line["speaker"] in ("Ward", "Showman"):
            bare.append((line, take, np.load(RAW / f"{line['id']}__{take}.npz")["x"].astype(float)))
        else:
            note(line, take, right, toneless, text)
    for result in judge(bare):
        note(*result)
    print(f"== nghe {len(new)} lần đọc, còn {sum(x.get('redo', False) for x in chosen.values())} câu nên đọc lại", flush=True)


def pitch_of(x):
    """Cao độ trung vị, Hz, bằng tự tương quan trên các đoạn hữu thanh."""
    x = signal.resample_poly(x, 1, 6)
    rate, n, found = SR // 6, 320, []
    for at in range(0, len(x) - n, n // 2):
        w = x[at:at + n] - x[at:at + n].mean()
        c = np.correlate(w, w, "full")[n - 1:]
        a, b = rate // 400, rate // 70
        k = a + c[a:b].argmax()
        if c[0] > 1e-3 and c[k] > .5 * c[0]:
            found.append(rate / k)
    return np.median(found) if found else 0


def spectrum(x):
    f, p = signal.welch(x, SR, nperseg=2048)
    edges = 150 * 2 ** (np.arange(0, 17) / 3)
    v = np.array([10 * np.log10(p[(f >= a) & (f < b)].mean() + 1e-14) for a, b in zip(edges[:-1], edges[1:])])
    return v - v.mean()


def report():
    import pyloudnorm
    meter = pyloudnorm.Meter(SR, block_size=.2)
    heard, chosen = json.loads(HEARD.read_text(encoding="utf-8")) if HEARD.exists() else {}, takes()
    size = wrong = 0
    voices = {}
    print(f"{'người':9}{'giọng':6}{'câu':>4}{'nghe':>5}{'đạt':>5}{'đọc lại':>8}{'đúng TB':>9}{'không dấu':>10}{'dài nhất/hạn':>14}{'đỉnh':>7}{'LUFS':>14}{'cao độ':>8}")
    for who in CAST:
        own = [x for x in lines() if x["speaker"] == who and clip(x).exists()]
        if not own:
            continue
        good, scores, soft, peak, loud, rate = 0, [], [], -99, [], 0
        sound = []
        for x in own:
            y = wavfile.read(clip(x))[1] / 32768
            size += clip(x).stat().st_size
            rate = max(rate, len(y) / SR / x["maxSeconds"])
            peak = max(peak, 20 * np.log10(np.abs(y).max()))
            loud.append(meter.integrated_loudness(y))
            sound.append(y)
            tried = chosen.get(x["id"], {})
            if x["id"] in heard:
                best = tried["tried"][str(tried["take"])] if str(tried["take"]) in tried["tried"] else 0
                scores.append(best)
                soft.append(heard[x["id"]]["toneless"])
                good += best >= PASS
        again = sum(len(chosen.get(x["id"], {}).get("tried", {})) > 1 or chosen.get(x["id"], {}).get("redo", False) for x in own)
        wrong += len(scores) - good
        joined = np.concatenate(sound)
        voices[who] = (pitch_of(joined[:40 * SR]), spectrum(joined))
        print(f"{who:9}{CAST[who][0]:6}{len(own):4}{len(scores):5}{good:5}{again:8}{np.mean(scores or [0]):9.0%}{np.mean(soft or [0]):10.0%}{rate:14.0%}{peak:7.1f}"
              f"{min(loud):7.1f}..{max(loud):5.1f}{voices[who][0]:7.0f}")
    print(f"tổng {size / 1e6:.1f} MB, {wrong} câu chưa đạt")
    people = [w for w in voices if w[1:].isdigit()]
    print("\nKhoảng cách giữa hai giọng: chênh phổ (dB) / chênh cao độ (nửa cung)")
    for i, a in enumerate(people):
        print("  ".join(f"{a}-{b} {np.abs(voices[a][1] - voices[b][1]).mean():.1f}/{abs(12 * np.log2(voices[a][0] / voices[b][0])):.1f}" for b in people[i + 1:]))
    for x in lines():
        if (t := chosen.get(x["id"])) and x["id"] in heard and max(t["tried"].values()) < PASS:
            print(f"{x['id']} {max(t['tried'].values()):.0%}  «{x['say']}» nghe thành «{heard[x['id']]['heard']}»")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    words = [a for a in sys.argv[1:] if not a.startswith("--")]
    report() if "--report" in sys.argv else listen(words[0] if words else "", "--alone" in sys.argv)
