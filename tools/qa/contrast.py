"""Độ đọc của mọi dòng chữ trên ảnh chụp từ exe: tỉ lệ tương phản theo WCAG và cỡ chữ nhỏ nhất.

  python -X utf8 -I tools/qa/contrast.py b51 [lượt …] [--all] [--picture tên]

Đọc cặp <ảnh>.png và <ảnh>.texts.json mà bộ kiểm ghi (QaInput.WriteTexts). Với mỗi dòng chữ:
  thường = màu chữ so với trung vị của nửa số điểm ảnh khác chữ nhất trong ô chữ (tức nền, kể cả bóng đổ và viền chữ);
  tệ     = so với phần nền gần màu chữ nhất trong nửa đó.
Ngưỡng: 4,5; chữ từ 24 px, hoặc đậm từ 18,7 px: 3,0. Chữ của nút đang tắt và chữ đang mờ dần (dưới 85 %) không tính.
"""

import argparse
import collections
import glob
import json
import numpy as np
import os
import sys
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def linear(rgb):
    rgb = np.asarray(rgb, dtype=np.float32) / 255.0
    return np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)


def light(rgb):
    return linear(rgb) @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)


def ratio(a, b):
    return (max(a, b) + 0.05) / (min(a, b) + 0.05)


def measure(image, item):
    x, y, w, h = item['at']
    left, top, right, bottom = max(0, int(x)), max(0, int(y)), min(image.shape[1], int(x + w) + 1), min(image.shape[0], int(y + h) + 1)
    if right - left < 4 or bottom - top < 4:
        return None
    box = light(image[top:bottom, left:right].reshape(-1, 3))
    text = float(light(np.array([[int(item['color'][i:i + 2], 16) for i in (1, 3, 5)]]))[0])
    # The half of the box that is least like the letters.
    far = np.sort(np.abs(np.log(box + 0.05) - np.log(text + 0.05)))[::-1]
    half = far[:max(1, len(far) // 2)]
    return float(np.exp(np.median(half))), float(np.exp(half[-1]))


def main():
    # The console of a child process has the code page of Windows, and the names of the nights are Vietnamese.
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    parser = argparse.ArgumentParser()
    parser.add_argument('copy')
    parser.add_argument('runs', nargs='*')
    parser.add_argument('--all', action='store_true', help='in cả dòng đạt')
    parser.add_argument('--picture', help='chỉ ảnh có tên này')
    o = parser.parse_args()
    base = os.path.join(ROOT, '.tmp', 'qa', 'out', o.copy)
    files = sorted(glob.glob(os.path.join(base, '**', '*.texts.json'), recursive=True))
    if o.runs:
        files = [f for f in files if os.path.relpath(f, base).replace('\\', '/').split('/')[0] in o.runs]
    worst, pictures, count, smallest = {}, 0, 0, collections.defaultdict(lambda: (1e9, ''))
    for path in files:
        name = os.path.basename(path)[:-len('.texts.json')]
        picture = path[:-len('.texts.json')] + '.png'
        if o.picture and name != o.picture or not os.path.exists(picture):
            continue
        with open(path, encoding='utf-8-sig') as file:
            data = json.load(file)
        image = np.asarray(Image.open(picture).convert('RGB'))
        # A picture smaller than the window would put every box in the wrong place.
        if image.shape[1] != data['width']:
            print('bỏ qua, cỡ ảnh khác cửa sổ:', path)
            continue
        pictures += 1
        for item in data['texts']:
            if item['off'] or item['opacity'] < 0.85:
                continue
            found = measure(image, item)
            if found is None:
                continue
            count += 1
            size = item['size']
            key = (data['width'], data['height'])
            if size < smallest[key][0]:
                smallest[key] = (size, f"{item['text'][:40]!r} ({name})")
            limit = 3.0 if size >= 24 or item['bold'] and size >= 18.66 else 4.5
            key = (item['text'], item['class'])
            if key not in worst or found[0] / limit < worst[key][0] / worst[key][2]:
                worst[key] = (found[0], found[1], limit, size, os.path.relpath(picture, base).replace('\\', '/'), item['color'])
    low = sorted((v[0] / v[2], k, v) for k, v in worst.items() if o.all or v[0] < v[2])
    print(f'{pictures} ảnh, {count} lần đo, {len(worst)} dòng chữ khác nhau, {sum(v[0] < v[2] for v in worst.values())} dòng dưới ngưỡng, '
          f'{sum(v[0] >= v[2] > v[1] for v in worst.values())} dòng đạt nhưng có chỗ nền dưới ngưỡng')
    for key, value in smallest.items():
        print(f'chữ nhỏ nhất ở {key[0]}x{key[1]}: {value[0]:.1f} px {value[1]}')
    for _, (text, kind), (usual, bad, limit, size, picture, color) in low:
        print(f'{usual:5.1f} tệ {bad:4.1f} / {limit:.1f}  {size:4.0f} px {color}  {text[:70]!r}  [{kind[:60]}]  {picture}')


main()
