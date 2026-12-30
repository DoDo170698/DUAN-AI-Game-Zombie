"""The wood and the bakelite of the rifle: the source has them in one flat red that looks like plastic in the light of a lamp."""
import numpy as np

# Dark, middle and light tone of the finished thing, sRGB.
TONES = {
    "wood": ((56, 30, 18), (94, 52, 30), (134, 82, 50)),
    "bakelite": ((66, 29, 17), (97, 44, 24), (124, 62, 35)),
}


def seasoned(color, kind):
    """color is an array of sRGB values from 0 to 1. Metal, scratched paint and everything else that is not red stays as it is."""
    high, low = color.max(2), color.min(2)
    # Olive cloth has as much colour, but as much green as red.
    red = np.clip(((high - low) / np.maximum(high, 1e-3) - .42) / .16, 0, 1) * np.clip((color[..., 0] / np.maximum(color[..., 1], 1e-3) - 1.3) / .3, 0, 1) * (high > .1)
    tone = color @ np.array((.3, .5, .2), color.dtype)
    known = tone[red > .9]
    if known.size == 0:
        return color
    dark, middle, light = np.percentile(known, (3, 50, 97))
    # The grain is there, but so faint that nobody sees it at arm's length.
    at = np.where(tone < middle, .5 * (tone - dark) / max(middle - dark, 1e-3), .5 + .5 * (tone - middle) / max(light - middle, 1e-3))
    at = np.clip(at, 0, 1)[..., None]
    a, b, c = (np.array(t, color.dtype) / 255 for t in TONES[kind])
    done = np.where(at < .5, a + (b - a) * at * 2, b + (c - b) * (at * 2 - 1))
    return color + (done - color) * red[..., None]
