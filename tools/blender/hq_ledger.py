"""Writes the HQ props into THIRD_PARTY_ASSETS.md. Safe to run again.

    python -X utf8 -I tools/blender/hq_ledger.py && python -I tools/check-ledger.py

Which source went into which file comes from hq_table.py and EnvKit_HQ.json, the rest from the manifest. Rows from TPA-191 on are written whole; in older rows
only the files, the state and the sentence that starts with "Thư viện Hq_:" change. GZ_HQ_OUT: where the built Assets/ is, default the project.
"""
import json
import os
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hq_paint
import hq_table
from hq_cards import SOURCES

PROJECT = Path(__file__).resolve().parents[2]
OUT = Path(os.environ.get("GZ_HQ_OUT") or PROJECT)
LEDGER, MANIFEST = PROJECT / "THIRD_PARTY_ASSETS.md", PROJECT / "docs/team/first-playable/asset-manifest.json"
DAY = "2026-12-29"
MESHES, PICTURES = "Assets/GameZombie/Art/Environment/HQ/", "Assets/GameZombie/Art/Textures/HQ/"
# What had to go from the pictures of a source (hq_paint.EDITS), and shapes that exist for real.
MARKS = {
    "p:korean_fire_extinguisher_01": "tem chữ Hàn thay bằng CHỮA CHÁY", "p:Megaphone_01": "tên hãng", "s:stereo-mixer": "chữ Soundcraft và bảng tên", "s:stage-monitor": "logo hãng", "s:microphone": "tên hãng",
    "p:power_box_01": "nhãn PowerHaven và hai tem chữ", "p:utility_box_01": "tem DANGER thay bằng NGUY HIỂM CÓ ĐIỆN tự vẽ", "p:utility_box_02": "tem DANGER thay bằng NGUY HIỂM CÓ ĐIỆN tự vẽ",
    "p:security_camera_01": "tem mã", "p:security_camera_02": "tem và logo", "p:plastic_jerrycan": "chữ và ký hiệu", "p:cement_bag": "toàn bộ nhãn Hy Lạp thay bằng XI MĂNG BẾN SƯƠNG tự đặt",
    "p:small_lpg_tank": "nhãn Greg's Gas, chữ WARNING", "p:portable_generator": "nhãn máy", "p:WetFloorSign_01": "chữ Anh thay bằng CHÚ Ý, SÀN ƯỚT", "p:metal_tool_chest": "logo", "p:tire_pump": "chữ trên thân",
    "p:industrial_pastic_container": "tem chữ", "p:old_military_crate": "chữ khắc", "p:old_military_compressor": "bảng tên máy", "p:Television_01": "tên hãng và chữ nút", "p:boombox": "tên hãng và chữ nút",
    "p:wall_clock": "chữ URBAN QUARTZ", "p:cassette_player": "tên máy", "p:plastic_thermos": "nhãn", "p:BarberShopChair_01": "tên hãng KOKEN", "p:plastic_container": "logo nắp",
    "p:hanging_picture_frame_01": "tranh gốc thay bằng tranh sen và bảng nội quy tự vẽ", "p:hanging_picture_frame_02": "tranh gốc thay bằng tranh đồng quê và giấy khen tự vẽ",
    "p:wine_bottles_01": "bốn nhãn gốc thay bằng nhãn rượu Việt tự đặt", "p:vintage_suitcase": "nhãn dán", "s:super-cub": "mọi chữ và logo Honda, biển số", "s:scooter-ds50": "mọi chữ Derbi, DS50; biển số thay bằng số giả 00-B1 047.21",
    "s:washing-machine": "tên hãng", "s:electric-fan": "tên hãng và chữ nút", "s:treadle-sewing-machine": "tên hãng trên thân và bàn đạp",
}
SHAPES = {"s:super-cub": "Dáng xe số có thật: đặt tên trung tính Hq_MotorbikeCub, không nhắc hãng", "s:scooter-ds50": "Dáng xe ga có thật: đặt tên trung tính Hq_ScooterOld", "s:stereo-mixer": "Dáng bàn trộn có thật: tên trung tính",
          "s:abandoned-bus": "Cùng gói với TPA-145 (cùng tác giả, cùng trang); bản này là lần tải 2026-12-29", "s:rice-cooker": "Hai vật liệu gốc không có ảnh đã sơn lại"}
# Why a downloaded model is not in the game.
DROPPED = {
    "Barrel_01": "thùng đỏ có hình nổ: người chơi sẽ tưởng bắn vào thì nổ; đã có hai loại thùng khác",
    "compost_bags": "chữ tiếng Anh to trên khắp bao",
    "industrial_pipe_lamp": "đèn bàn kiểu ống nước công nghiệp Âu Mỹ, không hợp hẻm phố",
    "ladder_sectioned_01": "thang ghép chuyên dụng, hình lạ, không gặp ở phố Việt Nam",
    "can_rusted": "nhãn tiếng Anh chiếm cả mặt lon",
    "spray_paint_bottles": "nhãn tiếng Anh; đồ quá nhỏ",
    "wooden_bucket_01": "xô gỗ đai sắt kiểu Âu cổ",
    "wooden_military_crate": "rương gỗ chữ tiếng Anh, giống rương báu",
    "planter_box_02": "trùng dáng và vật liệu với planter_box_01",
    "jacaranda_tree": "cây cao 20 m, gói 1k đã 215 MB; quá nặng cho hẻm",
    "seeding_tray_01": "khay ươm nhỏ, ít giá trị",
    "electric_stove": "bếp điện liền lò kiểu Mỹ, bếp Việt Nam dùng bếp ga",
    "vintage_microwave": "lò vi sóng ốp gỗ thập niên 70 kiểu Mỹ",
    "vintage_electric_kettle": "ấm điện đồng cổ kiểu Anh",
    "painted_wooden_sofa": "ghế băng cổ điển Bắc Âu",
    "painted_wooden_shelves": "kệ đồng quê Âu",
    "painted_wooden_bench": "ghế băng đồng quê Âu",
    "SchoolDesk_01": "bàn học kiểu Mỹ",
    "SchoolChair_01": "ghế học sinh kiểu Mỹ",
    "wooden_stool_02": "ghế cao 18 cm, sai cỡ người dùng",
    "wooden_bowl_01": "bát đẽo gốc cây, không gặp trong nhà phố",
    "tea_set_01": "bộ tách trà kiểu Anh",
    "ceramic_vase_03": "bình vuông nhỏ, trùng công dụng với ceramic_vase_01",
    "CashRegister_01": "máy tính tiền cổ kiểu Mỹ, có tên hãng",
    "long_life_food": "đồ hộp nhãn tiếng Anh; tiệm đã có hàng nhãn Việt tự vẽ",
    "food_avocado_01": "giảm lưới xong nhìn như quả trứng xám, không nhận ra là quả bơ; đã có 11 loại trái cây đẹp hơn",
    "lemon": "chợ Việt Nam bán chanh xanh, đã có food_lime_01",
    "wooden_crate_02": "chữ tiếng Anh khắc trên mặt; trùng wooden_crate_01",
    "plastic_crate_01": "TPA-010 đã gỡ từ trước vì logo GALLER đúc nổi",
    "water_manhole_cover": "chữ WATER đúc nổi trong lưới, không xóa bằng ảnh được",
    "fire_alarm": "chữ tiếng Anh đúc nổi trong lưới",
    "modular_electric_cables": "bộ mô-đun rời phải ghép tay theo từng bức tường; dây điện đã có trong bộ mẫu cũ, chưa cảnh nào gọi",
    "modular_pipes_plastic_01": "bộ mô-đun rời phải ghép tay theo từng bức tường; ống nước đã có trong bộ mẫu cũ, chưa cảnh nào gọi",
    "modular_metal_gutter": "bộ mô-đun rời kiểu máng Âu; chưa cảnh nào gọi",
    "vegetable-rack": "do Tripo sinh (vật liệu tên tripo_material): gói miễn phí của Tripo cấm thương mại và người đăng không nói dùng gói nào",
    "minivan": "tên nút kiểu bản mod trò chơi lái xe (chassis_dummy, bonnet_dummy), dáng và biển hiệu Wuling: không chắc người đăng có quyền",
}


def cells(line): return re.split(r"(?<!\\)\|", line)


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    kit = {p["name"]: p for p in json.loads((OUT / "Assets/GameZombie/Art/Environment/EnvKit_HQ.json").read_text(encoding="utf-8"))["pieces"]}
    assets = json.loads(MANIFEST.read_text(encoding="utf-8"))["assets"]
    by = {a["destination"]: a for a in assets}
    files, names = {}, {}
    for name, row in hq_table.ROWS.items():
        if name not in kit:
            continue
        for s in row["sources"]:
            key = s.get("src") or s.get("skin", "").split("#")[0]
            key = SOURCES.get(key[2:], key) if key.startswith("c:") else key
            if not key:
                continue
            a = by.get(("polyhaven/" if key[0] == "p" else "sketchfab/") + key[2:])
            if a is None:
                sys.exit(f"LỖI {name}: {key} không có trong kê khai")
            names[a["id"]] = key
            own = files.setdefault(a["id"], [])
            own += [MESHES + f"MS_Env_{n}.fbx" for n in (name, name + "_Glass") if n in kit and MESHES + f"MS_Env_{n}.fbx" not in own]
            page = row["page"]
            end = ".png" if hq_table.PAGES[page].get("leaf") else ".jpg"
            own += [p for p in (PICTURES + f"T_Env_{page}_BC{end}", PICTURES + f"T_Env_{page}_N.jpg", PICTURES + f"T_Env_{page}_MOS.png") if p not in own]

    def change(tpa):
        key = names[tpa]
        cards = any(s.get("src", "").startswith("c:") and SOURCES[s["src"][2:]] == key for r in hq_table.ROWS.values() for s in r["sources"])
        text = f"Thư viện Hq_: xử lý {DAY} bằng tools/blender/hq_build.py: đặt lại gốc và đơn vị mét, bỏ mặt không thấy được, 3 mức chi tiết, gom chung trang ảnh, chỉnh màu cho hợp game"
        text += "; vách lưới hoặc tán lá chụp thành thẻ alpha (hq_cards.py)" if cards else ""
        text += "; đã xóa trên ảnh màu và normal: " + MARKS[key] if key in MARKS else ""
        return text + ("; bản gốc giữ trong SourceArt/ đã thu gọn (bỏ phần không dùng, ảnh tối đa 2048) bằng tools/blender/hq_originals.py" if key[0] == "s" else "")

    def risk(tpa):
        key = names[tpa]
        return f"Đã soát ảnh màu và normal {DAY}: " + ("không còn chữ, logo gốc" if key in MARKS else "không có chữ, logo") + ("; " + SHAPES[key] if key in SHAPES else "")

    for key in {k.split("#")[0] for k in hq_paint.EDITS} - set(MARKS):
        sys.exit("LỖI thiếu lời ghi cho " + key)
    lines = LEDGER.read_text(encoding="utf-8").splitlines()
    top = next(i for i, l in enumerate(lines) if l.startswith("| ID |"))
    at = {c.strip(): i for i, c in enumerate(cells(lines[top])) if c.strip()}
    old, rest = {}, []
    end = top + 2
    while lines[end].startswith("| TPA-"):
        c = cells(lines[end]); old[c[1].strip()] = c; end += 1
    for a in assets:
        tpa = a["id"]
        if tpa in files and tpa < "TPA-191":
            c = old[tpa]; put = lambda k, v: c.__setitem__(at[k], f" {v} " if v else "  ")
            others = [p.strip() for p in c[at["Tệp trong dự án"]].split(";") if p.strip() and "_Hq" not in p]
            put("Tệp trong dự án", "; ".join(others + files[tpa]))
            put("Thay đổi", (c[at["Thay đổi"]].split("Thư viện Hq_:")[0].strip() + " " + change(tpa)).strip())
            before = c[at["Rủi ro, việc cần kiểm"]].split("Thư viện Hq_:")[0].strip()
            before = re.sub(r"^ĐIỀU KIỆN: ?", "Điều kiện cũ, đã làm: ", before)
            put("Rủi ro, việc cần kiểm", (before.rstrip(". ") + (". " if before else "") + "Thư viện Hq_: " + risk(tpa)[0].lower() + risk(tpa)[1:]).strip())
            put("Trạng thái", "Được dùng")
        elif "TPA-191" <= tpa < "TPA-400":
            size = sum(f["bytes"] for f in a["files"]) / 1e6; used = tpa in files; poly = a["source"] == "Poly Haven"
            why = DROPPED.get(a["name"]) or DROPPED.get(a["destination"].split("/")[1])
            # Other seats build from the same source: their files and their sentence stay.
            before = old.get(tpa)
            others = [p.strip() for p in before[at["Tệp trong dự án"]].split(";") if p.strip() and "_Hq" not in p] if before else []
            said = before[at["Thay đổi"]].split("Thư viện Hq_:")[0].strip() if before and others else ""
            state, note = ("Được dùng", risk(tpa)) if used else ("Đã gỡ", f"Đã xem {DAY}, không dùng: {why}") if why else ("Chờ duyệt", f"Đã tải và xem {DAY}, chưa chuẩn hóa xong nên chưa có trong game")
            if others and not used:
                state, note = "Được dùng", f"Đã soát ảnh màu {DAY}: không có chữ, logo"
            row = [tpa, a["name"], a["author"], a["source"], a["category"], a["license"], "Có" if a["attributionRequired"] else "Không", "Không", a["attribution"] or "", "; ".join(others + files.get(tpa, [])), "Không", state,
                   (said + " " + (change(tpa) if used else "")).strip(), note, "docs/licenses/" + ("source-polyhaven/" if poly else tpa + "/"), a["sourcePage"], a["licenseUrl"], a["destination"], f"{len(a['files'])} / {size:.1f}",
                   "xem kê khai" if poly else "xem kê khai; zip gốc " + a["package"]["sha256"]]
            old[tpa] = ["", *(f" {str(v).replace('|', chr(92) + '|')} " if v != "" else "  " for v in row), ""]
    lines[top + 2:end] = ["|".join(old[k]) for k in sorted(old)]
    own = f"| {PICTURES}T_Env_Hq* | tools/blender/hq_paint.py, hq_pictures.py: nhãn, biển, tranh sen, tranh đồng quê, giấy khen, bảng nội quy vẽ thêm lên trang ảnh (chữ vẽ bằng font TPA-117, TPA-118) | {DAY} | Không có ảnh do AI sinh; script do Claude viết |"
    lines = [l for l in lines if not l.startswith(f"| {PICTURES}T_Env_Hq* |")]
    last = max(i for i, l in enumerate(lines) if l.startswith("|"))
    lines.insert(last + 1, own)
    count = {}
    for c in old.values():
        count[c[at["Nguồn"]].strip()] = count.get(c[at["Nguồn"]].strip(), 0) + 1
    text = "\n".join(lines) + "\n"
    for name in ("Poly Haven", "Sketchfab"):
        text = re.sub(r"\*\*%s\*\* \(\d+\)" % name, f"**{name}** ({count[name]})", text)
    LEDGER.write_text(text, encoding="utf-8", newline="\n")
    print(f"SỔ: {len(files)} nguồn của thư viện Hq_, {len(old)} dòng TPA; Poly Haven {count['Poly Haven']}, Sketchfab {count['Sketchfab']}")


if __name__ == "__main__":
    main()
