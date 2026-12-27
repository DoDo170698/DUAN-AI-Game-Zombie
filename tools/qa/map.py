"""The drawn map of a trip: can everything that is written on it be read, wherever the team stands?

    python -X utf8 -I tools/qa/map.py <folder with T_Run_*.png> [picture to write]

The names of the places and the notes are part of the drawing. The game puts its marks over it (RunMapLayout.cs): the cross of a
place that lies behind the team, the arrow where it stands, the head of the boss at the end. For every stage and both ways of the
third one this counts how much of the ink of every note lies below a mark. Exit code 0: never more than a tenth.
"""
import os
import sys

import numpy
from PIL import Image

WIDTH = 2048
PLACES = [(300, 660), (850, 640), (1350, 232), (1346, 742), (1770, 388)]
STARTS = [(116, 780), (560, 360), (1100, 310), (1580, 360)]
# Where the words stand on the drawing of 27/12 10:35.
NOTES = {'đủ 6 đứa mới đi': (555, 92, 830, 142), 'hẻm hẹp, đi hàng một': (92, 308, 392, 352), 'Hẻm Gấp': (156, 366, 398, 430), 'còn đạn': (630, 288, 742, 324), 'Sân Chợ': (752, 438, 978, 508),
         'nhớ kéo cửa cuốn': (820, 252, 1050, 294), 'Xóm Trọ': (1234, 90, 1456, 150), 'ngắn hơn, mà nhiều cửa': (1478, 124, 1782, 170), 'cô Ba nói không ai mở cửa đâu': (1396, 38, 1788, 72),
         'cái loa ở đây. ĐỪNG LA!': (1556, 198, 1800, 292), 'nghỉ lần chót': (1328, 480, 1492, 516), 'Bến Xe': (1746, 470, 1942, 530), '5 giờ sáng xe chạy': (1700, 814, 1996, 858), 'trễ là ở lại': (1738, 868, 1880, 902),
         'đi vòng mấy cái sạp, đừng đụng nồi!': (698, 814, 986, 890), 'rộng, trống trải': (962, 884, 1166, 922), 'Phố Quán': (1298, 906, 1546, 962), 'chó hiền': (404, 928, 516, 962), 'mình ở đây nè': (60, 938, 256, 972)}


def main():
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    folder = sys.argv[1]
    paper = Image.open(os.path.join(folder, 'T_Run_Map.png')).convert('RGBA')
    scale = paper.width / WIDTH
    pixels = numpy.asarray(paper).astype(float)
    # The paper is stained: ink is much darker than the paper around it.
    around = numpy.asarray(paper.convert('L').resize((paper.width // 16, paper.height // 16), Image.BOX).resize(paper.size, Image.BICUBIC)).astype(float)
    ink = (pixels[..., :3].mean(axis=2) < around - 38) & (pixels[..., 3] > 128)
    marks = {}
    for name, size in (('Boss', 180), ('Done', 210), ('Here', 170)):
        side = round(size * scale)
        marks[name] = Image.open(os.path.join(folder, 'T_Run_%s.png' % name)).convert('RGBA').resize((side, side), Image.LANCZOS)
    good, sheets = True, []
    # The third stage goes through one of two places.
    for title, done, here in (('stage 1', [], 0), ('stage 2', [0], 1), ('stage 3', [0, 1], 2), ('stage 4 by Xóm Trọ', [0, 1, 2], 3), ('stage 4 by Phố Quán', [0, 1, 3], 3), ('won', [0, 1, 2, 4], None)):
        layer = Image.new('RGBA', paper.size)
        for name, (x, y) in [('Boss', PLACES[4])] + [('Done', PLACES[i]) for i in done] + ([('Here', STARTS[here])] if here is not None else []):
            mark = marks[name]
            layer.paste(mark, (round(x * scale - mark.width / 2), round(y * scale - mark.height / 2)), mark)
        covered = numpy.asarray(layer)[..., 3] > 100
        hidden = []
        for note, box in NOTES.items():
            x0, y0, x1, y1 = (round(v * scale) for v in box)
            written = ink[y0:y1, x0:x1]
            share = 100 * (written & covered[y0:y1, x0:x1]).sum() / max(1, written.sum())
            if written.sum() < 60:
                print('[harness] there is nothing written at "%s": the drawing has changed' % note)
                good = False
            if share > 10:
                hidden.append('"%s" %.0f %%' % (note, share))
        good &= not hidden
        print('%s %-22s %s' % ('ok  ' if not hidden else 'FAIL', title, 'every note can be read' if not hidden else 'hidden: ' + ', '.join(hidden)))
        sheet = paper.copy()
        sheet.alpha_composite(layer)
        sheets.append(sheet.convert('RGB').resize((paper.width // 2, paper.height // 2), Image.LANCZOS))
    if len(sys.argv) > 2:
        page = Image.new('RGB', (sheets[0].width * 2, sheets[0].height * 3))
        for i, sheet in enumerate(sheets):
            page.paste(sheet, (i % 2 * sheet.width, i // 2 * sheet.height))
        page.save(sys.argv[2], quality=88)
    print('PASS' if good else 'FAIL')
    return 0 if good else 1


if __name__ == '__main__':
    sys.exit(main())
