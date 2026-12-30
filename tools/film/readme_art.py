"""Ảnh cho README: lấy từ phim giới thiệu và ảnh cửa hàng trong Release, ghi vào docs/images. Chạy lại khi có phim hoặc ảnh mới.

    python -X utf8 -I tools/film/readme_art.py

Cần Pillow (tools/requirements.txt), ffmpeg (tools/get-tools.py) ảnh thật (git lfs pull --include "Release/**" --exclude "") và hai phim tải ở trang Releases vào Release
Các mốc giây ứng với hai phim của bản 0.7.0. Phim mới thì xem lại từng mốc.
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
    "vi": {"title": "MỞ ĐƯỜNG MÁU", "line": "Cả phố đang nghe.", "small": "Co-op zombie góc nhìn thứ nhất, 1–6 người", "windows": "Tải cho Windows", "macos": "Tải cho macOS"},
    "en": {"title": "DEAD WAY OUT", "line": "The street is listening.", "small": "First-person co-op zombies for 1 to 6 players", "windows": "Download for Windows", "macos": "Download for macOS"},
}
# Con nào ở giây nào trong phim; tên và cách hạ đã có sẵn trong hình.
FACES = {"non-bao-hiem": 34.7, "keo-keo": 36.25, "ma-no-canh": 43.6, "ong-gac": 19.5, "cau-dien": 38.1, "ganh": 42.1, "bau-so": 56.0}
FROM_STORE = {"hem": "1-hem", "mua": "2-dien", "giu-cong": "4-giu-cong", "bai-giu-xe": "9-bai-giu-xe", "xe-toi": "8-xe-toi", "sau-nguoi": "11-chan-dung", "duong": "7-duong"}
PEOPLE = ("Tam", "Hanh", "Khoa", "Bay", "Linh", "Vinh")
# Đoạn không có chữ trong phim: bắt đầu, dài bao nhiêu giây
MOVES = [(27.8, 1.5), (3.2, 1.3), (23.8, 1.15), (57.55, 1.15), (58.85, 1.7), (0.3, 1.4)]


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
    draw.text((68, 244), words["title"], font=font("BarlowCondensed-SemiBold", 132), fill=PAPER)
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


def dialogs(app="DeadWayOut"):
    """Hai hộp thoại của macOS ở lần mở đầu, vẽ lại theo ảnh chụp máy thật để tên game trong đó luôn đúng."""
    k, ink, grey, plain, bold = 3, (38, 38, 38), (128, 128, 128), "BeVietnamPro-Regular", "BeVietnamPro-Bold"

    def card(wide, high, back):
        image = Image.new("RGBA", (wide * k, high * k))
        draw = ImageDraw.Draw(image)
        draw.rounded_rectangle((0, 0, wide * k - 1, high * k - 1), 22 * k, fill=back)

        def box(x0, y0, x1, y1, fill, radius, line=None):
            draw.rounded_rectangle((x0 * k, y0 * k, x1 * k, y1 * k), radius * k, fill=fill, outline=line, width=3 * k if line else 0)

        def text(x, y, words, size, face=plain, fill=ink, anchor="lm"):
            draw.text((x * k, y * k), words, font=font(face, round(size * k)), fill=fill, anchor=anchor)
        return image, draw, box, text

    first, draw, box, text = card(322, 350, (241, 241, 241))
    draw.polygon([(63 * k, 36 * k), (94 * k, 92 * k), (32 * k, 92 * k)], fill=(246, 193, 21))
    draw.line([(63 * k, 36 * k), (94 * k, 92 * k), (32 * k, 92 * k), (63 * k, 36 * k), (94 * k, 92 * k)], fill=(246, 193, 21), width=10 * k, joint="curve")
    box(60.5, 52, 65.5, 75, (255, 255, 255), 2.5)
    box(60, 80, 66, 86, (255, 255, 255), 3)
    box(273, 13, 308, 48, (221, 221, 221), 17)
    text(290.5, 30.5, "?", 16, bold, anchor="mm")
    text(26, 134, f"“{app}” Not Opened", 15.5, bold)
    for i, line in enumerate(("Apple could not verify", f"“{app}” is free of malware", "that may harm your Mac or", "compromise your privacy.")):
        text(26, 167 + i * 20, line, 14.5)
    box(18, 256, 304, 291, (0, 122, 255), 17)
    text(161, 273.5, "Move to Trash", 15, fill=(255, 255, 255), anchor="mm")
    box(18, 298, 304, 333, (221, 221, 221), 17)
    text(161, 315.5, "Done", 15, anchor="mm")

    open_anyway, draw, box, text = card(733, 258, (255, 255, 255))
    text(24, 25, "Security", 19, bold)
    box(9, 51, 726, 110, (244, 244, 244), 12)
    text(24, 81, "Allow applications from", 18)
    text(656, 81, "App Store & Known Developers", 18, anchor="rm")
    box(675, 66, 706, 97, (221, 221, 221), 15)
    for y, tip in ((77, -5), (86, 5)):
        draw.line([(685 * k, y * k), (690.5 * k, (y + tip) * k), (696 * k, y * k)], fill=ink, width=2 * k, joint="curve")
    box(9, 127, 726, 270, (244, 244, 244), 12)
    text(24, 156, f"“{app}” was blocked to protect your Mac.", 18)
    box(543, 134, 714, 178, (221, 221, 221), 12, (215, 38, 38))
    text(628.5, 156, "Open Anyway", 18, anchor="mm")
    draw.line((24 * k, 190 * k, 711 * k, 190 * k), fill=(222, 222, 222), width=k)
    text(24, 218, f"Apple could not verify “{app}” is free of malware that may harm your Mac or", 14.5, fill=grey)
    text(24, 239, "compromise your privacy.", 14.5, fill=grey)
    for image, name in ((first, "macos-lan-dau"), (open_anyway, "macos-van-mo")):
        image.resize((image.width * 2 // k, image.height * 2 // k), Image.LANCZOS).save(OUT / f"{name}.png", optimize=True)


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
    save(frame(FILMS["vi"], 58.95), "san-dau.jpg", 960)
    save(frame(FILMS["en"], 46.92), "duong-en.jpg", 960)
    for name, store in FROM_STORE.items():
        save(Image.open(ROOT / f"Release/anh-cua-hang/{store}.jpg").convert("RGB"), f"{name}.jpg", 960)
    for name in PEOPLE:
        save(Image.open(ROOT / f"Assets/GameZombie/UI/Portraits/T_Portrait_{name}.png").convert("RGB"), f"nguoi-{name.lower()}.jpg", 280)
    moving(FILMS["vi"])
    dialogs()
    files = sorted(OUT.iterdir())
    print(f"{len(files)} ảnh, {sum(f.stat().st_size for f in files) / 1e6:.1f} MB trong {OUT.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
