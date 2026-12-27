"""Looks for the grid that the upscaler leaves where light moves over a surface that stands still (defect L-32).

  python -I tools/qa/grid.py [--scale 0.86] [--tell 3] picture-or-folder ...

The upscaler takes the new pixels of every frame at places that repeat every 1 / (1 - scale) pixels: 7.1 for the tier High.
Where its history does not fit any more, the old and the new pixels stand side by side and the picture has a sharp line at
that frequency in both directions. A block of 128 pixels counts when its line is more than 50 times as strong as what is
around it, across and down. The picture that showed the defect first has blocks of 1,000; the middle of all blocks is 5.
Exit code 1 when a picture has more than --most percent of such blocks.
"""
import argparse
import glob
import os
import sys

import numpy as np
from PIL import Image

SIZE, STRONG = 128, 50.0


def blocks(grey, scale):
    """(strength, x, y) of every block that is not black; strength is the smaller one of the two directions."""
    window = np.outer(np.hanning(SIZE), np.hanning(SIZE))
    f = np.abs(np.fft.fftfreq(SIZE))
    line = 1.0 - scale
    band = np.abs(f - line) < 0.02
    near = (f > max(0.06, line - 0.08)) & (f < min(0.45, line + 0.16)) & ~band
    height, width = grey.shape
    for y in range(0, height - SIZE + 1, SIZE // 2):
        for x in range(0, width - SIZE + 1, SIZE // 2):
            block = grey[y:y + SIZE, x:x + SIZE]
            mean = block.mean()
            if mean < 15:
                continue
            power = np.abs(np.fft.fft2((block - mean) * window)) ** 2
            strengths = []
            for row in (power[0] + power[1] + power[-1], power[:, 0] + power[:, 1] + power[:, -1]):
                strengths.append(row[band].max() / (np.median(row[near]) + 1e-9))
            yield min(strengths), x, y


def judge(path, scale):
    with Image.open(path) as picture:
        grey = np.asarray(picture.convert('L'), dtype=np.float64)
    found = sorted(blocks(grey, scale), reverse=True)
    if not found:
        return 0.0, []
    strong = [b for b in found if b[0] > STRONG]
    return 100.0 * len(strong) / len(found), strong


def main():
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('paths', nargs='+')
    parser.add_argument('--scale', type=float, default=0.86)
    parser.add_argument('--most', type=float, default=1.0, help='percent of the blocks')
    parser.add_argument('--tell', type=int, default=2, help='how many of the worst blocks to name')
    options = parser.parse_args()
    files = []
    for path in options.paths:
        files += sorted(glob.glob(os.path.join(path, '**', '*.png'), recursive=True)) if os.path.isdir(path) else [path]
    bad = 0
    for path in files:
        share, strong = judge(path, options.scale)
        if share > options.most:
            bad += 1
            print('GRID %5.1f %% of the blocks  %s  %s' % (share, path.replace('\\', '/'), ' '.join('%.0f at (%d, %d)' % b for b in strong[:options.tell])), flush=True)
    print('%d pictures, %d with a grid' % (len(files), bad))
    return 1 if bad else 0


if __name__ == '__main__':
    raise SystemExit(main())
