# 55-docs: tài liệu ra cùng exe 0.5.5

Xong phần chữ, 17:33 ngày 27/12/2026. **`docs/` chưa đổi, `go` chưa chạy lần nào trên dự án thật.** Ghế này thay người soạn bị ngắt lúc 16:04.

## Trước khi đóng gói: tài liệu chỉ đúng khi mã mới đã sang dự án chính
Lần chép gần nhất là 16:15 (`.tmp/next55/synced`). Lúc 17:33, `Assets/` vẫn có `runChorusScale` 1,11 và Dạo Đêm 0,95, màn chọn nghề cũ, chưa có `LevelDress.cs`. Phải chạy lại bước `sync` (và dựng lại nội dung) trước `ship`.

`ship55.sh` **không bắt được lỗi này**: bước `config_check.py` chỉ so cấu hình với mã, mà lúc này cả hai cùng ở số cũ. Tôi chạy thử trên dự án chính, nó báo ĐẠT. Đóng gói như vậy thì tỉ lệ thắng trong báo cáo và số cân bằng trong `04-game-design.md`, `07-ly-do-quay-lai.md` không đúng với exe, và đặc tả màn chọn nghề, phần phố dày hơn cũng lệch. Kiểm bằng lệnh sau, phải ra ba dòng:
```
grep -h "runChorusScale.*1.04" Assets/GameZombie/Scripts/Sim/Config/BossConfig.cs
grep -h "chorusScale>k__BackingField: 0.98" Assets/GameZombie/Config/CFG_Run.asset
ls Assets/GameZombie/Scripts/Editor/LevelDress.cs
```

## Chạy gì, khi exe 0.5.5 đã có
1. Điền số vào `.tmp/next55/docs/so-do.txt` (sáu số, xem mục "Số còn đợi"). Chưa có thì để trống, chạy lại sau cũng được.
2. `python -X utf8 -I .tmp/next55/docs/docs.py` để xem từng chỗ sẽ đổi. Mã 0 là mọi chỗ đều tìm thấy.
3. `python -X utf8 -I .tmp/next55/docs/docs.py go` để ghi vào `docs/`.
4. `python -X utf8 -I .tmp/next55/docs/check.py` để soát: tên trong hướng dẫn có thật trong `UiText*.cs`, liên kết, nhãn cũ, thông tin cá nhân.
5. Báo cáo cuối đã điền số nằm ở `.tmp/next55/docs/bao-cao-cuoi.md`. Bản gốc để sửa là `.tmp/handoff/bao-cao-cuoi.md`.

**Đừng chạy `.tmp/next53/docs.py` và `.tmp/next54/docs/docs.py` nữa**: `docs.py` này đã gồm cả hai.

Báo "KHÔNG THẤY" nghĩa là có ghế vừa sửa đúng dòng đó trong `docs/`. Chỗ khác vẫn được ghi. Sửa câu cũ trong `edits55.py`, hoặc xóa mục ấy nếu dòng đã đúng, rồi chạy lại: script tính lại từ bản gốc ở `docs-before/`.

## Tệp, trong `.tmp/next55/docs/`
| Tệp | Là gì |
|---|---|
| `docs.py` | Script duy nhất, áp cả ba đợt 5.3, 5.4, 5.5 |
| `HUONG-DAN-CHOI.md`, `HOW-TO-PLAY.md` | Hướng dẫn chơi hai thứ tiếng, chép cả tệp vào `docs/` |
| `steam/`, `muc/` | Các phần viết mới: trang cửa hàng (`09-phat-hanh-steam.md`), màn hình, khung mã |
| `edits55.py`, `old-waves.json` | Từng câu sửa của 5.5, và của hai đợt trước |
| `docs-preview/`, `docs.diff` | Kết quả chạy thử để đọc |
| `bao-cao-cuoi-nhap-cua-lead.md` | Nháp cũ của lead, giữ để tra, đã bỏ tên máy |

## Đã kiểm
- Chạy thử trên `docs/` thật lúc 17:33: 14 tệp, 236 chỗ (5.3: 60, 5.4: 77, 5.5: 99) và hai hướng dẫn, 0 lỗi.
- Trên bản chép: chạy thử, ghi, ghi lại, chạy thử. Lần ghi thứ hai đổi 0 tệp, kết quả trùng từng byte với bản đọc thử. Điền một số rồi ghi lại thì chỉ đổi đúng dòng có số đó.
- Các trường hợp khó, cũng trên bản chép: có người sửa tệp sau khi đã ghi (sửa đổi của họ còn nguyên, chỉ điền số), một câu bị sửa trước khi ghi (báo lỗi, chỗ khác vẫn ghi, sửa xong chạy lại thì ra đúng), tệp xuống dòng kiểu Windows, hướng dẫn bị sửa tay (không chép đè), tham số lạ.
- `check.py`: 0 chỗ sai. Phần 1 của hướng dẫn dài 653 từ tiếng Việt, 685 từ tiếng Anh, khoảng 3 phút ở 220 từ mỗi phút. Đây là phép đếm chữ, chưa ai đọc bấm giờ.
- Chữ trong mọi script vẽ biển hiệu, bao bì, tờ dán (cả `tex_paper.py` của phố dày hơn) đã đọc: tên và số điện thoại tự đặt, không thấy nhãn hiệu lớn. Riêng mì gói "Lúa Mới" trùng tên một loại rượu của Halico, nên đổi khi có dịp vẽ lại.
- Sổ giấy phép của 5.5: 106 tài sản đang dùng, 48 theo CC BY, đếm lại lúc 17:28.

## Theo tin nhắn của lead
- Cân bằng: ghế cân bằng đã ghi thẳng số cuối vào `04-game-design.md` và `07-ly-do-quay-lai.md`, nên tôi bỏ khoảng 10 câu sửa trùng của mình. Phần tôi thêm: "Báo trước lâu hơn" 102/160 so với 59/160.
- Bot không tự đổi thẻ, và luật "người thật đổi thẻ của bot" chưa làm: đã ghi ở `04-game-design.md` 3.1, khung mã mục 12 và báo cáo.
- Phố dày hơn, gồm cả đồ trong nhà thêm lúc 17:31: khung mã mục 12, cấu hình và ảnh trong trang Steam, báo cáo. Khảo sát nội dung đã thêm quán bia, két bia, đầu lọc thuốc lá.
- 96 câu nhanh, máy nghe đúng 81: trang Steam mục 7.4 và 9, báo cáo.
- Bốn lỗi của 5.3 đã sửa: báo cáo.
- Màn chọn nghề và sảnh làm lại lúc 17:18 và 17:30: đặc tả màn hình của chuyến đi (mục 8.1) và của phòng chơi (mục 7) viết theo mã mới.

## Số còn đợi
| Tên trong `so-do.txt` | Dùng ở | Lấy từ |
|---|---|---|
| kết luận QA | `09` (3 chỗ), báo cáo | ca kiểm exe 5.5 |
| test trong Unity | báo cáo | `.tmp/next55/turn-*.out`, bước `edit`, `play` |
| dung lượng exe | `09`, báo cáo | dòng "XONG exe bản 5.5" trong `build51.md` |
| bộ nhớ cao nhất, khung hình | `09`, báo cáo | đo exe lúc máy rảnh |
| phim và ảnh | `09` (3 chỗ), báo cáo | `55-film.md` |

Exe nặng hơn 2,5 GB thì nâng dòng "Storage" ở mục 2.5 lên 4 GB.

## Thấy sai hoặc thiếu trong game khi viết hướng dẫn
1. **Không có mục chỉnh cỡ chữ.** Đề bài có nhắc, trong mã không có, nên tôi không viết. Nếu thêm thì dùng câu ở cuối tệp này.
2. Xe cứu hộ đỗ cách vùng cứu hộ 14 m: người chơi dễ chạy ra xe rồi bị bỏ lại. Hướng dẫn có dặn, trong trận thì chỉ có dấu trên sân.
3. Màn Chơi cùng bạn báo về địa chỉ IP nhưng chưa nói đường truyền chưa mã hóa. Câu soạn sẵn ở `09` mục 4.
4. Dồn khó vào cuối: 82 % trận thua ở Đêm Thường nằm ở chặng cuối, mốc của bản thiết kế là 45 %.
5. Chặng 1 luôn qua Phố Quán, chặng 3 luôn qua Sân Chợ, chơi vài chuyến sẽ thấy quen.
6. Chưa có âm lượng nhạc riêng.
7. Bot làm theo câu nhanh nhưng không đáp lời, người chơi khó biết bot đã nghe.
8. Chơi tiếp chuyến đã lưu thì mất khoảnh khắc của các chặng trước.
9. Tiếng Anh ở 1280×720: chữ "Stranded" chạm biểu tượng ở màn kết quả (ghế `social` thấy, chưa ai sửa).
10. `companyName` còn là `DefaultCompany`. Chưa có dấu tuổi trên màn hình, cần khi phát hành ở Việt Nam.

## Đề nghị sửa `CLAUDE.md` (tôi không sửa)
- **Chuyển từ "Chưa chốt" sang "Đã chốt":** "Mạng: UDP tự viết trong `Scripts/Net` sau `ITransport`. Có App ID thì thêm đường Steam Networking Sockets." Dòng về Netcode for GameObjects bỏ đi.
- **Thêm vào "Đã chốt":** "Bản 5.5 (exe 0.5.5) là bản cuối về nội dung. Sau đó chỉ sửa lỗi và việc phát hành, xem `docs/team/first-playable/09-phat-hanh-steam.md` mục 7.4."
- **"Tên game"** vẫn chưa chốt, ghi thêm tên đề xuất: The Street Has Ears / Phố Có Tai.
- **Thêm vào "Quy tắc kiến trúc":** "Đổi thẻ, cặp cảnh hoặc số cân bằng thì tăng `RunContent.Version`; đổi gói mạng thì tăng `NetProtocol.Version`; đổi `ZombieMotion` thì nướng lại zombie."
- **Thêm vào "Vị trí tệp":** "Bản lưu của người chơi nằm cạnh exe. Chỉ khi thư mục đó không cho ghi thì game mới dùng `AppData\LocalLow`." Đây là ngoại lệ duy nhất của luật không ghi ổ C.
- **Thêm vào "Công cụ":** "Hướng dẫn chơi: `docs/HUONG-DAN-CHOI.md`, `docs/HOW-TO-PLAY.md`. Đổi chữ trong game thì sửa hai tệp này."

## Câu để sẵn nếu thêm chỉnh cỡ chữ
- Hướng dẫn, mục "Dễ nhìn, dễ nghe, dễ né": "**Cỡ chữ**: phóng to chữ trong trận và phụ đề." / "**Text size**: makes the HUD and subtitles larger."
- Trang Steam 2.2, 2.3, dòng trợ năng: "Larger text." / "Phóng to chữ." Khi đó tick được ô Adjustable Text Size ở 2.4.
