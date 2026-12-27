"""Copy the pieces of one stage set into a Unity project and write the manifest EnvKit.cs reads next to EnvKit.json. Safe to rerun.

    python -I tools/blender/stage_unity_export.py K01 [project folder]     (default: this project)

The set comes from tools/blender/stage_<set>.py, in .tmp/asset-work/stage/<set>. Files whose bytes did not change are left alone.
"""
import json
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ART = "Assets/GameZombie/Art/"


def copy(source, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    if target.is_file() and target.read_bytes() == source.read_bytes():
        return 0
    shutil.copyfile(source, target)
    return 1


def material(name, kind, texture="", **more):
    entry = {"name": name, "kind": kind, "baseMap": "", "normalMap": "", "maskMap": "", "emissionMap": "", "baseColor": "", "emissionColor": "",
             "emissionIntensity": 0, "alphaClip": 0, "metresPerTile": 0}
    if texture:
        entry.update(baseMap=texture + "_BC.png", normalMap=texture + "_N.png", maskMap=texture + "_MOS.png")
    return {**entry, **more}


def main():
    name = sys.argv[1]
    project = Path(sys.argv[2]) if len(sys.argv) > 2 else ROOT
    source = ROOT / ".tmp/asset-work/stage" / name.lower()
    kit = json.loads((source / f"{name.lower()}.json").read_text(encoding="utf-8"))
    folder, texture = f"{ART}Environment/{name}/", f"T_Env_{name}"
    changed = sum(copy(source / f"{texture}_{m}.png", project / ART / "Textures/Surfaces" / f"{texture}_{m}.png") for m in ("BC", "N", "MOS"))
    pieces = []
    for piece, entry in kit["pieces"].items():
        for part, data in entry["parts"].items():
            path = folder + data["file"]
            changed += copy(source / data["file"], project / path)
            pieces.append({"name": piece + ("" if part == "main" else part), "path": path, "group": "hàng" if part == "_Goods" else "đồ", "structural": False,
                           "triangles": data["triangles"], "min": data["boundsMin"], "max": data["boundsMax"], "slots": data["materials"],
                           "of": "" if part == "main" else piece, "offset": data["localPosition"]})
    materials = [material(f"M_Env_{name}", "atlas", texture)]
    slots = {slot for piece in pieces for slot in piece["slots"]}
    if f"M_Env_{name}Glow" in slots:
        materials.append(material(f"M_Env_{name}Glow", "atlas", texture, emissionMap=texture + "_BC.png", emissionIntensity=3))
    if "M_Env_GlassClear" in slots:
        materials.append(material("M_Env_GlassClear", "glass", baseColor="#CCE6E61A"))
    manifest = project / ART / f"Environment/EnvKit_{name}.json"
    text = json.dumps({"materials": materials, "pieces": pieces}, ensure_ascii=False, indent=1)
    if not manifest.is_file() or manifest.read_text(encoding="utf-8") != text:
        manifest.write_text(text, encoding="utf-8", newline="\n")
    print(f"{name}: {len(pieces)} pieces, {len(materials)} materials, {changed} files changed; slots {sorted(slots)}")


if __name__ == "__main__":
    main()
