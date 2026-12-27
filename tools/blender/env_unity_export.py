"""Copy the environment kit into a Unity project and write the manifest EnvKit.cs reads. Safe to rerun.

    python -I tools/blender/env_unity_export.py [project folder]     (default: this project)

Files whose bytes did not change are left alone, so Unity does not import them again.
"""
import json
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
KIT = ROOT / ".tmp/asset-staging/processed/environment"
ART = "Assets/GameZombie/Art/"


def copy(source, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    if target.is_file() and target.read_bytes() == source.read_bytes():
        return 0
    shutil.copyfile(source, target)
    return 1


def noise(rng, h, w, scale):
    """Smooth noise that wraps in x."""
    gh, gw = max(2, h // scale) + 1, max(2, w // scale)
    grid = rng.random((gh, gw), dtype=np.float32)
    grid = np.concatenate([grid, grid[:, :1]], 1)
    y, x = np.linspace(0, gh - 1.001, h, dtype=np.float32), np.linspace(0, gw - 0.001, w, endpoint=False, dtype=np.float32)
    yi, xi = y.astype(int), x.astype(int)
    fy, fx = (y - yi)[:, None], (x - xi)[None]
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    a = grid[yi][:, xi] * (1 - fx) + grid[yi][:, xi + 1] * fx
    b = grid[yi + 1][:, xi] * (1 - fx) + grid[yi + 1][:, xi + 1] * fx
    return a * (1 - fy) + b * fy


def sky(path):
    """Cloudy night after rain, city glow on the horizon. Equirectangular, drawn from a fixed seed."""
    h, w = 1024, 2048
    rng = np.random.default_rng(26)
    clouds = sum(noise(rng, h, w, s) * a for s, a in ((400, .4), (190, .28), (90, .16), (44, .09), (20, .05), (9, .02)))
    lo, hi = np.percentile(clouds, (22, 88))
    clouds = np.clip((clouds - lo) / (hi - lo), 0, 1) ** 1.3
    up = np.sin((0.5 - (np.arange(h) + 0.5) / h) * np.pi)[:, None].astype(np.float32)
    high = np.clip(up, 0, 1)
    deep, haze, glow = np.array([.012, .021, .044]), np.array([.075, .095, .135]), np.array([.24, .15, .08])
    base = deep + (haze - deep) * np.exp(-high * 5)[..., None]
    lit = np.array([.125, .138, .165]) * (0.35 + 1.0 * noise(rng, h, w, 260))[..., None]
    img = base * (1 - clouds[..., None] * .75) + lit * clouds[..., None] * .75
    img += glow * (np.exp(-high * 9) * (0.35 + 0.65 * noise(rng, h, w, 500)))[..., None] * 0.55
    img = np.where(up[..., None] < 0, haze * 0.7, img)
    srgb = np.where(img <= .0031308, img * 12.92, 1.055 * np.power(np.clip(img, 1e-6, 1), 1 / 2.4) - .055)
    srgb += (rng.random((h, w, 1)) - .5) / 255
    Image.fromarray((np.clip(srgb, 0, 1) * 255).astype(np.uint8)).save(path)


def main():
    project = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else ROOT
    if not (project / "ProjectSettings").is_dir():
        sys.exit(f"Not a Unity project: {project}")
    kit = json.loads((KIT / "kit.json").read_text(encoding="utf-8"))
    changed = 0
    for f in sorted((KIT / "Materials").glob("T_Env_*.png")):
        folder = "Textures/Decals/" if f.name.startswith("T_Env_Decal") else "Textures/Surfaces/"
        changed += copy(f, project / ART / folder / f.name)
    night = KIT / "T_Env_NightSky_BC.png"
    if not night.is_file():
        sky(night)
    changed += copy(night, project / ART / "Textures/Surfaces" / night.name)
    pieces = []
    for name, p in kit["pieces"].items():
        changed += copy(KIT / p["file"], project / p["unityPath"])
        pieces.append({"name": name, "path": p["unityPath"], "group": p["group"], "structural": p["lightmapUV"], "triangles": p["triangles"],
                       "min": p["boundsMin"], "max": p["boundsMax"], "slots": p["materialSlots"]})
    materials = [{"name": n, "kind": {"lát": "tile", "riêng": "prop", "phát sáng": "glow"}.get(m["kind"], m["kind"]),
                  **{a: m.get(b, d) for a, b, d in (("baseMap", "baseMap", ""), ("normalMap", "normalMap", ""), ("maskMap", "maskMap", ""), ("emissionMap", "emissionMap", ""),
                     ("baseColor", "baseColor", ""), ("emissionColor", "emissionColor", ""), ("emissionIntensity", "emissionIntensity", 0), ("alphaClip", "alphaClip", 0),
                     ("metresPerTile", "metresPerTile", 0))}} for n, m in kit["materials"].items()]
    manifest = project / ART / "Environment/EnvKit.json"
    text = json.dumps({"materials": materials, "pieces": pieces}, ensure_ascii=False, indent=1)
    if not manifest.is_file() or manifest.read_text(encoding="utf-8") != text:
        manifest.write_text(text, encoding="utf-8", newline="\n")
    print(f"{len(pieces)} pieces, {len(materials)} materials, {changed} files changed")


if __name__ == "__main__":
    main()
