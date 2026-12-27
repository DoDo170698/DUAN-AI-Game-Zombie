"""Gộp một bản sao làm việc (.tmp/ws/<tên>) vào dự án chính, so ba chiều với gốc .tmp/ws/base.

    python -I tools/ws-merge.py gameplay --dry-run
    python -I tools/ws-merge.py gameplay --apply

Phạm vi: Assets/, Packages/, ProjectSettings/, kể cả .meta. Không bao giờ xóa tệp, không đụng sổ giấy phép.
Chỉ thư viện chuẩn và git (git merge-file).

- Chỉ nguồn đổi: chép. Hai bên giống nhau, hoặc đích đã có thay đổi của nguồn: bỏ qua.
- Cùng đổi một tệp văn bản: gộp ba chiều. Có xung đột thì đích giữ nguyên, bản có dấu <<<<<<< nằm ở
  .tmp/ws/merge-<tên>/conflicts/ để gỡ tay.
- Cùng đổi tệp do builder sinh, hoặc tệp nhị phân: đích giữ nguyên và liệt kê.
- Bị xóa ở một bên: chỉ liệt kê.

--apply dừng khi Unity đang mở dự án đích, và cất bản cũ của mọi tệp bị ghi đè ở .tmp/ws/merge-<tên>/backup-<giờ>/.
Mã thoát: 0 = gộp trọn, 2 = còn việc phải làm tay, 1 = lỗi.
"""
import argparse
import filecmp
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
from datetime import datetime
from pathlib import Path

PROJECT = Path(__file__).resolve().parent.parent
TREES = ("Assets", "Packages", "ProjectSettings")
LEDGER = "third_party_assets.md"
TEXT = {".cs", ".asmdef", ".asmref", ".asset", ".uss", ".tss", ".uxml", ".shader", ".hlsl", ".shadergraph", ".compute", ".inputactions",
        ".json", ".txt", ".md", ".meta", ".xml", ".rsp", ".unity", ".prefab", ".mat", ".controller", ".anim", ".mixer", ".renderTexture"}
# ProjectBuilder.BuildAll ghi lại các tệp này. Config/*.asset thì không: ConfigBuilder chỉ tạo tệp còn thiếu.
GENERATED = (r"\.(unity|prefab|mat)$", r"_NavMesh\.asset$", r"LightingData\.asset$", r"^Assets/GameZombie/Art/.*\.asset$", r"/CFG_Audio\.asset$")
GROUPS = (("copy_new", "Chép mới"), ("copy_changed", "Chép đè (chỉ nguồn đổi)"), ("merged", "Gộp ba chiều sạch"),
          ("conflict", "XUNG ĐỘT, gỡ tay"), ("binary", "Cùng đổi tệp nhị phân, chọn tay"),
          ("regenerate", "Cùng đổi tệp sinh từ mã, chạy lại ProjectBuilder.BuildAll"),
          ("deleted_in_target", "Đích đã xóa, không chép trở lại"),
          ("deleted_in_target_changed", "Đích đã xóa nhưng nguồn có sửa, cần xem"),
          ("deleted_in_source", "Nguồn đã xóa, đích vẫn giữ"), ("duplicate_guid", "TRÙNG GUID sau khi gộp"))


def fail(message):
    print("LỖI " + message)
    sys.exit(1)


def scan(root):
    files = {}
    for tree in TREES:
        for folder, _, names in os.walk(root / tree):
            for name in names:
                if name.lower() not in (LEDGER, LEDGER + ".meta"):
                    path = Path(folder, name)
                    files[path.relative_to(root).as_posix()] = path
    return files


def is_text(path):
    return Path(path).suffix in TEXT


def read(files, path):
    """Nội dung thô, None khi không có tệp."""
    return files[path].read_bytes() if path in files else None


def identical(path, a, b):
    """So từng khối, và chỉ khi cùng kích thước: ảnh và lưới có thể rất lớn."""
    return path in a and path in b and a[path].stat().st_size == b[path].stat().st_size and filecmp.cmp(a[path], b[path], shallow=False)


def untouched(path, a, b):
    """Cùng cỡ và cùng giờ sửa: bản sao giữ giờ của tệp gốc, nên khỏi đọc nội dung (ổ cứng quay đọc hàng nghìn tệp rất chậm)."""
    if path not in a or path not in b:
        return False
    one, two = a[path].stat(), b[path].stat()
    return one.st_size == two.st_size and one.st_mtime_ns == two.st_mtime_ns


def same(path, a, b):
    if a == b or a is None or b is None:
        return a == b
    return is_text(path) and a.replace(b"\r\n", b"\n") == b.replace(b"\r\n", b"\n")


def merge(target, base, source, work):
    """(nội dung, số chỗ xung đột). Kiểu xuống dòng theo đích."""
    paths = []
    for label, data in (("dich", target), ("goc", base or b""), ("nguon", source)):
        path = work / label
        path.write_bytes(data.replace(b"\r\n", b"\n"))
        paths.append(str(path))
    run = subprocess.run(["git", "merge-file", "-p", "-L", "dich", "-L", "goc", "-L", "nguon", *paths], capture_output=True)
    # Mã thoát là số xung đột; từ 128 trở lên là git báo lỗi.
    if run.returncode >= 128:
        fail("git merge-file: " + run.stderr.decode("utf-8", "replace"))
    result = run.stdout
    return (result.replace(b"\n", b"\r\n") if b"\r\n" in target else result), run.returncode


def guid(data):
    found = re.search(rb"^guid: ([0-9a-f]{32})", data, re.M)
    return found.group(1).decode() if found else None


def plan(base, source, target):
    groups = {key: [] for key, _ in GROUPS}
    writes, marked = {}, {}
    skipped = target_only = 0
    with tempfile.TemporaryDirectory(dir=PROJECT / ".tmp") as folder:
        work = Path(folder)
        for path in sorted(set(base) | set(source) | set(target)):
            if path not in base and path not in source:
                target_only += 1
                continue
            if untouched(path, base, source):
                if path not in target:
                    groups["deleted_in_target"].append(path)
                else:
                    target_only += 1
                continue
            if not is_text(path) and identical(path, base, source) and identical(path, base, target):
                skipped += 1
                continue
            b, s = read(base, path), read(source, path)
            t = b if untouched(path, base, target) else read(target, path)
            if same(path, s, t):
                skipped += 1
            elif same(path, b, s):
                if t is None:
                    groups["deleted_in_target"].append(path)
                else:
                    target_only += 1
            elif s is None:
                groups["deleted_in_source"].append(path)
            elif t is None and b is not None:
                groups["deleted_in_target_changed"].append(path)
            elif same(path, b, t):
                groups["copy_new" if t is None else "copy_changed"].append(path)
                writes[path] = s
            elif path.endswith(".meta") and guid(s) != guid(t):
                groups["conflict"].append(path + "  (hai GUID khác nhau)")
            elif any(re.search(rule, path) for rule in GENERATED):
                groups["regenerate"].append(path)
            elif not is_text(path) or b"\0" in s + t:
                groups["binary"].append(path)
            else:
                result, conflicts = merge(t, b, s, work)
                if conflicts:
                    groups["conflict"].append(f"{path}  ({conflicts} chỗ)")
                    marked[path] = result
                elif same(path, result, t):
                    skipped += 1
                else:
                    groups["merged"].append(path)
                    writes[path] = result
    owners = {}
    for path in sorted(set(target) | set(writes)):
        if path.endswith(".meta"):
            owners.setdefault(guid(writes[path] if path in writes else read(target, path)), []).append(path)
    groups["duplicate_guid"] = [f"{key}: " + ", ".join(paths) for key, paths in owners.items() if key and len(paths) > 1]
    return groups, writes, marked, {"unchanged_or_already_there": skipped, "changed_only_in_target": target_only}


def unity_has_open(root):
    lock = root / "Temp" / "UnityLockfile"
    if not lock.exists():
        return False
    try:
        with open(lock, "r+b"):
            return False
    except OSError:
        return True


def write(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description="Gộp bản sao làm việc vào dự án chính.")
    parser.add_argument("name", help="tên bản sao trong .tmp/ws")
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--dry-run", action="store_true")
    mode.add_argument("--apply", action="store_true")
    parser.add_argument("--source", type=Path, help="mặc định .tmp/ws/<tên>")
    parser.add_argument("--base", type=Path, default=PROJECT / ".tmp/ws/base")
    parser.add_argument("--target", type=Path, default=PROJECT)
    args = parser.parse_args()
    if not re.fullmatch(r"[\w-]+", args.name):
        fail("tên chỉ gồm chữ, số, _ và -")
    roots = [path.resolve() for path in (args.base, args.source or PROJECT / ".tmp/ws" / args.name, args.target)]
    for root in roots:
        if not root.is_relative_to(PROJECT):
            fail(f"{root} nằm ngoài dự án")
        if not (root / "Assets").is_dir():
            fail(f"{root} không có Assets/")
    if len(set(roots)) != 3:
        fail("gốc, nguồn và đích phải khác nhau")
    if args.apply and unity_has_open(roots[2]):
        fail("Unity đang mở dự án đích; đóng rồi chạy lại")

    base, source, target = map(scan, roots)
    groups, writes, marked, counts = plan(base, source, target)
    counts.update({key: len(paths) for key, paths in groups.items()})
    out = PROJECT / ".tmp/ws" / f"merge-{args.name}"
    shutil.rmtree(out / "conflicts", ignore_errors=True)
    for path, data in marked.items():
        write(out / "conflicts" / path, data)

    backup = None
    if args.apply:
        backup = out / ("backup-" + datetime.now().strftime("%Y%m%d-%H%M%S"))
        for path, data in writes.items():
            if path in target:
                write(backup / path, target[path].read_bytes())
            write(roots[2] / path, data)

    report = {"name": args.name, "applied": args.apply, "when": datetime.now().isoformat(timespec="seconds"),
              "base": str(roots[0]), "source": str(roots[1]), "target": str(roots[2]),
              "backup": str(backup) if backup else None, "counts": counts, "files": groups}
    json_path = PROJECT / ".tmp/ws" / f"merge-{args.name}.json"
    write(json_path, json.dumps(report, ensure_ascii=False, indent=2).encode("utf-8"))

    print(("ĐÃ GỘP " if args.apply else "CHẠY THỬ ") + f"{roots[1]} -> {roots[2]}")
    for key, title in GROUPS:
        print(f"{len(groups[key]):5}  {title}")
        # Tệp mới thường rất nhiều; danh sách đủ nằm trong JSON.
        if key != "copy_new":
            for path in groups[key]:
                if not (path.endswith(".meta") and path[:-5] in groups[key]):
                    print("         " + path)
    print(f"{counts['changed_only_in_target']:5}  Chỉ đích đổi, giữ nguyên")
    print(f"{counts['unchanged_or_already_there']:5}  Giống nhau")
    if marked:
        print(f"Bản có dấu xung đột: {out / 'conflicts'}")
    print(f"JSON: {json_path}")
    todo = any(groups[key] for key in ("conflict", "binary", "regenerate", "deleted_in_target_changed", "duplicate_guid"))
    return 2 if todo else 0


if __name__ == "__main__":
    sys.exit(main())
