"""Joins the per-piece renders into labelled sheets: python -I tools/blender/env_sheet.py"""
import json, os
from PIL import Image, ImageDraw, ImageFont
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
P = os.path.join(ROOT, ".tmp", "asset-staging", "processed")
OUT = os.path.join(P, "previews", "environment")
kit = json.load(open(os.path.join(P, "environment", "kit.json"), encoding="utf-8"))["pieces"]
font = ImageFont.truetype(os.path.join(ROOT, ".tmp", "asset-staging", "downloads", "googlefonts", "bevietnampro", "BeVietnamPro-Regular.ttf"), 17)
SHEETS = {"1_tuong_mat_tien": ("tường", "mặt tiền", "khung cửa", "cổng"), "2_tang_tren_nen_mai": ("tầng trên", "nền", "mái"), "3_vat_can_lon": ("vật cản lớn", "đạo cụ lớn"),
          "4_dao_cu_nho": ("đạo cụ nhỏ",), "5_den_day_bien": ("đèn", "dây điện", "biển hiệu"), "6_do_nha": "env_pieces_home", "7_ben_xe": "env_pieces_station"}
for name, groups in SHEETS.items():
    items = [k for k, v in kit.items() if (v.get("script") == groups if "script" in v else v["group"] in groups) and os.path.exists(os.path.join(OUT, "pieces", k + ".png"))]
    if not items:
        continue
    cols, w, h = 5, 480, 394
    S = Image.new("RGB", (cols * w, -(-len(items) // cols) * h), (24, 26, 28)); d = ImageDraw.Draw(S)
    for i, k in enumerate(items):
        x, y = i % cols * w, i // cols * h
        S.paste(Image.open(os.path.join(OUT, "pieces", k + ".png")).convert("RGB").resize((w, h)), (x, y))
        d.text((x + 8, y + 6), f"{k}  {'/'.join(map(str, kit[k]['triangles']))}", font=font, fill=(255, 235, 150), stroke_width=2, stroke_fill=(0, 0, 0))
    S.save(os.path.join(OUT, f"sheet_{name}.jpg"), quality=88)
    print(name, len(items))
