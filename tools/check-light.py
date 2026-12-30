"""Cảnh nào còn đúng ánh sáng đã nướng, cảnh nào phải nướng lại. Không cần mở Unity, chạy trong vài giây.

    python -X utf8 -I tools/check-light.py .                    dự án này
    python -X utf8 -I tools/check-light.py . <dự án khác>       kèm danh sách tệp khác nhau giữa hai bên

Cùng cách tính với EnvBake.InputHash. Nướng lại hết mất hơn 1 giờ, nên xem trước khi chạy tools\\full-build.cmd.
"""
import hashlib
import json
import sys
from pathlib import Path

ROOT = "Assets/GameZombie"
SHARED = ["LightingBuilder.cs", "LevelFurniture.cs", "Art/EnvKit.cs", "Art/EnvMaterials.cs", "Art/EnvLevelArt.cs", "Art/EnvLevelProps.cs", "Art/EnvLevelLamps.cs",
          "Art/EnvMeshes.cs", "Art/EnvBakeSettings.cs", "Art/Pieces/LevelPlan.cs"]
SCENES = {}


def read_scenes(project: Path) -> None:
    """The list stands in EnvBake.cs; a copy here would grow old."""
    import re
    code = text(next((project / ROOT / "Scripts/Editor").rglob("EnvBake.cs")))
    names = {"BuildPaths.LevelScene": "Level_M1", "BuildPaths.PerfScene": "PerfHorde"}
    for path, own in re.findall(r"\(([\w.]+), new(?: string\[0\]|\[\] \{([^}]*)\})\)", code[code.index("Baked ="):code.index("SharedSources")]):
        scene = names.get(path) or re.sub(r"(P\d\d)", r"_\1", "Stage" + path.split(".")[1])
        SCENES[scene] = re.findall(r'"(\w+)"', own)
    more = next((project / ROOT / "Scripts/Editor").rglob("MoreStages.cs"), None)
    if more is None:
        print("MoreStages.cs is not here yet: the four stages of 5.5 are not looked at")
        return
    # MoreStages.Baked: every pair of the list that has no line above, with the files of its two pieces.
    pieces = {k: v for k, v in re.findall(r"\[RoutePiece\.(P\d\d)\] = \(\) => new (\w+)\(", text(more))}
    pairs = re.findall(r"new RoutePair\(RoutePiece\.(P\d\d), RoutePiece\.(P\d\d)", text(project / ROOT / "Scripts/Sim/Run/RunPairs.cs").split("All = new[]")[1].split("};")[0])
    for pair in pairs:
        if "Stage_" + "_".join(pair) in SCENES:
            continue
        own = ["StageLayout", "StageTidy", "SignSight", "K01TiemTapHoa", "StageJoint"]
        for piece in pair:
            own += [pieces[piece]] + {"P06": ["HandPaint"], "P07": ["KaraokeArt", "KrKit"]}.get(piece, [])
        SCENES["Stage_" + "_".join(pair)] = own
    # StageDark: the pairs with a second scene, in a night without power.
    dark = project / ROOT / "Scripts/Sim/Run/RunBlackout.cs"
    for pair in re.findall(r"new RoutePair\(RoutePiece\.(P\d\d), RoutePiece\.(P\d\d)", text(dark)) if dark.exists() else []:
        own = ["StageLayout", "StageTidy", "SignSight", "K01TiemTapHoa", "StageJoint"]
        for piece in pair:
            own += [pieces[piece]] + (["HandPaint"] if piece == "P06" else [])
        SCENES["Stage_" + "_".join(pair) + "_Dark"] = own + ["BlackoutLook"] + (["AlleySign"] if pair == ("P02", "P01") else [])



def files(project: Path, scene: str) -> list[Path]:
    root, own = project / ROOT, SCENES[scene]
    kit = next(root.rglob("Art/EnvKit.json"), None) or next(root.rglob("EnvKit.json"))
    listed = [root / "Scripts/Editor" / name for name in SHARED] + [root / "Scripts/Editor/Art/Pieces" / (name + ".cs") for name in own] + [kit]
    if "K01TiemTapHoa" in own:
        listed.append(kit.with_name("EnvKit_K01.json"))
    if "P04XomTro" in own or "P05PhoQuan" in own or "P06BaiGiuXe" in own:
        listed.append(kit.with_name("EnvKit_Street.json"))
    if "P07KaraokeNgoNho" in own and kit.with_name("EnvKit_Karaoke.json").exists():
        listed.append(kit.with_name("EnvKit_Karaoke.json"))
    return listed


def text(path: Path) -> str:
    return path.read_bytes().decode("utf-8-sig").replace("\r\n", "\n")


def main() -> int:
    project = Path(sys.argv[1])
    read_scenes(project)
    stale = 0
    for scene in SCENES:
        want = hashlib.sha256("".join(text(path) for path in files(project, scene)).encode("utf-8")).hexdigest()
        record = project / ROOT / "Scenes" / (scene + "_Lighting.json")
        have = json.loads(record.read_text(encoding="utf-8-sig")) if record.exists() else {}
        good = have.get("inputs") == want
        stale += not good
        print(f"{scene:14} {'CÒN MỚI' if good else 'PHẢI NƯỚNG'}  nướng lúc {have.get('bakedAtUtc', '-')} UTC, {have.get('seconds', 0):.0f} giây, {have.get('lightmaps', 0)} bản đồ sáng, {str(have.get('inputs', '-'))[:10]} / {want[:10]}")
    if len(sys.argv) > 2:
        other = Path(sys.argv[2])
        names = {path.relative_to(project) for scene in SCENES for path in files(project, scene)}
        for name in sorted(names):
            if not (other / name).exists():
                print("THIẾU ở bên kia:", name.as_posix())
            elif text(project / name) != text(other / name):
                print("KHÁC NHAU:", name.as_posix())
    return stale


if __name__ == "__main__":
    sys.exit(main())
