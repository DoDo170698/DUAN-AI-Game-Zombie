# TRAILER
Ghế Họa sĩ, 27/12/2026.

- Phim: `.tmp/trailer/trailer-b5.mp4` (64,4 giây, 113 MB). Bảng khung: `trailer-b5.bang.jpg`; đầu, giữa, cuối từng cảnh: `trailer-b5.look.jpg`.
- Danh sách cắt: `.tmp/trailer/trailer-b5.json`. Ghép lại: `python -I tools/film/cut.py .tmp/trailer/trailer-b5.json check` (khoảng 2 phút).
- Quay một phim: `python -I tools/film/shoot.py <tên> <giây tối đa> <tham số game>` (khoảng 2 phút cho 45 giây, tự xóa phim thô).
- `cut.py sheet <phim>`: bảng khung mỗi 2 giây. `cut.py events <film.jsonl>`: các mốc của trận.

| Phim | Tham số |
|---|---|
| nguoi | `110 -gz-seed 3` |
| sung | `45 -gz-seed 5 -gz-weapon Shotgun` |
| gan, cho, tru | `40 -gz-view horde-close` / `market-wide` / `holdout`, kèm `-gz-perf -gz-duration 45 -gz-seed 3` |
| tiem | `8 -gz-view room -gz-stage 1 -gz-duration 10 -gz-seed 3` |
| trum3 | `45 -gz-view boss -gz-duration 48 -gz-seed 8` |
| b5-boss | phim 20 giây lead đã quay, góc `boss` |

## Trường trong JSON
- Chung: `out`, `bpm`, `game` (dB tiếng game), `films`.
- Cảnh: `film`, `in` (giây hoặc `sự kiện[:giá trị][#thứ][+-giây]`), `beats`, `speed`, `zoom` [đầu, cuối], `centre`, `flash`, `fade_in`, `fade_out`, `gain`, `text`.
- Biển số: `plate` (cỡ px), `y`, `beats`, `text`.
- Chữ: `say`, `side` left/centre/right, `y`, `size`, `at`, `for`, `small`, `colour`. Chỗ trống của HUD là giữa hình, y 250–400.
- Nhạc: `file` trong `Audio/Music`, `at`, `from`, `beats` (đều tính bằng phách), `gain`, `fade_in`, `fade_out`.

## Thay cảnh khi có bản 5.1
Còn thiếu: mưa, súng máy, mã tấu, gục và cứu, trùm ở góc nhìn thứ nhất. Quay phim mới, thêm vào `films`, đổi `film` và `in` của cảnh cần thay; giữ nguyên `beats` thì nhạc không lệch.
Hình và nhạc đều của game, đã có trong sổ giấy phép. Tiếng: -13,2 LUFS, đỉnh -1,3 dB; chỉ đo, chưa ai nghe thử.

## Lỗi cho T: bot 0 đứng nhìn tường
Exe bản 5 (04:27), phim `.tmp/film/p1/film.mp4`, chặng 1, seed 3:
`GameZombie.exe -gz-walkthrough -gz-stage 1 -gz-seed 3` (quay bằng `python -I tools/film/shoot.py p1 128 -gz-stage 1 -gz-seed 3`).
- Giây 4–20: đứng trong tiệm, nhìn góc phòng.
- Giây 32–45: đứng sát góc tường và cửa tôn.
- Giây 70–81: mặt sát tường xanh tối, gần như không thấy gì.
- Giây 84–115: nhìn cửa sổ xanh, trong khi cổng đang mở và bầy 43 con kéo tới từ giây 99,5. Không nhìn về phía bầy, không bắn.

Hai phim chặng 4 cũng vậy, nên không có cảnh trùm góc nhìn thứ nhất:
- `trum1` (`-gz-stage 4 -gz-seed 3`): 2–31 nhìn kệ hàng, 34–45 nhìn mặt tiền tối, không bắn viên nào.
- `trum2` (`-gz-stage 4 -gz-seed 5 -gz-weapon Shotgun`): 6–29 nhìn góc tiệm, 34–45 cùng mặt tiền tối đó.
- `xom` (`-gz-stage 3 -gz-seed 3`): 2–12 đứng ở cửa, 14–26 đứng ngoài hiên, 30–40 đứng đầu hẻm.
- `nguoi` (người chơi ảo, chặng 1, seed 3): 72–100 nhìn cửa sổ.

## Lỗi hình thấy trong phim bản 5
| Phim, giây | Lỗi |
|---|---|
| `gan` 0–3,2; 5,4; 12,2; 29,8; 32,8; 35,3 | Thịt treo ở sạp bên phải màu cam chói |
| `nguoi` 46,9; 48,4; 49,0 | Thịt treo hồng sáng, gần như tự phát sáng dưới đèn pin |
| `sung` 28,9; `nguoi` 49,0 | Đầu, ngực đồng đội đứng sát cháy trắng vì đèn pin của người chơi |
| `gan` cả phim | Zombie sát máy có mặt gần như đen, chỉ còn áo; đèn pin đốt một đốm trắng trên áo |
| `gan` cả phim | Góc nhìn quay quá gắt (0,25 giây từ trời xuống đất), không có tay súng |
| `tru` cả phim | Cột tối che từ x 1170 tới 1580 của khung 1920 |
| `nguoi` 40–44, `sung` 28–45 | Biển "NHÀ TRỌ ĐÊM" nằm sau thanh "Cổng mở sau…", chữ chồng lên nhau |
| `trum1`, `trum2`, `xom` giây 0 | Khung đầu cháy trắng một mảng ở cột cửa tiệm |
| `tiem` 2–8 | Hai bìa chọn đường: dòng chữ nhỏ quá nhạt trên nền bìa |

TRAILER XONG: 64,4 giây, 113 MB (bản nháp từ exe bản 5).
