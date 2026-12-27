"""Atlas of the street and the lodging house (P05, P04): the painter's labels (tools/art/street_labels.py) at half their
size plus the plain colours of the grocery atlas; dirt, relief and masks as in stage_textures.py.

    python -I tools/blender/stage_street_textures.py <output folder with labels/>
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stage_textures as T

SIZES = {"cart_front": (1024, 288, "paint"), "cart_glass": (768, 160, "paint"), "menu_board": (512, 704, "paint"), "menu_small": (384, 512, "film"), "sign_quan": (1024, 256, "paint"), "sign_bia": (512, 512, "paint"),
         "crate_beer": (384, 256, "film"), "beer_label": (256, 256, "paper"), "parasol": (512, 512, "film"), "sign_tro": (768, 384, "paint"), "rules_tro": (384, 512, "paper"), "meter": (192, 256, "paint"), "stencil_ads": (512, 384, "card"),
         **{"room_%d" % i: (192, 128, "paint") for i in range(1, 7)}}
T.ITEMS[:] = [(n, w, h, "#808080", lambda c: None, k) for n, (w, h, k) in SIZES.items()] + [(n, 60, 60, c, lambda c: None, k) for n, (c, k) in T.PATCH.items()]
missing = [n for n in SIZES if not os.path.exists(os.path.join(sys.argv[1], "labels", n + ".png"))]
assert not missing, missing
T.main(sys.argv[1], "Street")
