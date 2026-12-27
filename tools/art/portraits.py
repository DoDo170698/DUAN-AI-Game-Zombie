"""Portraits of the six survivors, the boss, the whistling guard and two voices without a face: background, final sizes, check sheet and install.

    python -I tools/art/portraits.py                                  reads .tmp/art/portraits/src from portrait_render.py
    python -I tools/art/portraits.py half                             only the six from the belt up, with a transparent background
    python -I tools/art/portraits.py install <.../Assets/GameZombie>  also copies them to UI/Portraits with .meta files
"""
import hashlib
import re
import shutil
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / ".tmp/art/portraits"
PEOPLE = {"Tam": "Tâm", "Hanh": "Hạnh", "Khoa": "Khoa", "Bay": "Bảy", "Linh": "Linh", "Vinh": "Vinh",      # by survivor id
          "Showman": "Bầu Sô", "Ward": "Loa phường", "Radio": "Bộ đàm", "Guard": "Ông Gác"}
BACK = (27, 33, 39)
FONT = ROOT / "Assets/GameZombie/UI/Fonts/BeVietnamPro-Bold.ttf"


def small(im, n, amount):
    return im.resize((n, n), Image.LANCZOS).filter(ImageFilter.UnsharpMask(.7, amount, 0))


def make(who):
    im = Image.open(OUT / f"src/{who}.png").convert("RGBA")
    page = Image.new("RGBA", im.size, BACK + (255,))
    page.alpha_composite(im)
    im = page.convert("RGB").resize((512, 512), Image.LANCZOS).filter(ImageFilter.UnsharpMask(1.0, 45, 0))
    im.save(OUT / f"T_Portrait_{who}.png", optimize=True)
    small(im, 96, 90).save(OUT / f"T_Portrait_{who}_96.png", optimize=True)


def half(who):
    """The screen shows it 405x540 in a window of 1080 lines, so this is enough for one of 1440."""
    im = Image.open(OUT / f"src/{who}_Half.png").convert("RGBA")
    im = im.convert("RGBa").resize((576, 768), Image.LANCZOS).convert("RGBA")
    colour = im.convert("RGB").filter(ImageFilter.UnsharpMask(1.0, 45, 0))
    colour.putalpha(im.getchannel("A"))
    colour.save(OUT / f"T_Portrait_{who}_Half.png", optimize=True)


def sheet():
    page = Image.new("RGB", (1760, 2620), "#4A5058")
    d, f = ImageDraw.Draw(page), ImageFont.truetype(str(FONT), 26)
    for i, (who, name) in enumerate(PEOPLE.items()):
        big, tiny = (Image.open(OUT / f"T_Portrait_{who}{k}.png") for k in ("", "_96"))
        x, y = 16 + i % 3 * 528, 16 + i // 3 * 560
        page.paste(big, (x, y))
        d.text((x + 4, y + 516), f"{i}  {name}", "#EDE6D2", f)
        x = 16 + i * 174
        page.paste(tiny, (x, 2270))
        eye = tiny.resize((48, 48), Image.LANCZOS)
        page.paste(eye, (x, 2382)), page.paste(eye.convert("L"), (x + 56, 2382))
        page.paste(eye.resize((144, 144), Image.NEAREST), (x, 2450))
    page.save(OUT / "sheet.jpg", quality=93)


def install(assets):
    guid = lambda q: hashlib.md5(("GameZombie/run/" + q).encode()).hexdigest()
    base = (ROOT / "Assets/GameZombie/UI/Cards/T_Card_Paper_Common.png.meta").read_text(encoding="utf-8")
    dst = Path(assets) / "UI/Portraits"
    dst.mkdir(parents=True, exist_ok=True)
    put = lambda q, t: Path(q).write_text(t, encoding="utf-8", newline="\n")
    put(f"{dst}.meta", f"fileFormatVersion: 2\nguid: {guid('UI/Portraits')}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n"
                       "  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
    for p in sorted(OUT.glob("T_Portrait_*.png")):
        shutil.copyfile(p, dst / p.name)
        put(dst / f"{p.name}.meta", re.sub(r"(?m)^guid: .*$", "guid: " + guid("UI/Portraits/" + p.name), base))


if __name__ == "__main__":
    if sys.argv[1:2] == ["half"]:
        for person in list(PEOPLE)[:6]:
            half(person)
        sys.exit()
    for person in PEOPLE:
        make(person)
    sheet()
    if sys.argv[1:2] == ["install"]:
        install(sys.argv[2])
