"""Reads the pictures of the scenario "aimed": what gun and arms cover, and how bright the arms are.

  python -I tools/qa/aimed.py .tmp/qa/out/b4v/aimed [side of the middle square, default 400]

The square is measured in a picture 1080 lines high, like the one the player sees. Light: 250 of 255 and more counts as burnt out.
Writes one sheet with the marked pictures beside the folder.
"""
import collections
import glob
import os
import sys

import numpy as np
from PIL import Image, ImageDraw


def load(path):
    return np.asarray(Image.open(path).convert('RGB')).astype(np.int16)


def light(picture):
    return picture[..., 0] * 0.299 + picture[..., 1] * 0.587 + picture[..., 2] * 0.114


def clean(mask):
    """Noise is single pixels, a gun is not: a pixel counts when most of its neighbours do."""
    padded = np.pad(mask.astype(np.uint8), 2)
    total = sum(np.roll(np.roll(padded, dy, 0), dx, 1) for dy in range(-2, 3) for dx in range(-2, 3))
    return total[2:-2, 2:-2] >= 13


def differs(a, b):
    return clean(np.abs(a - b).max(axis=2) > 9)


def main():
    # The console of a child process has the code page of Windows, and the names of the nights are Vietnamese.
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    folder, side = sys.argv[1].rstrip('/\\'), int(sys.argv[2]) if len(sys.argv) > 2 else 400
    names = sorted({os.path.basename(p).rsplit('-1-all', 1)[0] for p in glob.glob(os.path.join(folder, 'aimed-*-1-all.png'))})
    rows, tiles = [], []
    for name in names:
        full, no_arms, nothing = (load(os.path.join(folder, name + end)) for end in ('-1-all.png', '-2-no-arms.png', '-3-nothing.png'))
        height, width = full.shape[:2]
        both, arms = differs(full, nothing), differs(full, no_arms)
        half = round(side * height / 1080 / 2)
        square = (slice(height // 2 - half, height // 2 + half), slice(width // 2 - half, width // 2 + half))
        above = (slice(height // 2 - half, height // 2), square[1])
        shine, world = light(full), light(nothing)
        row = collections.OrderedDict(name=name, whole=100 * both.mean(), square=100 * both[square].mean(), above=100 * both[above].mean(), below=200 * both[square].mean() - 100 * both[above].mean(),
                                      arms=100 * arms.mean(), light=shine[arms].mean() if arms.any() else 0, burnt=100 * (shine[arms] >= 250).mean() if arms.any() else 0,
                                      near=100 * (shine[arms] >= 225).mean() if arms.any() else 0, around=world[~both].mean())
        for end, key in (('-4-no-hand-lamp.png', 'nolamp'), ('-5-no-muzzle-light.png', 'noflash')):
            path = os.path.join(folder, name + end)
            row[key] = light(load(path))[arms].mean() if os.path.exists(path) and arms.any() else None
        rows.append(row)
        picture = full.astype(np.uint8).copy()
        edge = both ^ clean(np.roll(both, 3, 0) & np.roll(both, -3, 0) & np.roll(both, 3, 1) & np.roll(both, -3, 1))
        picture[edge] = (0, 255, 255)
        image = Image.fromarray(picture)
        draw = ImageDraw.Draw(image)
        draw.rectangle((width // 2 - half, height // 2 - half, width // 2 + half, height // 2 + half), outline=(255, 0, 255), width=3)
        draw.text((20, 20), '%s   square %.0f %%' % (name, row['square']), fill=(255, 255, 0), font_size=44)
        tiles.append(image.resize((960, round(960 * height / width))))
    print('%-28s %7s %8s %7s %7s | %6s %6s %6s %6s %7s | %s' % ('', 'whole', 'square', 'above', 'below', 'arms', 'light', '>=225', '>=250', 'around', 'arms without the lamp of the hands / without the light of the muzzle'))
    for r in rows:
        print('%-28s %6.1f%% %7.1f%% %6.1f%% %6.1f%% | %5.1f%% %6.0f %5.1f%% %5.1f%% %7.0f | %s / %s' % (
            r['name'][6:], r['whole'], r['square'], r['above'], r['below'], r['arms'], r['light'], r['near'], r['burnt'], r['around'],
            '-' if r['nolamp'] is None else '%.0f' % r['nolamp'], '-' if r['noflash'] is None else '%.0f' % r['noflash']))
    if tiles:
        high = tiles[0].height
        sheet = Image.new('RGB', (1920, high * ((len(tiles) + 1) // 2)))
        for i, tile in enumerate(tiles):
            sheet.paste(tile, (960 * (i % 2), high * (i // 2)))
        sheet.save(folder + '-sheet.jpg', quality=88)
        print(folder + '-sheet.jpg')


if __name__ == '__main__':
    main()
