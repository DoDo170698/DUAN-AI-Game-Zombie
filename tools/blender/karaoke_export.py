"""Copies the karaoke house into a Unity project and writes EnvKit_Karaoke.json, which KrKit.cs and KaraokeArt.cs read.

    python -X utf8 -I tools/blender/karaoke_export.py <project folder> [--so-far]

Run karaoke_textures.py, karaoke_sheet.py, karaoke_decals.py and karaoke_build.py before. The file holds the materials
(karaoke_materials.py), the pieces (karaoke.json of the build), and where everything stands, hangs and shines
(karaoke_layout.py). To move one sofa it is enough to run this script again: no mesh changes. Files whose bytes did not
change are left alone, so Unity imports only what is new. --so-far: also with pieces that are not built yet, which the game
then leaves out with a warning.
"""
import json
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import karaoke_layout as Y  # noqa: E402
import karaoke_materials as M  # noqa: E402

TREE = HERE.parents[1]
ROOT = TREE if (TREE / ".tmp/asset-staging").is_dir() else TREE.parents[2]          # the tree of a worker lies in .tmp/ws
WORK, ART = ROOT / ".tmp/asset-work/stage/karaoke", Path("Assets/GameZombie/Art")
# How fine the light is baked, against 16 texels a metre: rooms for guests are seen from near and full of neon.
FINE = {"R1": 2, "R2": 2, "R3": 2, "R4": 2, "R5": 2, "R6": 1.5, "R7": 2, "R8": 1.5, "L": 2, "C1": 2, "C2": 2, "C3": 2}
KNOWN = ("EnvKit.json", "EnvKit_K01.json", "EnvKit_Street.json")


def copy(source, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    if target.is_file() and target.stat().st_size == source.stat().st_size and target.read_bytes() == source.read_bytes():
        return 0
    shutil.copyfile(source, target)
    return 1


def main():
    project = Path(sys.argv[1]).resolve()
    built = json.loads((WORK / "karaoke.json").read_text(encoding="utf-8")); changed = 0
    used = {p["piece"] for p in Y.PLACES} | {"Kr_Sign_Way"}
    pieces, slots = [], set()
    for name, e in sorted(built.items()):
        if name not in used:
            continue
        path = ART / "Environment/Karaoke" / e["file"]; changed += copy(WORK / e["file"], project / path); slots.update(e["materials"])
        fine = FINE.get(name[len("Kr_Shell_"):], 1) if name.startswith("Kr_Shell_") else 1
        pieces.append(dict(name=name, path=path.as_posix(), structural=e["structural"], lightmap=fine, triangles=e["triangles"], min=e["boundsMin"], max=e["boundsMax"]))
    missing = sorted(n for n in used if n.startswith("Kr_") and n not in built)
    if missing:
        print("CHUA DUNG %d mẫu: %s" % (len(missing), ", ".join(missing)))
        if "--so-far" not in sys.argv:
            sys.exit(1)

    slots |= {"M_Env_" + v for p in Y.PLACES for v in p["swap"].values()} | {"M_Env_" + m["material"] for m in Y.MARKS}
    kit = {m["name"] for f in KNOWN for m in json.loads((ROOT / ART / "Environment" / f).read_text(encoding="utf-8"))["materials"]}
    table = {m["name"]: m for m in M.table()}
    materials = [m for n, m in table.items() if n in slots]
    unknown = sorted(s for s in slots if s not in table and s not in kit and s not in M.OF_THE_KIT)
    if unknown:
        sys.exit("KHONG CO VAT LIEU: " + ", ".join(unknown))
    for folder, kinds in (("Surfaces", ("baseMap", "normalMap", "maskMap", "emissionMap")), ("Decals", ("baseMap",))):
        for f in sorted({m[k] for m in materials for k in kinds if m[k] and (m["kind"] == "decal") == (folder == "Decals")}):
            if (WORK / "tex" / f).is_file():
                changed += copy(WORK / "tex" / f, project / ART / "Textures" / folder / f)
            elif not (ROOT / ART / "Textures" / folder / f).is_file():
                sys.exit("KHONG CO ANH: " + f)

    places = []
    for p in Y.PLACES:
        s = p["scale"]; s = [s[0], s[2], s[1]] if hasattr(s, "__len__") else [s] * 3       # Blender's axes to Unity's
        places.append(dict(p, scale=[round(float(v), 3) for v in s], swap=["%s>%s" % q for q in p["swap"].items()]))
    text = json.dumps(dict(materials=materials, pieces=pieces, places=places, lamps=Y.LIGHTS, marks=Y.MARKS), ensure_ascii=False, indent=None, separators=(",", ":"))
    text = text.replace('},{', '},\n{').replace(':[{', ':[\n{')
    out = project / ART / "Environment/EnvKit_Karaoke.json"; out.parent.mkdir(parents=True, exist_ok=True)
    if not out.is_file() or out.read_text(encoding="utf-8") != text:
        out.write_text(text, encoding="utf-8", newline="\n"); changed += 1
    size = sum(f.stat().st_size for f in (project / ART).rglob("*") if f.is_file()) / 1e6
    print("%d mẫu, %d vật liệu, %d chỗ đặt, %d đèn (%d thời gian thực), %d vết, đổi %d tệp, thư mục Art %.0f MB" % (len(pieces), len(materials), len(places), len(Y.LIGHTS), sum(l["live"] for l in Y.LIGHTS), len(Y.MARKS), changed, size))
    names = {p["name"]: p for p in pieces}; near = sum(names[p["piece"]]["triangles"][0] for p in Y.PLACES if p["piece"] in names)
    print("tam giác nếu vẽ hết nhà ở mức gần: %d" % near)


main()
