NHÃN PHỐ QUÁN VÀ XÓM TRỌ SẴN SÀNG

Nhãn và biển cho P05 Phố Quán, P04 Xóm Trọ. Ghế Blender ghép vào atlas thứ hai, tự thêm bụi, normal, MOS.
Nhãn hàng K01 không vẽ lại: bản của ghế Blender đã được duyệt.

- Tệp: `.tmp/asset-work/stage/street/labels/<tên>.png`, 19 ô, RGB, gấp 2 lần cỡ ô được đặt.
- Mặt nạ sơn (L, trắng là sơn): `.tmp/asset-work/stage/street/masks/stencil_ads.png`, dùng nếu muốn làm decal trên tường thật.
- Bảng xem: `.tmp/art/street/sheet.jpg` (đúng cỡ trong atlas).
- Dựng lại: `python -I tools/art/street_labels.py [tên ...]` (vài giây, RAM nhỏ, không cần Blender).

Ô: cart_front, cart_glass, menu_board, menu_small, sign_quan, sign_bia, crate_beer, beer_label, parasol,
room_1 đến room_6, sign_tro, rules_tro, meter, stencil_ads.

Tên bịa: Quán Đèn Dầu, Hủ Tiếu Gõ Dì Tư Đầu Hẻm, Bia Bến Đò (cùng hãng với lon bia ở K01), Xóm Trọ Bà Năm.
Số điện thoại bắt đầu bằng 0000. Mã vạch trên công tơ chỉ là vạch trang trí.

## Dòng sổ giấy phép (nháp, bảng "Tự làm")

| Đường dẫn | Script hoặc người tạo | Ngày | AI |
|---|---|---|---|
| (atlas phố, đường dẫn do ghế Blender đặt) | `tools/art/street_labels.py` cùng script ghép atlas của ghế Blender (chữ vẽ bằng font TPA-117, TPA-118, TPA-119) | 2026-12-26 | Không có ảnh do AI sinh; script do Claude viết |

TPA-119 (Anton, SIL OFL 1.1) đang ở trạng thái "Chờ duyệt" trong sổ: cần đổi trạng thái trước khi atlas vào `Assets/`.
