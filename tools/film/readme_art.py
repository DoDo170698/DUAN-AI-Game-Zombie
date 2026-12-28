"""Ảnh cho README: lấy từ phim giới thiệu và ảnh cửa hàng trong Release, ghi vào docs/images. Chạy lại khi có phim hoặc ảnh mới.

    python -X utf8 -I tools/film/readme_art.py

Cần Pillow (tools/requirements.txt), ffmpeg (tools/get-tools.py) và phim, ảnh thật: git lfs pull --include "Release/**" --exclude "Release/*.zip"
Các mốc giây ứng với hai phim của bản 0.5.5. Phim mới thì xem lại từng mốc.
"""
import io
import subprocess
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT, FFMPEG = ROOT / "docs/images", ROOT / ".tools/ffmpeg/bin/ffmpeg.exe"
FILMS = {"vi": ROOT / "Release/phim-gioi-thieu-vi.mp4", "en": ROOT / "Release/trailer-en.mp4"}
FONTS, ICON = ROOT / "Assets/GameZombie/UI/Fonts", ROOT / "Assets/GameZombie/UI/Icon/T_AppIcon_512.png"
DARK, SIGN, PAPER, LAMP = (9, 15, 18), (24, 78, 119), (246, 242, 230), (255, 205, 96)

WORDS = {
    "vi": {"line": "Cả phố đang nghe.", "small": "Co-op zombie góc nhìn thứ nhất, 1–6 người", "windows": "Tải cho Windows", "macos": "Tải cho macOS"},
    "en": {"line": "The street is listening.", "small": "First-person co-op zombies for 1 to 6 players", "windows": "Download for Windows", "macos": "Download for macOS"},
}
# Con nào ở giây nào trong phim; tên và cách hạ đã có sẵn trong hình.
FACES = {"non-bao-hiem": 34.5, "keo-keo": 37.1, "ma-no-canh": 43.3, "ong-gac": 19.8, "cau-dien": 38.6, "ganh": 42.3, "bau-so": 56.6}
FROM_STORE = {"hem": "1-hem", "mua": "2-dien", "giu-cong": "4-giu-cong", "bai-giu-xe": "9-bai-giu-xe", "xe-toi": "8-xe-toi", "sau-nguoi": "11-chan-dung", "duong": "7-duong"}
PEOPLE = ("Tam", "Hanh", "Khoa", "Bay", "Linh", "Vinh")
# Đoạn không có chữ trong phim: bắt đầu, dài bao nhiêu giây
MOVES = [(28.8, 1.1), (1.9, 1.2), (23.9, 1.0), (57.55, 1.15), (58.8, 1.7), (0.4, 1.4)]


def frame(film, second):
    done = subprocess.run([str(FFMPEG), "-v", "error", "-ss", str(second), "-i", str(film), "-frames:v", "1", "-f", "image2pipe", "-c:v", "png", "-"],
                          capture_output=True, check=True)
    return Image.open(io.BytesIO(done.stdout)).convert("RGB")


def font(name, size):
    return ImageFont.truetype(str(FONTS / (name + ".ttf")), size)


def save(image, name, width=None, quality=84):
    if width and image.width != width:
        image = image.resize((width, round(image.height * width / image.width)), Image.LANCZOS)
    image.save(OUT / name, quality=quality, optimize=True, progressive=True)


def banner(words, showman):
    wide, high = 1600, 640
    picture = showman.resize((round(showman.width * high / showman.height), high), Image.LANCZOS)
    left = wide - picture.width
    fade = Image.new("L", (picture.width, 1))
    for x in range(picture.width):
        fade.putpixel((x, 0), round(255 * min(1, max(0, (x - 90) / 380)) ** 1.4))
    image = Image.new("RGB", (wide, high), DARK)
    image.paste(picture, (left, 0), fade.resize(picture.size))
    icon = Image.open(ICON).convert("RGBA").resize((104, 104), Image.LANCZOS)
    image.paste(icon, (72, 128), icon)
    draw = ImageDraw.Draw(image)
    draw.text((68, 244), "GAME-ZOMBIE", font=font("BarlowCondensed-SemiBold", 132), fill=PAPER)
    draw.text((72, 402), words["line"], font=font("BeVietnamPro-Bold", 40), fill=LAMP)
    draw.text((72, 466), words["small"], font=font("BeVietnamPro-Regular", 24), fill=(196, 204, 204))
    return image


def button(text):
    """Như biển tên đường trong game."""
    wide, high = 640, 132
    image = Image.new("RGBA", (wide, high))
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle((0, 0, wide - 1, high - 1), 18, fill=SIGN)
    draw.rounded_rectangle((8, 8, wide - 9, high - 9), 12, outline=PAPER, width=4)
    draw.text((wide / 2, high / 2), text, font=font("BarlowCondensed-SemiBold", 66), fill=PAPER, anchor="mm")
    return image


def moving(film):
    """Vài giây cắt từ phim, tự chạy trong README."""
    parts = "".join(f"[0:v]trim=start={start}:duration={length},setpts=PTS-STARTPTS[p{i}];" for i, (start, length) in enumerate(MOVES))
    chain = parts + "".join(f"[p{i}]" for i in range(len(MOVES))) + f"concat=n={len(MOVES)}:v=1,fps=15,scale=800:-2:flags=lanczos"
    subprocess.run([str(FFMPEG), "-y", "-v", "error", "-threads", "4", "-i", str(film), "-filter_complex", chain, "-an", "-c:v", "libwebp",
                    "-quality", "56", "-compression_level", "5", "-loop", "0", str(OUT / "trong-game.webp")], check=True)


def main():
    if not FFMPEG.exists() or any(film.stat().st_size < 1e6 for film in FILMS.values()):
        sys.exit("Thiếu ffmpeg hoặc phim thật, xem đầu tệp này")
    OUT.mkdir(parents=True, exist_ok=True)
    showman = frame(FILMS["vi"], 57.9)
    for language, words in WORDS.items():
        save(banner(words, showman), f"bia-{language}.jpg", quality=88)
        for system in ("windows", "macos"):
            button(words[system]).quantize(64).save(OUT / f"tai-{system}-{language}.png", optimize=True)
        for name, second in FACES.items():
            save(frame(FILMS[language], second), f"{name}-{language}.jpg", 1280 if name == "bau-so" else 640)
        save(frame(FILMS[language], 12.6), f"nghe-{language}.jpg", 960)
    save(frame(FILMS["vi"], 59.2), "san-dau.jpg", 960)
    for name, store in FROM_STORE.items():
        save(Image.open(ROOT / f"Release/anh-cua-hang/{store}.jpg").convert("RGB"), f"{name}.jpg", 960)
    for name in PEOPLE:
        save(Image.open(ROOT / f"Assets/GameZombie/UI/Portraits/T_Portrait_{name}.png").convert("RGB"), f"nguoi-{name.lower()}.jpg", 280)
    moving(FILMS["vi"])
    files = sorted(OUT.iterdir())
    print(f"{len(files)} ảnh, {sum(f.stat().st_size for f in files) / 1e6:.1f} MB trong {OUT.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
