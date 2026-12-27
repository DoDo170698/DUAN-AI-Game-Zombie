OUTFITS SẴN SÀNG

Hai bộ đồ thêm (`_B`, `_C`) cho 4 thân zombie thường. Lead đã duyệt cả 8 lúc 22:16 ngày 2026-12-26.
Bảng xem: `.tmp/art/outfits/sheet.jpg` (mỗi thân 3 cột: gốc, B, C; ánh sáng đêm, texture 1K).

## Tệp

Nguồn `.tmp/art/outfits/`, đích `Assets/GameZombie/Art/Characters/Zombies/<Thân>/` (cạnh `T_<Thân>_BC.png`, chép theo cùng thiết lập nhập).
Tất cả 2048×2048, PNG RGBA 8 bit, sRGB.

| Tệp | Bộ đồ | Độ sáng vải (0–255) / độ bão hòa |
|---|---|---|
| `T_Male_Adult_01_BC_B.png` | Áo bóng đá xanh lá khoang nhạt (không theo đội nào), quần đùi sẫm | 81 / 0,20 |
| `T_Male_Adult_01_BC_C.png` | Áo ca-rô xanh xám, quần đùi bò, giày nâu | 91 / 0,20 |
| `T_Male_Adult_05_BC_B.png` | Công nhân đường: gi-lê cam phản quang, áo xanh | 80 / 0,35 |
| `T_Male_Adult_05_BC_C.png` | Áo gió hai mảng xanh ngọc và tro, quần sáng | 86 / 0,20 |
| `T_Female_Adult_01_BC_B.png` | Đồ bộ hoa tím | 80 / 0,26 |
| `T_Female_Adult_01_BC_C.png` | Sơ mi trắng, quần đen | 103 / 0,10 |
| `T_Female_Adult_05_BC_B.png` | Áo khoác chống nắng hoa, quần sẫm | 96 / 0,19 |
| `T_Female_Adult_05_BC_C.png` | Đồ công nhân may: áo xanh nhạt cổ xanh than | 92 / 0,21 |

Độ sáng bộ gốc để so: 104, 53, 67, 84 (theo thứ tự thân trong bảng).

## Quy ước

- Chỉ BC khác. N, MOS, ID, UV, lưới dùng chung với bộ gốc.
- Da, tóc và kênh alpha giống bộ gốc từng byte (script tự kiểm, in `True` cho cả 8).
- Chỉ vẽ ở nơi kênh G của ID lớn hơn 0, nên bảy màu nhuộm hiện có vẫn chạy.
- Script đọc BC gốc từ `Assets` lúc dựng. Nếu sửa da hoặc máu của BC gốc thì chạy lại script.
- Không chữ, không logo, không huy hiệu, không quốc kỳ.

## Dựng lại

```
bash .tmp/turn-blender.sh hoa-si python -I tools/zombie_outfits.py [Thân ...]
```
Cần `.tmp/art/outfits/src/<Thân>.npz` do `tools/blender/zombie_mesh_dump.py` ghi ra (chạy lại khi lưới hoặc UV đổi).
Bảng xem: `tools/blender/zombie_outfit_sheet.py` cho từng thân (`--bodies=<Thân> --out=look/<Thân>.png`), rồi `tools/zombie_outfits.py --join`.

## Dòng sổ giấy phép (nháp, bảng "Tự làm")

| Đường dẫn | Script hoặc người tạo | Ngày | AI |
|---|---|---|---|
| `Assets/GameZombie/Art/Characters/Zombies/<Thân>/T_<Thân>_BC_{B,C}.png` | `tools/blender/zombie_mesh_dump.py`, `tools/zombie_outfits.py` (vẽ bằng mã trên texture gốc) | 2026-12-26 | Không có ảnh do AI sinh; script do Claude viết |

Đây là tệp dẫn xuất từ Rocketbox (MIT): TPA-082 `Male_Adult_01`, TPA-083 `Male_Adult_05`, TPA-084 `Female_Adult_01`,
TPA-085 `Female_Adult_05`. Các dòng đó đã phủ `<Thân>/**`; giữ nguyên ghi công.
