"""python -X utf8 -I cards_art.py   Puts the approved card art into the project, with import settings.
From the three papers it also cuts the shape of the price strip (bottom 192 of 1080 rows, white, the paper's own alpha):
UI Toolkit cannot clip one picture by the alpha of another, so the strip is a picture of its own, tinted with the ink."""
import hashlib, io, os, shutil
from pathlib import Path
from PIL import Image
P = Path(__file__).resolve().parents[2].as_posix() + '/'
SRC, ROOT = P + '.tmp/art/cards/', P + 'Assets/GameZombie'
DST = ROOT + '/UI/Cards'
PICTURES = ['C01', 'C07', 'C08', 'C12', 'C13', 'C14', 'C15', 'D1', 'D2', 'D5']
PAPERS = ['Common', 'Rare', 'Unique']
STRIP = 192

def guid(path): return hashlib.md5(('GameZombie/rogue/' + path).encode('utf-8')).hexdigest()

def meta(path, srgb, alpha_usage):
    text = io.open(P + 'Assets/GameZombie/UI/Backdrops/T_Backdrop_Menu.png.meta', encoding='utf-8').read()
    lines, out = text.split('\n'), []
    for line in lines:
        key = line.strip().split(':')[0]
        if key == 'guid': line = 'guid: ' + guid(path[len(ROOT):])
        elif key == 'enableMipMap': line = '    enableMipMap: 1'
        elif key == 'sRGBTexture': line = f'    sRGBTexture: {srgb}'
        elif key == 'filterMode': line = '    filterMode: 2'
        elif key == 'alphaUsage': line = f'  alphaUsage: {alpha_usage}'
        elif key == 'alphaIsTransparency': line = '  alphaIsTransparency: 1'
        out.append(line)
    io.open(path + '.meta', 'w', encoding='utf-8', newline='').write('\n'.join(out))

os.makedirs(DST, exist_ok=True)
io.open(DST + '.meta', 'w', encoding='utf-8', newline='').write(
    'fileFormatVersion: 2\nguid: ' + guid('/UI/Cards') + '\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
for name in PICTURES:
    picture = Image.open(f'{SRC}T_Card_{name}.png')
    assert picture.size == (1024, 768) and picture.mode == 'L', (name, picture.size, picture.mode)
    shutil.copyfile(f'{SRC}T_Card_{name}.png', f'{DST}/T_Card_{name}.png')
    meta(f'{DST}/T_Card_{name}.png', 0, 2)
for name in PAPERS:
    paper = Image.open(f'{SRC}T_Card_Paper_{name}.png')
    assert paper.size == (720, 1080) and paper.mode == 'RGBA', (name, paper.size, paper.mode)
    shutil.copyfile(f'{SRC}T_Card_Paper_{name}.png', f'{DST}/T_Card_Paper_{name}.png')
    meta(f'{DST}/T_Card_Paper_{name}.png', 1, 1)
    alpha = paper.getchannel('A').crop((0, 1080 - STRIP, 720, 1080))
    white = Image.new('L', alpha.size, 255)
    Image.merge('RGBA', (white, white, white, alpha)).save(f'{DST}/T_Card_Strip_{name}.png', optimize=True)
    meta(f'{DST}/T_Card_Strip_{name}.png', 1, 1)
    top = alpha.crop((0, 0, 720, 4)).getbbox()
    print(name, 'alpha box of the strip', alpha.getbbox(), 'top rows', top)
print(sorted(os.listdir(DST)))
