"""Keeps the survivors as they are without gear, before the game gets the new ones: the gear pipeline always starts from these.

    python -X utf8 -I tools/art/survivor_base.py

Copies Survivor_<Name>/{MS_*.fbx, T_*_BC, _N, _MOS.png} from Assets to .tmp/asset-work/gear/base, only when the FBX there still has
one material (a second one means the gear is already on it) and the copy does not exist yet. On a new machine run
tools/blender/survivors.cmd first and put its files into Assets.
"""
import os
import shutil
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import survivor_fit as fit  # noqa: E402

PEOPLE = ("Worker", "Nurse", "Doctor", "Guard", "Vendor", "Mechanic")
GAME = os.path.join(fit.ROOT, "Assets", "GameZombie", "Art", "Characters", "Survivors")
KEPT = os.path.join(fit.WORK, "base")


def main():
    wanted = {n: os.path.join(GAME, f"Survivor_{n}") for n in PEOPLE if not os.path.isdir(os.path.join(KEPT, f"Survivor_{n}"))}
    geared = [n for n, folder in wanted.items() if max(fit.fbx(os.path.join(folder, f"MS_Survivor_{n}.fbx"))["slots"]) > 1]
    if geared:
        sys.exit("These already carry gear, restore the plain ones first: " + ", ".join(geared))
    for n, folder in wanted.items():
        part = os.path.join(KEPT + ".new", f"Survivor_{n}")
        os.makedirs(part, exist_ok=True)
        for f in (f"MS_Survivor_{n}.fbx", *(f"T_Survivor_{n}_{k}.png" for k in ("BC", "N", "MOS"))):
            shutil.copyfile(os.path.join(folder, f), os.path.join(part, f))
    if wanted:
        os.makedirs(KEPT, exist_ok=True)
        for n in wanted:
            os.replace(os.path.join(KEPT + ".new", f"Survivor_{n}"), os.path.join(KEPT, f"Survivor_{n}"))
        os.rmdir(KEPT + ".new")
    print("BASE", KEPT, "copied:", ", ".join(wanted) or "nothing, all there")


if __name__ == "__main__":
    main()
