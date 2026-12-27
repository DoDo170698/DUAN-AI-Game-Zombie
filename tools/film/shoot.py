"""Films one take of the build for the trailer: like tools/film.cmd, but can end the game after so many seconds.

    python -I tools/film/shoot.py <name> <most seconds> <game options...>
    python -I tools/film/shoot.py small <name> <most seconds> <game options...>          the same take in small, to look at before it is filmed
    python -I tools/film/shoot.py look <name> <most real seconds> <game options...>      only the log of the match, at many times the speed
    python -I tools/film/shoot.py tour <name> <most real seconds> <picture,picture...> <game options...>    pictures of the interface
    python -I tools/film/shoot.py is <all of the above>                                  code 0 when that take lies there already
    python -I tools/film/shoot.py build                                                  version and number of the build

Result: .tmp/film/<name>/film.mp4, film.jsonl (log of the match) and a contact sheet; with -gz-camera also camera.jsonl (shots and
moments in seconds of the film, and where everybody was) and a sheet with a row for each shot. A small take goes to
.tmp/film/look-<name>/, with stills.jpg: three pictures of every shot. The music is left out: cut.py lays it below. The raw
pictures need about 30 MB for every second, so a take also ends when the disk runs low.
"""
import hashlib
import json
import re
import shutil
import struct
import subprocess
import sys
import threading
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / "Builds/Windows/GameZombie_Data"
FF = str(ROOT / ".tools/ffmpeg/bin/ffmpeg.exe")
QUIET = ROOT / ".tmp/locks/quiet"
PATIENCE = 420                                                       # real seconds without a picture: the moment to begin at never came


def build():
    """Version and number of the build. The number changes with every build, the exe itself does not."""
    version = re.search(rb"(?<![\w.])\d+\.\d+\.\d+(?![\w.])", (DATA / "globalgamemanagers").read_bytes())
    number = re.search(r"build-guid=(\w+)", (DATA / "boot.config").read_text(encoding="utf-8", errors="replace"))
    return [version.group().decode() if version else "?", number.group(1) if number else "?"]


def stamp(kind, most, options):
    """Everything that a take depends on: the same again would be the same pictures."""
    camera = options[options.index("-gz-camera") + 1] if "-gz-camera" in options else None
    return {"build": build(), "kind": kind, "most": most, "options": options, "camera": hashlib.md5((ROOT / camera).read_bytes()).hexdigest() if camera else None}


def arguments(name, options, size):
    mode = [] if "-gz-view" in options or "-gz-uitour" in options else ["-gz-walkthrough"]
    return [ROOT / "Builds/Windows/GameZombie.exe", "-logFile", ROOT / f"Logs/film-{name}.log", *mode, "-gz-no-music", "-popupwindow",
            "-screen-width", size[0], "-screen-height", size[1], "-screen-fullscreen", 0, *options]


def start(args):
    """The game with the caches of the project instead of those on drive C."""
    env = subprocess.run(["cmd", "/c", str(ROOT / "tools/_env.cmd"), ">nul", "&", "set"], capture_output=True, text=True, errors="replace", cwd=ROOT).stdout
    return subprocess.Popen(list(map(str, args)), cwd=ROOT, env=dict(line.split("=", 1) for line in env.splitlines() if "=" in line))


def stop(game):
    if game.poll() is None:
        game.kill()                                                  # our own child, nobody else's
        game.wait()


def fresh(name):
    out = ROOT / ".tmp/film" / name
    shutil.rmtree(out, ignore_errors=True)
    out.mkdir(parents=True)
    return out


def cut(*args):
    subprocess.run([sys.executable, "-X", "utf8", "-I", str(ROOT / "tools/film/cut.py"), *map(str, args)], check=True)


def look(name, most, options):
    """A film that never begins: the match runs on at six times the speed."""
    out = fresh(name)
    never = out / "never.json"
    never.write_text('{"from": "99999"}', encoding="utf-8")
    game, begun = start([*arguments(name, options, (640, 360)), "-gz-log", out / "film.jsonl", "-gz-report", out / "report.json", "-gz-camera", never]), time.time()
    while game.poll() is None and time.time() - begun < most and not QUIET.exists():
        time.sleep(1)
    stop(game)
    print(f"{name}: game {game.returncode}, {time.time() - begun:.0f} s, {out / 'film.jsonl'}")
    cut("brief", out / "film.jsonl")


def tour(name, most, wanted, options):
    """The tour of the interface goes on for many minutes; the game is ended as soon as the pictures are there."""
    out, begun = fresh(name), time.time()
    game = start([*arguments(name, ["-gz-uitour", *options], (1920, 1080)), "-gz-shots", out, "-gz-report", out / "report.json"])
    left = set(wanted)
    while left and game.poll() is None and time.time() - begun < most and not QUIET.exists():
        time.sleep(1)
        left = {p for p in left if not (out / f"{p}.png").exists() or time.time() - (out / f"{p}.png").stat().st_mtime < 1}
    stop(game)
    for f in out.glob("*.png"):
        if f.stem not in wanted:
            f.unlink()
    print(f"{name}: {len(wanted) - len(left)} of {len(wanted)} pictures, {time.time() - begun:.0f} s" + (", missing " + " ".join(sorted(left)) if left else ""))
    return len(left) < len(wanted)                                   # a build may not have all of them


def feed(source, sink, over):
    """The encoder reads right behind the game, while the pictures are still in memory: this disk is far too slow to read them back."""
    while not source.exists():
        if over.is_set():
            return sink.close()
        time.sleep(.2)
    with open(source, "rb", buffering=0) as f:
        while True:
            ended = over.is_set()
            piece = f.read(1 << 22)
            if piece:
                sink.write(piece)
            elif ended:
                return sink.close()
            else:
                time.sleep(.05)


def film(name, most, options, small):
    out = fresh(name)
    wav, raw, silent, whole = out / "film.wav", out / "film.mjpeg", out / "silent.mp4", out / "film.mp4"
    args = [*arguments(name, options, (640, 360) if small else (1920, 1080)), "-gz-log", out / "film.jsonl", "-gz-report", out / "report.json", "-gz-film", out]
    if "-gz-camera" in options:
        args += ["-gz-camera-log", out / "camera.jsonl"]
    begun, over = time.time(), threading.Event()
    coder = subprocess.Popen([FF, "-y", "-hide_banner", "-loglevel", "error", "-r", "60", "-f", "mjpeg", "-i", "-", "-vf", "vflip", "-c:v", "libx264", "-preset",
                              "veryfast", "-threads", "2" if small else "4", "-crf", "21" if small else "17", "-g", "60", "-pix_fmt", "yuv420p", str(silent)], stdin=subprocess.PIPE)
    game = start(args)
    feeder = threading.Thread(target=feed, args=(raw, coder.stdin, over))
    feeder.start()
    while game.poll() is None:
        time.sleep(1)
        free = shutil.disk_usage(ROOT).free / 1e9
        if QUIET.exists():                                           # somebody measures: leave at once, film again later
            stop(game)
            over.set()
            feeder.join()
            coder.wait()
            shutil.rmtree(out, ignore_errors=True)
            sys.exit("stopped for .tmp/locks/quiet")
        late = not wav.exists() and time.time() - begun > PATIENCE
        if (wav.exists() and wav.stat().st_size / 192000 >= most) or free < 4 or late:
            stop(game)
            print("the moment to begin at never came" if late else f"ended: {free:.1f} GB free")
    over.set()
    print(f"{name}: game {game.returncode}, {time.time() - begun:.0f} s", flush=True)
    feeder.join()
    coder.wait()
    raw.unlink(missing_ok=True)                                      # up to 2 GB: gone before anything after it can fail
    if coder.returncode or not wav.exists():
        sys.exit(f"{name}: no film, see Logs/film-{name}.log")
    size = wav.stat().st_size - 44
    with open(wav, "r+b") as f:                                      # a game that was ended has not closed its header
        f.write(struct.pack("<4sI4s4sIHHIIHH4sI", b"RIFF", size + 36, b"WAVE", b"fmt ", 16, 1, 2, 48000, 192000, 4, 16, b"data", size))
    for f in (silent, wav):                                          # one long read each, or the busy disk makes it minutes
        with open(f, "rb") as piece:
            while piece.read(1 << 24):
                pass
    frames = subprocess.run([FF.replace("ffmpeg.exe", "ffprobe.exe"), "-v", "error", "-show_entries", "stream=nb_frames", "-of", "csv=p=0", str(silent)],
                            capture_output=True, text=True).stdout.strip()
    print(f"pictures {int(frames or 0) / 60:.2f} s, sound {size / 192000:.2f} s")      # they must agree, slow shots too
    subprocess.run([FF, "-y", "-hide_banner", "-loglevel", "error", "-i", str(silent), "-i", str(wav), "-c:v", "copy", "-af", "apad", "-c:a", "aac", "-b:a", "192k",
                    "-shortest", str(whole)], check=True)            # as long as its pictures, whatever a slow shot did to the sound
    for f in (silent, wav):
        f.unlink()
    print(f"{whole} {whole.stat().st_size / 1e6:.0f} MB, {time.time() - begun:.0f} s")
    # A game that ended by itself before the time is up is fine, one that broke is not worth keeping as done.
    cut("stills" if small else "shots" if (out / "camera.jsonl").exists() else "sheet", whole)


def main(args):
    if args == ["build"]:
        return print(*build())
    asks = args[0] == "is"
    args = args[asks:]
    kind = args[0] if args[0] in ("small", "look", "tour") else "film"
    args = args[kind != "film":]
    name, most, options = args[0], float(args[1]), args[2:]
    folder = {"small": "look-", "look": "log-"}.get(kind, "") + name
    now, note = stamp(kind, most, options), ROOT / ".tmp/film" / folder / "take.json"
    if asks:
        sys.exit(0 if note.exists() and json.loads(note.read_text(encoding="utf-8")) == now else 1)
    if kind == "look":
        look(folder, most, options)
    elif kind == "tour":
        if not tour(folder, most, options[0].split(","), options[1:]):
            sys.exit(1)
    else:
        film(folder, most, options, kind == "small")
    note.write_text(json.dumps(now, ensure_ascii=False), encoding="utf-8")


if __name__ == "__main__":
    main(sys.argv[1:])
