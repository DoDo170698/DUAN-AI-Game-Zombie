"""Nén bản dựng trong Builds/Windows thành Release/DeadWayOut-<phiên bản>-Windows.zip rồi mở lại để kiểm từng tệp.

    python -X utf8 -I tools/pack-release.py

Bỏ thư mục "BackUpThisFolder" của Unity (ký hiệu gỡ lỗi, không phát cho người chơi), bỏ cài đặt, hồ sơ, bản lưu và ảnh của người đã
chơi thử ngay trong thư mục đó, và kèm hướng dẫn chơi.
"""
import hashlib
import re
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
BUILD, SKIP = ROOT / "Builds/Windows", ("_BackUpThisFolder_", "_DoNotShip")


def main():
    version = re.search(r"bundleVersion: (\S+)", (ROOT / "ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8"))[1]
    if not (BUILD / "DeadWayOut.exe").exists():
        sys.exit("Chưa có bản dựng: chạy tools\\full-build.cmd trước")
    if others := [p.name for p in BUILD.glob("*_Data") if p.name != "DeadWayOut_Data"]:
        sys.exit(f"Trong {BUILD.name} còn bản dựng dưới tên khác, dọn trước đã: {others}")
    files = [p for p in sorted(BUILD.rglob("*")) if p.is_file() and not any(word in p.relative_to(BUILD).parts[0] for word in SKIP)
             and not (p.parent == BUILD and p.suffix == ".json") and p.relative_to(BUILD).parts[0] != "Anh"]
    target = ROOT / f"Release/DeadWayOut-{version}-Windows.zip"
    target.parent.mkdir(exist_ok=True)
    part, sizes = target.with_suffix(".part"), {}
    with zipfile.ZipFile(part, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as packed:
        for path in files + [ROOT / "docs/HUONG-DAN-CHOI.md", ROOT / "docs/HOW-TO-PLAY.md"]:
            name = f"DeadWayOut-{version}/" + (path.relative_to(BUILD) if path.is_relative_to(BUILD) else Path(path.name)).as_posix()
            packed.write(path, name)
            sizes[name] = path.stat().st_size
    with zipfile.ZipFile(part) as packed:
        bad = packed.testzip()  # giải nén hết và đối chiếu CRC của từng tệp
        same = {i.filename: i.file_size for i in packed.infolist()} == sizes
    if bad or not same:
        sys.exit(f"Tệp nén hỏng: {bad}")
    part.replace(target)
    print(f"{target.relative_to(ROOT)}: {len(sizes)} tệp, {sum(sizes.values()) / 1e6:.0f} MB nén còn {target.stat().st_size / 1e6:.0f} MB, đã mở lại và khớp từng tệp")
    with open(target, "rb") as file:
        print("SHA-256", hashlib.file_digest(file, "sha256").hexdigest())


if __name__ == "__main__":
    main()
