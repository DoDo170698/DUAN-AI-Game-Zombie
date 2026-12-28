"""Tải các công cụ bản portable vào .tools: ghim phiên bản, đối chiếu SHA-256 mà nơi phát hành công bố. Chỉ dùng thư viện chuẩn.

Chạy từ gốc dự án:
    python -I tools/get-tools.py               tải những thứ còn thiếu
    python -I tools/get-tools.py ffmpeg 7zip   chỉ những thứ này
    python -I tools/get-tools.py --check       chỉ xem đã có gì, không dùng mạng

Dựng bản Windows và chơi game không cần tới chúng. rcodesign: ký bản macOS; blender: làm lại mô hình; ffmpeg: âm thanh và phim;
uv: chạy MCP cho Unity; 7zip: mở gói .7z.
Không cài gì vào máy và không ghi ra ngoài thư mục dự án. Giọng nói AI có lệnh riêng: tools/audio/voice/fetch.py.
Mã thoát: 0 = đủ, 1 = còn thiếu hoặc hỏng.
"""
import argparse
import hashlib
import os
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
# tên: (tệp cho biết là đã có, dung lượng tải MB, SHA-256, các địa chỉ)
WANTED = {
    "7zip": ("7zr.exe", 1, "e80db2dad715a6c5adabe292d31ed54e11f4e9b99ca349827b50573b175891bc",
             ["https://github.com/ip7z/7zip/releases/download/26.06/7zr.exe"]),
    "ffmpeg": ("bin/ffmpeg.exe", 37, "835b9a733445ba7a56a37a26cf7bde84e2f3ce7da2a8ec984276bb2abb1b922c",
               ["https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.7z",
                "https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-9.1-essentials_build.7z"]),
    "uv": ("uvx.exe", 25, "4599e5fcab7f4eb1c1524c2ead0a95f825971b5d32015cdc22477193b4b7e27f",
           ["https://github.com/astral-sh/uv/releases/download/0.14.0/uv-x86_64-pc-windows-msvc.zip"]),
    "rcodesign": ("rcodesign.exe", 9, "54bb500e2da7a8de02fcae0f331d1cac6e6d7173b4281042ff9c528ba3159aaa",
                  ["https://github.com/indygreg/apple-platform-rs/releases/download/apple-codesign%2F0.29.0/apple-codesign-0.29.0-x86_64-pc-windows-msvc.zip"]),
    "blender": ("blender.exe", 398, "a30713554b8fe83e92114d7792a75cbc5204333b6edd886852c82195572a6c34",
                ["https://download.blender.org/release/Blender4.5/blender-4.5.18-windows-x64.zip"]),
}


def download(urls, digest, target):
    """Tải về target; chỉ giữ tệp khi đúng mã băm. Dùng curl có sẵn trong Windows 10 trở lên: nó tin cùng kho chứng chỉ
    như trình duyệt, còn Python có thể thiếu chứng chỉ gốc mà Windows chưa từng cần tới."""
    curl = Path(os.environ.get("SystemRoot", r"C:\Windows")) / "System32/curl.exe"
    for url in urls:
        done = subprocess.run([str(curl) if curl.exists() else "curl", "-fsSL", "--retry", "3", "--connect-timeout", "30",
                               "--speed-limit", "1000", "--speed-time", "60", "-o", str(target), url]).returncode
        if done == 0 and target.exists():
            with open(target, "rb") as file:
                if hashlib.file_digest(file, "sha256").hexdigest() == digest:
                    return
            print(f"  sai mã băm: {url}")
        else:
            print(f"  curl báo lỗi {done}: {url}")
        target.unlink(missing_ok=True)
    raise RuntimeError("không tải được bản đúng mã băm")


def unpack(archive, folder, seven):
    folder.mkdir(parents=True)
    if archive.suffix == ".zip":
        with zipfile.ZipFile(archive) as packed:
            for name in packed.namelist():
                if not (folder / name).resolve().is_relative_to(folder.resolve()):
                    raise RuntimeError(f"đường dẫn lạ trong gói: {name}")
            packed.extractall(folder)
    elif archive.suffix == ".7z":
        subprocess.run([str(seven), "x", "-y", "-bso0", "-bsp0", f"-o{folder}", str(archive)], check=True)
    else:
        shutil.copyfile(archive, folder / archive.name)
    inside = list(folder.iterdir())
    # Nhiều gói bọc mọi thứ trong một thư mục mang tên phiên bản.
    return inside[0] if len(inside) == 1 and inside[0].is_dir() else folder


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description="Tải công cụ portable vào .tools")
    parser.add_argument("names", nargs="*", metavar="tên", help=", ".join(WANTED))
    parser.add_argument("--check", action="store_true", help="chỉ xem, không tải")
    parser.add_argument("--into", type=Path, default=ROOT / ".tools", help="thư mục khác, để thử")
    args = parser.parse_args()
    if unknown := set(args.names) - set(WANTED):
        parser.error("không có công cụ: " + ", ".join(sorted(unknown)))
    into, work = args.into.resolve(), ROOT / ".tmp/get-tools"
    names = [name for name in WANTED if not args.names or name in args.names]
    if "ffmpeg" in names and "7zip" not in names and not (into / "7zip/7zr.exe").exists():
        names.insert(0, "7zip")

    missing = 0
    for name in names:
        mark, size, digest, urls = WANTED[name]
        if (into / name / mark).exists():
            print(f"{name}: đã có")
            continue
        if args.check:
            print(f"{name}: thiếu (tải khoảng {size} MB)")
            missing += 1
            continue
        if (into / name).exists():
            print(f"{name}: {into / name} đã có nhưng thiếu {mark}. Xóa thư mục đó rồi chạy lại.")
            missing += 1
            continue
        print(f"{name}: đang tải khoảng {size} MB", flush=True)
        try:
            shutil.rmtree(work, ignore_errors=True)
            work.mkdir(parents=True)
            archive = work / urls[0].rsplit("/", 1)[1]
            download(urls, digest, archive)
            fresh = unpack(archive, work / "unpacked", into / "7zip/7zr.exe")
            if not (fresh / mark).exists():
                raise RuntimeError(f"gói không có {mark}")
            into.mkdir(parents=True, exist_ok=True)
            shutil.move(str(fresh), str(into / name))
            if name == "blender":
                (into / name / "portable").mkdir(exist_ok=True)  # Blender giữ thiết lập ở đây thay cho hồ sơ người dùng
            print(f"{name}: xong")
        except (OSError, RuntimeError, subprocess.CalledProcessError, zipfile.BadZipFile) as error:
            print(f"{name}: HỎNG, {error}")
            missing += 1
        finally:
            shutil.rmtree(work, ignore_errors=True)
    return 1 if missing else 0


if __name__ == "__main__":
    sys.exit(main())
