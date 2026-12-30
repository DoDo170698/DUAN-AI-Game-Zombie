"""Tải asset bên thứ ba theo kê khai, lặp lại được. Chỉ dùng thư viện chuẩn.

Chạy từ gốc dự án:
    python -I tools/fetch-assets.py              tải những tệp còn thiếu hoặc sai mã băm
    python -I tools/fetch-assets.py --verify     chỉ kiểm tệp trên đĩa, không dùng mạng
    python -I tools/fetch-assets.py --only TPA-001 TPA-002
    python -I tools/fetch-assets.py --lock       ghi sha256 cho mục đang để null (lần tải đầu)

Kê khai: docs/team/first-playable/asset-manifest.json
Asset có "manual": true cần đăng nhập nên không có url. Kho git giữ sẵn tệp gốc của chúng trong SourceArt/ (Git LFS), script chép từ đó:
    git lfs pull --include "SourceArt/**" --exclude ""
Script không giải nén và không chạy tệp nào đã tải về.
Mã thoát: 0 = mọi tệp đều đúng, 1 = có tệp hỏng, 2 = kê khai hoặc tham số sai.
"""
import argparse
import concurrent.futures
import hashlib
import io
import json
import os
import re
import shutil
import struct
import sys
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
import zipfile
from pathlib import Path

PROJECT = Path(__file__).resolve().parent.parent
MANIFEST = PROJECT / "docs/team/first-playable/asset-manifest.json"
KEPT = PROJECT / "SourceArt"
HARD_LIMIT = 3_500_000_000
USER_AGENT = "asset-fetch/1.0"
CHUNK = 1 << 20
RESERVED = re.compile(r"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", re.I)


class ManifestError(Exception):
    pass


# ---------------------------------------------------------------- đường dẫn

def safe_target(root: Path, relative: str) -> Path:
    """Trả về đường dẫn tuyệt đối nằm chắc chắn trong root, hoặc báo lỗi."""
    parts = relative.split("/")
    for part in parts:
        if (part in ("", ".", "..") or re.search(r'[<>:"\\|?*\x00-\x1f]', part)
                or part[-1] in " ." or RESERVED.match(part)):
            raise ManifestError(f"đường dẫn không an toàn: {relative!r}")
    target = root.joinpath(*parts)
    # resolve() đi theo symlink và junction, nên bắt được cả lối thoát kiểu đó.
    if not target.resolve().is_relative_to(root.resolve()):
        raise ManifestError(f"đường dẫn ra ngoài thư mục tải: {relative!r}")
    return target


# ---------------------------------------------------------------- mạng

class HostGuard(urllib.request.HTTPRedirectHandler):
    def __init__(self, hosts):
        self.hosts = hosts

    def check(self, url):
        u = urllib.parse.urlsplit(url)
        if u.scheme != "https" or u.hostname not in self.hosts:
            raise ManifestError(f"máy chủ không nằm trong allowedHosts: {url}")

    def redirect_request(self, req, fp, code, msg, headers, newurl):
        self.check(newurl)
        return super().redirect_request(req, fp, code, msg, headers, newurl)


class Net:
    def __init__(self, hosts):
        self.guard = HostGuard(set(hosts))
        self.opener = urllib.request.build_opener(self.guard)

    def open(self, url, headers=None, method="GET"):
        self.guard.check(url)
        req = urllib.request.Request(
            url, method=method, headers={"User-Agent": USER_AGENT, **(headers or {})})
        return self.opener.open(req, timeout=90)


class RangeFile(io.RawIOBase):
    """Đọc một tệp từ xa theo khoảng byte, để lấy vài mục trong zip rất lớn."""

    def __init__(self, net, url):
        self.net, self.url, self.pos = net, url, 0
        with net.open(url, method="HEAD") as r:
            self.size = int(r.headers["Content-Length"])

    def readable(self):
        return True

    def seekable(self):
        return True

    def tell(self):
        return self.pos

    def seek(self, offset, whence=0):
        self.pos = offset + (0, self.pos, self.size)[whence]
        return self.pos

    def readinto(self, buf):
        if self.pos >= self.size:
            return 0
        end = min(self.size, self.pos + len(buf)) - 1
        with self.net.open(self.url, {"Range": f"bytes={self.pos}-{end}"}) as r:
            if r.status != 206:
                raise OSError("máy chủ không hỗ trợ Range")
            data = r.read(end - self.pos + 1)
        buf[:len(data)] = data
        self.pos += len(data)
        return len(data)


# ---------------------------------------------------------------- tách lưới FBX

class FbxNode:
    __slots__ = ("name", "count", "props", "children", "terminated")

    def __init__(self, name, count, props, children, terminated):
        self.name, self.count, self.props = name, count, props
        self.children, self.terminated = children, terminated


def _fbx_scalars(node):
    """Các thuộc tính vô hướng ở đầu nút (đủ cho id, tên, loại)."""
    out, p, b = [], 0, node.props
    fmt = {"Y": "<h", "I": "<i", "F": "<f", "D": "<d", "L": "<q", "C": "<b"}
    for _ in range(node.count):
        kind = chr(b[p])
        p += 1
        if kind in fmt:
            out.append(struct.unpack_from(fmt[kind], b, p)[0])
            p += struct.calcsize(fmt[kind])
        elif kind in "SR":
            n = struct.unpack_from("<I", b, p)[0]
            out.append(b[p + 4:p + 4 + n])
            p += 4 + n
        else:
            break
    return out


def fbx_parse(data):
    if data[:21] != b"Kaydara FBX Binary  \x00":
        raise ValueError("không phải FBX nhị phân")
    version = struct.unpack_from("<I", data, 23)[0]
    head, size = ("<QQQB", 25) if version >= 7500 else ("<IIIB", 13)

    def read(p):
        end, count, plen, nlen = struct.unpack_from(head, data, p)
        if end == 0:
            return None, p + size
        q = p + size
        name = data[q:q + nlen]
        q += nlen
        props = data[q:q + plen]
        q += plen
        children, terminated = [], False
        while q < end:
            child, q = read(q)
            if child is None:
                terminated = True
                break
            children.append(child)
        if q != end:
            raise ValueError("cấu trúc FBX lỗi")
        return FbxNode(name, count, props, children, terminated), end

    nodes, p = [], 27
    while True:
        node, p = read(p)
        if node is None:
            break
        nodes.append(node)
    return version, nodes, data[p:]


def fbx_write(version, nodes, footer):
    head, size = ("<QQQB", 25) if version >= 7500 else ("<IIIB", 13)
    out = bytearray(b"Kaydara FBX Binary  \x00\x1a\x00" + struct.pack("<I", version))

    def write(node):
        start = len(out)
        out.extend(b"\0" * size + node.name + node.props)
        for child in node.children:
            write(child)
        if node.terminated:
            out.extend(b"\0" * size)
        struct.pack_into(head, out, start, len(out), node.count, len(node.props), len(node.name))

    for node in nodes:
        write(node)
    out.extend(b"\0" * size)
    # Chân tệp: mã 16 byte, đệm tới bội số 16, 4 byte 0, phiên bản, 120 byte 0, mã kết.
    out.extend(footer[:16])
    out.extend(b"\0" * ((16 - len(out) % 16) or 16))
    out.extend(b"\0" * 4)
    out.extend(footer[-140:])
    return bytes(out)


MESH_NODES = {b"Geometry", b"Deformer", b"Material", b"Texture", b"Video", b"Pose"}


def strip_fbx_mesh(data):
    """Bỏ lưới, da, vật liệu; giữ xương và đường cong chuyển động."""
    version, nodes, footer = fbx_parse(data)
    if fbx_write(version, nodes, footer) != data:
        raise ValueError("đọc rồi ghi lại FBX không khớp từng byte; dừng để tránh làm hỏng")
    top = {n.name: n for n in nodes}
    removed, dropped = set(), {}
    keep = []
    for obj in top[b"Objects"].children:
        v = _fbx_scalars(obj)
        if obj.name in MESH_NODES or (obj.name == b"Model" and v[2] == b"Mesh"):
            removed.add(v[0])
            dropped[obj.name] = dropped.get(obj.name, 0) + 1
        else:
            keep.append(obj)
    top[b"Objects"].children = keep
    links = []
    for c in top[b"Connections"].children:
        v = _fbx_scalars(c)
        if v[1] not in removed and v[2] not in removed:
            links.append(c)
    top[b"Connections"].children = links
    definitions, kinds = top[b"Definitions"], []
    for n in definitions.children:
        if n.name == b"ObjectType":
            gone = dropped.get(_fbx_scalars(n)[0], 0)
            for c in n.children:
                if c.name == b"Count" and gone:
                    left = _fbx_scalars(c)[0] - gone
                    c.props = b"I" + struct.pack("<i", left)
                    gone = -1 if left <= 0 else 0
            if gone == -1:
                continue
        kinds.append(n)
    for n in kinds:
        if n.name == b"Count":
            n.props = b"I" + struct.pack("<i", _fbx_scalars(n)[0] - sum(dropped.values()))
    definitions.children = kinds
    result = fbx_write(version, nodes, footer)
    _, check, _ = fbx_parse(result)
    objects = next(n for n in check if n.name == b"Objects").children
    if any(o.name in MESH_NODES for o in objects) or b"PolygonVertexIndex" in result:
        raise ValueError("vẫn còn lưới sau khi tách")
    if not any(o.name == b"AnimationCurve" for o in objects):
        raise ValueError("mất đường cong chuyển động khi tách")
    return result


TRANSFORMS = {"strip-fbx-mesh": strip_fbx_mesh}


# ---------------------------------------------------------------- tải

class Fetcher:
    def __init__(self, manifest, lock):
        self.net = Net(manifest["allowedHosts"])
        self.lock_mode = lock
        self.zips = {}
        self.zip_guard = threading.Lock()

    def zip_member(self, entry):
        # Một luồng mỗi lúc: ZipFile dùng chung vị trí đọc.
        with self.zip_guard:
            url = entry["url"]
            if url not in self.zips:
                self.zips[url] = zipfile.ZipFile(io.BufferedReader(RangeFile(self.net, url), CHUNK))
            archive = self.zips[url]
            if archive.getinfo(entry["zipMember"]).file_size > 64_000_000:
                raise ValueError("mục trong zip lớn bất thường")
            return archive.read(entry["zipMember"])

    def fetch(self, entry, target):
        """Tải một tệp. Trả về sha256 của nội dung ghi xuống đĩa."""
        limit = entry["bytes"]
        target.parent.mkdir(parents=True, exist_ok=True)
        part = target.with_name(target.name + ".part")
        sha, md5, size = hashlib.sha256(), hashlib.md5(), 0
        try:
            with open(part, "wb") as f:
                if "zipMember" in entry:
                    data = self.zip_member(entry)
                    source_sha = hashlib.sha256(data).hexdigest()
                    if entry.get("sourceSha256") is None and self.lock_mode:
                        entry["sourceSha256"] = source_sha
                    if source_sha != entry.get("sourceSha256"):
                        raise ValueError("bản gốc sai sha256")
                    if "transform" in entry:
                        data = TRANSFORMS[entry["transform"]](data)
                    if entry["bytes"] is None and self.lock_mode:
                        entry["bytes"] = limit = len(data)
                    chunks = [data]
                    response = None
                else:
                    response = self.net.open(entry["url"])
                    chunks = iter(lambda: response.read(CHUNK), b"")
                try:
                    for chunk in chunks:
                        size += len(chunk)
                        if size > limit:
                            raise ValueError("tệp lớn hơn dung lượng đã kê khai")
                        sha.update(chunk)
                        md5.update(chunk)
                        f.write(chunk)
                finally:
                    if response:
                        response.close()
            if size != limit:
                raise ValueError(f"nhận {size} byte, kê khai {limit}")
            if entry.get("md5") and md5.hexdigest() != entry["md5"]:
                raise ValueError("sai md5 do nguồn công bố")
            digest = sha.hexdigest()
            if entry["sha256"] is None and self.lock_mode:
                entry["sha256"] = digest
            if digest != entry["sha256"]:
                raise ValueError("sai sha256")
            os.replace(part, target)
            return digest
        finally:
            part.unlink(missing_ok=True)


def sha256_of(path):
    with open(path, "rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def is_good(entry, target):
    return (entry["sha256"] is not None and target.is_file()
            and target.stat().st_size == entry["bytes"] and sha256_of(target) == entry["sha256"])


def take_kept(asset, entry, target):
    """Chép tệp phải đăng nhập mới tải được từ SourceArt. Trả về lời báo lỗi, hoặc None khi xong."""
    kept = safe_target(KEPT, asset["destination"] + "/" + entry["path"])
    if not kept.is_file():
        return "phải tự tải trong trình duyệt: " + asset["sourcePage"]
    if not is_good(entry, kept):
        return 'SourceArt chưa có tệp thật, chạy: git lfs pull --include "SourceArt/**" --exclude ""'
    target.parent.mkdir(parents=True, exist_ok=True)
    part = target.with_name(target.name + ".part")
    shutil.copyfile(kept, part)
    os.replace(part, target)
    return None


def load(path):
    manifest = json.loads(path.read_text(encoding="utf-8"))
    root = (PROJECT / manifest["downloadRoot"]).resolve()
    if root == PROJECT or not root.is_relative_to(PROJECT):
        raise ManifestError("downloadRoot nằm ngoài thư mục dự án")
    jobs, seen = [], set()
    for asset in manifest["assets"]:
        for entry in asset["files"]:
            target = safe_target(root, asset["destination"] + "/" + entry["path"])
            key = str(target).lower()
            if key in seen:
                raise ManifestError(f"trùng đường dẫn đích: {target}")
            seen.add(key)
            if entry.get("transform") and entry["transform"] not in TRANSFORMS:
                raise ManifestError(f"transform không rõ: {entry['transform']}")
            jobs.append((asset, entry, target))
    limit = min(manifest["maxTotalBytes"], HARD_LIMIT)
    # Trần chỉ áp cho phần script tự tải; mục "manual" do người đăng nhập và tải tay.
    total = sum(e["bytes"] or 0 for a, e, _ in jobs if not a.get("manual"))
    if total > limit:
        raise ManifestError(f"tổng kê khai {total / 1e6:.0f} MB vượt trần {limit / 1e6:.0f} MB")
    return manifest, jobs, root


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description="Tải asset theo kê khai")
    ap.add_argument("--verify", action="store_true", help="chỉ kiểm, không tải")
    ap.add_argument("--lock", action="store_true", help="ghi sha256 cho mục đang null")
    ap.add_argument("--only", nargs="+", metavar="ID", help="chỉ xử lý các ID này")
    ap.add_argument("--jobs", type=int, default=4)
    args = ap.parse_args()
    if args.verify and args.lock:
        ap.error("--verify và --lock không dùng cùng nhau")
    try:
        manifest, jobs, root = load(MANIFEST)
        if args.only:
            unknown = set(args.only) - {a["id"] for a, _, _ in jobs}
            if unknown:
                raise ManifestError("không có ID: " + ", ".join(sorted(unknown)))
            jobs = [j for j in jobs if j[0]["id"] in args.only]
    except (ManifestError, KeyError, OSError, ValueError) as e:
        print(f"LỖI kê khai: {e}")
        return 2

    fetcher = Fetcher(manifest, args.lock)
    failures, counts = [], {"đã có": 0, "tải mới": 0, "chép": 0}
    guard = threading.Lock()

    def work(job):
        asset, entry, target = job
        label = f"{asset['id']} {asset['destination']}/{entry['path']}"
        error = None
        if is_good(entry, target):
            state = "đã có"
        elif args.verify:
            state, error = None, "thiếu hoặc sai mã băm"
        elif asset.get("manual"):
            state, error = "chép", take_kept(asset, entry, target)
        elif entry["sha256"] is None and not args.lock:
            state, error = None, "chưa có sha256 trong kê khai (dùng --lock)"
        else:
            state = "tải mới"
            for attempt in range(3):
                try:
                    fetcher.fetch(entry, target)
                    error = None
                    break
                except (ManifestError, ValueError, KeyError, struct.error, zipfile.BadZipFile) as e:
                    error = str(e)
                    break
                except OSError as e:
                    error = str(e)
                    if isinstance(e, urllib.error.HTTPError) and e.code < 500 and e.code != 429:
                        break
                    if attempt < 2:
                        time.sleep(2 ** (attempt + 1))
        with guard:
            if error:
                failures.append((label, error))
                print(f"HỎNG {label}: {error}", flush=True)
            else:
                counts[state] += 1

    with concurrent.futures.ThreadPoolExecutor(max(1, min(args.jobs, 8))) as pool:
        list(pool.map(work, jobs))

    if args.lock:
        temp = MANIFEST.with_suffix(".json.part")
        temp.write_text(json.dumps(manifest, ensure_ascii=False, indent=1) + "\n",
                        encoding="utf-8", newline="\n")
        os.replace(temp, MANIFEST)
    on_disk = sum(p.stat().st_size for p in root.rglob("*") if p.is_file()) if root.exists() else 0
    print(f"{counts['đã có']} tệp đã có, {counts['tải mới']} tệp tải mới, {counts['chép']} tệp chép từ SourceArt, {len(failures)} hỏng; "
          f"trên đĩa {on_disk / 1e6:.1f} MB")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
