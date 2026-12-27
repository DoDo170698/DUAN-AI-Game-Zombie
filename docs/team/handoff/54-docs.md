# 5.4: tài liệu (ghế phát hành)

Xong 14:28 ngày 27/12/2026. `docs/` chưa đổi. Chưa chạy `go` lần nào trên bản thật.

## 1. Lead chạy, đúng thứ tự
1. Khi 5.3 được nghiệm thu: `python -X utf8 -I .tmp/next53/docs.py go`
2. Khi 5.4 được nghiệm thu: `python -X utf8 -I .tmp/next54/docs/docs.py go`

- Bỏ `go` là chạy thử: ghi bản xem trước vào `.tmp/next54/docs/docs-preview` và `docs.diff`, không đụng `docs/`.
- Chạy bước 2 trước bước 1 thì script dừng, mã thoát 2, không ghi gì. Câu nào không tìm thấy thì báo tên và thoát mã 1, các câu khác vẫn làm.
- Lỡ chạy lại bước 1 sau bước 2: tệp không đổi, nhưng nó báo 15 chỗ không làm được và thoát mã 1. Bỏ qua được.
- Bản cũ của từng tệp nằm ở `.tmp/next54/docs/docs-before`.

## 2. Tệp
Ở `.tmp/next54/docs/`: `docs.py`, `HUONG-DAN-CHOI.md`, `HOW-TO-PLAY.md`, `steam/2.1-new.md` (giữ như 5.3), `steam/2.2-new.md`, `steam/2.3-new.md` (đã bật mọi đoạn `[5.4]`).

`go` sửa 78 chỗ trong 9 tệp và thay 2 hướng dẫn:

| Tệp trong `docs/` | Thêm gì |
|---|---|
| `team/first-playable/03-architecture.md` | Năm tham số `-gz-special`, `-gz-camera`, `-gz-camera-log`, `-gz-no-hud`, `-gz-no-music` |
| `team/first-playable/04-ui-spec.md` | Chữ trên nút của tay cầm PlayStation |
| `team/first-playable/09-phat-hanh-steam.md` | Trang Steam, khảo sát nội dung, khai báo AI, ảnh, trailer theo 5.4 |
| `team/roguelite-run/03-architecture.md` | Sự kiện cũ có thêm tham số, pha của hai con mới, độ rộng gói |
| `team/roguelite-run/03-architecture-lat-2-4.md` | Enum mới, 7 sự kiện mới, 9 thẻ, `NetProtocol` 11, tên tệp hình, tiếng, thoại |
| `team/roguelite-run/04-game-design.md`, `04-ui-spec.md` | Chỗ thiết kế khác với mã, chữ trên thẻ, lời nhắc, lưới bộ thẻ 24 lá |
| `team/roguelite-run/07-ly-do-quay-lai.md` | 9 thử thách, 8 số mới trong hồ sơ, `RunContent` 2 |
| `team/coop-network/03-architecture.md` | Mã người trong gói `Room` |
| `HUONG-DAN-CHOI.md`, `HOW-TO-PLAY.md` | Hai zombie mới, 24 thẻ, ba thẻ cần giải thích, nút PlayStation |

## 3. Đã kiểm
- Chạy thử 14:26: mã thoát 0, 78 chỗ, không thiếu câu nào.
- Chạy cả hai lệnh `go` trong một bản sao rồi xóa bản sao: 11 tệp giống hệt bản xem trước. Chạy `go` lần hai không đổi gì.
- Enum, số sự kiện, độ rộng gói, chữ trên thẻ, số của thẻ: đối chiếu với mã trong `.tmp/ws/next`, gồm cả lần gộp 14:12. Seed của Chuyến Hôm Nay `20261228|2` tự tính lại bằng Python.
- Tên in đậm trong hai hướng dẫn: đối chiếu với `UiText*.cs`, đủ cả hai thứ tiếng.
- Trang Steam: hai mô tả ngắn 295 và 274 ký tự, không còn dấu `[5.4]`, không có từ bị cấm.
- Chưa mở Unity, chưa nhìn hình thật. Mọi thứ ở trên là đọc mã và chạy script.

## 4. Lead cần biết
1. **Mã người 16 bit** (gói `Room`, dòng 11 trong bảng gói mạng) mới có ở `.tmp/ws/fix53`, `next` chưa có. Không gộp thì bỏ hai câu đó.
2. **Số 400 câu thoại** chỉ đúng khi 60 clip mới được đóng gói. Khi đó `TPA-187` trong cả hai bản `THIRD_PARTY_ASSETS.md` vẫn ghi 340, phải sửa thành 400. Không đóng gói thì đổi 400 về 340 trong `docs.py`.
3. `SpecialKind` và `SpecialPhase` nay dùng hết 3 bit trong gói. Con đặc biệt kế tiếp phải nới gói.
4. **Xe cứu hộ** lúc viết chưa có hình, nên mục 2.6 dặn chụp chiếc xe đỗ sẵn ở bến. Nếu cây `.tmp/ws/bus` đưa xe thật vào thì sửa gạch đầu dòng "Ảnh 8".
5. Chữ thẻ Đ4 trong game ghi "nghe xuyên tường", nhưng game chưa che tiếng theo tường. Tài liệu chép đúng chữ trong mã và ghi chú bên cạnh.
6. **Lỗi cũ của tôi:** mục 3.1 của trang Steam ghi không có lời thoại nào nhắc rượu. Có một câu, `VO_S6_Thanks_01`: "Em nợ chầu nhậu!", phụ đề Anh "Beers are on me!". `docs.py` của 5.4 đã sửa; bản 5.3 còn sai, đừng điền khảo sát theo bản đó.
7. `.tmp/trailer/plan.md` không còn trên đĩa. Trang Steam nay ghi thẳng lệnh quay thay vì dẫn tới tệp đó.
8. Chưa ai thử tay cầm PlayStation thật. Tôi thêm việc B8 trong danh sách việc trước khi nộp.

## 5. Chỗ chờ số, dấu `[ĐỢI 5.4]`

| Tệp | Chờ gì |
|---|---|
| `09-phat-hanh-steam.md`, đầu trang | Kết luận QA của 5.4 |
| cùng tệp, 2.5 dòng Memory | Bộ nhớ cao nhất của tiến trình |
| cùng tệp, 2.5 dòng Storage | Dung lượng bản dựng |
| cùng tệp, 2.5 đoạn khung hình | fps trung bình và 1 % thấp |
| cùng tệp, 2.6 | Bốn phim `p1` đến `p4` để cắt ảnh |
| cùng tệp, mục 6 | Phim nguyên liệu của `shots54.sh` |
| `03-architecture-lat-2-4.md`, mục 6 dòng 11 | Gói đầy nhất sau khi gộp. Số 1.192 byte đo trên cây thẻ trước khi gộp, tôi không ghi |
| `07-ly-do-quay-lai.md`, mục 1 | Tỉ lệ thắng ở ba mức |
| `07-ly-do-quay-lai.md`, mục 3 | Cần bao nhiêu lượt để mở chín lá mới |

Có số thì tìm `[ĐỢI 5.4]` trong `docs/` sau bước 2 và thay thẳng ở đó.
