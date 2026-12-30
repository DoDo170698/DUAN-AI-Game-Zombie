"""Sinh ASSET_MANIFEST.csv và LICENSES.md ở gốc dự án từ sổ, kê khai và tệp thật. Chỉ thư viện chuẩn.

    python -X utf8 -I tools/asset-library.py             viết lại hai tệp
    python -X utf8 -I tools/asset-library.py --check     chỉ kiểm: thiếu, dư, trùng, hai tệp đã cũ. Mã thoát 1 khi có lỗi

Nguồn sự thật là THIRD_PARTY_ASSETS.md và docs/team/first-playable/asset-manifest.json; hai tệp sinh ra không sửa tay. Số tam giác đọc từ các bảng
EnvKit*.json hoặc ngay trong FBX, cỡ ảnh đọc từ đầu tệp, nhớ lại trong .tmp/asset-library.json. Tệp chưa tải về (con trỏ Git LFS) thì hai ô đó để trống.
Biến môi trường GZ_ASSET_ROOTS: các thư mục chứa Assets/, cách nhau bằng dấu chấm phẩy, thư mục trước thắng; mặc định là gốc dự án.
"""
import csv
import io
import json
import os
import re
import struct
import sys
import zlib
from collections import Counter
from pathlib import Path

PROJECT = Path(__file__).resolve().parent.parent
ROOTS = [Path(p) for p in os.environ.get("GZ_ASSET_ROOTS", str(PROJECT)).split(";") if p]
CACHE = PROJECT / ".tmp/asset-library.json"
SHEET, TEXT = PROJECT / "ASSET_MANIFEST.csv", PROJECT / "LICENSES.md"
COLUMNS = ["id", "tên", "loại", "tác giả", "URL nguồn", "giấy phép", "URL giấy phép", "được dùng thương mại", "bắt buộc ghi nguồn", "cách tạo", "tệp trong game", "trạng thái",
           "dòng ghi công", "số tam giác LOD0", "cỡ texture", "ngày tải hoặc ngày làm", "ghi chú"]
MEASURED = ("số tam giác LOD0", "cỡ texture")
# Cùng danh sách với AssetLedgerAudit.cs: tệp nào trong Assets/ phải có dòng sổ.
NEEDS_ROW = set(""".png .jpg .jpeg .tga .tif .tiff .psd .bmp .gif .webp .svg .dds .exr .hdr .fbx .obj .blend .dae .glb .gltf .3ds .max .ma .mb .abc .usd .usdz .anim
.wav .ogg .mp3 .flac .aif .aiff .m4a .ttf .otf .ttc""".split())
PICTURES, MODELS = (".png", ".jpg", ".jpeg", ".tga"), (".fbx",)

# Giấy phép: địa chỉ gốc, toàn văn trong kho, điều kiện bằng lời thường.
TERMS = {
    "CC0 1.0": ("https://creativecommons.org/publicdomain/zero/1.0/", "docs/licenses/full/CC0-1.0.txt", "Tác giả bỏ mọi quyền: được dùng, sửa, bán và phát lại, không phải ghi nguồn."),
    "Public domain (tác giả từ bỏ quyền)": ("https://creativecommons.org/publicdomain/mark/1.0/", "", "Thuộc về mọi người: được dùng, sửa, bán và phát lại, không phải ghi nguồn."),
    "CC BY 4.0": ("https://creativecommons.org/licenses/by/4.0/", "docs/licenses/full/CC-BY-4.0.txt", "Được dùng, sửa, bán và phát lại, miễn là ghi tên tác giả, kèm liên kết giấy phép và nói rõ đã sửa."),
    "CC BY 3.0": ("https://creativecommons.org/licenses/by/3.0/", "docs/licenses/full/CC-BY-3.0.txt", "Được dùng, sửa, bán và phát lại, miễn là ghi tên tác giả, kèm liên kết giấy phép và nói rõ đã sửa."),
    "MIT": ("https://opensource.org/license/mit", "", "Được dùng, sửa, bán và phát lại, miễn là kèm nguyên văn dòng bản quyền và giấy phép."),
    "SIL OFL 1.1": ("https://openfontlicense.org/", "", "Phông chữ: được kèm trong phần mềm có bán tiền; không bán riêng phông; phải kèm nguyên văn dòng bản quyền và giấy phép."),
    "OpenRAIL-M (BigScience Open RAIL-M)": ("https://huggingface.co/Supertone/supertonic-3/blob/main/LICENSE", "", "Mô hình đọc giọng: âm tạo ra được bán kèm game; phải nói rõ giọng do máy tạo, không giả giọng người thật, không dùng để lừa dối hay gây hại (Phụ lục A)."),
    "Apache 2.0": ("https://www.apache.org/licenses/LICENSE-2.0", "", "Mô hình tạo ảnh: ảnh tạo ra được dùng và bán kèm game; mô hình không đi kèm game. Giấy phép không đòi ghi nguồn ảnh, dự án tự khai ảnh do máy tạo."),
}


def tables(text):
    found, current = [], None
    for line in text.splitlines():
        if not line.startswith("|"):
            current = None
            continue
        c = [p.strip().replace("\\|", "|") for p in re.split(r"(?<!\\)\|", line.strip())[1:-1]]
        if current is None:
            current = (c, []); found.append(current)
        elif not all(re.fullmatch(r":?-+:?", p or "x") for p in c):
            current[1].append(dict(zip(current[0], c)))
    return found


def parts(cell): return [p.strip() for p in cell.split(";") if p.strip()]


def entry(row, listed):
    """Mục kê khai của một dòng sổ. Hai dòng cùng một gói tải thì chỉ một dòng có mục, dòng kia ghi "Cùng gói với TPA-…"."""
    return listed.get(row["ID"]) or next((listed[i] for i in re.findall(r"Cùng gói với (TPA-\d+)", row["Rủi ro, việc cần kiểm"]) if i in listed), {})


# --- tệp thật

def walk():
    """Đường dẫn trong dự án -> tệp thật của mọi thứ dưới Assets/, trừ .meta."""
    found = {}
    for root in ROOTS:
        for folder, _, names in os.walk(root / "Assets"):
            rel = Path(folder).relative_to(root).as_posix() + "/"
            for n in names:
                if not n.endswith(".meta"):
                    found.setdefault(rel + n, os.path.join(folder, n))
    return found


def matching(pattern, files):
    """`**` vượt thư mục, `*` thì không, như AssetLedger.Matches trong Unity."""
    if "*" not in pattern:
        return [pattern] if pattern in files else []
    out = re.sub(r"\\\*\\\*/|\\\*\\\*|\\\*", lambda m: {"\\*\\*/": "(?:.*/)?", "\\*\\*": ".*", "\\*": "[^/]*"}[m[0]], re.escape(pattern))
    good = re.compile(out).fullmatch
    return [f for f in files if good(f)]


def picture(path):
    """(rộng, cao) hoặc None."""
    with open(path, "rb") as f:
        b = f.read(26)
        if b[:8] == b"\x89PNG\r\n\x1a\n":
            return struct.unpack(">II", b[16:24])
        if b[:2] == b"\xff\xd8":
            f.seek(2)
            while True:
                m = f.read(4)
                if len(m) < 4 or m[0] != 0xFF:
                    return None
                size = struct.unpack(">H", m[2:])[0]
                if 0xC0 <= m[1] <= 0xCF and m[1] not in (0xC4, 0xC8, 0xCC):
                    h, w = struct.unpack(">HH", f.read(5)[1:])
                    return w, h
                f.seek(size - 2, 1)
        if path.lower().endswith(".tga"):
            return struct.unpack("<HH", b[12:16])
    return None


def fbx(path):
    """Số tam giác của mức chi tiết gần nhất trong một tệp FBX nhị phân."""
    b = Path(path).read_bytes()
    if b[:18] != b"Kaydara FBX Binary":
        return None
    wide = struct.unpack_from("<I", b, 23)[0] >= 7500
    count, name, up = {}, {}, {}

    def scalar(at):
        kind = b[at:at + 1]
        if kind == b"L": return struct.unpack_from("<q", b, at + 1)[0], at + 9
        if kind in (b"S", b"R"):
            n = struct.unpack_from("<I", b, at + 1)[0]
            return b[at + 5:at + 5 + n], at + 5 + n
        if kind in (b"I", b"F"): return None, at + 5
        if kind == b"D": return None, at + 9
        if kind == b"C": return None, at + 2
        if kind == b"Y": return None, at + 3
        n, coded, size = struct.unpack_from("<III", b, at + 1)
        return (kind, n, coded, at + 13, size), at + 13 + (size if coded else n * {b"i": 4, b"f": 4, b"d": 8, b"l": 8, b"b": 1}[kind])

    def nodes(at, end, inside, owner):
        while at < end:
            if wide: stop, props, _ = struct.unpack_from("<QQQ", b, at); q = at + 24
            else: stop, props, _ = struct.unpack_from("<III", b, at); q = at + 12
            if not stop:
                return
            n = b[q]; key = b[q + 1:q + 1 + n].decode("latin1"); q += 1 + n
            values = []
            for _ in range(props):
                v, q = scalar(q); values.append(v)
            if key in ("Objects", "Connections"):
                nodes(q, stop, key, None)
            elif inside == "Objects" and key == "Geometry" and values[2] == b"Mesh":
                nodes(q, stop, "Geometry", values[0])
            elif inside == "Objects" and key == "Model":
                name[values[0]] = values[1].split(b"\x00")[0].decode("latin1")
            elif inside == "Geometry" and key == "PolygonVertexIndex":
                _, n, coded, start, size = values[0]
                raw = zlib.decompress(b[start:start + size]) if coded else b[start:start + n * 4]
                count[owner] = n - 2 * sum(1 for i in range(3, len(raw), 4) if raw[i] & 0x80)
            elif inside == "Connections" and key == "C" and values[0] == b"OO":
                up.setdefault(values[1], values[2])
            at = stop
    nodes(27, len(b), "", None)
    level = {}
    for g, n in count.items():
        m = re.search(r"LOD(\d)", name.get(up.get(g), ""))
        level.setdefault(int(m[1]) if m else 0, []).append(n)
    return sum(level[min(level)]) if level else None


class Sizes:
    """Số tam giác và cỡ ảnh của từng tệp, nhớ theo dung lượng và giờ sửa để lần sau khỏi đọc lại."""

    def __init__(self, files):
        self.files, self.kit = files, {}
        self.known = json.loads(CACHE.read_text(encoding="utf-8")) if CACHE.is_file() else {}
        for rel, path in files.items():
            if re.fullmatch(r"Assets/GameZombie/Art/Environment/EnvKit\w*\.json", rel):
                with open(path, "rb") as f:
                    raw = f.read()
                if not raw.startswith(b"version https://"):
                    for p in json.loads(raw.decode("utf-8-sig")).get("pieces", []):
                        if p.get("path") and p.get("triangles"):
                            self.kit[p["path"]] = p["triangles"][0]

    def of(self, rel):
        if rel in self.kit:
            return self.kit[rel]
        path = self.files[rel]; s = os.stat(path); stamp = f"{s.st_size}-{s.st_mtime_ns}"
        old = self.known.get(rel)
        if not old or old[0] != stamp:
            with open(path, "rb") as f:
                pointer = f.read(16).startswith(b"version https://")
            old = self.known[rel] = [stamp, None if pointer else fbx(path) if rel.lower().endswith(MODELS) else picture(path)]
        return old[1]

    def cells(self, rels):
        triangles = [t for t in (self.of(r) for r in rels if r.lower().endswith(MODELS)) if t]
        pictures = Counter("%dx%d" % tuple(p) for p in (self.of(r) for r in rels if r.lower().endswith(PICTURES)) if p)
        show = "" if not triangles else str(triangles[0]) if len(triangles) == 1 else f"{min(triangles)} đến {max(triangles)} ({len(triangles)} model)"
        return show, "; ".join(f"{s} ({n} ảnh)" if n > 1 else s for s, n in sorted(pictures.items(), key=lambda t: (-int(t[0].split("x")[0]), t[0])))

    def save(self):
        CACHE.parent.mkdir(exist_ok=True)
        CACHE.write_text(json.dumps(self.known), encoding="utf-8")


# --- hai tệp sinh ra

def used(row):
    """Có tệp trong game, hoặc là phông chỉ dùng để vẽ chữ lên ảnh của game."""
    return row["Trạng thái"] == "Được dùng" and (bool(row["Tệp trong dự án"]) or "chỉ dùng để vẽ chữ" in row["Rủi ro, việc cần kiểm"])


# Vì sao một asset có trong sổ mà không có trong game.
IDLE = {"Chờ duyệt": "Chưa dùng.", "Được dùng": "Được phép dùng nhưng chưa có cảnh nào cần.", "Đã gỡ": "Đã gỡ khỏi game.", "Chỉ thử nghiệm": "Chỉ để thử, không vào bản phát hành."}


def kind_of(path):
    low = path.lower()
    for mark, kind in ((".wav", "Âm thanh"), ("/audio/", "Âm thanh"), ("/scenes/", "Ánh sáng nướng"), ("/vfx/", "Hiệu ứng"), ("/ui/", "Giao diện"), ("/characters/", "Nhân vật"), ("/animation", "Hoạt ảnh"), ("/weapons/", "Súng"),
                       ("/decals/", "Decal"), ("/environment/", "Môi trường"), ("/textures/", "Vật liệu")):
        if mark in low:
            return kind
    return "Khác"


def called(path):
    return next((p for p in reversed(path.split("/")) if p.strip("*")), path)


def sheet(rows, own, listed, files):
    sizes, out = Sizes(files), [COLUMNS]
    for r in rows:
        a = entry(r, listed); paths = parts(r["Tệp trong dự án"])
        measured = sizes.cells([f for p in paths for f in matching(p, files)])
        day = a.get("downloadedOn") or a.get("licenseReadOn") or next(iter(re.findall(r"20\d\d-\d\d-\d\d", r["AI"] + r["Thay đổi"])), "")
        out.append([r["ID"], r["Tên"], r["Loại"], r["Tác giả"], r["Trang nguồn"], r["Giấy phép"], r["URL giấy phép"], "yes" if a.get("commercialUse", True) else "no", "yes" if r["Bắt buộc ghi công"] == "Có" else "no",
                    "tải về" if r["AI"] == "Không" else "AI", "; ".join(paths), "dùng" if used(r) else "không dùng", r["Dòng ghi công"], *measured, day,
                    r["Thay đổi"] or r["Rủi ro, việc cần kiểm"] if used(r) else " ".join(t for t in (IDLE[r["Trạng thái"]], r["Thay đổi"], r["Rủi ro, việc cần kiểm"]) if t)])
    for i, r in enumerate(own, 1):
        measured = sizes.cells(matching(r["Đường dẫn"], files))
        mixed = re.search(r"do AI tạo \(xem (TPA-\d+)\)", r["AI"])
        out.append([f"TL-{i:03d}", called(r["Đường dẫn"]), kind_of(r["Đường dẫn"]), "Dự án", "", "Thuộc dự án", "", "yes", "no", f"tự dựng, một phần AI ({mixed[1]})" if mixed else "tự dựng", r["Đường dẫn"], "dùng", "", *measured, r["Ngày"],
                    r["Script hoặc người tạo"] + ". " + r["AI"]])
    sizes.save()
    s = io.StringIO(newline="")
    csv.writer(s, lineterminator="\n").writerows(out)
    return s.getvalue()


def licences(rows, own, listed):
    live = [r for r in rows if used(r)]
    kinds = sorted({r["Giấy phép"] for r in live}, key=lambda k: (-sum(r["Giấy phép"] == k for r in live), k))
    of = lambda k, owed=None: [r for r in live if r["Giấy phép"] == k and (owed is None or (r["Bắt buộc ghi công"] == "Có") == owed)]

    def full(k):
        """Toàn văn trong kho của một giấy phép."""
        if TERMS[k][1]:
            return [TERMS[k][1]]
        found = []
        for r in of(k):
            folder = PROJECT / r["Bằng chứng"]
            found += [r["Bằng chứng"] + p.name for p in sorted(folder.glob("*")) if re.match(r"(LICENSE|OFL)", p.name)]
        return list(dict.fromkeys(found))

    def owed(k):
        q = of(k, True); who = list(dict.fromkeys(a.strip() for r in q for a in r["Tác giả"].split(",")))
        return "Không ai" if not q else ", ".join(who) if len(who) <= 8 else f"{len(who)} tác giả, xem mục \"{k}\" bên dưới"

    out = ["# Giấy phép asset của Mở Đường Máu / Dead Way Out", "",
           "Tệp này do `tools/asset-library.py` sinh từ `THIRD_PARTY_ASSETS.md`; đừng sửa tay. Từng món, tệp trong game, số tam giác và cỡ ảnh: xem `ASSET_MANIFEST.csv`. Trong game, các dòng ghi công hiện ở màn Ghi công.", "",
           f"Game đang dùng {len(live)} asset của người khác và {len(own)} nhóm tệp tự làm. Tất cả đều được phép dùng trong game có bán tiền.", "", "## Bảng giấy phép", "",
           "| Giấy phép | Số asset đang dùng | Điều kiện | Phải ghi công ai | Toàn văn |", "|---|---|---|---|---|"]
    for k in kinds:
        texts = full(k)
        where = "; ".join(f"[{Path(t).name}]({t})" if len(texts) == 1 else f"[{Path(t).parent.name}]({t})" for t in texts)
        out.append(f"| [{k}]({TERMS[k][0]}) | {len(of(k))} | {TERMS[k][2]} | {owed(k)} | {where or f'[trang gốc]({TERMS[k][0]})'} |")
    out += ["", "## Phải ghi công", "", "Giữ nguyên văn các dòng dưới đây trong game và ở mọi nơi phát hành."]
    for k in kinds:
        if of(k, True):
            out += ["", f"### {k}", ""] + ["- " + line for line in dict.fromkeys(r["Dòng ghi công"] for r in of(k, True))]
    # Kho đang công khai: tệp gốc giữ trong SourceArt/ cũng là phát lại, nên tác giả của chúng cũng phải được ghi tên.
    said = {r["Dòng ghi công"] for r in live}
    kept = [r for r in rows if r["Bắt buộc ghi công"] == "Có" and r["Dòng ghi công"] not in said and entry(r, listed).get("manual")]
    if kept:
        out += ["", "### Không có trong game, chỉ giữ tệp gốc trong `SourceArt/`", ""] + ["- " + r["Dòng ghi công"] for r in kept]
    out += ["", "## Toàn văn phải kèm theo"]
    for k in kinds:
        texts = [(t, (PROJECT / t).read_text(encoding="utf-8", errors="replace").strip()) for t in full(k)]
        if k == "MIT":
            for t, body in {body: (t, body) for t, body in texts}.values():
                out += ["", "### MIT", "", "Dùng cho: " + ", ".join(r["Tên"] for r in of(k)) + ".", "", "```text", body, "```"]
        elif k == "SIL OFL 1.1":
            out += ["", "### SIL Open Font License 1.1", ""] + [f"- {r['Tên']}: {(PROJECT / r['Bằng chứng'] / 'OFL.txt').read_text(encoding='utf-8').splitlines()[0]}" for r in of(k)] + ["", "```text", "\n".join(texts[0][1].splitlines()[1:]).strip(), "```"]
    out += ["", "Các giấy phép còn lại dài, nên để nguyên tệp: xem cột \"Toàn văn\" ở bảng đầu.", "", "## Không phải ghi công", "", "Cảm ơn các tác giả đã cho dùng tự do:"]
    for k in kinds:
        for source in dict.fromkeys(r["Nguồn"] for r in of(k, False)):
            q = [r for r in of(k, False) if r["Nguồn"] == source]
            who = sorted({a.strip() for r in q for a in r["Tác giả"].split(",")}, key=str.lower)
            out += ["", f"- **{source}** ({k}, {len(q)} asset): " + ", ".join(who) + "."]
    out += ["", "## Nội dung do máy tạo", ""] + [f"- {r['Tên']} ({r['ID']}): {r['AI']}. Giấy phép {r['Giấy phép']}." for r in live if r["AI"] != "Không"]
    out += ["", "Phần tự làm của dự án (mô hình, texture, biển hiệu, âm thanh dựng bằng script) nằm trong bảng \"Tự làm\" của `THIRD_PARTY_ASSETS.md` và các dòng `TL-` của `ASSET_MANIFEST.csv`.", ""]
    return "\n".join(out)


# --- kiểm

def audit(rows, own, assets, files):
    """Lỗi: thiếu, dư, trùng. Lưu ý: thứ không cấm nhưng nên biết."""
    bad, note = [], []
    listed = {a["id"]: a for a in assets}; ids = Counter(r["ID"] for r in rows)
    bad += [f"TRÙNG mã {i} có {n} dòng trong sổ" for i, n in ids.items() if n > 1]
    bad += [f"TRÙNG mã {i} có {n} mục trong kê khai" for i, n in Counter(a["id"] for a in assets).items() if n > 1]
    first = {}
    for a in assets:
        first.setdefault(a["destination"] + "/" + a["files"][0]["path"], []).append(a["id"])
    bad += [f"TRÙNG món: {' và '.join(v)} cùng là {k}" for k, v in first.items() if len(v) > 1]
    page = {}
    for r in rows:
        page.setdefault((r["Trang nguồn"], r["Tên"]), []).append(r)
    for (where, _), same in page.items():
        if len(same) > 1 and not any(o["ID"] in r["Rủi ro, việc cần kiểm"] for r in same for o in same if o is not r):
            bad.append(f"TRÙNG nguồn: {' và '.join(r['ID'] for r in same)} cùng lấy từ {where}")
    bad += [f"THIẾU dòng sổ cho {i} của kê khai" for i in listed if i not in ids]
    note += [f"{r['ID']} {r['Tên']}: có trong sổ, không có trong kê khai (đồ do máy tạo thì đúng)" for r in rows if not entry(r, listed) and r["AI"] == "Không"]
    for r in rows:
        if r["Giấy phép"] not in TERMS:
            bad.append(f"THIẾU lời giải thích giấy phép {r['Giấy phép']} ({r['ID']}) trong tools/asset-library.py")
        if r["Bắt buộc ghi công"] == "Có" and not r["Dòng ghi công"]:
            bad.append(f"THIẾU dòng ghi công của {r['ID']} {r['Tên']}")
        if r["Giấy phép"].startswith("CC BY") and not ("creativecommons.org/licenses/by/" in r["Dòng ghi công"] and re.search(r"modified|sửa đổi|adapted", r["Dòng ghi công"])):
            bad.append(f"THIẾU liên kết giấy phép hoặc lời \"đã sửa đổi\" trong dòng ghi công của {r['ID']} {r['Tên']}")
        if used(r) and not (PROJECT / r["Bằng chứng"]).is_dir():
            bad.append(f"THIẾU thư mục bằng chứng {r['Bằng chứng']} của {r['ID']}")
    bad += [f"THIẾU toàn văn {t[1]}" for t in TERMS.values() if t[1] and not (PROJECT / t[1]).is_file()]
    covered = {}
    for r in rows + own:
        label = r.get("ID") or r["Đường dẫn"]
        for p in parts(r.get("Tệp trong dự án", "") or r.get("Đường dẫn", "")):
            hits = matching(p, files)
            if not hits:
                bad.append(f"THIẾU tệp: sổ ghi {p} ({label}) nhưng không thấy trong Assets/")
            for f in hits:
                covered.setdefault(f, []).append(r)
    for f in files:
        name = f.rsplit("/", 1)[-1]
        if (Path(name).suffix.lower() in NEEDS_ROW or name.startswith("ZA_") and name.endswith(".asset")) and f not in covered:
            bad.append(f"DƯ tệp không có dòng sổ: {f}")
    for f, who in covered.items():
        for r in who:
            if r.get("Trạng thái", "Được dùng") != "Được dùng":
                bad.append(f"DƯ tệp của món không được dùng: {f} ({r['ID']}: {r['Trạng thái']})")
    return bad, note


def plain(text):
    """CSV bỏ hai cột đo, để máy chưa tải tệp LFS vẫn so được."""
    skip = [COLUMNS.index(c) for c in MEASURED]
    return [[v for i, v in enumerate(row) if i not in skip] for row in csv.reader(io.StringIO(text, newline=""))]


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    found = tables((PROJECT / "THIRD_PARTY_ASSETS.md").read_text(encoding="utf-8"))
    rows = next(t[1] for t in found if "ID" in t[0])
    own = next(t[1] for t in found if "Đường dẫn" in t[0])
    assets = json.loads((PROJECT / "docs/team/first-playable/asset-manifest.json").read_text(encoding="utf-8"))["assets"]
    listed, files = {a["id"]: a for a in assets}, walk()
    bad, note = audit(rows, own, assets, files)
    unknown = [r for r in rows if r["Giấy phép"] not in TERMS]
    table, text = ("", "") if unknown else (sheet(rows, own, listed, files), licences(rows, own, listed))
    if "--check" in sys.argv:
        old = SHEET.read_text(encoding="utf-8-sig") if SHEET.is_file() else ""
        if plain(old.replace("\r\n", "\n")) != plain(table.replace("\r\n", "\n")):
            bad.append("CŨ: ASSET_MANIFEST.csv không khớp sổ, chạy lại tools/asset-library.py")
        if not TEXT.is_file() or TEXT.read_text(encoding="utf-8") != text:
            bad.append("CŨ: LICENSES.md không khớp sổ, chạy lại tools/asset-library.py")
    elif not unknown:
        SHEET.write_text(table, encoding="utf-8-sig", newline="")
        TEXT.write_text(text, encoding="utf-8", newline="\n")
    print("\n".join(["LỖI " + b for b in bad] + ["LƯU Ý " + n for n in note]) or "ĐẠT")
    print(f"{len(rows)} asset của người khác ({sum(map(used, rows))} đang dùng), {len(own)} nhóm tệp tự làm, {len(files)} tệp trong Assets/, {len(bad)} lỗi")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
