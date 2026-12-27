# NĂM ẢNH NỀN MÀN TẢI THEO CHẶNG (bảng góc máy)
Người viết: Họa sĩ, 27/12/2026. Người dựng: d1/d2, trong `KeyArt.cs`. Chưa chụp thử trong Unity.
Tọa độ là mét trong cảnh, lấy từ `plan.json`. Phác khối: `D:\DuAn\DUAN-AI\Game-Zombie\.tmp\art\keyart\sketch.png` (cam = người, xanh = zombie, khung trắng = bảng chữ, chấm vàng = đèn thêm). Đổi số rồi chạy lại `python -I .tmp/art/keyart/check.py`: nó báo `<<<` khi người lọt vào đồ vật, ra ngoài sàn hoặc sát mép ảnh.

## Bố cục chung
- Bảng "Đang tải" che x 640–1280, y 340 đến khoảng 560 (khung 1920 x 1080). Vì vậy máy đặt **thấp 0,9 m, ngửa lên 7,9 độ**, đường chân trời ở y 670: đám đông hiện trọn dưới bảng chữ, phía trên là dây điện, mái, trời.
- Mọi ảnh FOV dọc 60, 2560 x 1440, nhìn về +Z. Sáu người quay lưng về máy, chia hai cánh trái và phải, chừa lối giữa cho đám đông.
- Thứ tự người 0–5 như `Survivors()` hiện nay (Doctor, Guard, Mechanic, Nurse, Vendor, Worker); súng và tư thế giữ nguyên.
- Zombie rải ngẫu nhiên có seed trong vùng ghi dưới, cách nhau ít nhất 0,7 m, vẫn dùng `CheckCapsule`; hướng về máy.
- Khi chạy theo chuyến, bản đồ tuyến phủ gần hết màn hình trong 2,5 giây đầu; ảnh chỉ lộ rõ sau đó. Tầng giao diện quyết định, ảnh không cần đổi.

## Máy, sương, zombie
| Tệp (`UI/Backdrops/`) | Cảnh | Máy `from` | Máy `to` | Sương | Màu sương | Zombie: số và vùng (x; z) |
|---|---|---|---|---|---|---|
| `T_Loading_P01_HemGap.png` | P01P02 | 0,2; 0,9; 25,6 | 0; 3,17; 42 | 0,034 | 0,15; 0,14; 0,13 | 18: (-1,7..1,7; 35,6..41,8), (-1,7..1,7; 43..50), (2,2..5; 38,4..41,6) |
| `T_Loading_P02_SanCho.png` | P01P02 | -1,75; 0,9; 71,4 | -1,75; 5,35; 103,4 | 0,022 | 0,11; 0,15; 0,15 | 40: (-20..18; 80..104) |
| `T_Loading_P04_XomTro.png` | P04P02 | 0; 0,9; 13,2 | 0; 4,65; 40,2 | 0,030 | 0,10; 0,13; 0,18 | 22: (-3,5..3,5; 25..47), (-6,5..-4,3; 27,6..30,4), (4,3..6,5; 33,6..36,4) |
| `T_Loading_P05_PhoQuan.png` | P01P05 | -8,3; 0,9; 74,2 | -8,1; 4,79; 102,2 | 0,024 | 0,15; 0,13; 0,16 | 34: (-14..-2; 85,5..101), (-1..6; 89..101) |
| `T_Loading_P03_BenXe.png` | P03 | 0; 0,9; 55,4 | 0; 4,32; 80 | 0,020 | 0,13; 0,155; 0,20 | 45: (-20..20; 65,5..77,5) |

## Sáu người (x; z; yaw)
| Ảnh | 0 | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|
| Hẻm Gấp | -1,35; 28,9; 6 | 1,45; 29,1; -5 | -1,55; 31,1; 10 | 1,5; 31,0; -8 | -1,0; 32,9; 2 | 0,75; 32,5; -3 |
| Sân Chợ | -3,7; 76,1; 4 | 0,3; 76,2; -6 | -4,9; 76,7; -8 | 1,5; 76,8; 9 | -6,0; 76,9; -20 | 2,7; 76,6; 18 |
| Xóm Trọ | -1,9; 17,4; 4 | 1,8; 17,2; -4 | -2,9; 18,4; 12 | 2,9; 18,1; -10 | -2,6; 20,6; 0 | 1,5; 19,6; -6 |
| Phố Quán | -10,2; 78,0; 3 | -6,4; 77,9; -3 | -11,4; 78,8; -10 | -4,7; 79,0; 14 | -10,9; 81,0; 6 | -6,3; 80,7; 8 |
| Bến Xe | -1,9; 59,4; 4 | 1,8; 59,6; -4 | -3,2; 60,2; -22 | 3,1; 60,4; 24 | -2,2; 61,2; -6 | 2,4; 61,3; 8 |

## Đèn thêm (`Lamp(vị trí, hướng, màu, cường độ, tầm, góc, bóng)`)
| Ảnh | Đèn | Ý đồ |
|---|---|---|
| Hẻm Gấp | A: (0; 3; 49), (0; -0,12; -1), (1; 0,80; 0,52), 240, 24, 110, có bóng. B: (6; 2,6; 40), (-1; -0,15; 0), (1; 0,70; 0,38), 120, 12, 90, có bóng | Vàng cam đèn đường. Đám đông thành bóng đen trước đèn A; đèn B lộ bọn đang rẽ ra từ khúc gấp |
| Sân Chợ | A: (-1; 3,2; 104), (0; -0,1; -1), (0,80; 1; 0,86), 300, 36, 120, có bóng. B: (-14; 3,2; 96), (0,6; -0,25; -1), (0,80; 1; 0,86), 120, 22, 90, không | Trắng ngả xanh của đèn ống. Lối giữa hai dãy sạp là vệt sáng dẫn mắt |
| Xóm Trọ | A: (-6,5; 2,1; 18,1), (1; -0,12; 0), (1; 0,72; 0,42), 90, 12, 80, có bóng. B: (0; 3,3; 51), (0; -0,1; -1), (0,55; 0,72; 1), 220, 34, 110, có bóng | Ánh đèn phòng trọ hắt ngang qua cửa (z 17,3–18,9) lên nhóm bên trái; cuối sân xanh lạnh, dây phơi và zombie in bóng |
| Phố Quán | A: (-4,2; 2,4; 80,5), (0; -1; 0), (0,85; 0,95; 1), 45, 5, 130, không. B: (4; 3,2; 97), (-1; -0,12; -0,25), (1; 0,55; 0,50), 220, 24, 110, có bóng | Đèn ống trên xe hủ tiếu; hồng cam từ phố bên hắt lên mặt đường ướt |
| Bến Xe | A, B: (-5,6; 2; 78,6) và (6,2; 2; 78,6), (0; -0,08; -1), (0,82; 0,91; 1), 260, 34, 100, có bóng. C, D: (-10,7; 1; 72,3) và (-10,7; 1; 73,7), (1; -0,04; -0,45), (1; 0,93; 0,78), 140, 26, 45, chỉ C có bóng | Hai cột đèn pha có thật (`Floodlight_Tripod`) chiếu ngược; đèn pha xe khách cắt ngang bầy |
| Tất cả | Viền: ngay trên máy, y 4,2, z lùi 1 m sau người gần nhất về phía đám đông, hướng (0; -0,7; -1), (0,62; 0,78; 1), 60, 11, 80, không | Viền lạnh trên vai và súng, như ảnh menu |

## Cần chỉnh khi thấy ảnh thật
- `Open()` đang cố định `BuildPaths.LevelScene`: cần nhận tên cảnh.
- Trần và mái hiên chưa có trong `plan.json`: nếu đèn thêm hoặc đèn viền chui vào mái thì hạ xuống dưới mái.
- Phòng Q2 (Xóm Trọ): cửa phải mở, nếu không đèn A bị chặn. Đầu xe khách `Bus 1` có thể ở phía kia: đổi x đèn C, D sang -21,3 thì đèn sẽ rọi vào tường, khi đó bỏ C, D và tăng A, B lên 320.
- Đạt khi: thu ảnh về 480 px vẫn đếm được sáu người, đọc được đám đông dưới bảng chữ, và năm ảnh khác nhau ngay từ màu.
- Không dùng nền đỏ hoặc vàng chói: hai màu đó dành cho cảnh báo trong trận.
