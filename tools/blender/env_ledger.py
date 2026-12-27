"""Write the environment kit into THIRD_PARTY_ASSETS.md from kit.json. Safe to rerun.

    python -I tools/blender/env_ledger.py && python -I tools/check-ledger.py

Touches only "Tệp trong dự án" and "Thay đổi" of the rows in CHANGES, and the kit's own lines under "Tự làm".
"""
import importlib.util
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
KIT = ROOT / ".tmp/asset-staging/processed/environment"
LEDGER = ROOT / "THIRD_PARTY_ASSETS.md"
MESHES = "Assets/GameZombie/Art/Environment/"
SURFACES = "Assets/GameZombie/Art/Textures/Surfaces/"
DECALS = "Assets/GameZombie/Art/Textures/Decals/"
BAKED, BACKDROPS = "Assets/GameZombie/Scenes/", "Assets/GameZombie/UI/Backdrops/*.png"
DAY, AI = "2026-12-26", "Không có mẫu thu; script do Claude viết"
PACK = "Hạ còn tối đa 2K, chỉnh màu, gói lại kênh MOS (kim loại, AO, vũng nước, độ nhẵn)"
EYES = "; đã mở và soát normal, độ nhám 2026-12-26: không có chữ, logo"
MESH = "Dựng LOD, đặt lại gốc và đơn vị mét"
ONLY = "Chỉ dùng lưới, không chép texture nào của gói; vật liệu tự làm hoặc CC0. " + MESH
CHANGES = {
    "TPA-041": PACK + "; thêm bản ướt có vũng nước", "TPA-043": PACK + "; hai bản sàn và thô",
    "TPA-046": PACK, "TPA-048": PACK + "; ba màu vôi dùng chung N/MOS", "TPA-049": PACK, "TPA-050": PACK, "TPA-054": PACK, "TPA-055": PACK, "TPA-078": PACK,
    "TPA-080": PACK + "; ba màu sơn dùng chung N/MOS",
    "TPA-066": "Tách vệt bẩn thành decal có alpha, thêm vệt chảy sinh bằng script", "TPA-069": "Tách vệt bẩn thành decal có alpha, thêm vệt chảy sinh bằng script",
    "TPA-001": MESH + ". Chỉ dùng bản trơn, bỏ mesh và texture graffiti. " + PACK + EYES,
    "TPA-005": MESH + ". Chỉ dùng bản trơn, đã xóa tem hãng trên màu và normal. " + PACK + EYES,
    "TPA-008": MESH + ". " + PACK + "; thêm bản đồ phát sáng" + EYES,
    "TPA-009": MESH + ". " + PACK + EYES, "TPA-011": MESH + ". " + PACK + EYES,
    "TPA-013": MESH + ". Thay toàn bộ texture màu bằng đen nhám. " + PACK + EYES,
    "TPA-014": MESH + ". Đã xóa chữ và ký hiệu. " + PACK + EYES,
    "TPA-015": MESH + ". Đã xóa logo, chữ và ký hiệu, sơn lại màu. " + PACK + EYES,
    "TPA-038": MESH + ". " + PACK + EYES,
    "TPA-138": MESH + ". Ba màu ghế dùng chung N/MOS, đổi màu và độ nhẵn", "TPA-143": MESH + ". Đổi màu vải, gói lại kênh MOS",
    "TPA-124": ONLY, "TPA-125": ONLY + ". Bỏ cân có logo", "TPA-135": ONLY + ". Bỏ mọi bảng chữ và ảnh món ăn",
    "TPA-141": ONLY + ". Bỏ toàn bộ rác có nhãn", "TPA-142": ONLY,
}


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    spec = importlib.util.spec_from_file_location("env_materials", Path(__file__).with_name("env_materials.py"))
    table = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(table)
    kit = json.loads((KIT / "kit.json").read_text(encoding="utf-8"))

    of, own = {}, {}
    for piece in kit["pieces"].values():
        # Font rows cover the font files; the signs are pictures drawn with them.
        sources = [s for s in piece["sources"] if s not in ("TPA-117", "TPA-118")]
        for s in sources:
            of.setdefault(s, set()).add(piece["unityPath"])
        if not sources:
            own[piece["unityPath"]] = "tools/blender/" + piece.get("script", "env_pieces") + ".py"
    own[MESHES + "Collision/MS_Env_*_COL.fbx"] = "tools/blender/env_kit_build.py"
    own[SURFACES + "T_Env_NightSky_BC.png"] = "tools/blender/env_unity_export.py"
    own[BACKDROPS] = "Scripts/Editor/Art/KeyArt.cs (chụp từ màn chơi)"
    # Lightmaps and reflections that Unity bakes from the scenes.
    own.update({BAKED + scene + "/**": "tools/bake-lighting.cmd" for scene in ("Level_M1", "PerfHorde")})
    source_of = {**table.SURFACE_SOURCES, **table.PROPS, "DecalLeakA": "TPA-066", "DecalLeakB": "TPA-069"}
    for name, s in list(source_of.items()):
        source_of.setdefault(table.SHARED.get(name, name), s)
    for f in sorted((KIT / "Materials").glob("T_Env_*.png")):
        name = f.stem[len("T_Env_"):].rsplit("_", 1)[0]
        path = (DECALS if name.startswith("Decal") else SURFACES) + f.name
        if name in source_of:
            of.setdefault(source_of[name], set()).add(path)
        else:
            fonts = " (chữ vẽ bằng font TPA-117, TPA-118)" if name in ("Signs", "DecalStencil", "Home") else ""
            own[path] = "tools/blender/env_textures" + ("_home" if name in ("Home", "TVStatic") else "") + ".py" + fonts
    if set(of) != set(CHANGES):
        sys.exit(f"LỖI nguồn lệch: {sorted(set(of) ^ set(CHANGES))}")

    mine = re.compile(r"/(MS|T)_Env_")
    lines, out, done = LEDGER.read_text(encoding="utf-8").splitlines(), [], set()
    header = next(re.split(r"(?<!\\)\|", l) for l in lines if l.startswith("| ID |"))
    at = {c.strip(): i for i, c in enumerate(header)}
    for line in lines:
        m = re.match(r"\| (TPA-\d+) \|", line)
        if m and m[1] in of:
            c = re.split(r"(?<!\\)\|", line)
            if c[at["Trạng thái"]].strip() != "Được dùng":
                sys.exit(f"LỖI {m[1]} không ở trạng thái Được dùng")
            others = [p.strip() for p in c[at["Tệp trong dự án"]].split(";") if p.strip() and not mine.search(p)]
            c[at["Tệp trong dự án"]] = " " + "; ".join(others + sorted(of[m[1]])) + " "
            old, new = c[at["Thay đổi"]].strip(), "Kit bối cảnh: " + CHANGES[m[1]]
            c[at["Thay đổi"]] = " " + (old.split("Kit bối cảnh:")[0].strip() + " " + new).strip() + " "
            line = "|".join(c)
            done.add(m[1])
        elif re.match(r"\| Assets/\S*/(MS|T)_Env_", line) or line.startswith(("| " + BAKED, "| " + BACKDROPS)):
            continue
        out.append(line)
    if done != set(of):
        sys.exit(f"LỖI thiếu dòng: {sorted(set(of) - done)}")
    end = max(i for i, l in enumerate(out) if l.startswith("|"))
    out[end + 1:end + 1] = [f"| {p} | {s} | {DAY} | {AI} |" for p, s in sorted(own.items())]
    LEDGER.write_text("\n".join(out) + "\n", encoding="utf-8", newline="\n")
    print(f"SỔ: {len(of)} dòng TPA, {len(own)} dòng tự làm")


if __name__ == "__main__":
    main()
