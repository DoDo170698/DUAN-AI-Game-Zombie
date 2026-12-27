"""Tạo hoặc nạp đầy một bản sao làm việc (.tmp/ws/<tên>) từ dự án chính, kèm Library đã nhập sẵn.

    python -I tools/ws-snapshot.py chars

- Library: các tệp bất biến (Artifacts, PackageCache, ShaderCache) dùng liên kết cứng nên gần như không tốn chỗ, phần còn lại chép thật.
- Assets, Packages, ProjectSettings, tools: chép thật. Tệp mã đã có trong bản sao thì giữ nguyên, vì ghế khác có thể đang sửa.
- Gốc để gộp ba chiều sau này nằm ở .tmp/ws/base-<tên>: python -I tools/ws-merge.py <tên> --base .tmp/ws/base-<tên> --dry-run

Dừng khi Unity đang mở dự án chính hoặc khi bản sao đã có Library.
"""
import os
import shutil
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

PROJECT = Path(__file__).resolve().parent.parent
TREES = ("Assets", "Packages", "ProjectSettings", "tools")
CODE = {".cs", ".asmdef", ".asmref", ".shader", ".hlsl", ".uss", ".tss", ".uxml", ".py", ".cmd", ".rsp"}
# Unity ghi các tệp này một lần dưới tên là mã băm nội dung, rồi chỉ đọc hoặc xóa.
LINKED = {"Artifacts", "PackageCache", "ShaderCache"}


def unity_has_open(root):
    lock = root / "Temp" / "UnityLockfile"
    if not lock.exists():
        return False
    try:
        with open(lock, "r+b"):
            return False
    except OSError:
        return True


def files(root):
    for folder, _, names in os.walk(root):
        if "__pycache__" not in folder:
            for name in names:
                yield Path(folder, name)


def is_code(path):
    return (Path(path.stem).suffix if path.suffix == ".meta" else path.suffix).lower() in CODE


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    if len(sys.argv) != 2:
        sys.exit("Cách dùng: python -I tools/ws-snapshot.py <tên>")
    copy, base = PROJECT / ".tmp/ws" / sys.argv[1], PROJECT / ".tmp/ws" / ("base-" + sys.argv[1])
    if unity_has_open(PROJECT):
        sys.exit("LỖI Unity đang mở dự án chính.")
    if (copy / "Library").exists() or base.exists():
        sys.exit("LỖI bản sao đã có Library, hoặc đã có " + base.name + ".")
    start, jobs, kept = time.time(), [], []
    for tree in TREES:
        for source in files(PROJECT / tree):
            relative = source.relative_to(PROJECT)
            target = copy / relative
            if target.exists() and is_code(source):
                if target.read_bytes() != source.read_bytes():
                    kept.append(relative.as_posix())
            else:
                jobs.append((shutil.copy2, source, target))
            if tree != "tools":
                jobs.append((shutil.copy2, source, base / relative))
    linked = 0
    for source in files(PROJECT / "Library"):
        relative = source.relative_to(PROJECT)
        link = relative.parts[1] in LINKED
        linked += link
        jobs.append((os.link if link else shutil.copy2, source, copy / relative))
    for folder in sorted({job[2].parent for job in jobs}):
        folder.mkdir(parents=True, exist_ok=True)
    with ThreadPoolExecutor(8) as pool:
        for _ in pool.map(lambda job: job[0](job[1], job[2]), jobs):
            pass
    print(f"XONG {copy.name}: {len(jobs)} tệp ({linked} liên kết cứng) trong {time.time() - start:.0f} giây; giữ {len(kept)} tệp mã đang sửa dở.")
    for path in kept:
        print("   giữ " + path)


main()
