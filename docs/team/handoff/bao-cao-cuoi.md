# Báo cáo cuối: game zombie co-op, bản 5.5

Nháp ngày 27/12/2026. Chữ ĐỢI 5.5 trong ngoặc vuông là số chưa đo xong, danh sách ở cuối.

Bản 5.5 là bản cuối về nội dung. Bấm đúp `tools\play.cmd` là vào game. Lần đầu nên đọc phần 1 của `docs\HUONG-DAN-CHOI.md`, mất khoảng 3 phút.

**Kết luận kiểm thử:** `[ĐỢI 5.5: kết luận QA]`.

## Trong game có gì

- Bắn zombie góc nhìn thứ nhất, trong một khu phố Việt Nam ban đêm. Từ 1 đến 6 người, thiếu ai thì bot chơi thay. Chơi một mình không cần mạng.
- Một chuyến có bốn chặng, cuối cùng là hạ trùm rồi lên chuyến xe cuối. Sáu bot chơi thắng thì mất 24 đến 30 phút.
- Năm khu phố cộng bến xe, ghép theo tám cách. Năm kiểu đường: quen, đông, im ắng, mưa lớn, kẹt xe.
- Sáu nghề, 24 lá thẻ, sáu loại zombie đặc biệt, trùm Bầu Sô.
- Ba mức khó, Chuyến Hôm Nay, và Trận nhanh cho lúc ít thời gian.
- Zombie nghe tiếng súng, tiếng chân, và cả micro của bạn nếu bạn bật. Nói chuyện với đồng đội theo khoảng cách, hoặc bấm một trong tám câu nhanh.
- Tiếng Việt và tiếng Anh, đổi phím, tay cầm.

**Mới so với bản 5.3:** sáu nghề; Bãi Giữ Xe, đường Kẹt Xe và bốn cách ghép mới; hai zombie Câu Điện và Gánh; chín lá thẻ; câu nhanh; chú thích tiếng động; báo trước lâu hơn; xe cứu hộ chạy vào thật; zombie giật khi trúng đạn; phố và nhà cửa nhiều đồ hơn: dây điện, xe máy, hàng quán dọn vội, vũng nước, bếp và tivi trong nhà.

**Lỗi của 5.3 đã sửa:** ngày viết dính chữ ở Chuyến Hôm Nay, chữ chạm đường kẻ trong Cài đặt, tay zombie cháy trắng khi đứng sát đèn, một dòng tiếng Việt trong trang Ghi công tiếng Anh.

Chuyến đang lưu dở của bản cũ sẽ bị bỏ. Cài đặt, thẻ đã mở và điểm vẫn còn. Bản 5.3 được cất ở `Builds\Windows-53`.

## Chơi thế nào

1. Chọn **Chuyến đi**, chọn **Dạo Đêm**, chọn một nghề là lên đường.
2. Làm theo dòng mục tiêu ở mép trên màn hình: mở cổng, lấy thẻ ở tủ đồ, bật cầu dao, giữ chỗ, vào phòng an toàn, chọn đường đi tiếp.
3. Ở bến xe: gây ồn để dụ trùm vào vòng đèn, bật cầu dao, bắn vào loa. Hạ xong thì đứng vào vùng có dấu trên sân, đừng chạy ra chỗ xe đỗ.
4. Chơi với bạn: **Chơi cùng bạn › Tạo phòng**. Hai máy phải chung mạng, hoặc chung một mạng ảo (VPN).

## Đã kiểm gì

| Phần | Kết quả |
|---|---|
| Bản 5.5, test trong Unity | `[ĐỢI 5.5: test trong Unity]` |
| Bản 5.5, test ngoài Unity | 1.054 ca đạt, 1 ca hỏng. Ca hỏng là ca chỉ chạy được trong Unity |
| Exe 5.5 | `[ĐỢI 5.5: dung lượng exe]`; bộ nhớ cao nhất `[ĐỢI 5.5: bộ nhớ cao nhất]` |
| Độ khó, sáu bot chơi trọn chuyến | Dạo Đêm thắng 114/160 chuyến (71 %), Đêm Thường 124/320 (39 %), Thức Trắng 28/320 (9 %). Đo bằng bộ mô phỏng, chưa phải exe |
| Tốc độ với 150 zombie, GTX 1660 SUPER, 1080p, mức Cao | Bản 5.5: `[ĐỢI 5.5: khung hình]`. Bản 5: 121 đến 156 hình mỗi giây ở hai cảnh, cảnh cố thủ chưa đo được |
| Chơi mạng, sáu cửa sổ game trên một máy | 8,4 KB mỗi giây cho mỗi người |
| Nói chuyện, hai cửa sổ trên một máy, tiếng giả | Trễ khoảng 0,1 giây, mất 0 trên 1.841 gói |
| Có gửi gì ra ngoài không | Bản 5.3: mở 13 lần để chơi một mình, không mở cổng mạng nào. Bản 5.5 chưa đo |

## Còn gì chưa chắc

- **Chưa có người thật nào chơi.** Khó dễ, vui hay không, có đủ 20 phút không đều mới đoán từ bot.
- **Chưa thử với đồ thật:** hai máy tính qua mạng, micro, tay cầm, một máy chưa từng cài game.
- **Chưa ai nghe tiếng.** Máy nghe lại 96 câu nhanh thì 15 câu lệch vần, phần lớn là tiếng địa phương.
- **Trùm là chỗ khó nhất.** Ở Đêm Thường, 82 % số chuyến thua của bot nằm ở chặng cuối.
- **Có thể thấy lặp.** Chặng 1 luôn qua Phố Quán, chặng 3 luôn qua Sân Chợ.
- Chủ phòng thoát thì cả phòng dừng.
- **Chưa làm:** chỉnh cỡ chữ, âm lượng nhạc riêng, đổi thẻ giúp bot, đường Cúp Điện, ba khu phố còn lại trong bản thiết kế, đồ ngoại hình, năm động tác phải tải từ Mixamo (cần đăng nhập Adobe).

## Còn thiếu để bán trên Steam

Trang cửa hàng hai thứ tiếng, cấu hình, xếp loại tuổi, khai báo AI và danh sách kiểm 26 mục đã soạn trong `docs\team\first-playable\09-phat-hanh-steam.md`.

**Chỉ bạn làm được:**

1. **Tên game và tài khoản Steamworks.** Tôi đề xuất The Street Has Ears, tiếng Việt là Phố Có Tai. Phí 100 USD mỗi game, trả xong phải chờ ít nhất 21 ngày.
2. **Giấy phép năm gói âm thanh** TPA-101, 103, 104, 106, 114: mở từng trang, xem còn ghi CC0 không, chụp lại.
3. **Khuôn mặt của sáu nhân vật** (TPA-086 đến 089). Giấy phép cho dùng mô hình nhưng không nói gì về quyền hình ảnh của người mẫu. Bạn chấp nhận, hay để tôi thay đầu?
4. **Giấy phép phát hành ở Việt Nam.** Cần luật sư, hoặc quyết định chưa bán ở đây. Muốn bán ở đây thì game còn thiếu dấu tuổi trên màn hình.
5. **Người chơi thử:** ít nhất sáu người chưa biết game.
6. **Hai máy tính thật**, micro thật, tay cầm Xbox và PlayStation thật.
7. **Một người bản ngữ** đọc lại tiếng Anh trong game và trên trang cửa hàng.

**Tôi làm khi có tên và App ID:** mời bạn qua Steam và mã hóa đường truyền, đổi tên công ty và chỗ lưu, bản dựng sạch để nộp, ảnh bìa, logo. Phim và ảnh chụp của 5.5: `[ĐỢI 5.5: phim và ảnh]`.

## Những việc bạn cần biết

- **Máy tự tắt khi chạy nặng.** Hai lần trong lúc làm: 26/12 lúc 13:56 và 27/12 lúc 08:48. Lần sau làm hỏng 14 tệp của Unity, đã khôi phục. Nhật ký Windows cho thấy trước đó cũng đã có vào 31/7, 25/8, 5/12 và 6/12. Nên kiểm tra nguồn điện và nhiệt độ.
- **Tôi đã lỡ đụng tệp ngoài dự án trên ổ C.** Tệp `%TEMP%\d.txt` của bạn bị ghi đè thành rỗng lúc khoảng 13:00 ngày 27/12, không có bản sao để trả lại. Ngoài ra, 912 tệp tạm của Unity (280 MB) mà lượt nướng sáng đầu tiên ghi nhầm ra ổ C đã được xóa. Trong dự án thì ảnh và nhật ký kiểm thử của bản 3 trở về trước (5 GB) đã xóa để lấy chỗ.
- **Dự án chưa có bản sao nào.** Kho git chưa có commit. Bạn cho phép thì tôi commit; nên chép thêm một bản ra ổ khác.
- **Ổ D có thể dọn thêm:** các thư mục nháp trong `.tmp\ws`. Bốn bản dựng cũ của chính tôi (`Windows-4`, `Windows-5`, `WindowsDev`, `WindowsBaseline`, 2,7 GB) đã xóa.

## Số còn đợi

| Tên | Lấy từ đâu |
|---|---|
| kết luận QA | Ca kiểm exe 5.5 |
| test trong Unity | `.tmp\next55\turn-*.out`, bước edit và play |
| dung lượng exe | Dòng "XONG exe bản 5.5" trong `.tmp\handoff\build51.md` |
| bộ nhớ cao nhất, khung hình | Đo exe 5.5 lúc máy rảnh |
| phim và ảnh | `.tmp\handoff\55-film.md` |
