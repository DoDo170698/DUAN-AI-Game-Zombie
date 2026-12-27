# 5.5: phim giới thiệu chính thức và ảnh cửa hàng (ghế `quayphim`)

**Phần chuẩn bị xong 17:51 ngày 27/12/2026. Chưa quay cảnh nào: `Builds\Windows` vẫn là 0.5.3.** Không có tệp nào phải gộp vào Unity.
Có 0.5.5 thì chạy lần lượt sáu bước dưới đây. Mỗi cảnh tự xin suất exe (`turn.sh film`), chờ khi có `.tmp/locks/quiet`, bỏ qua cảnh đã có, nên bị ngắt thì chạy lại đúng lệnh đó.

## 1. Lệnh, theo thứ tự
```
1  LOOK=1 bash tools/film/shots55.sh                                                   duyệt nhỏ 12 cảnh, ước 20–25 phút
      xem .tmp/film/look-<tên>/stills_1.jpg (ba khung mỗi góc máy); hỏng thì đổi góc hoặc SCOUT="13 15 20" bash tools/film/shots55.sh <tên>
2  python -X utf8 -I tools/film/cut.py .tmp/trailer/trailer-55.json look check         phim thử từ cảnh nhỏ, 2–4 phút: trailer-55.look.mp4, .look.look_1..4.jpg
3  bash tools/film/shots55.sh                                                          quay thật 12 cảnh, ước 30–35 phút
4  bash tools/film/shots55.sh keo non nom cuu mua cho the-en duong-en giong-en nghe-en hud-hem hud-trum        cảnh thêm, bản Anh, ảnh có HUD, ước 30 phút
5  python -X utf8 -I tools/film/cut.py .tmp/trailer/trailer-55.json check              phim tiếng Việt; rồi trailer-55-en.json: phim tiếng Anh
6  python -X utf8 -I tools/film/cut.py store tools/film/store.json                     ảnh cửa hàng ở .tmp/store
```
Chạy bằng `run_in_background`. Bản dựng không phải 0.5.5 thì `shots55.sh` dừng ngay (`WANT=0.5.6` để đổi). Số phút là ước tính theo các phim trước (2–2,5 phút một cảnh 1080p); ổ đĩa đang bận thì lâu hơn.

## 2. Danh sách cảnh (12 cảnh đầu đủ dựng cả phim)
| # | Cảnh | Thấy gì | Dài | Quay |
|---|---|---|---|---|
| 1 | `dien` | Mưa đêm, Hẻm Gấp: Câu Điện bước dưới đèn, gồng, dòng điện nhảy qua cả đội (bốn góc) | 40 s | 2,5 phút |
| 2 | `trum` | Bầu Sô vào Bến Xe, mặt gần, sóng loa quét đội, đội vừa lùi vừa bắn | 55 s | 3 phút |
| 3 | `hem` | Hẻm vắng có loa phường, sáu người đi qua ống kính, chân dung từng người | 56 s | 3 phút |
| 4 | `bay` | Mở cổng, bầy tràn tới sát máy, đội dàn hàng giữ | 45 s | 2,5 phút |
| 5 | `ganh` | Gánh ở Sân Chợ: bước tới, gồng, quét đòn gánh, người bay lên | 36 s | 2,5 phút |
| 6 | `xe55` | Bầu Sô gục, xe cứu hộ húc cổng, đỗ lại, đội chạy lên xe | 40 s | 2,5 phút |
| 7 | `baixe` | Bãi Giữ Xe: biển hiệu, dãy xe máy, Ông Gác quay đầu và thổi còi, đường kẹt xe khách | 60 s | 3 phút |
| 8 | `sung` | Mắt người chơi, súng hoa cải, không HUD: zombie trúng đạn loạng choạng, ngã | 30 s | 2,5 phút |
| 9 | `the` | Mắt người chơi: chọn thẻ, thẻ nào cũng có giá, rồi vòng câu nói nhanh chọn “Im nào” | 11 s | 1,5 phút |
| 10 | `giong` | Mắt người chơi, có HUD: thanh mic sáng, zombie quay lại chỗ vừa nói | 24 s | 2 phút |
| 11 | `duong` | Hai tấm đường của màn sau: Mưa Lớn hay Kẹt Xe, cả đội bầu | 9 s | 1,5 phút |
| 12 | `nghe` | Sáu ảnh màn chọn nghề (tua giao diện, không phải phim) | 6 ảnh | 5–7 phút |
| 13 | `keo` | Kẹo Kéo kéo loa giữa Phố Quán, bầy đi theo nhạc | 36 s | 2,5 phút |
| 14 | `non` | Nón Bảo Hiểm xông giữa hai hàng xe máy, bị đẩy rớt nón | 32 s | 2 phút |
| 15 | `nom` | Ma-nơ-canh đứng im ở Sân Chợ, rồi lao tới khi không ai nhìn | 36 s | 2,5 phút |
| 16 | `cuu` | Một người gục, bạn đỡ dậy, cả đội che | 24 s | 2 phút |
| 17 | `mua` | Xóm Trọ trong mưa lớn | 45 s | 2,5 phút |
| 18 | `cho` | 150 zombie ở chợ nhìn từ trên | 40 s | 2,5 phút |
| 19 | `dao` | Mắt người chơi, dao phay, không HUD (để thay) | 30 s | 2 phút |
| 20 | `smg` | Mắt người chơi, tiểu liên, không HUD (để thay) | 30 s | 2 phút |
| 21 | `ben` | Bến Xe thủ, bầy tới từ hai phía (để thay) | 40 s | 2,5 phút |
| – | `the-en` | Như `the`, giao diện tiếng Anh | 11 s | 1,5 phút |
| – | `duong-en` | Như `duong`, tiếng Anh | 9 s | 1,5 phút |
| – | `giong-en` | Như `giong`, tiếng Anh | 24 s | 2 phút |
| – | `nghe-en` | Như `nghe`, tiếng Anh | 6 ảnh | 5–7 phút |
| – | `hud-hem` | Hẻm Gấp qua mắt người chơi, đủ HUD: ảnh cửa hàng 1 | 16 s | 2 phút |
| – | `hud-baixe` | Bãi Giữ Xe qua mắt người chơi, đủ HUD (dự bị) | 26 s | 2 phút |
| – | `hud-trum` | Bầu Sô qua mắt người chơi, đủ HUD: ảnh cửa hàng 3 | 30 s | 2,5 phút |
| – | `gac` | Ông Gác trong Hẻm Gấp (nếu cảnh ở bãi xe hỏng) | 36 s | 2,5 phút |
| – | `ketxe` | Bãi Giữ Xe từ cửa khác (dự bị) | 45 s | 2,5 phút |
| – | `chomua` | Sân Chợ trong mưa (dự bị) | 45 s | 2,5 phút |

## 3. Phim
34 cảnh cắt, 116 phách = 72.5 giây.

| # | Giây | Dài | Lấy ở đâu | Chữ | Thay bằng khi thiếu |
|---|---|---|---|---|---|
| 0 | 0.0 | 1.88 | dien ShockArc-0.9 |  | dien, trum |
| 1 | 1.9 | 1.25 | ganh SurvivorThrown-0.45 |  | ganh |
| 2 | 3.1 | 1.88 | bay shot:bay-hem+0.6 |  | bay |
| 3 | 5.0 | 5.00 | hem shot:hem-vang+1.5 | “Bà con cài then lại.” / “Ngoài hẻm đông lắm, mà chẳng ai nói câu nào.” |  |
| 4 | 10.0 | 2.50 | hem shot:chan-dung+0.6 | Sáu người. |  |
| 5 | 12.5 | 2.50 | sáu ảnh nghề | Sáu nghề. |  |
| 6 | 15.0 | 1.88 | the 7.3 | “Nói nhỏ. Hắn nghe đó.” | hem |
| 7 | 16.9 | 1.88 | baixe shot:bx-bien+2.6 |  | hem |
| 8 | 18.8 | 2.50 | baixe shot:gac-truoc+1.2 | ÔNG GÁC: Đừng để ông thổi còi | baixe, gac |
| 9 | 21.2 | 2.50 | giong 6.0 | Zombie nghe được mic của bạn. |  |
| 10 | 23.8 | 1.25 | baixe shot:gac-coi+0.2 |  | gac, hem |
| 11 | 25.0 | 2.50 | bay shot:bay-mat+0.6 |  | bay |
| 12 | 27.5 | 1.25 | sung 4.0 |  |  |
| 13 | 28.8 | 1.25 | bay shot:bay-giu+1.0 |  |  |
| 14 | 30.0 | 1.25 | cuu shot:cuu-dat+0.4 |  | sung |
| 15 | 31.2 | 1.25 | cho shot:chien-tren+3.0 |  | bay |
| 16 | 32.5 | 2.50 | non shot:non-mat+1.2 | NÓN BẢO HIỂM: Đẩy rớt nón, bắn đầu | non, sung |
| 17 | 35.0 | 2.50 | keo shot:keo-truoc+1.5 | KẸO KÉO: Bắn vỡ loa, cả bầy choáng | dien |
| 18 | 37.5 | 2.50 | dien shot:dien-truoc+2.0 | CÂU ĐIỆN: Hắn nạp điện thì tản ra | dien |
| 19 | 40.0 | 2.50 | ganh shot:ganh-truoc+2.0 | GÁNH: Bắn vỡ hai thúng trước | ganh |
| 20 | 42.5 | 2.50 | nom shot:nom-dung+1.0 | MA-NƠ-CANH: Phải có người nhìn nó | ganh |
| 21 | 45.0 | 2.50 | the 1.75 | Thẻ nào cũng có giá. |  |
| 22 | 47.5 | 2.50 | duong 3.0 | Chọn đường mà đi. |  |
| 23 | 50.0 | 1.25 | mua shot:mua-truoc+1.5 | Mưa lớn. | dien |
| 24 | 51.2 | 1.25 | baixe shot:bx-coach+4.5 | Kẹt xe. | baixe, ketxe |
| 25 | 52.5 | 2.50 | trum shot:trum-dai+0.5 | Gọi xe. Rồi ráng mà giữ. |  |
| 26 | 55.0 | 2.50 | trum shot:trum-vao+0.6 | BẦU SÔ: Hắn mù, đi theo tiếng ồn |  |
| 27 | 57.5 | 1.25 | trum shot:trum-mat+0.6 |  | trum |
| 28 | 58.8 | 1.88 | trum shot:trum-song+0.4 |  | trum |
| 29 | 60.6 | 1.88 | trum shot:trum-doi+1.0 |  | trum |
| 30 | 62.5 | 1.25 | xe55 shot:xe-cong+0.4 |  |  |
| 31 | 63.8 | 1.88 | xe55 shot:xe-vao+0.8 | Xe tới! |  |
| 32 | 65.6 | 1.88 | xe55 shot:xe-doi+0.6 |  | xe55 |
| 33 | 67.5 | 5.00 | biển số 6 | GAME-ZOMBIE / Co-op 1–6 người / “Thở nhẹ vậy, Bầu cũng nghe mà cưng.” / Tên tạm · Đang phát triển |  |

Nhạc và lời chỉ lấy của game: loa phường, bộ đàm, Bầu Sô, ba câu nói nhanh; tên zombie và lời khuyên lấy theo chữ trong game. Chỉ có 12 cảnh đầu thì sáu chỗ (14, 15, 16, 17, 20, 23) dùng cảnh thay ở cột cuối, độ dài không đổi.

## 4. Ảnh cửa hàng 1920x1080 (`tools/film/store.json`)
| Ảnh | HUD | Cảnh quay | Thấy gì |
|---|---|---|---|
| `1-hem` | có | `hud-hem` 7.0 | Hẻm Gấp qua mắt người chơi: đèn súng rọi dọc hẻm, bầy đang tới, đủ HUD |
| `2-dien` | không | `dien` ShockArc+0.05 | Mưa đêm, Câu Điện: dòng điện nhảy qua cả đội |
| `3-bauso` | có | `hud-trum` 3.0 | Bầu Sô ở Bến Xe, thanh máu trùm và đồng hồ chờ xe |
| `4-giu-cong` | không | `bay` shot:bay-giu#2+2 | Cả đội dàn hàng giữ cổng, bầy tràn tới trong hẻm |
| `5-mic` | có | `giong` 7.0 | Thanh mic sáng lên, zombie quay lại chỗ vừa nói |
| `6-the` | có | `the` 3.4 | Các thẻ để chọn, thẻ nào cũng ghi cái giá phải trả |
| `7-duong` | có | `duong` 5.0 | Hai con đường cho màn sau: Mưa Lớn hay Kẹt Xe, cả đội bầu |
| `8-xe-toi` | không | `xe55` shot:xe-vao+1.8 | Xe cứu hộ húc cổng vào Bến Xe |
| `9-bai-giu-xe` | không | `baixe` shot:bx-bien+3.0 | Dự bị: Bãi Giữ Xe với biển hiệu và dãy xe máy |
| `10-ganh` | không | `ganh` SurvivorThrown+0.15 | Dự bị: Gánh quét đòn gánh, người bay lên |
| `11-chan-dung` | không | `hem` shot:chan-dung+1.8 | Dự bị: chân dung cả đội dưới đèn đường |

Ảnh lấy thẳng từ cảnh quay, khung nét nhất quanh mốc. Muốn khung khác: xem `.tmp/store/<ảnh>.choices.jpg`, ghi số vào `"pick"`, chạy lại lệnh 6 với tên ảnh ở cuối.

## 5. Lead đã duyệt cả bốn điểm (chiều 27/12/2026)
Chờ lead nhắn khi có exe 0.5.5 và QA chạy xong rồi mới quay; trước đó không chạy exe, không dựng lại phim thử.
1. **Ba giây đầu, được:** dòng điện của Câu Điện nhảy qua cả đội trong mưa, rồi Gánh quét người bay, rồi bầy tràn vào máy. Sóng loa của Bầu Sô là cảnh thay, đã nằm trong `or` của cảnh cắt 0: tự dùng khi thiếu cảnh Câu Điện.
2. **Quay thêm sáu cảnh `keo non nom cuu mua cho`: có.** Thiếu chúng thì phim chỉ nêu tên ba con (Ông Gác, Câu Điện, Gánh) thay vì sáu.
3. **Bốn cảnh giao diện tiếng Anh: có.** Nếu không phim tiếng Anh sẽ hiện màn thẻ, đường, nghề bằng tiếng Việt.
4. **Biển cuối, được:** “GAME-ZOMBIE”, “Co-op 1–6 người”, câu của Bầu Sô, “Tên tạm · Đang phát triển”. Có tên thật thì sửa một dòng trong mỗi danh sách.

## 6. Đã kiểm, chưa có exe
- **Dựng thử cả hai thứ tiếng** bằng phim giả (khung hình khối theo đúng máy quay và bản đồ 5.5, ảnh màn nghề, khung phim cũ): đủ 21 cảnh và chỉ 12 cảnh đầu, bốn phim đều 34 cảnh cắt, 72,50 giây, không thiếu mốc, không trùng góc, không chữ nào tràn, đè nhau hay hiện quá ngắn. Phần kiểm chỉ báo ba cặp giống nhau, vì `the` và `duong` đang là khung trống. Xem được ngay nhịp, nhạc, lời và chữ: `.tmp/film55/kiem/vi.look.mp4`, `en.look.mp4` (phim hình khối); bảng khung `vi.look.look_1..4.jpg`, `en.look.look_1..4.jpg` cùng chỗ.
- **Chạy thử `shoot.py` và `shots55.sh`** với chương trình giả thay exe (`.tmp/film55/gia/`): quay nhỏ, quay 1080p, chụp giao diện, so hạt giống, chạy lại bỏ qua cảnh đã có, sai bản dựng thì dừng. Hình và tiếng dài bằng nhau (11,35 giây).
- **Tiếng:** -13,6 LUFS, đỉnh -1,4 dBFS. Câu chào của Bầu Sô từng chìm trong nhạc (chỉ hơn 2,6 dB); nay ai nói thì nhạc tự hạ (đo được hơn 5,9 dB), rồi nâng câu đó thêm 2 dB. Tiếng game thật chưa có trong phép đo.
- **Tệp máy quay:** mã đọc của 5.5 chạy ngoài Unity trên mọi tệp trong `tools/film/cameras`: 13 đạt, 0 trượt. Hạt giống: bảng Python trùng bảng C# cả 540 dòng.
- Lỗi tìm ra nhờ dựng thử, đã sửa: ffmpeg không nhận quá 100 khung một lượt nên bảng duyệt của phim dài bị trống; các mảnh phim ghi màu khác nhau; màu từ khung JPEG của game tới phim nay lệch tối đa 3/255 (đo bằng tám ô màu).
- `non.json` viết lại vì ở Bãi Giữ Xe hàng xe máy cao 1,1 m chặn máy quay thấp; `trum.json` cho máy tìm chỗ trống rộng hơn quanh Bầu Sô.

## 7. Chưa biết, chỉ thấy khi có exe
- Điểm vào của `giong` (giây 6), `sung` (giây 4, 11, 19), `the` (1,75 và 7,3), `hud-hem`, `hud-trum` là số đoán: chỉnh sau bước 1–2.
- Bầu Sô có thể bị chiếc xe khách ở Bến Xe che ở `trum-mat`, `trum-song`; đã có cảnh thay `trum-vong`, `trum-san`.
- Đường đi của zombie đặc biệt và của đội do trận thật quyết định, hình khối không đoán được.
- Độ sáng thật: `cut.py` tự nâng cảnh tối (nhiều nhất 1,5 lần gamma) và báo cảnh nào vẫn tối trên điện thoại.

## 8. Ổ đĩa
Ổ D còn 22 GB lúc 17:48. Khung thô nhiều nhất khoảng 1,8 GB một lúc, xóa ngay sau khi nén, cả khi cảnh đó hỏng. Cảnh đã nén 100–250 MB mỗi cảnh, tất cả dưới 5 GB. `shots55.sh` dừng khi còn dưới 12 GB. Duyệt xong phim thật thì xóa được `.tmp/film/<tên cảnh>`, `.tmp/trailer/parts-55*` và đồ thử `.tmp/film55/{thu,thu12,kiem,gia}`.

## 9. Tệp
- Mới: `tools/film/shots55.sh`, `tools/film/store.json`, `tools/film/cameras/{baixe,the,giong,mat-som,mat-trum}.json`.
- Sửa: `tools/film/{shoot,cut}.py`, `tools/film/cameras/{dien,non,trum}.json`, `tools/film/cameras/README.md`, `.tmp/trailer/trailer-55.json`, `trailer-55-en.json`.
- Bỏ (đã được thay): `tools/film/shots54.sh`, `tools/film/cameras/xe.json`. Bản cũ của mọi tệp: `.tmp/film55/before/`.
- Bản vá phím cho máy quay (`FilmScript`, `FilmCamera`, `WalkthroughDriver`, `UiTour.Rogue`) lead đã gộp vào 5.5 lúc 16:33; chỉ chạy khi có `-gz-camera` hoặc `-gz-uitour`.
- Viết lại tệp này sau khi đổi danh sách: `python -X utf8 -I .tmp/film55/handoff.py`.
