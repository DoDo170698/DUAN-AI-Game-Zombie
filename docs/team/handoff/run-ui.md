HÌNH CHUYẾN ĐI, THẺ C02–C06, BIỂN TÊN TRÙM SẴN SÀNG

Bảng xem: `.tmp/art/run-ui/sheet.jpg`. Dựng lại: `python -I tools/art/cards.py C02 C03 C04 C05 C06` và `python -I tools/art/run_ui.py` (khoảng 2 phút cả hai).
Chưa thử trong Unity.

## Ghế C: màn tải và chọn đường

Đã đặt trong `.tmp/ws/run/Assets/GameZombie/UI/Run/` (18 PNG, đủ `.meta`, GUID cố định). Chép lại sau khi vẽ lại:
`python -I tools/art/run_ui.py install D:/DuAn/DUAN-AI/Game-Zombie/.tmp/ws/run/Assets/GameZombie`. Dòng sổ đã thêm.

### Bản đồ (màn tải, màn kết quả)
`T_Run_Map.png` 2048×1024, mép xé nên có alpha. Đặt giữa màn, rộng khoảng 1500 px ở 1080p, nền tối phía sau. Dưới 1100 px thì ghi chú nhỏ khó đọc, nhưng tên chỗ vẫn đọc được.

Tọa độ dưới đây là px trên bản đồ, gốc trên trái. Đổi ra phần trăm: x / 2048, y / 1024. Cũng có trong `.tmp/art/run-ui/layout.json`.

| Nét đã đi | x | y | rộng | cao | Đoạn |
|---|---|---|---|---|---|
| `T_Run_Path_1` | 108 | 536 | 452 | 364 | Chặng 1: Hẻm Gấp tới tiệm 1 |
| `T_Run_Path_2` | 548 | 504 | 548 | 284 | Chặng 2: Sân Chợ tới tiệm 2 |
| `T_Run_Path_3A` | 1092 | 328 | 472 | 212 | Chặng 3 qua Xóm Trọ, tới tiệm 3 |
| `T_Run_Path_3B` | 1084 | 492 | 504 | 408 | Chặng 3 qua Phố Quán, tới tiệm 3 |
| `T_Run_Path_4` | 1568 | 536 | 376 | 256 | Chặng cuối tới Bến Xe |

| Dấu (256×256, đỏ, đặt theo tâm) | Cỡ trên bản đồ | Tâm |
|---|---|---|
| `T_Run_Done` gạch chỗ đã qua | 210 | Hẻm Gấp 300; 660. Sân Chợ 850; 640. Xóm Trọ 1350; 232. Phố Quán 1346; 742 |
| `T_Run_Here` mũi tên "đang ở đây" | 170 | Tiệm 1 560; 360. Tiệm 2 1100; 310. Tiệm 3 1580; 360. Đầu đường 116; 780 |
| `T_Run_Boss` đầu lâu và loa | 180 | 1770; 388 |

- Muốn vẽ dần nét đường: cho ô chứa cắt (overflow hidden) lớn dần từ trái sang phải.
- LƯU Ý: tên năm chỗ vẽ chết trong hình. Kế hoạch đợt 2 của tech lead chỉ có P01, P02, P03 nên chặng 3 chưa đi Xóm Trọ hay Phố Quán thật. Khi chưa có P04, P05: đừng hiện tên mảnh khác cạnh bản đồ, hoặc báo tôi làm bản không tên (sửa vài dòng).

### Bìa chọn đường
- `T_Route_Board.png` 1024×768 có alpha. Vùng đặt chữ: x 60–960, y 110–540. Dưới y 566 là nếp gấp và mép rách, để trống. Bìa thứ hai nên lật ngang hoặc xoay 1–2° để khỏi giống nhau.
- Mực chữ đề nghị `#2A211B`.
- 8 biểu tượng 256×256, trắng trên nền trong: tô bằng `-unity-background-image-tint-color` cùng màu mực. Dấu đường khoảng 25 % bề rộng bìa, phần thưởng khoảng 14 %.

| Dấu đường | Hình | Thưởng (GD 1.5) | Hình thưởng |
|---|---|---|---|
| Đường Quen | `T_Route_Mark_Familiar` | Thêm 1 hộp đạn | `T_Route_Reward_Ammo` |
| Đông Người | `T_Route_Mark_Crowded` | Lần chọn thẻ kế có 4 lá | `T_Route_Reward_Cards` |
| Im Ắng | `T_Route_Mark_Quiet` | 2 túi cứu thương | `T_Route_Reward_Medkits` |
| Mưa Lớn | `T_Route_Mark_Rain` | Vượt chặng êm hơn | `T_Route_Reward_Quiet` |

## Ghế G: thẻ và thanh máu trùm

G tự chép vào `UI/Cards`, `UI/Boss`, tự viết `.meta`, USS và dòng sổ (đã thống nhất), nên tôi không đụng vào hai thư mục đó.

- `.tmp/art/cards/T_Card_C02.png` đến `T_Card_C06.png`: 1024×768, L, trắng là mực. C02 và C05 hiếm. `.meta` như `T_Card_C01.png.meta`.
- `.tmp/art/boss/T_Boss_Name.png` 640×128 RGBA: chữ "BẦU SÔ" vẽ sẵn, đặt giữa, chồng lên mép trên thanh máu.
- `.tmp/art/boss/T_Circle_{Ready,Powered,Burnt}.png` 128×128 RGBA: bóng rỗng, bóng đặc có tia, bóng vỡ gạch chéo. Phân biệt được khi ảnh xám ở 27 px. `.meta` của biển và đèn: sRGB bật, alpha từ tệp, như `T_Card_Paper_Common.png.meta`.

### Nguồn cho sổ
| Tệp | Nguồn |
|---|---|
| C02, C04, C05 | Vẽ hoàn toàn bằng mã (`tools/art/cards.py`): thêm vào bảng "Tự làm" |
| C03 | Bàn tay: TPA-127 FP arms, CC BY 4.0 |
| C06 | Mặt và một người sau: TPA-082. Người sau còn lại: TPA-083. Bàn tay: TPA-127 |
| `T_Boss_Name.png` | `tools/art/run_ui.py`, chữ vẽ bằng font TPA-119: "Tự làm" |
| `T_Circle_*.png` | `tools/art/run_ui.py`: "Tự làm" |

C03, C06 dẫn xuất từ mô hình: thêm đường dẫn vào cột tệp của các dòng TPA đó, giữ ghi công.
