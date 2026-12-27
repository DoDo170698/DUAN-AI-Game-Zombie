"""Gives loose hair the dull finish of the hair painted on the head.

    python -X utf8 -I tools/art/hair_gloss.py <T_*_MOS.png>... [--out <folder>]

The hair cards of the Rocketbox people come without a gloss picture, so zombie_lod_build.py gave them its default of 0.30.
Painted hair has 0.02 to 0.08. In the game the cards mirrored the sky and stood out as flat grey patches. Whole areas of
exactly that value are hair cards in these maps, so they are replaced; single texels of it on the edges of other things
are left alone. Running it twice changes nothing.
"""
import argparse
import os

import numpy as np
from PIL import Image

DEFAULT, DULL = 76, 12  # of 255


def areas(mask):
    """The mask without specks and lines thinner than three texels."""
    def spread(m, joined):
        for axis in (0, 1):
            m = joined(m, joined(np.roll(m, 1, axis), np.roll(m, -1, axis)))
        return m
    return spread(spread(mask, np.logical_and), np.logical_or) & mask


def main():
    args = argparse.ArgumentParser()
    args.add_argument("maps", nargs="+")
    args.add_argument("--out")
    args = args.parse_args()
    for path in args.maps:
        with Image.open(path) as picture:
            if picture.mode != "RGBA":
                print(os.path.basename(path), "has no gloss channel, skipped")
                continue
            pixels = np.array(picture)
        cards = areas(pixels[..., 3] == DEFAULT)
        share = 100.0 * cards.mean()
        if share < 0.2:
            print(os.path.basename(path), "has no hair cards with the default gloss")
            continue
        pixels[..., 3][cards] = DULL
        target = os.path.join(args.out, os.path.basename(path)) if args.out else path
        if args.out:
            os.makedirs(args.out, exist_ok=True)
        Image.fromarray(pixels, "RGBA").save(target + ".new", format="PNG", optimize=False)
        os.replace(target + ".new", target)
        print(f"{os.path.basename(path)}: {share:.1f} % of the map")


if __name__ == "__main__":
    main()
