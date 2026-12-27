# Hình thẻ nâng cấp M3 lát 1

- Đặc tả: `docs/team/roguelite-run/04-ui-spec.md` mục 1. Chưa chép gì vào `Assets/`.
- Tệp giao, ở `.tmp/art/cards/`:
  - `T_Card_{C01,C07,C08,C12,C13,C14,C15,D1,D2,D5}.png`: 1024×768, một kênh 8 bit (mode L), trắng = có mực.
  - `T_Card_Paper_{Common,Rare,Unique}.png`: 720×1080 RGBA, alpha thẳng (không nhân sẵn), không bóng đổ.
- Tấm xem: `sheet_cards_1x.png` (10 thẻ, cỡ menu), `sheet_cards_2x.png`, `sheet_papers.png` (3 giấy), `sheet_pictures.png` (cỡ thật), `sheet_thumbs_72.png` (72×72; hàng trên cắt vuông 768, hàng dưới cắt 640).
- Dựng lại (Blender rồi PIL):
  - `tools\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\art\cards_render.py`
  - `python -I tools/art/cards.py`
  - Thêm mã lá để làm riêng: `-- C01` cho Blender, `C01 sheet` cho PIL.
- Script: `tools/art/cards_rig.py` (tạo dáng, render), `cards_render.py` (cảnh từng lá), `cards.py` (in lụa, giấy, tấm xem).

## Kiểm
- Chạy lại cả hai bước từ đầu: 13 tệp `T_*` trùng MD5. (Sau đó chỉ sửa vị trí bọt khí của giấy Độc.) Ảnh trung gian trong `src/` không trùng MD5 vì chưa tắt metadata của Blender.
- Điểm ảnh xám 0,6–1,8 % mỗi hình, chỉ là khử răng cưa ở mép.
- Chênh sáng vùng chữ: Thường 6,4 %, Hiếm 5,2 %, Độc 2,0 % (mức cho phép 8 %).
- Chưa thử trong Unity.

## Khi nối vào game
- Import hình: Single Channel (R) hoặc Alpha from Gray Scale, sRGB tắt, có mipmap vì khổ gọn thu còn 72 px. Import giấy: sRGB bật, Alpha Is Transparency bật.
- **Dải giá phải cắt theo alpha của giấy**, nếu không sẽ lấp mất mép xé và tua rua. Tấm xem đang làm như vậy.
- Nên dùng dấu cách không ngắt giữa số và đơn vị ("2 m", "3 m"): trong thẻ mẫu dòng bị gãy đúng chỗ đó.
- Hình tràn mép tệp ở C01, C07, C08, C15, D2: cắt đúng khung 312×234, đừng thêm viền.

## Khác đặc tả
- D2: đạn vẽ thành đống viên đạn rời, không phải cụm chấm. Bản chấm tròn trông như bàn phím máy đánh chữ.
- Giấy Hiếm: tua rua cao 56 px (đặc tả 40), nằm trọn dưới dải giá. Hai miếng keo dưới dán ở cạnh bên, ngay trên dải giá, vì dán đúng góc sẽ bị dải giá che.
- C07: bàn tay zombie ở mép trái gần như nằm ngoài khổ 72×72; ở khổ đứng thấy đủ.
- D1: chữ thập trên nắp túi in một mực (xanh đen), không dùng đỏ trên trắng để tránh dấu Chữ thập đỏ.

## Dự thảo dòng sổ (bảng "Tự làm", thêm khi chép vào Assets; đổi đường dẫn theo nơi đặt thật)
| Đường dẫn | Script hoặc người tạo | Ngày | AI |
|---|---|---|---|
| Assets/GameZombie/UI/Cards/T_Card_Paper_*.png | tools/art/cards.py | 2026-12-26 | Không có ảnh do AI sinh; script do Claude viết |
| Assets/GameZombie/UI/Cards/T_Card_C14.png | tools/art/cards.py | 2026-12-26 | Không có ảnh do AI sinh; script do Claude viết |
| Assets/GameZombie/UI/Cards/T_Card_{C01,C07,C08,C12,C13,C15,D1,D2,D5}.png | tools/art/cards_render.py + cards.py (bóng dáng từ mô hình bên dưới) | 2026-12-26 | Không có ảnh do AI sinh; script do Claude viết |

Hình dẫn xuất từ mô hình đã có trong sổ, nên thêm đường dẫn của lá vào cột tệp của các dòng này và giữ ghi công:

| Nguồn | Lá |
|---|---|
| Rocketbox, MIT: TPA-082 (Male_Adult_01) | C01, C12, C15 |
| TPA-083 (Male_Adult_05) | C01, C15 |
| TPA-084 (Female_Adult_01) | C15 |
| TPA-085 (Female_Adult_05) | C01, C15 |
| TPA-086 (Doctor) | D5 |
| TPA-087 (Nurse, Vendor) | C07, C12 |
| TPA-088 (Worker, Mechanic) | C07, D5 |
| TPA-127 FP arms, CC BY 4.0 | C01, C07, C08, C15, D2 |
| TPA-128 AKM, CC BY 4.0 | C07, C08 |
| TPA-129 Shotgun Model 31, CC BY 4.0 | C07 |
| TPA-028 medical_box, CC0 | D1 |
| TPA-029 ammo_box, CC0 (kèm gỗ TPA-034 chỉ ở texture, không dùng) | D2 |

Còi, chìa khóa, ổ công tắc, mâm, chén, đũa, viên đạn dựng bằng script; mũ bảo hiểm là của `tools/blender/zombie_headwear.py`; nón lá có sẵn trong mô hình Vendor. C13 không dùng mô hình ngoài.

CARDS ART SẴN SÀNG
