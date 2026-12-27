"""Kiểm định dạng THIRD_PARTY_ASSETS.md theo 03-architecture.md mục 6. Chỉ đọc, thư viện chuẩn.

    python -I tools/check-ledger.py

Không thay AssetLedgerAudit (quét Assets/ trong Unity); script này kiểm sổ khi không mở Unity.
Mã thoát: 0 = đạt, 1 = có lỗi.
"""
import json
import re
import sys
from pathlib import Path

PROJECT = Path(__file__).resolve().parent.parent
MACHINE = ["ID", "Tên", "Tác giả", "Giấy phép", "Bắt buộc ghi công", "Cấm phát lại tệp gốc",
           "Dòng ghi công", "Tệp trong dự án", "AI", "Trạng thái"]
STATES = {"Chờ duyệt", "Được dùng", "Chỉ thử nghiệm", "Đã gỡ"}
RESTRICTED = "Assets/GameZombie/Restricted/"


def cells(line):
    """Tách một dòng bảng; `\\|` là ký tự | nằm trong ô."""
    parts = re.split(r"(?<!\\)\|", line.strip())
    if len(parts) < 3 or parts[0] or parts[-1]:
        return None
    return [p.strip().replace("\\|", "|") for p in parts[1:-1]]


def tables(text):
    """Danh sách bảng: (tiêu đề cột, [(số dòng, các ô)])."""
    found, current = [], None
    for number, line in enumerate(text.splitlines(), 1):
        if not line.lstrip().startswith("|"):
            current = None
        elif current is None:
            current = (cells(line), [])
            found.append(current)
        else:
            current[1].append((number, cells(line)))
    return found


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    errors = []
    found = tables((PROJECT / "THIRD_PARTY_ASSETS.md").read_text(encoding="utf-8"))
    if len(found) != 2:
        errors.append(f"phải có đúng 2 bảng, đang có {len(found)}")
    for header, rows in found:
        if not header or len(set(header)) != len(header):
            errors.append("tiêu đề cột hỏng hoặc trùng tên")
        for number, row in rows:
            if row is None or len(row) != len(header or []):
                errors.append(f"dòng {number}: sai số cột")
        if not rows or not all(re.fullmatch(r":?-+:?", c) for c in rows[0][1] or ["x"]):
            errors.append("thiếu dòng gạch ngang dưới tiêu đề")
    third = [t for t in found if t[0] and "ID" in t[0]]
    if len(third) != 1:
        errors.append(f"phải có đúng 1 bảng có cột ID, đang có {len(third)}")
    missing = [c for c in MACHINE if not third or c not in third[0][0]]
    if missing:
        errors.append("thiếu cột: " + ", ".join(missing))
    if errors:
        print("\n".join("LỖI " + e for e in errors))
        return 1

    header, rows = third[0]
    ledger, required = {}, 0
    for number, values in rows[1:]:
        row = dict(zip(header, values))
        def bad(message):
            errors.append(f"dòng {number} ({row['ID']}): {message}")
        if not re.fullmatch(r"TPA-\d{3,}", row["ID"]):
            bad("ID sai dạng")
        if row["ID"] in ledger:
            bad("trùng ID")
        ledger[row["ID"]] = row
        for column in MACHINE:
            optional = (column == "Tệp trong dự án"
                        or column == "Dòng ghi công" and row["Bắt buộc ghi công"] == "Không")
            if row[column] in ("", "-", "–", "—") and not (optional and row[column] == ""):
                bad(f"ô trống hoặc chỉ có gạch: {column}")
        for column in ("Bắt buộc ghi công", "Cấm phát lại tệp gốc"):
            if row[column] not in ("Có", "Không"):
                bad(f"{column} phải là Có hoặc Không")
        required += row["Bắt buộc ghi công"] == "Có"
        if row["Trạng thái"] not in STATES:
            bad("trạng thái lạ")
        for path in filter(None, (p.strip() for p in row["Tệp trong dự án"].split(";"))):
            if not path.startswith("Assets/"):
                bad(f"đường dẫn không nằm trong Assets/: {path}")
            elif row["Cấm phát lại tệp gốc"] == "Có" and not path.startswith(RESTRICTED):
                bad(f"phải nằm trong Restricted/: {path}")
        evidence = PROJECT / row.get("Bằng chứng", "")
        if not row.get("Bằng chứng", "").startswith("docs/licenses/") or not evidence.is_dir():
            bad("Bằng chứng không trỏ tới thư mục có thật trong docs/licenses/")
        elif (evidence / "OFL.txt").is_file():
            notice = (evidence / "OFL.txt").read_text(encoding="utf-8").splitlines()[0]
            if not notice.startswith("Copyright") or notice not in row["Dòng ghi công"]:
                bad("Dòng ghi công không chứa nguyên văn dòng bản quyền trong OFL.txt")

    manifest = json.loads((PROJECT / "docs/team/first-playable/asset-manifest.json")
                          .read_text(encoding="utf-8"))
    for asset in manifest["assets"]:
        row = ledger.get(asset["id"])
        if row is None:
            errors.append(f"{asset['id']} có trong kê khai nhưng thiếu trong sổ")
        elif ((row["Tên"], row["Tác giả"], row["Giấy phép"])
              != (asset["name"], asset["author"], asset["license"])
              or (row["Bắt buộc ghi công"] == "Có") != asset["attributionRequired"]
              or (row["Cấm phát lại tệp gốc"] == "Không") != asset["redistributeOriginal"]):
            errors.append(f"{asset['id']} lệch giữa sổ và kê khai")

    own = next(len(t[1]) - 1 for t in found if t is not third[0])
    print("\n".join("LỖI " + e for e in errors) or "ĐẠT")
    print(f"{len(ledger)} asset, {len(header)} cột, {required} dòng bắt buộc ghi công, "
          f"{own} dòng tự làm, "
          f"{len(errors)} lỗi")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
