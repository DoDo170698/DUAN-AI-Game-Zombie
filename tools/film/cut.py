"""Cuts a trailer: scenes, words and our own music from one JSON list, to H.264 1080p60.

    python -I tools/film/cut.py <list.json>                 writes the film named by "out"
    python -I tools/film/cut.py <list.json> check           also .look_1.jpg ...: first, middle and last picture of every cut, and what is wrong with them
    python -I tools/film/cut.py <list.json> look [check]    the same from the small takes (LOOK=1), to .look.mp4
    python -I tools/film/cut.py <list.json> plan            cuts nothing: which film and moment every cut gets, and what does not fit
    python -I tools/film/cut.py store <store.json> [name]   pictures for the shop: the sharpest near each moment, and the others to choose from
    python -I tools/film/cut.py sheet <film.mp4>            film.sheet_1.jpg ...: a picture every 2 s with its time, to choose from
    python -I tools/film/cut.py shots <film.mp4>            film.shots_1.jpg: a row for each shot of a -gz-camera film, and how bright it is
    python -I tools/film/cut.py stills <film.mp4>           stills_1.jpg: only three pictures for each shot, with what happens in it
    python -I tools/film/cut.py events <log.jsonl>          the moments of a -gz-log by name and time
    python -I tools/film/cut.py brief <log.jsonl>           the same in one line, to compare seeds

Lengths are in beats of the music (96 BPM: one beat is 37.5 pictures). "in" is in seconds of the source film, or a moment of its
log: "bossPhase+1.5", "specialSpawned:Loudspeaker#2-0.5" (name, a value the line must hold, which one of them, seconds). A film of
-gz-camera has camera.jsonl beside it, and its moments come from there: "shot:hem-qua+0.4", "BossArrived+1". The words use
the fonts of the game. Everything is made piece by piece with two threads, so little memory is needed; a piece whose
settings did not change is not made again. Fields: tools/film/cameras/README.md
"""
import hashlib
import importlib.util
import json
import math
import re
import subprocess
import sys
from functools import lru_cache
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FF = ROOT / ".tools/ffmpeg/bin/ffmpeg.exe"
FONTS = "Assets/GameZombie/UI/Fonts/"
BIG, SMALL = FONTS + "BarlowCondensed-SemiBold.ttf", FONTS + "BeVietnamPro-Bold.ttf"
MUSIC = "Assets/GameZombie/Audio/Music/"
PLATE = "Assets/GameZombie/UI/Icon/T_AppIcon_1024.png"
RATE, FPS, W, H = 48000, 60, 1920, 1080
LINES, KEEP = ["-threads", "2", "-filter_threads", "2"], ["-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-maxrate", "20M", "-bufsize", "40M", "-pix_fmt", "yuv420p",
                                                          "-threads", "2", "-r", str(FPS), "-video_track_timescale", "15360", "-g", "60"]
# How the colours of every piece are written: pieces that differ in this do not join well.
FLAT = "scale=out_color_matrix=bt709:out_range=tv:out_chroma_loc=left,format=yuv420p,setsar=1"
TAGS = "setparams=range=tv:colorspace=bt709:color_primaries=bt709:color_trc=bt709:chroma_location=left"
# What a phone in a bright room still shows: the mean of a picture in 8 bits, and how much of it may be black.
BRIGHT, DARK, BLACK, MOST_LIFT = 60, 42, .45, 1.5
EDGE = 96                                                            # words keep this far from the border


class Missing(Exception):
    """A take or a moment that is not there. A cut then goes on to its next "or"."""


def run(args, feed=None):
    p = subprocess.Popen([str(FF), "-y", "-hide_banner", "-loglevel", "error", *map(str, args)], cwd=ROOT, stdin=subprocess.PIPE if feed else subprocess.DEVNULL,
                         stderr=subprocess.PIPE, creationflags=0x4000)                 # below normal: the machine is shared
    if feed:
        try:
            for piece in feed:
                p.stdin.write(piece)
        except OSError:
            pass                                                     # it has closed its end; its own message says why
    error = p.communicate()[1].decode("utf-8", "replace")
    if p.returncode:
        sys.exit("ffmpeg: " + error[-2500:])


def frames(film, look, size, start=None, seconds=None):
    """Pictures of a film as an array of RGB."""
    import numpy as np
    w, h = size
    cut = (["-ss", start] if start is not None else []) + (["-t", seconds] if seconds is not None else [])
    p = subprocess.run([str(FF), "-hide_banner", "-loglevel", "error", *map(str, [*LINES, *cut, "-i", film, "-vf", f"{look}scale={w}:{h}", "-fps_mode", "passthrough", "-f", "rawvideo",
                                                                               "-pix_fmt", "rgb24", "-"])], cwd=ROOT, capture_output=True, creationflags=0x4000)
    if p.returncode or not p.stdout:
        sys.exit(f"ffmpeg: no pictures of {film}. " + p.stderr.decode("utf-8", "replace")[-1500:])
    return np.frombuffer(p.stdout, np.uint8).reshape(-1, h, w, 3)


def only(numbers):
    """The filter that lets these pictures through. Added up in pairs: ffmpeg reads no sum of more than 100."""
    def total(some):
        half = len(some) // 2
        return f"({total(some[:half])}+{total(some[half:])})" if half else f"eq(n,{some[0]})"
    return f"select='{total(sorted(set(numbers)))}',"


def grey(pictures):
    """How bright the points are, 0 to 255 as they are written in the film."""
    return pictures.astype("f4") @ (.2126, .7152, .0722)


@lru_cache(None)
def length(film):
    probe = subprocess.run([str(FF), "-hide_banner", "-i", str(film)], cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace").stderr
    found = re.search(r"Duration: (\d+):(\d+):([\d.]+)", probe)
    if not found:
        raise Missing(f"{film} cannot be read")
    h, m, s = found.groups()
    return int(h) * 3600 + int(m) * 60 + float(s)


def read(log):
    """The lines of a -gz-log. A game that was stopped leaves its last line unfinished."""
    for line in Path(log).read_text(encoding="utf-8").splitlines():
        if line.endswith("}"):
            yield json.loads(line)


@lru_cache(None)
def notes(film):
    """What happened in a film, by its own clock. An ordinary film begins with the match, so the clock of the log is the clock of the film."""
    for log in ((ROOT / film).with_name("camera.jsonl"), (ROOT / film).with_suffix(".jsonl")):
        if log.exists():
            return [x for x in read(log) if x["event"] != "track"]
    return []


def moment(film, text):
    """Seconds in the film."""
    if not isinstance(text, str):
        return text
    m = re.fullmatch(r"([A-Za-z]+)(?::((?:[^#+-]|-(?=[A-Za-z]))+))?(?:#(\d+))?([+-][\d.]+)?", text)
    if not m:
        sys.exit(f"cannot read the moment {text!r}")
    name, value, which, shift = m.groups()
    hits = [x["t"] for x in notes(film) if x["event"] == name and (value is None or value in map(str, x.values()))]
    if len(hits) < int(which or 1):
        raise Missing(f"{film}: {text!r} happens {len(hits)} times")
    return round(max(0, hits[int(which or 1) - 1] + float(shift or 0)), 3)


def shot_at(film, t):
    """Name, begin and end of the shot of the flying camera that is on at this second. A film through somebody's eyes is one shot."""
    begun = [(x["name"], x["t"]) for x in notes(film) if x["event"] == "shot"]
    on = max((i for i, (_, a) in enumerate(begun) if a <= t + .001), default=None)
    if on is None:
        return "", 0., length(film)
    return begun[on][0], begun[on][1], begun[on + 1][1] if on + 1 < len(begun) else length(film)


# Words -------------------------------------------------------------------------------------------------------------------

def words(tmp, key, texts, seconds):
    """drawtext filters. Position by name; each line comes with a short rise and goes before the cut."""
    out = []
    for i, t in enumerate(texts):
        f = tmp / f"{key}_{i}.txt"
        f.write_text(t["say"], encoding="utf-8", newline="")
        size, start = t.get("size", 96), t.get("at", .12)            # below 0: it is there already, left over from the cut before
        end = min(seconds, start + t.get("for", 99))
        fade = .14
        shown = f"min(1,max(0,(t-{start})/{fade}))*min(1,max(0,({end:.3f}-t)/{fade}))" if end < seconds else f"min(1,max(0,(t-{start})/{fade}))"
        x = {"left": "120", "right": "w-tw-120"}.get(t.get("side", "left"), "(w-tw)/2")
        y = f"{t.get('y', 760)}+14*pow(1-min(1,max(0,(t-{start})/.35)),3)"
        look = (f"fontfile={SMALL if t.get('small') else BIG}:textfile={f.relative_to(ROOT).as_posix()}:expansion=none:fontsize={size}"
                f":fontcolor=0x{t.get('colour', 'F4F1EA')}:x={x}:y='{y}':alpha='{shown}'")
        # A soft dark copy below keeps the words readable on a lamp as well as on asphalt.
        out.append("drawtext=" + look + ":borderw=2:bordercolor=0x0E1418@0.55:shadowx=0:shadowy=4:shadowcolor=0x0E1418@0.75")
    return out


def shade(height):
    """The lower edge gets dark (below 0: the upper one), for words over a picture that is full of things itself."""
    step, ways = max(2, round(abs(height) / 64) * 2), range(32)
    return [f"drawbox=x=0:y={(H - (32 - i) * step) if height > 0 else (31 - i) * step}:w=iw:h={step}:color=0x0B1014@{.8 * ((i + 1) / 32) ** 1.3:.3f}:t=fill" for i in ways]


@lru_cache(None)
def sign(name, line, size):
    """The enamel plate of plate.py. This file runs isolated, so its neighbour is found by its path."""
    spec = importlib.util.spec_from_file_location("plate", Path(__file__).with_name("plate.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module.plate(name, line, size)


def sign_place(t, art):
    edge = 70                                                        # the soft shadow around the plate reaches further out
    return {"left": edge, "right": W - edge - art.width}.get(t.get("side", "left"), (W - art.width) // 2), t.get("y", 740)


def misfits(cut, seconds):
    """Words that leave the picture, lie on each other or go before anybody has read them."""
    from PIL import ImageFont
    out, places = [], []
    for t in cut.get("text", []):
        size, start = t.get("size", 96), t.get("at", .12)
        font = ImageFont.truetype(str(ROOT / (SMALL if t.get("small") else BIG)), size)
        a, b, c, d = font.getbbox(t["say"])
        x = {"left": 120, "right": W - (c - a) - 120}.get(t.get("side", "left"), (W - (c - a)) / 2)
        places.append((t["say"], x, t.get("y", 760), x + c - a, t.get("y", 760) + size * 1.2, start, start + t.get("for", 99)))
        if size < 34:
            out.append(f"{t['say']!r}: {size} px is too small for a phone")
    for t in cut.get("signs", []):
        art = sign(t["name"], t.get("line", ""), t.get("size", 104))
        x, y = sign_place(t, art)
        places.append((t["name"] + ". " + t.get("line", ""), x + 26, y + 26, x + art.width - 26, y + art.height - 26, t.get("at", .2), 99))
    for i, (say, x0, y0, x1, y1, start, end) in enumerate(places):
        if x0 < EDGE - 1 or x1 > W - EDGE + 1 or y0 < EDGE / 2 or y1 > H - EDGE / 2 + 12:
            out.append(f"{say!r} reaches {x0:.0f}-{x1:.0f} x {y0:.0f}-{y1:.0f}")
        shown, needs = min(seconds, end) - max(0, start), .5 + .22 * len(re.findall(r"\w+", say))
        if start >= 0 and shown < needs and not cut.get("goes_on"):
            out.append(f"{say!r} is there for {shown:.1f} s, reading it takes {needs:.1f} s")
        for other in places[:i]:
            if x0 < other[3] and other[1] < x1 and y0 < other[4] and other[2] < y1 and start < other[6] - .01 and other[5] < end - .01:
                out.append(f"{say!r} lies on {other[0]!r}")
    return out


# One cut -----------------------------------------------------------------------------------------------------------------

def lift(film, start, seconds):
    """How much brighter a cut has to be for a phone, as a gamma. What is bright enough stays as the game drew it."""
    mean = float(grey(frames(film, f"fps={5 / seconds:.4f},", (160, 90), start, seconds)).mean())
    return round(min(MOST_LIFT, max(1, math.log(max(mean, 4) / 255) / math.log(BRIGHT / 255))), 3)


def still_frames(files, count, zoom, centre):
    """Pictures of the interface, one after the other, with a slow push. Moved by parts of a point: ffmpeg would make letters tremble."""
    from PIL import Image
    pictures = [Image.open(ROOT / f).convert("RGB") for f in files]
    for i in range(count):
        im = pictures[i * len(pictures) // count]
        z = zoom[0] + (zoom[1] - zoom[0]) * i / max(1, count - 1)
        w, h = im.width / z, im.height / z
        yield im.transform((W, H), Image.AFFINE, (w / W, 0, (im.width - w) * centre[0], 0, h / H, (im.height - h) * centre[1]), Image.BICUBIC).tobytes()


def picture(cut, count, tmp, key):
    seconds, out = count / FPS, tmp / f"{key}.mp4"
    texts = cut.get("text", [])
    if "plate" in cut:                                               # the enamel house number, alone in the dark
        size = cut["plate"]
        look = (f"[0]format=rgba,scale=1024:1024[p];[p]scale=w='trunc({size}*(1+.05*t/{seconds:.3f})/2)*2':h=-2:eval=frame:flags=bicubic[q];"
                f"[1][q]overlay=(W-w)/2:{cut.get('y', 470)}-h/2:eval=frame:format=auto,fade=in:d=0.35")
        tail = cut.get("fade_out", .8)
        look += "".join("," + w for w in words(tmp, key, texts, seconds)) + f",fade=out:st={seconds - tail:.3f}:d={tail},{FLAT},{TAGS}"
        run([*LINES, "-loop", 1, "-r", FPS, "-i", PLATE, "-f", "lavfi", "-i", f"color=0x0E1418:s={W}x{H}:r={FPS}", "-filter_complex", look,
             "-frames:v", count, "-an", *KEEP, out])
        return
    speed, z, centre, feed = cut.get("speed", 1), cut.get("zoom", [1, 1]), cut.get("centre", [.5, .5]), None
    if "pictures" in cut:
        source, chain, feed = ["-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", FPS, "-i", "-"], [], still_frames(cut["pictures"], count, z, centre)
    else:
        source = ["-ss", cut["in"], "-t", seconds * speed + .5, "-i", cut["film"]]
        chain = [f"setpts=(PTS-STARTPTS)/{speed}", f"fps={FPS}"]
        if cut.get("small"):                                         # a take of LOOK=1
            chain.append(f"scale={W}:{H}:flags=bicubic")
        if z != [1, 1]:                                              # push in; centre in shares of the picture
            cx, cy = centre
            near = min(z)                                            # cut out the common part first: far less to enlarge
            if near > 1:
                chain.append(f"crop=trunc(iw/{near}/2)*2:trunc(ih/{near}/2)*2:(iw-ow)*{cx}:(ih-oh)*{cy}")
                z = [v / near for v in z]
            w = f"{z[0]}+({z[1] - z[0]})*min(1,t/{seconds:.3f})"
            chain += [f"scale=w='trunc({W}*({w})/2)*2':h='trunc({H}*({w})/2)*2':eval=frame:flags=bicubic", f"crop={W}:{H}:'(iw-{W})*{cx}':'(ih-{H})*{cy}'"]
        if cut.get("gamma", 1) != 1:
            chain.append(f"eq=gamma={cut['gamma']}")
    chain += [cut.get("grade", "eq=contrast=1.05:saturation=1.05" if "film" in cut else "null"), FLAT]
    if cut.get("fade_in"):
        chain.append(f"fade=in:d={cut['fade_in']}")
    if cut.get("flash"):                                             # two bright pictures on the beat
        chain.append("eq=brightness='.22*max(0,1-t/.07)':eval=frame")
    if cut.get("shade"):
        chain += shade(cut["shade"])
    chain += words(tmp, key, texts, seconds)
    if cut.get("fade_out"):
        chain.append(f"fade=out:st={seconds - cut['fade_out']:.3f}:d={cut['fade_out']}")
    graph, signs, last = [f"[0:v]{','.join(chain + ['tpad=stop_mode=clone:stop_duration=1'])}[v0]"], [], "v0"
    for i, t in enumerate(cut.get("signs", [])):                     # comes like something that is hung up: quickly, and settles
        f, start = tmp / f"{key}_sign{i}.png", t.get("at", .2)
        art = sign(t["name"], t.get("line", ""), t.get("size", 104))
        art.save(f)
        x, y = sign_place(t, art)
        signs += ["-loop", 1, "-r", FPS, "-t", seconds, "-i", f]
        graph.append(f"[{i + 1}:v]format=rgba" + (f",fade=in:st={start}:d=0.08:alpha=1" if start > 0 else "") + f"[s{i}]")      # below 0: it hangs there already
        graph.append(f"[{last}][s{i}]overlay=x={x}:y='{y}+34*exp(-9*max(0,t-{start}))*cos(22*max(0,t-{start}))':eval=frame:format=auto[v{i + 1}]")
        last = f"v{i + 1}"
    run([*LINES, *source, *signs, "-filter_complex", ";".join(graph) + f";[{last}]format=yuv420p,{TAGS}[out]", "-map", "[out]", "-frames:v", count, "-an", *KEEP, out], feed)


# The list ----------------------------------------------------------------------------------------------------------------

def load(path):
    """A list with "base" is that list again with other films, other "cuts" (number of the cut: what takes its place) or, with "words" for every word in it, in another language."""
    plan = json.loads(Path(path).read_text(encoding="utf-8"))
    if "base" not in plan:
        return plan
    base, said = load(ROOT / plan["base"]), plan.get("words")
    base.setdefault("films", {}).update(plan.get("films", {}))
    base.update({key: plan[key] for key in ("out", "parts", "takes") if key in plan})
    for i, cut in plan.get("cuts", {}).items():
        if cut["beats"] != base["cuts"][int(i)]["beats"]:
            sys.exit(f"cut {i}: {cut['beats']} beats in {path}, {base['cuts'][int(i)]['beats']} in its base")
        base["cuts"][int(i)] = cut
    if not said:
        return base
    for i, cut in enumerate(base["cuts"]):
        for t in (t for c in [cut, *cut.get("or", [])] for t in c.get("text", []) + c.get("signs", [])):
            for field in ("say", "name", "line"):
                if t.get(field):
                    if t[field] not in said:
                        sys.exit(f"cut {i}: no word for {t[field]!r} in {path}")
                    t[field] = said[t[field]]
    return base


def take(plan, name, small):
    """The folder of a take: of its names the first that is there. A name that "films" does not know is its own."""
    names = plan.get("films", {}).get(name, name)
    names = [names] if isinstance(names, str) else names
    for n in names:
        folder = Path(n).parent if n.endswith(".mp4") else Path(plan.get("takes", ".tmp/film")) / (("look-" if small else "") + n)
        if (ROOT / folder).exists():
            return folder.as_posix()
    raise Missing("no take " + " or ".join(names))


def built(cut):
    """The build that a cut was filmed from, as shoot.py wrote it down."""
    note = (ROOT / (cut["film"] if "film" in cut else cut["pictures"][0])).with_name("take.json")
    return " ".join(json.loads(note.read_text(encoding="utf-8"))["build"])[:14] if note.exists() else "an unknown build"


def choose(plan, cut, seconds, small):
    """The first of a cut and its "or" that can be cut, with files and seconds instead of names and moments, and what is odd about it."""
    why = []
    for one in [cut, *({**{k: v for k, v in cut.items() if k != "or"}, **o} for o in cut.get("or", []))]:
        one, odd = {k: v for k, v in one.items() if k != "or"}, []
        try:
            if "pictures" in one:
                found = [f for f in (Path(take(plan, p.split("/")[0], False)) / p.split("/")[1] for p in one["pictures"]) if (ROOT / f).exists()]
                if not found:
                    raise Missing("none of its pictures")
                if len(found) < len(one["pictures"]):
                    odd.append(f"only {len(found)} of {len(one['pictures'])} pictures")
                one["pictures"] = [f.as_posix() for f in found]
            elif "film" in one:
                asked, one["film"] = one["in"], take(plan, one["film"], small) + "/film.mp4"
                if not (ROOT / one["film"]).exists():
                    raise Missing(f"no {one['film']}")
                one["in"], needs = moment(one["film"], asked), seconds * one.get("speed", 1)
                name, begins, ends = shot_at(one["film"], one["in"])
                spare = ends - one["in"] - needs - .02
                if spare < 0:                                        # the next shot would begin inside of the cut
                    if isinstance(asked, str) and asked.startswith("shot:") and ends - begins >= needs + .05:
                        one["in"] = round(one["in"] + spare, 3)
                        odd.append(f"in moved by {spare:.2f} s")
                    elif one["in"] + needs > length(one["film"]):
                        raise Missing(f"{one['film']} ends {-spare:.2f} s too early for {asked!r}")
                    else:
                        odd.append(f"runs {-spare:.2f} s into the next shot")
                one["shot"], one["small"] = name, small
            return one, odd + (["instead of: " + "; ".join(why)] if why else [])
        except Missing as reason:
            why.append(str(reason))
    raise Missing("; ".join(why))


def main(path, options):
    plan, small = load(path), "look" in options
    beat = 60 / plan.get("bpm", 96)
    out = ROOT / plan["out"]
    if small:
        out = out.with_suffix(".look.mp4")
    tmp = out.parent / ("parts-" + plan.get("parts", out.stem) + ("-look" if small else ""))      # two languages share the cuts without words
    at, spans, chosen, wrong = 0., [], [], []
    for cut in plan["cuts"]:
        a, at = round(at * beat * FPS), at + cut["beats"]
        spans.append((a, round(at * beat * FPS) - a))
    total, seen, used, builds = sum(n for _, n in spans) / FPS, {}, [], {}
    for i, (cut, (a, n)) in enumerate(zip(plan["cuts"], spans)):
        try:
            one, odd = choose(plan, cut, n / FPS, small)
        except Missing as reason:
            wrong.append(f"cut {i}: {reason}")
            print(f"cut {i:2} at {a / FPS:6.2f} s  {n / FPS:5.2f} s  MISSING")
            continue
        chosen.append(one)
        if "plate" not in one:
            builds.setdefault(built(one), []).append(i)
        odd += misfits(one, n / FPS)
        place = (one["film"], one["shot"]) if one.get("shot") else None
        if place and place in seen and not one.get("same"):
            odd.append(f"the same shot as cut {seen[place]}")
        seen.setdefault(place, i)
        if "film" in one:
            end = one["in"] + n / FPS * one.get("speed", 1)
            odd += [f"the same seconds as cut {j}" for j, film, a0, a1 in used if film == one["film"] and one["in"] < a1 and a0 < end and not one.get("same")]
            used.append((i, one["film"], one["in"], end))
        wrong += [f"cut {i}: {o}" for o in odd]
        print(f"cut {i:2} at {a / FPS:6.2f} s  {n / FPS:5.2f} s  {Path(one['film']).parent.name if 'film' in one else 'pictures' if 'pictures' in one else 'plate':10} {one.get('in', ''):<8} {one.get('shot', '')}", flush=True)
    for build in sorted(builds, key=lambda b: -len(builds[b]))[1:]:  # an old take of the same name is still there
        wrong.append(f"cuts {' '.join(map(str, builds[build]))}: from {build}, the others from {max(builds, key=lambda b: len(builds[b]))}")
    least, most = plan.get("length", [0, 9999])
    if not least <= total <= most:
        wrong.append(f"{total:.1f} s long, not {least} to {most}")
    print(f"{len(plan['cuts'])} cuts, {total:.2f} s")
    if "plan" in options or len(chosen) < len(plan["cuts"]):
        print("\n".join(["to look at:", *wrong] if wrong else ["nothing to look at"]))
        return len(chosen) == len(plan["cuts"])

    tmp.mkdir(parents=True, exist_ok=True)
    parts, own = [], "".join(Path(__file__).with_name(f).read_text(encoding="utf-8") for f in (Path(__file__).name, "plate.py"))
    for i, (cut, (a, n)) in enumerate(zip(chosen, spans)):
        stamp = [cut, n, own] + [(ROOT / f).stat().st_mtime for f in ([cut["film"]] if "film" in cut else cut.get("pictures", []))]
        key = f"{hashlib.md5(json.dumps(stamp, sort_keys=True).encode()).hexdigest()[:12]}"
        done = tmp / f"{key}.ok"
        if not done.exists():
            if "film" in cut and "gamma" not in cut:
                cut["gamma"] = lift(cut["film"], cut["in"], n / FPS * cut.get("speed", 1))
            picture(cut, n, tmp, key)
            done.write_text(str(cut.get("gamma", 1)), encoding="utf-8")
        parts.append((tmp / f"{key}.mp4", float(done.read_text(encoding="utf-8") or 1)))
        print(f"cut {i:2} made, gamma {parts[-1][1]}", flush=True)
    (tmp / "list.txt").write_text("".join(f"file '{p.name}'\n" for p, _ in parts), encoding="utf-8")

    # Sound of the game, one stream; then the music, which presses it down.
    inputs, graph, mix = [], [], []
    for cut, (a, n) in zip(chosen, spans):
        if "film" not in cut or cut.get("gain", 0) <= -60:
            continue
        # "tail": the sound goes on under the next cut and fades there.
        k, s, speed, tail = len(inputs) // 6, n / FPS + cut.get("tail", 0), cut.get("speed", 1), max(.03, cut.get("tail", 0))
        inputs += ["-ss", cut["in"], "-t", s * speed, "-i", cut["film"]]
        tempo = f"atempo={speed}," if speed != 1 else ""
        graph.append(f"[{k}:a]{tempo}aresample={RATE},aformat=channel_layouts=stereo,volume={cut.get('gain', 0)}dB,afade=in:d=0.012,"
                     f"afade=out:st={max(0, s - tail):.3f}:d={tail},adelay={round(a * 1000 / FPS)}:all=1[g{k}]")
        mix.append(f"[g{k}]")
    run([*LINES, *inputs, "-filter_complex", ";".join(graph) + f";{''.join(mix)}amix=inputs={len(mix)}:normalize=0,apad=whole_dur={total}[a]",
         "-map", "[a]", "-t", total, "-c:a", "pcm_s16le", tmp / "game.wav"])
    inputs, graph, beds, spoken = [], [], [], []
    for m in plan["music"]:
        file = m["file"] if "/" in m["file"] else MUSIC + m["file"] + ".wav"
        if not (ROOT / file).exists():
            wrong.append(f"no sound {file}")
            continue
        k, s = len(inputs) // 6, m["beats"] * beat
        inputs += ["-ss", m.get("from", 0) * beat, "-t", s, "-i", file]
        graph.append(f"[{k}:a]aresample={RATE},aformat=channel_layouts=stereo,volume={m.get('gain', 0)}dB,afade=in:d={m.get('fade_in', .01)},"
                     f"afade=out:st={max(0, s - m.get('fade_out', .05)):.3f}:d={m.get('fade_out', .05)},adelay={round(m['at'] * beat * 1000)}:all=1[m{k}]")
        (spoken if "/Voice/" in file else beds).append(f"[m{k}]")
    mixed = "{}amix=inputs={}:normalize=0,apad=whole_dur=" + str(total)
    graph.append(mixed.format("".join(beds), len(beds)) + ("[b]" if spoken else "[a]"))
    if spoken:                                                       # whoever speaks presses the music down
        graph.append(mixed.format("".join(spoken), len(spoken)) + ",asplit[v][key];[b][key]sidechaincompress=threshold=0.03:ratio=2.5:attack=20:release=350[d];[d][v]amix=inputs=2:normalize=0[a]")
    run([*LINES, *inputs, "-filter_complex", ";".join(graph), "-map", "[a]", "-t", total, "-c:a", "pcm_f32le", tmp / "music.wav"])
    run([*LINES, "-f", "concat", "-safe", 0, "-i", tmp / "list.txt", "-i", tmp / "game.wav", "-i", tmp / "music.wav", "-filter_complex",
         f"[1:a]volume={plan.get('game', -6)}dB[g];[2:a]asplit[m][key];[g][key]sidechaincompress=threshold=0.03:ratio=3:attack=15:release=250[d];"
         f"[d][m]amix=inputs=2:normalize=0,loudnorm=I=-14:TP=-1.5:LRA=11,aresample={RATE}[a]",
         "-map", "0:v", "-map", "[a]", "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", "-t", total, "-movflags", "+faststart", out])
    print(f"{out}  {total:.2f} s  {out.stat().st_size / 1e6:.0f} MB")
    if "thumb" in plan:                                              # a shop wants the still of a film out of the film itself
        run([*LINES, "-ss", plan["thumb"] * beat, "-i", out, "-frames:v", 1, "-q:v", 2, out.with_suffix(".thumb.jpg")])
    if "check" in options:
        wrong += look_at(out, chosen, spans, [g for _, g in parts])
    print("\n".join(["to look at:", *wrong] if wrong else ["nothing to look at"]))
    return True


def look_at(film, cuts, spans, lifted):
    """Sheets with three pictures of every cut, and whether a phone would still show them. Two cuts that look alike are named."""
    import numpy as np
    from PIL import Image, ImageDraw, ImageFont
    w, h, rows, out = 480, 270, 9, []
    wanted = [f for a, n in spans for f in (a + 1, a + n // 2, a + n - 3)]
    got = frames(film, only(wanted), (w, h))
    pictures, font, shapes = dict(zip(sorted(set(wanted)), got)), ImageFont.truetype(str(ROOT / BIG), 22), []
    for page in range(0, len(cuts), rows):
        some = list(range(page, min(len(cuts), page + rows)))
        sheet = Image.new("RGB", (3 * (w + 4), len(some) * (h + 28)), (24, 24, 28))
        draw = ImageDraw.Draw(sheet)
        for row, i in enumerate(some):
            (a, n), cut = spans[i], cuts[i]
            three = [pictures[f] for f in (a + 1, a + n // 2, a + n - 3)]
            bright = grey(np.stack(three))
            means, black = bright.mean((1, 2)), (bright < 18).mean((1, 2))
            text = f"{i}  {a / FPS:.2f} s  {n / FPS:.2f} s  {Path(cut['film']).parent.name + ' ' + cut['shot'] if 'film' in cut else ''}  light {means.mean():.0f}  black {black.mean() * 100:.0f}%  gamma {lifted[i]}"
            shade = (255, 220, 90)
            # A cut may fade: it is dark when none of its pictures shows anything.
            if "plate" not in cut and (means.max() < DARK or np.median(black) > BLACK):
                out.append(f"cut {i}: dark, light {means.mean():.0f}, black {np.median(black) * 100:.0f}%")
                shade = (255, 90, 80)
            draw.text((6, row * (h + 28) + 1), text, font=font, fill=shade)
            for k, p in enumerate(three):
                sheet.paste(Image.fromarray(p), (k * (w + 4), row * (h + 28) + 26))
            tiny = np.asarray(Image.fromarray(three[1]).convert("L").resize((24, 14), Image.BOX), float)
            shapes.append((tiny - tiny.mean()) / (tiny.std() + 1e-3))
        sheet.save(film.with_suffix(f".look_{page // rows + 1}.jpg"), quality=88)
    for i in range(len(cuts)):
        for j in range(i):
            alike = float((shapes[i] * shapes[j]).mean())
            if alike > .82 and "plate" not in cuts[i]:
                out.append(f"cut {i} looks like cut {j} ({alike:.2f})")
    return out


# Looking at takes --------------------------------------------------------------------------------------------------------

def sheet(film):
    film = Path(film)
    run([*LINES, "-i", film, "-vf", f"select='isnan(prev_selected_t)+gte(t-prev_selected_t,2)',scale=384:-2,drawtext=fontfile={BIG}:text='%{{pts}}':fontsize=26:x=120:y=6:fontcolor=yellow:borderw=2,tile=5x9:padding=4",
         "-fps_mode", "passthrough", film.with_name(film.stem + ".sheet_%d.jpg")])


def shots(film, each=6, size=(384, 216), named="film.shots", per_page=9):
    """A row of pictures for every shot, with its name and when it was on. For each the mean light, and how much is burnt or black."""
    import numpy as np
    from PIL import Image, ImageDraw, ImageFont
    film, (w, h) = Path(film), size
    ends = length(film.resolve())
    lines = notes(film.resolve().relative_to(ROOT).as_posix())
    begun = [(x["name"], x["t"]) for x in lines if x["event"] == "shot" and x["t"] < ends - .3]
    rows = [(name, t, begun[i + 1][1] if i + 1 < len(begun) else ends) for i, (name, t) in enumerate(begun)] or [("film", 0, ends)]
    if len(rows) == 1:                                               # through somebody's eyes: in pieces of six seconds
        name, a, b = rows[0]
        rows = [(name, a + k * 6, min(b, a + k * 6 + 6)) for k in range(max(1, math.ceil((b - a - .5) / 6)))]
    wanted = [round((a + (b - a) * (k + .5) / each) * FPS) for _, a, b in rows for k in range(each)]
    got = frames(film.resolve(), only(wanted), size)
    pictures = dict(zip(sorted(set(wanted)), got))
    line = h + (52 if each == 3 else 26)
    sheet, font = Image.new("RGB", (each * (w + 4), len(rows) * line), (24, 24, 28)), ImageFont.truetype(str(ROOT / BIG), 20)
    draw = ImageDraw.Draw(sheet)
    for i, (name, a, b) in enumerate(rows):
        row = [pictures[n] for n in wanted[i * each:i * each + each] if n in pictures]
        light = grey(np.stack(row)) if row else np.zeros((1, 1, 1))
        mean, black = light.mean(), (light < 12).mean()
        text = f"{name}  {a:.2f}-{b:.2f}  light {mean:.0f}  burnt {(light > 245).mean() * 100:.1f}%  black {black * 100:.0f}%"
        draw.text((6, i * line + 1), text, font=font, fill=(255, 90, 80) if mean < DARK / 1.4 or black > BLACK else (255, 220, 90))
        inside = [f"{x['event']}{':' + str(x['param']) if x.get('param') else ''} +{x['t'] - a:.1f}" for x in lines if a <= x["t"] < b and x["event"] not in ("shot", "PacingChanged")]
        print(text + ("   " + "  ".join(inside[:12]) if inside else ""))
        if each == 3:
            draw.text((6, i * line + 26), "  ".join(inside)[:170], font=font, fill=(150, 170, 180))
        for k, p in enumerate(row):
            sheet.paste(Image.fromarray(p), (k * (w + 4), i * line + line - h - 2))
    for part in range(0, len(rows), per_page):                       # so many rows are still readable in one picture
        sheet.crop((0, part * line, sheet.width, min(len(rows), part + per_page) * line)).save(film.with_name(f"{named}_{part // per_page + 1}.jpg"), quality=88)


def stills(film):
    shots(film, 3, (480, 270), "stills", 7)


def store(path, name=None):
    """The pictures of the shop. For every one the sharpest near its moment, and a sheet of all to choose another by its number: "pick"."""
    import numpy as np
    from PIL import Image, ImageDraw, ImageFont
    plan = json.loads(Path(path).read_text(encoding="utf-8"))
    out, missing = ROOT / plan["out"], []
    out.mkdir(parents=True, exist_ok=True)
    for one in plan["pictures"]:
        if name and name != one["name"]:
            continue
        if "still" in one:                                               # from the tour of the interface: there is nothing to choose
            if (still := ROOT / take(plan, one["take"], False) / one["still"]).exists():
                with Image.open(still) as picture:
                    picture.convert("RGB").save(out / f"{one['name']}.png")
                    picture.convert("RGB").save(out / f"{one['name']}.jpg", quality=95, subsampling=0)
            else:
                missing.append(one["name"])
            continue
        for place in [one, *one.get("or", [])]:
            place = {**one, **place}                                     # another moment of the same take needs no name
            try:
                film = take(plan, place["take"], False) + "/film.mp4"
                at = moment(film, place["at"])
                break
            except Missing as reason:
                print(f"{one['name']}: {reason}")
        else:
            missing.append(one["name"])
            continue
        begin = max(0, at - .6)
        some = frames(film, "fps=10,", (W, H), begin, 1.3)[:12]
        light = grey(some[:, ::2, ::2])
        # Fine edges are lost first when something moves: how much a point differs from its neighbours.
        sharp = np.abs(4 * light[:, 1:-1, 1:-1] - light[:, :-2, 1:-1] - light[:, 2:, 1:-1] - light[:, 1:-1, :-2] - light[:, 1:-1, 2:]).mean((1, 2))
        best = place.get("pick", one.get("pick", int(sharp.argmax())))
        picture, gamma = some[best], min(MOST_LIFT, max(1, math.log(max(float(light[best].mean()), 4) / 255) / math.log(BRIGHT / 255)))
        if gamma > 1.02:
            picture = (255 * (np.arange(256) / 255) ** (1 / gamma) + .5).astype(np.uint8)[picture]
        Image.fromarray(picture).save(out / f"{one['name']}.png")
        Image.fromarray(picture).save(out / f"{one['name']}.jpg", quality=95, subsampling=0)
        sheet, font = Image.new("RGB", (4 * 484, 3 * 274), (24, 24, 28)), ImageFont.truetype(str(ROOT / BIG), 30)
        draw = ImageDraw.Draw(sheet)
        for i, p in enumerate(some):
            x, y = i % 4 * 484, i // 4 * 274
            sheet.paste(Image.fromarray(p).resize((480, 270), Image.BOX), (x, y))
            draw.text((x + 8, y + 4), str(i), font=font, fill=(90, 255, 120) if i == best else (255, 220, 90), stroke_width=2, stroke_fill=(0, 0, 0))
        sheet.save(out / f"{one['name']}.choices.jpg", quality=85)
        print(f"{one['name']}: {film} {begin + best / 10:.2f} s, picture {best} of {len(some)}, gamma {gamma:.2f}")
    if missing:
        print("not there yet: " + " ".join(missing))


# Logs --------------------------------------------------------------------------------------------------------------------

def events(log):
    seen = {}
    for x in read(log):
        if x["event"] not in ("shotStats", "zombieKilled", "damageTaken", "spawnDeferred", "cardOffered", "track"):
            seen[x["event"]] = n = seen.get(x["event"], 0) + 1
            print(f"{x['t']:8.2f}  {x['event']}#{n}  " + " ".join(f"{k}={v}" for k, v in x.items() if k not in ("event", "t", "seed", "run")))


def brief(log):
    """What a seed has to offer: how many people one current went through, how many a sweep threw, and when the great moments come."""
    lines, out, chain = list(read(log)), [], []
    for x in lines + [{"event": "end", "t": 9999}]:
        if chain and (x["event"] == "shocked" and x.get("link") == 0 or x["t"] - chain[-1] > .3):
            out.append(f"{chain[0]:.1f} current through {len(chain)}")
            chain = []
        if x["event"] == "shocked":
            chain.append(x["t"])
        elif x["event"] == "swept":
            out.append(f"{x['t']:.1f} sweep hits {x.get('hit')}")
        elif x["event"] in ("specialSpawned", "specialKilled", "gateActivated", "hordeSpawned", "survivorDowned", "reviveFinished", "bossPhase", "rescueActivated", "zoneOpened", "stageHold", "safeRoomClosed", "matchEnded"):
            out.append(f"{x['t']:.1f} {x['event']}" + (f" {x['kind']}" if "kind" in x and x["event"].startswith("special") else f" {x['result']}" if "result" in x else ""))
    print(" | ".join(out) or "nothing happens")


if __name__ == "__main__":
    if sys.argv[1] in ("sheet", "shots", "stills", "store", "events", "brief"):
        globals()[sys.argv[1]](*sys.argv[2:])
    elif not main(sys.argv[1], sys.argv[2:]):
        sys.exit(1)
