"""The pictures of one movement, taken one after the other, on one sheet to look at.

  python -X utf8 -I tools/qa/strips.py <folder with pictures> [--out <folder>] [--only <part of the name>] [--columns 6] [--width 480]

A strip is a row of files <name>-01.png, <name>-02.png, ... as the scenario "looks54" writes them. With --all every other picture
of the folder goes on sheets of twelve as well, so nothing has to be opened one by one.
"""
import argparse
import os
import re

from PIL import Image, ImageDraw


def sheet(paths, out, columns, width, title):
    pictures = [Image.open(path).convert('RGB') for path in paths]
    height = max(round(p.height * width / p.width) for p in pictures)
    rows = -(-len(pictures) // columns)
    page = Image.new('RGB', (min(columns, len(pictures)) * width, rows * (height + 18) + 20), (24, 24, 24))
    draw = ImageDraw.Draw(page)
    draw.text((6, 4), title, fill=(255, 210, 90))
    for i, (path, picture) in enumerate(zip(paths, pictures)):
        x, y = i % columns * width, 20 + i // columns * (height + 18)
        page.paste(picture.resize((width, round(picture.height * width / picture.width)), Image.LANCZOS), (x, y))
        draw.text((x + 4, y + height + 2), os.path.splitext(os.path.basename(path))[0], fill=(220, 220, 220))
    page.save(out, quality=88)
    print(out)


def main():
    arguments = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    arguments.add_argument('folder')
    arguments.add_argument('--out')
    arguments.add_argument('--only', default='')
    arguments.add_argument('--columns', type=int, default=6)
    arguments.add_argument('--width', type=int, default=480)
    arguments.add_argument('--all', action='store_true')
    options = arguments.parse_args()
    out = options.out or os.path.join(options.folder, 'sheets')
    os.makedirs(out, exist_ok=True)
    strips, single = {}, []
    for name in sorted(os.listdir(options.folder)):
        if not name.endswith('.png') or options.only not in name:
            continue
        found = re.fullmatch(r'(.+)-(\d\d)\.png', name)
        if found:
            strips.setdefault(found.group(1), []).append(os.path.join(options.folder, name))
        else:
            single.append(os.path.join(options.folder, name))
    for name, paths in strips.items():
        sheet(paths, os.path.join(out, name + '.jpg'), options.columns, options.width, name)
    if options.all:
        for i in range(0, len(single), 12):
            sheet(single[i:i + 12], os.path.join(out, 'pictures-%02d.jpg' % (i // 12 + 1)), 4, 640, 'pictures %d to %d' % (i + 1, min(i + 12, len(single))))


if __name__ == '__main__':
    main()
