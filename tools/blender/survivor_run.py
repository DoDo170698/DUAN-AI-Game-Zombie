"""Several survivor steps in one Blender, so that only one runs at a time:

    survivor_run.py -- gear Nurse + py survivor_cloth.py Nurse + py survivor_paint.py Nurse + pack Nurse --out DIR + look out.png --people Nurse

"py" runs a script of tools/art with the system's Python. A step that fails skips the rest of that person, not of the others.
Every step reads the scripts of this folder again, so that one can be corrected while a long run is under way.
"""
import importlib
import os
import subprocess
import sys
import time
import traceback

import bpy

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

steps, now = [], []
for a in sys.argv[sys.argv.index("--") + 1:] + ["+"]:
    if a == "+":
        steps, now = steps + ([now] if now else []), []
    else:
        now.append(a)
bad = {}
for s in steps:
    who = s[2] if s[0] == "py" else s[1] if s[0] != "look" else None
    if who in bad:
        print("SKIPPED", " ".join(s)[:90], flush=True)
        continue
    t = time.time()
    for name, m in list(sys.modules.items()):
        if name != "__main__" and os.path.normcase(getattr(m, "__file__", None) or "").startswith(os.path.normcase(HERE)):
            del sys.modules[name]
    try:
        if s[0] == "py":
            bpy.ops.wm.read_factory_settings(use_empty=True)        # give the memory back first
            r = subprocess.run(["python", "-X", "utf8", "-I", os.path.join(os.path.dirname(HERE), "art", s[1]), *s[2:]], capture_output=True, text=True, encoding="utf8")
            print(r.stdout[-4000:], r.stderr[-4000:], flush=True)
            if r.returncode:
                raise RuntimeError(f"{s[1]} ended with {r.returncode}")
        else:
            sys.argv = [s[0], "--"] + s[1:]
            importlib.import_module("survivor_" + s[0]).main()
        print("STEP", " ".join(s)[:90], f"{time.time() - t:.1f} s", flush=True)
    except Exception:
        bad[who] = True
        traceback.print_exc()
        print("FAILED", " ".join(s)[:90], flush=True)
sys.exit(1 if bad else 0)
