"""Only how bright the arms are in the pictures of the scenario "aimed" (L-20): two of the five pictures of each place, so it is
quick on a slow disk. The rest of the numbers: aimed.py.

  python -I tools/qa/arms.py .tmp/qa/out/b5/aimed
"""
import glob
import os
import sys

import numpy as np
from PIL import Image


def load(path):
    image = Image.open(path).convert('RGB')
    return np.asarray(image.resize((image.width // 2, image.height // 2), Image.BOX)).astype(np.int16)


def clean(mask):
    padded = np.pad(mask.astype(np.uint8), 1)
    total = sum(np.roll(np.roll(padded, dy, 0), dx, 1) for dy in range(-1, 2) for dx in range(-1, 2))
    return total[1:-1, 1:-1] >= 5


def main():
    # The console of a child process has the code page of Windows, and the names of the nights are Vietnamese.
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    folder = sys.argv[1].rstrip('/\\')
    print('%-28s %7s %7s %7s %7s' % ('', 'arms', 'light', '>=225', '>=250'), flush=True)
    worst = 0
    for path in sorted(glob.glob(os.path.join(folder, 'aimed-*-1-all.png'))):
        name = os.path.basename(path)[6:-len('-1-all.png')]
        full, bare = load(path), load(path.replace('-1-all.png', '-2-no-arms.png'))
        arms = clean(np.abs(full - bare).max(axis=2) > 9)
        if not arms.any():
            print('%-28s no arms in the picture' % name, flush=True)
            continue
        light = (full[..., 0] * 0.299 + full[..., 1] * 0.587 + full[..., 2] * 0.114)[arms]
        near = 100 * (light >= 225).mean()
        worst = max(worst, near)
        print('%-28s %6.1f%% %7.0f %6.1f%% %6.1f%%' % (name, 100 * arms.mean(), light.mean(), near, 100 * (light >= 250).mean()), flush=True)
    print('worst %.1f %% of the arms at 225 and more; the limit is 3 %%: %s' % (worst, 'pass' if worst <= 3 else 'FAIL'))


if __name__ == '__main__':
    main()
