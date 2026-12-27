"""Do lightmap UV triangles overlap? 60000 random points per mesh, exact point-in-triangle test.
    python -I tools/blender/stage_uv_check.py <_uv2.json written by stage_check.py>"""
import json, sys
import numpy as np
rng, worst = np.random.default_rng(1), 0
for name, faces in json.load(open(sys.argv[1])).items():
    p, n = rng.random((60000, 2)), np.zeros(60000, int)
    for a, b, c in (np.array(f) for f in faces if len(f) == 3):
        det = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(det) < 1e-14: continue
        d = p - a; u = (d[:, 0] * (c[1] - a[1]) - d[:, 1] * (c[0] - a[0])) / det; v = (d[:, 1] * (b[0] - a[0]) - d[:, 0] * (b[1] - a[1])) / det
        n += (u > 1e-9) & (v > 1e-9) & (u + v < 1 - 1e-9)
    over = (n > 1).sum() / max(1, (n > 0).sum()); worst = max(worst, over)
    print("%-42s used %3.0f %%  overlap %.2f %%" % (name, (n > 0).mean() * 100, over * 100))
print("worst overlap %.2f %%" % (worst * 100))
