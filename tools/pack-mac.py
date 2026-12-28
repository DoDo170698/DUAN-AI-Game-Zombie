"""Ký bản dựng trong Builds/macOS rồi nén thành Release/DeadWayOut-<phiên bản>-macOS.zip, mở lại và kiểm từng tệp.

    python -X utf8 -I tools/pack-mac.py             ký rồi nén
    python -X utf8 -I tools/pack-mac.py --signed    chỉ nén, khi app đã được ký ở nơi khác (ví dụ bằng tài khoản Apple Developer trên máy Mac)

Chạy ngay trên Windows: rcodesign (python -I tools/get-tools.py rcodesign) làm thay việc của codesign. Chữ ký này không gắn với tài khoản
nhà phát triển Apple, nên ở lần mở đầu người chơi phải tự cho phép game. Cách làm nằm trong tệp DOC-TRUOC-READ-FIRST.txt đi kèm.
"""
import hashlib
import plistlib
import re
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
BUILD, SIGN = ROOT / "Builds/macOS", ROOT / ".tools/rcodesign/rcodesign.exe"
APP = BUILD / "DeadWayOut.app"
SKIP = ("_BackUpThisFolder_", "_DoNotShip")  # ký hiệu gỡ lỗi của Unity
# macOS hiện những lời này khi hỏi quyền. Thiếu lời cho micro thì nó tắt luôn game.
ASKS = {
    "en": {"NSMicrophoneUsageDescription": "Zombies hear you when you speak. Teammates hear you only if you switch that on in Settings.",
           "NSLocalNetworkUsageDescription": "To find rooms on your network and to let friends join yours."},
    "vi": {"NSMicrophoneUsageDescription": "Zombie nghe được khi bạn nói. Đồng đội chỉ nghe được nếu bạn bật mục đó trong Cài đặt.",
           "NSLocalNetworkUsageDescription": "Để tìm phòng trong mạng của bạn và để bạn bè vào được phòng bạn tạo."},
}
# Quyền ghi trong chữ ký: mã C# của game chạy qua JIT, và micro. Thiếu là macOS tắt game hoặc chặn micro.
RIGHTS = ("com.apple.security.cs.allow-jit", "com.apple.security.cs.allow-unsigned-executable-memory",
          "com.apple.security.cs.disable-executable-page-protection", "com.apple.security.cs.disable-library-validation",
          "com.apple.security.device.audio-input")
FIRST = """MỞ ĐƯỜNG MÁU / DEAD WAY OUT {version} - macOS 12 trở lên, máy Apple Silicon hoặc Intel

LẦN MỞ ĐẦU TIÊN
Game chưa đăng ký với Apple nên macOS chặn ở lần mở đầu. Chỉ phải làm một lần:

1. Kéo DeadWayOut vào thư mục Ứng dụng (Applications).
2. Bấm đúp DeadWayOut. Máy báo chưa xác minh được: bấm Xong (Done), đừng bấm Chuyển vào Thùng rác.
3. Mở Cài đặt hệ thống > Quyền riêng tư & Bảo mật, kéo xuống mục Bảo mật, bấm Vẫn mở (Open Anyway) và nhập mật khẩu máy.
   macOS 14 trở về trước: giữ Control và bấm vào DeadWayOut, chọn Mở (Open), rồi bấm Mở lần nữa.

Không thấy nút Vẫn mở, hoặc máy báo "bị hỏng" (damaged): mở Terminal, dán dòng này rồi nhấn Enter, sau đó mở lại game.

    xattr -dr com.apple.quarantine /Applications/DeadWayOut.app

Cài đặt, hồ sơ và ảnh nằm ở ~/Library/Application Support/Dead Way Out
Cách chơi: HUONG-DAN-CHOI.md


ENGLISH - macOS 12 or later, Apple silicon or Intel

OPENING IT THE FIRST TIME
The game is not registered with Apple, so macOS blocks it once:

1. Drag DeadWayOut into Applications.
2. Double-click it. macOS says it could not be verified: click Done, not Move to Trash.
3. Open System Settings > Privacy & Security, scroll down to Security, click Open Anyway and enter your password.
   On macOS 14 and earlier: Control-click DeadWayOut, choose Open, then click Open again.

If there is no Open Anyway button, or macOS says the game is damaged, paste this line into Terminal, press Enter and open the game again:

    xattr -dr com.apple.quarantine /Applications/DeadWayOut.app

Settings, profile and pictures are kept in ~/Library/Application Support/Dead Way Out
How to play: HOW-TO-PLAY.md
"""


def digest(path):
    found = hashlib.sha256()  # hashlib.file_digest chưa có trong Python đi kèm máy Mac
    with open(path, "rb") as file:
        while block := file.read(1 << 20):
            found.update(block)
    return found


def is_code(path):
    with open(path, "rb") as file:
        return file.read(4) in (b"\xca\xfe\xba\xbe", b"\xca\xfe\xba\xbf", b"\xcf\xfa\xed\xfe")


def describe(version):
    """Info.plist và lời xin quyền theo ngôn ngữ của máy. Phải xong trước khi ký."""
    path = APP / "Contents/Info.plist"
    info = plistlib.loads(path.read_bytes())
    if not re.fullmatch(r"[A-Za-z0-9.-]+", info["CFBundleIdentifier"]) or "template" in info["CFBundleIdentifier"]:
        sys.exit(f"Tên định danh lạ: {info['CFBundleIdentifier']}")
    info.update(ASKS["en"], CFBundleVersion=version, CFBundleShortVersionString=version, CFBundleDevelopmentRegion="en",
                CFBundleGetInfoString=f"Dead Way Out {version}")
    path.write_bytes(plistlib.dumps(info))
    for language, words in ASKS.items():
        folder = APP / f"Contents/Resources/{language}.lproj"
        folder.mkdir(exist_ok=True)
        (folder / "InfoPlist.strings").write_bytes(plistlib.dumps(words, fmt=plistlib.FMT_BINARY))
    return info


def sign(info):
    if not SIGN.exists():
        sys.exit("Thiếu rcodesign: python -I tools/get-tools.py rcodesign")
    work = ROOT / ".tmp/mac-sign"
    work.mkdir(parents=True, exist_ok=True)
    (work / "main.plist").write_bytes(plistlib.dumps(dict.fromkeys(RIGHTS, True)))
    (work / "none.plist").write_bytes(plistlib.dumps({}))
    # Phần khai quyền trong thư viện của Unity thừa một ký tự, rcodesign không đọc được: phải khai lại cho từng tệp.
    rights = ["-e", "main.plist"]
    for path in sorted(p for p in APP.rglob("*") if p.is_file() and is_code(p)):
        if path != APP / "Contents/MacOS" / info["CFBundleExecutable"]:
            rights += ["-e", f"{path.relative_to(APP)}:none.plist"]
    done = subprocess.run([str(SIGN), "sign", *rights, str(APP)], cwd=work, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if done.returncode:
        sys.exit("Ký không được:\n" + done.stderr[-2000:])


def sealed():
    """Mọi tệp trong app phải khớp danh sách mã băm đã ký; lệch một tệp là macOS báo app bị hỏng."""
    contents, listed = APP / "Contents", {}
    seal = plistlib.loads((contents / "_CodeSignature/CodeResources").read_bytes())["files2"]
    for name, entry in seal.items():
        listed[name] = entry.get("hash2") if isinstance(entry, dict) else None
    main = plistlib.loads((contents / "Info.plist").read_bytes())["CFBundleExecutable"]
    unsealed = {"_CodeSignature/CodeResources", "Info.plist", "PkgInfo", f"MacOS/{main}"}  # hai tệp đầu và tệp chạy nằm trong chữ ký chính
    wrong = []
    for path in sorted(p for p in contents.rglob("*") if p.is_file()):
        name = path.relative_to(contents).as_posix()
        if name in unsealed:
            continue
        if name not in listed:
            wrong.append(f"không có trong chữ ký: {name}")
        elif listed[name]:  # thư viện có chữ ký riêng thì chỉ ghi mã của chữ ký đó
            if digest(path).digest() != listed[name]:
                wrong.append(f"sai mã băm: {name}")
    wrong += [f"có trong chữ ký nhưng thiếu tệp: {name}" for name in listed if not (contents / name).exists()]
    if wrong:
        sys.exit("Chữ ký không khớp:\n" + "\n".join(wrong[:20]))
    return len(listed)


def main():
    version = re.search(r"bundleVersion: (\S+)", (ROOT / "ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8"))[1]
    if not (APP / "Contents/Info.plist").exists():
        sys.exit("Chưa có bản dựng: chạy tools\\build-mac.cmd trước")
    if "--signed" in sys.argv[1:]:
        info = plistlib.loads((APP / "Contents/Info.plist").read_bytes())
    else:
        info = describe(version)
        sign(info)
    count = sealed()

    files = [p for p in sorted(BUILD.rglob("*")) if p.is_file() and not any(word in p.relative_to(BUILD).parts[0] for word in SKIP)]
    target = ROOT / f"Release/DeadWayOut-{version}-macOS.zip"
    target.parent.mkdir(exist_ok=True)
    part, sizes, runs = target.with_suffix(".part"), {}, []
    with zipfile.ZipFile(part, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as packed:
        def add(name, data=None, path=None):
            entry = zipfile.ZipInfo.from_file(path, name) if path else zipfile.ZipInfo(name, (2026, 1, 1, 0, 0, 0))
            code = bool(path) and is_code(path)
            # Windows không có quyền "chạy được", nên phải tự ghi: thiếu nó thì macOS không mở được game.
            entry.create_system, entry.external_attr = 3, (0o100755 if code else 0o100644) << 16
            entry.compress_type = zipfile.ZIP_DEFLATED
            if path:
                with open(path, "rb") as source, packed.open(entry, "w") as into:
                    while block := source.read(1 << 20):
                        into.write(block)
                sizes[name] = path.stat().st_size
            else:
                packed.writestr(entry, data)
                sizes[name] = len(data)
            if code:
                runs.append(name)

        top = f"DeadWayOut-{version}/"
        add(top + "DOC-TRUOC-READ-FIRST.txt", FIRST.format(version=version).encode("utf-8"))
        for path in [ROOT / "docs/HUONG-DAN-CHOI.md", ROOT / "docs/HOW-TO-PLAY.md"]:
            add(top + path.name, path=path)
        for path in files:
            add(top + path.relative_to(BUILD).as_posix(), path=path)
    with zipfile.ZipFile(part) as packed:
        bad = packed.testzip()  # giải nén hết và đối chiếu CRC của từng tệp
        same = {i.filename: i.file_size for i in packed.infolist()} == sizes
        can_run = {i.filename for i in packed.infolist() if i.external_attr >> 16 & 0o111} == set(runs)
    if bad or not same or not can_run or f"{top}DeadWayOut.app/Contents/MacOS/{info['CFBundleExecutable']}" not in runs:
        sys.exit(f"Tệp nén hỏng: {bad}")
    part.replace(target)
    print(f"{target.relative_to(ROOT)}: {len(sizes)} tệp, {sum(sizes.values()) / 1e6:.0f} MB nén còn {target.stat().st_size / 1e6:.0f} MB, "
          f"{len(runs)} tệp chạy được, {count} mục trong chữ ký khớp, {info['CFBundleIdentifier']}\nSHA-256 {digest(target).hexdigest()}")


if __name__ == "__main__":
    main()
