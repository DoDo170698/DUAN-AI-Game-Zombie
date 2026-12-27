"""Turns the four Rocketbox atlases into zombies: dead skin, ruined faces, dirt, a map that says where blood comes first.

Usage: python -I tools/zombie_textures.py [body name ...]
Reads  .tmp/asset-staging/processed/zombies/<Name>/   Writes Assets/GameZombie/Art/Characters/Zombies/<Name>/
Also fulfils the ledger conditions of TPA-082..085: faces unrecognisable, pocket stitching, label and shoe imprint removed.
The result depends only on the input and the seed.
"""
import sys
from pathlib import Path

import cv2
import numpy as np
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
SOURCE, TARGET = ROOT / ".tmp/asset-staging/processed/zombies", ROOT / "Assets/GameZombie/Art/Characters/Zombies"
SIZE = 2048
# Atlas pixels, read off the pictures. "eye" is the eyeball island, "clear" are boxes holding marks that must go.
BODIES = {
    "Male_Adult_01": dict(seed=11, eyes=((872, 1252), (995, 1252)), nose=(933, 1315), mouth=(933, 1365), eye=(418, 176), clear=(), dye=False),
    "Male_Adult_05": dict(seed=23, eyes=((365, 1695), (482, 1695)), nose=(425, 1752), mouth=(428, 1800), eye=(1902, 490), clear=(), dye=False),
    "Female_Adult_01": dict(seed=37, eyes=((1163, 805), (1288, 805)), nose=(1226, 870), mouth=(1224, 920), eye=(60, 1675),
                            clear=(("thread", 285, 104, 412, 156), ("thread", 1134, 1410, 1244, 1458)), dye=True,
                            # This forearm touches the jeans in the atlas, so it is not an island of its own.
                            arm=(1440, 1080, 1880, 1360)),
    "Female_Adult_05": dict(seed=41, eyes=((900, 1310), (1018, 1310)), nose=(957, 1368), mouth=(957, 1413), eye=(1043, 356),
                            clear=(("box", 1234, 366, 1258, 388), ("dark", 345, 650, 425, 750), ("dark", 640, 1730, 790, 1900)), dye=False),
}


def noise(rng, cells, octaves=4):
    """Smooth noise from 0 to 1."""
    total, weight = np.zeros((SIZE, SIZE), np.float32), 0.0
    for octave in range(octaves):
        grid = rng.random((min(SIZE, cells << octave) + 1,) * 2).astype(np.float32)
        total += cv2.resize(grid, (SIZE, SIZE), interpolation=cv2.INTER_CUBIC) * 0.5 ** octave
        weight += 0.5 ** octave
    total /= weight
    low, high = np.percentile(total, (1, 99))
    return np.clip((total - low) / (high - low), 0, 1)


def step(low, high, value):
    t = np.clip((value - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return a + (np.asarray(b, np.float32) - a) * t[..., None]


def blob(center, radius_x, radius_y):
    y, x = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    return np.sqrt(((x - center[0]) / radius_x) ** 2 + ((y - center[1]) / radius_y) ** 2)


def clear_marks(color, boxes):
    for kind, x0, y0, x1, y1 in boxes:
        part = color[y0:y1, x0:x1]
        if kind == "dark":
            color[y0:y1, x0:x1] = np.minimum(cv2.GaussianBlur(part, (0, 0), 14), 26)
            continue
        mask = np.zeros(color.shape[:2], np.uint8)
        if kind == "box":
            mask[y0:y1, x0:x1] = 255
        else:
            # Orange thread on blue cloth.
            local = part.astype(np.float32)
            warm = (local[..., 0] - local[..., 2] > np.median(local[..., 0] - local[..., 2]) + 14).astype(np.uint8) * 255
            mask[y0:y1, x0:x1] = cv2.dilate(warm, np.ones((5, 5), np.uint8))
        color[:] = cv2.inpaint(color, mask, 5, cv2.INPAINT_TELEA)


def build(name, info):
    rng = np.random.default_rng(info["seed"])
    folder = SOURCE / name
    read = lambda suffix: cv2.cvtColor(cv2.imread(str(folder / f"T_{name}_{suffix}.png"), cv2.IMREAD_UNCHANGED), cv2.COLOR_BGRA2RGBA)
    source, alpha = read("BC")[..., :3].copy(), read("BC")[..., 3]
    region = cv2.cvtColor(cv2.imread(str(folder / f"T_{name}_Mask.png")), cv2.COLOR_BGR2RGB)
    region = cv2.resize(region, (SIZE, SIZE), interpolation=cv2.INTER_NEAREST)
    # Gaps between islands follow the nearest island: mipmaps read them.
    inside = region.max(axis=2) > 127
    nearest = ndimage.distance_transform_edt(~inside, return_distances=False, return_indices=True)
    normal = cv2.cvtColor(cv2.imread(str(folder / f"T_{name}_N.png")), cv2.COLOR_BGR2RGB).astype(np.float32) / 127.5 - 1
    surface = read("MOS").astype(np.float32) / 255
    clear_marks(source, info["clear"])
    color = source.astype(np.float32) / 255
    head, body, cards = region[..., 0] > 127, region[..., 1] > 127, region[..., 2] > 127

    # Skin: whole islands of the body by their usual hue, single pixels on the head.
    hsv = cv2.cvtColor(cv2.GaussianBlur(color, (0, 0), 3), cv2.COLOR_RGB2HSV)
    hue, saturation, value = (hsv[..., 0] + 180) % 360 - 180, hsv[..., 1], hsv[..., 2]
    skin = np.zeros((SIZE, SIZE), np.float32)
    count, labels = cv2.connectedComponents(body.astype(np.uint8))
    for label in range(1, count):
        island = (labels == label) & inside
        if island.sum() < 400:
            continue
        h, s, v = (np.median(channel[island]) for channel in (hue, saturation, value))
        is_skin = 13 < h < 29 and 0.22 < s < 0.62 and v > 0.5
        if "-v" in sys.argv:
            cy, cx = ndimage.center_of_mass(island)
            print(f"  island {cx:.0f},{cy:.0f} size {island.sum()} hsv {h:.0f} {s:.2f} {v:.2f} skin {is_skin}")
        if is_skin:
            skin[island] = 1
    if "arm" in info:
        x0, y0, x1, y1 = info["arm"]
        part = np.s_[y0:y1, x0:x1]
        skin[part] = np.maximum(skin[part], body[part] & (hue[part] > 5) & (hue[part] < 45))
    face = blob(((info["eyes"][0][0] + info["eyes"][1][0]) / 2, info["nose"][1] + 60), 330, 330) < 1
    head_skin = head & (value > 0.42) & (hue > 2) & (hue < (26 if info["dye"] else 32)) & (saturation > 0.2)
    skin = np.maximum(skin, cv2.GaussianBlur(head_skin.astype(np.float32), (0, 0), 3))
    near_face = blob(info["nose"], 150, 130)
    skin = np.maximum(skin, (head & (near_face < 1)).astype(np.float32) * step(1.0, 0.85, near_face))
    skin, head, body, cards = (channel[nearest[0], nearest[1]] for channel in (skin, head, body, cards))
    hair = np.clip((head | cards) * (1 - skin), 0, 1)
    cloth = body * (1 - np.clip(skin, 0, 1))

    grey = color @ np.array((0.3, 0.59, 0.11), np.float32)
    fine, middle, wide = noise(rng, 96), noise(rng, 24), noise(rng, 7)
    ridge = lambda cells: 1 - np.abs(noise(rng, cells, 3) * 2 - 1)

    # Dead skin: most of the colour goes, bruises and veins come.
    tone = mix(np.full((SIZE, SIZE, 3), (0.50, 0.53, 0.44), np.float32), (0.44, 0.42, 0.45), step(0.45, 0.8, wide))
    relief = np.clip(grey / np.maximum(cv2.GaussianBlur(grey, (0, 0), 40), 0.05), 0.35, 1.5)
    dead = np.clip(tone * (relief ** 1.5)[..., None] * (0.72 + 0.4 * middle)[..., None], 0, 1)
    dead = mix(dead, color * 0.75, np.full((SIZE, SIZE), 0.22, np.float32))
    dead = mix(dead, (0.23, 0.13, 0.19), 0.6 * step(0.62, 0.9, middle) * step(0.35, 0.7, wide))
    dead = mix(dead, (0.20, 0.20, 0.27), 0.42 * step(0.965, 0.998, ridge(30)) * step(0.3, 0.6, wide))
    dead = mix(dead, (0.17, 0.14, 0.09), 0.55 * step(0.55, 0.95, fine * 0.5 + wide * 0.5))

    # The face: sunken eyes, hollow cheeks, a torn mouth. Nothing of the scanned person may stay recognisable.
    rough = (middle - 0.5) * 0.9 + (fine - 0.5) * 0.5
    gore_mask = np.zeros((SIZE, SIZE), np.float32)
    for x, y in info["eyes"]:
        ring = blob((x, y + 6), 62, 50) + rough * 0.45
        dead = mix(dead, (0.10, 0.055, 0.07), 0.9 * step(1.15, 0.35, ring))
    for side in (-1, 1):
        cheek = blob((info["mouth"][0] + side * 92, info["mouth"][1] - 28), 48, 62) + rough * 0.3
        dead = mix(dead, (0.17, 0.14, 0.15), 0.65 * step(1.2, 0.2, cheek))
    mouth = blob((info["mouth"][0], info["mouth"][1] + 6), 86, 42) + rough * 0.75
    torn = blob((info["mouth"][0] + (72 if info["seed"] % 2 else -72), info["mouth"][1] - 34), 46, 58) + rough * 0.8
    bridge = blob((info["nose"][0], info["nose"][1] - 6), 40, 30) + rough * 0.7
    for shape, strength in ((mouth, 1.0), (torn, 1.0), (bridge, 0.75)):
        gore_mask = np.maximum(gore_mask, strength * step(1.02, 0.72, shape))
    brow = blob((info["nose"][0] - (60 if info["seed"] % 2 else -60), info["eyes"][0][1] - 70), 58, 26) + rough * 0.9
    gore_mask = np.maximum(gore_mask, 0.9 * step(1.0, 0.75, brow))
    gore_mask *= head
    gore = mix(np.full((SIZE, SIZE, 3), (0.20, 0.022, 0.018), np.float32), (0.045, 0.008, 0.01), step(0.4, 0.75, fine))
    gore = mix(gore, (0.36, 0.17, 0.12), 0.5 * step(0.78, 0.95, noise(rng, 160, 2)))

    result = color.copy()
    result = mix(result, dead, np.clip(skin, 0, 1))
    # Hair: black or nearly so, greasy; a white beard would point at one man.
    dyed = np.clip(grey[..., None] * np.array((0.30, 0.25, 0.22), np.float32) * (1.0 if not info["dye"] else 0.62), 0, 1)
    result = mix(result, dyed, hair)
    beard = head & (saturation < 0.34) & (near_face < 1.9) & (not info["dye"]) & (info["seed"] == 23) & (np.mgrid[0:SIZE, 0:SIZE][0] > info["nose"][1] - 10)
    result = mix(result, dyed * 1.2, cv2.GaussianBlur(beard.astype(np.float32), (0, 0), 4) * 0.95)
    result = mix(result, gore, gore_mask)

    # Clothes: washed out, then mud.
    cloth_grey = (result @ np.array((0.3, 0.59, 0.11), np.float32))[..., None]
    worn = (cloth_grey + (result - cloth_grey) * 0.62) * 0.8
    result = mix(result, worn, cloth)
    dirt = step(0.42, 0.95, 0.55 * wide + 0.45 * fine)
    result = mix(result, result * np.array((0.42, 0.35, 0.27), np.float32), cloth * dirt * 0.85)
    result = mix(result, (0.10, 0.080, 0.055), cloth * 0.55 * step(0.72, 0.98, middle * 0.6 + fine * 0.4))

    # Milky, bloodshot eyes.
    eyeball = blob(info["eye"], 62, 62)
    white = mix(np.full((SIZE, SIZE, 3), (0.60, 0.57, 0.48), np.float32), (0.36, 0.08, 0.06), 0.8 * step(0.35, 0.95, eyeball) * (0.5 + 0.5 * fine))
    white = mix(white, (0.72, 0.74, 0.70), step(0.42, 0.30, eyeball))
    white = mix(white, (0.30, 0.32, 0.31), step(0.16, 0.09, eyeball))
    result = mix(result, white, (head & (eyeball < 1)).astype(np.float32))

    # Where blood comes first: 1 = always, 0 = never. Splashes with hard edges, runs below the mouth.
    splash = np.clip(0.5 * wide + 0.3 * middle + 0.2 * fine, 0, 1)
    y, x = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    column = cv2.resize(rng.random((1, 180)).astype(np.float32), (SIZE, 1), interpolation=cv2.INTER_CUBIC)[0]
    below = np.clip(1 - np.abs(x - info["mouth"][0]) / 120, 0, 1) * step(0, 30, y - info["mouth"][1]) * step(330, 60, y - info["mouth"][1])
    runs = head * below * step(0.35, 0.9, column[None, :] + 0.25 * middle)
    order = np.clip(np.maximum(splash, runs) + 0.10 * skin * body, 0, 1)
    order = np.maximum(order, gore_mask) * ~cards

    # Bumps: pores and torn edges.
    height = 0.5 * fine * skin + 1.6 * middle * skin - 5.0 * cv2.GaussianBlur(gore_mask, (0, 0), 2) + 1.5 * fine * gore_mask
    normal[..., 0] -= cv2.Sobel(height.astype(np.float32), cv2.CV_32F, 1, 0) * 0.22
    normal[..., 1] += cv2.Sobel(height.astype(np.float32), cv2.CV_32F, 0, 1) * 0.22
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-4)

    smooth = surface[..., 3]
    smooth = np.where(cloth > 0.5, smooth * 0.55, smooth)
    smooth = smooth + (0.34 + 0.14 * middle - smooth) * np.clip(skin, 0, 1)
    smooth = smooth + (0.72 - smooth) * gore_mask
    smooth = np.where(head & (eyeball < 1), 0.85, smooth)
    surface = np.dstack((np.zeros_like(smooth), surface[..., 1], np.zeros_like(smooth), np.clip(smooth, 0, 1)))

    out = TARGET / name
    out.mkdir(parents=True, exist_ok=True)

    def save(suffix, channels):
        data = (np.clip(channels, 0, 1) * 255 + 0.5).astype(np.uint8)
        code = cv2.COLOR_RGBA2BGRA if data.shape[2] == 4 else cv2.COLOR_RGB2BGR
        cv2.imwrite(str(out / f"T_{name}_{suffix}.png"), cv2.cvtColor(data, code), [cv2.IMWRITE_PNG_COMPRESSION, 9])

    save("BC", np.dstack((result, alpha.astype(np.float32) / 255)))
    save("N", normal * 0.5 + 0.5)
    save("MOS", surface)
    save("ID", np.dstack((np.clip(skin, 0, 1), cloth, order)))
    print(name, f"skin {skin.mean():.3f} cloth {cloth.mean():.3f} hair {hair.mean():.3f} gore {gore_mask.mean():.4f}")


def main():
    for name in [a for a in sys.argv[1:] if a != "-v"] or BODIES:
        build(name, BODIES[name])


if __name__ == "__main__":
    main()
