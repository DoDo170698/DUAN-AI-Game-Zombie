CHÂN DUNG SẴN SÀNG: 6 NGƯỜI SỐNG SÓT, BẦU SÔ, ÔNG GÁC, LOA PHƯỜNG, BỘ ĐÀM

Đã đặt trong `.tmp/ws/run/Assets/GameZombie/UI/Portraits/` (12 PNG RGB, đủ `.meta`, sRGB, GUID cố định). Dòng sổ đã thêm. Chưa thử trong Unity.
Bảng xem: `.tmp/art/portraits/sheet.jpg` (cỡ 512, 96, 48, và 48 ảnh xám).

| Mã | Tên | Tệp lớn 512×512 | Tệp nhỏ 96×96 | Nhận ra nhờ |
|---|---|---|---|---|
| 0 | Tâm | `T_Portrait_Tam.png` | `T_Portrait_Tam_96.png` | Mũ bảo hộ cam |
| 1 | Hạnh | `T_Portrait_Hanh.png` | `T_Portrait_Hanh_96.png` | Áo xanh lá, búi tóc |
| 2 | Khoa | `T_Portrait_Khoa.png` | `T_Portrait_Khoa_96.png` | Áo blouse trắng, khẩu trang xanh |
| 3 | Bảy | `T_Portrait_Bay.png` | `T_Portrait_Bay_96.png` | Mũ kê-pi, áo xanh dương |
| 4 | Linh | `T_Portrait_Linh.png` | `T_Portrait_Linh_96.png` | Nón lá, áo vàng |
| 5 | Vinh | `T_Portrait_Vinh.png` | `T_Portrait_Vinh_96.png` | Khăn rằn, áo ca-rô đỏ |
| | Bầu Sô | `T_Portrait_Showman.png` | `T_Portrait_Showman_96.png` | Mũ cao, kính cam, mi-crô, ánh đèn tím |
| | Ông Gác (zombie) | `T_Portrait_Guard.png` | `T_Portrait_Guard_96.png` | Mũ kê-pi trắng dính máu, dây còi đỏ |
| | Loa phường / loa khu phố | `T_Portrait_Ward.png` | `T_Portrait_Ward_96.png` | Loa sắt, mèo mướp |
| | Bộ đàm xe cứu hộ | `T_Portrait_Radio.png` | `T_Portrait_Radio_96.png` | Tay găng cầm bộ đàm, vô lăng mờ |

Bốn ảnh cuối (8 PNG + 8 `.meta`) thêm 27/12 07:34, đặt trong `.tmp/ws/next/Assets/GameZombie/UI/Portraits/`; sáu ảnh cũ ở đó không đổi một byte.

- Bản 96 cho ô từ 32 tới 96 px (danh sách đội, phụ đề). Bản 512 cho màn kết quả và chọn nhân vật.
- Nền đồng màu `#1B2127`, không alpha: đặt ô cùng màu để liền khung. Mọi người nhìn về bên trái hình.
- Trạng thái (gục, chết): dùng tint hoặc giảm độ đục trong USS, không cần hình riêng.

Dựng lại: `portrait_render.py` từng người qua `turn-blender.sh` (lệnh ở đầu tệp), rồi
`python -I tools/art/portraits.py install D:/DuAn/DUAN-AI/Game-Zombie/.tmp/ws/next/Assets/GameZombie`.
