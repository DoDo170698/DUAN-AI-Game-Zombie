"""How well zombies far away are seen in the rain, from the pictures of the scenario "rain" (tools/qa/agent/QaWeather.cs).

  python -I tools/qa/rain.py .tmp/qa/out/b51/rain

For every scene there are four pictures per distance, all from one place: dry or rain, with four zombies or "-empty". Where the dry pair differs
the zombies stand; in that shape both weathers are measured. "seen" is how much the zombies change the picture there, out of 255, less what
the picture changes by itself just around them (rain, dust, light); "sharp" is the same against the light of the place, so darkness alone does
not count as bad sight. Kept = rain / dry. Writes one sheet with the pairs beside the folder.
"""
import glob
import os
import re
import sys

import numpy as np
from PIL import Image, ImageDraw


def light(path):
    picture = np.asarray(Image.open(path).convert('RGB')).astype(np.float32)
    return picture[..., 0] * 0.299 + picture[..., 1] * 0.587 + picture[..., 2] * 0.114


def soft(values, size=4):
    """Means of small squares: single drops are thinner than a zombie."""
    height, width = values.shape[0] // size * size, values.shape[1] // size * size
    return values[:height, :width].reshape(height // size, size, width // size, size).mean(axis=(1, 3))


def grown(mask, steps):
    for _ in range(steps):
        padded = np.pad(mask, 1)
        mask = padded[1:-1, 1:-1] | padded[:-2, 1:-1] | padded[2:, 1:-1] | padded[1:-1, :-2] | padded[1:-1, 2:]
    return mask


def shape(difference, distance, height):
    """The zombies in the dry pair: strong changes in the part of the picture in which four of them can stand."""
    rows, columns = difference.shape
    tall = 1.75 / distance / (2 * np.tan(np.radians(37.5))) * rows  # a vertical view of about 75 degrees
    wide = tall * 2.6
    window = np.zeros_like(difference, dtype=bool)
    middle = rows // 2
    window[max(0, int(middle - tall)):min(rows, int(middle + tall * 1.4)), max(0, int(columns / 2 - wide)):min(columns, int(columns / 2 + wide))] = True
    return window & (difference > 6), window


def main():
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    folder = sys.argv[1]
    pairs = {}
    for path in glob.glob(os.path.join(folder, '*seen-*m.png')) + glob.glob(os.path.join(folder, '*seen-*m-empty.png')):
        found = re.search(r'seen-(.+)-(rain|dry)-(\d+)m(-empty)?\.png$', os.path.basename(path))
        if found:
            pairs.setdefault((found[1], int(found[3])), {})[found[2] + ('-empty' if found[4] else '')] = path
    if not pairs:
        sys.exit('No pictures "seen-..." in ' + folder)
    print('%-18s %6s | %17s | %17s | %11s | %s' % ('scene', 'metres', 'dry seen / sharp', 'rain seen / sharp', 'kept', 'light of the street dry / rain'))
    rows, bad = [], 0
    for (scene, distance), files in sorted(pairs.items()):
        if len(files) < 4:
            print('%-18s %6d | only %s' % (scene, distance, ', '.join(sorted(files))))
            continue
        pictures = {name: soft(light(path)) for name, path in files.items()}
        dry = np.abs(pictures['dry'] - pictures['dry-empty'])
        mask, window = shape(dry, distance, None)
        if mask.sum() < 12:
            print('%-18s %6d | the zombies are not to be found in the dry pictures (%d squares)' % (scene, distance, mask.sum()))
            continue
        around = window & ~grown(mask, 4)
        result = {}
        for weather in ('dry', 'rain'):
            change = np.abs(pictures[weather] - pictures[weather + '-empty'])
            seen = max(0.0, change[mask].mean() - (change[around].mean() if around.sum() > 12 else 0.0))
            place = pictures[weather + '-empty'][grown(mask, 4)].mean()
            result[weather] = (seen, seen / (place + 5))
        kept = [result['rain'][i] / max(1e-3, result['dry'][i]) for i in (0, 1)]
        lights = [pictures[w + '-empty'].mean() for w in ('dry', 'rain')]
        poor = result['rain'][1] < 0.1
        bad += poor
        print('%-18s %6d | %8.1f %8.2f | %8.1f %8.2f | %4.0f%% %4.0f%% | %.1f / %.1f%s' % (scene, distance, *result['dry'], *result['rain'], kept[0] * 100, kept[1] * 100, *lights, '   HARD TO SEE' if poor else ''))
        rows.append((scene, distance, files))
    # The pairs side by side, the middle of each picture.
    if rows:
        wide, high = 760, 430
        sheet = Image.new('RGB', (2 * wide, len(rows) * high))
        for i, (scene, distance, files) in enumerate(rows):
            for j, weather in enumerate(('dry', 'rain')):
                picture = Image.open(files[weather]).convert('RGB')
                w, h = picture.size
                part = picture.crop((w // 4, h // 4, w * 3 // 4, h * 3 // 4)).resize((wide, high))
                ImageDraw.Draw(part).text((8, 6), '%s %s %d m' % (scene, weather, distance), fill=(255, 240, 120))
                sheet.paste(part, (j * wide, i * high))
        target = folder.rstrip('/\\') + '-seen.jpg'
        sheet.save(target, quality=88)
        print('sheet: ' + target)
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main())
