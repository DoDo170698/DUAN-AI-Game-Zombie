# Thư viện đồ vật bản 0.7: đã có gì, còn thiếu gì

Ngày 2026-12-29. Danh sách từng món nằm ở `ASSET_MANIFEST.csv` (mở bằng Excel), giấy phép và lời ghi công nằm ở `LICENSES.md`. Cả hai ở thư mục gốc của dự án.

![48 món tiêu biểu trong 251 mẫu mới](../../images/asset-library.jpg)

## Tóm tắt

| | Số lượng |
|---|---|
| Asset của người khác đang có trong game | 294 |
| Trong đó phải ghi công | 103, màn Ghi công trong game tự lấy từ sổ |
| Asset thêm ở bản 0.7 | 179 |
| Đồ vật 3D mới | 168 món gốc, làm thành 251 mẫu đặt được vào cảnh |
| Tiền đã trả | 0 đồng |
| Món trong game không được phép bán kèm game | 0 |

## Cần gì, lấy được gì

| Nhóm | Đã có | Nguồn |
|---|---|---|
| Quán karaoke | Loa sân khấu, loa trầm, loa kiểm âm, micro, bàn trộn âm, quả cầu gương, bể cá, ba bộ sofa, bàn thấp, ghế quầy, màn chiếu, bình chữa cháy | Sketchfab, Poly Haven |
| Tường, sàn, da, thảm của quán karaoke | 8 vật liệu | ambientCG |
| Cảnh nền màn hình karaoke | Vịnh Hạ Long, đầm sen, ruộng bậc thang | AI tạo: Z-Image-Turbo |
| Cây xanh | Chuối, tre, cọ, hai cây lớn, dây leo, dương xỉ, cỏ, bụi, hơn 20 chậu cây | Poly Haven, Sketchfab |
| Đường phố | Xe số, xe ga, xe đạp, xe khách bỏ hoang, xe đẩy đồ ăn, cột điện, biến áp, tủ điện, máy phát, rào bê tông, thùng rác, phuy, can, bình gas, loa phường | Poly Haven, Sketchfab |
| Nhà ở | Tủ, giường, bộ bàn ghế gỗ kiểu Á, tivi, quạt, tủ lạnh, máy giặt, máy khâu đạp chân, nồi cơm điện, phích nước, chậu nhựa, chổi, dép, lư hương, đèn lồng, tranh, giấy khen | Poly Haven, Sketchfab |
| Chợ, bếp, đồ ăn | 16 loại trái cây và củ, thúng, giỏ mây, rổ nhựa, két nhựa, thớt, dao, chai rượu nhãn Việt | Poly Haven, Sketchfab |
| Đồ mang của 6 nhân vật | Ba lô, túi cứu thương, túi đeo, bình tông, bộ đàm, đèn đội đầu, mỏ lết, xà beng, bình ủ | Sketchfab, Poly Haven |
| Mặt tường, mặt đường | 10 bản quét đúng cỡ thật, thay cho bản cũ bị kéo giãn | Poly Haven |

Mọi tên hãng, chữ nước ngoài và biển số thật trên các món này đã xóa hoặc thay bằng chữ Việt tự đặt.

## Còn thiếu hoặc chưa đạt

| Món | Tình trạng | Vì sao |
|---|---|---|
| Xe nước mía, tủ thuốc lá vỉa hè, loa kéo tay, sập gỗ, xe đẩy trái cây | Chưa có | Không tìm được bản tả thực vừa miễn phí vừa cho dùng trong game có bán tiền |
| Bàn thờ ông Địa – Thần Tài, xe ba gác, bếp than tổ ong | Vẫn là bản tự dựng của các bản trước | Như trên |
| Quả bơ | Bỏ | Giảm lưới xong nhìn như quả trứng xám; đã có trái cây khác đẹp hơn |
| 35 món khác đã xem | Bỏ | Xem bảng dưới |

Không còn món nào đã chọn mà chưa làm.

### 35 món đã xem và bỏ

| Vì sao bỏ | Món |
|---|---|
| Kiểu Âu Mỹ, không gặp ở nhà phố Việt Nam (14) | Đèn ống nước, thang ghép, xô gỗ đai sắt, bếp điện liền lò, lò vi sóng ốp gỗ, ấm điện đồng, sofa, kệ và ghế băng gỗ sơn, bàn và ghế học sinh, bát gỗ, bộ trà, máy tính tiền cổ |
| Chữ tiếng Anh hoặc tên hãng không xóa được (9) | Bao phân bón, lon gỉ, bình sơn xịt, rương quân đội, đồ hộp, một thùng gỗ, một két nhựa, nắp cống, chuông báo cháy |
| Trùng món đã có (3) | Một bồn cây, một bình gốm, chanh vàng |
| Bộ rời phải ghép tay, chưa cảnh nào cần (3) | Dây điện, ống nước, máng nước |
| Quá nặng hoặc quá nhỏ (2) | Cây phượng tím cao 20 m, khay ươm |
| Sai cỡ hoặc dễ hiểu lầm (2) | Ghế đẩu cao 18 cm; thùng đỏ có hình nổ, người chơi sẽ tưởng bắn vào thì nổ |
| Không chắc người đăng có quyền (2) | Giá rau do Tripo tạo, xe tải nhỏ dáng Wuling |

## Nguồn đã xét và loại

| Nguồn | Vì sao không dùng |
|---|---|
| TRELLIS.2 (AI tạo model 3D) | Bước xuất model cần nvdiffrast, giấy phép của NVIDIA không cho dùng thương mại; không có tài khoản thì mỗi ngày chỉ chạy được 2 phút |
| Tripo, gói miễn phí (AI tạo model 3D) | Cấm dùng thương mại. Một giá rau trên Sketchfab cũng bị bỏ vì do Tripo tạo ra |
| Fab, Unity Asset Store, Mixamo | Cấm phát lại tệp gốc, mà kho mã nguồn đang công khai |
| Model của Kenney, Quaternius, Poly Pizza | Hình khối đơn giản (low-poly), không hợp đồ họa tả thực |

## Bạn cần biết

| Việc | Lý do |
|---|---|
| Khi đăng Steam, khai hai thứ do AI tạo: giọng nói và ba cảnh nền karaoke | Steam yêu cầu khai nội dung AI có sẵn trong game |
| Không xóa màn Ghi công và thư mục `Licenses` đi kèm game | 103 asset phải ghi công |
| Xe số, xe ga, bàn trộn âm giữ dáng của sản phẩm có thật | Đã xóa tên hãng và đặt tên trung tính; rủi ro thấp nhưng nên biết |

## Tự kiểm lại

```
python -X utf8 -I tools/asset-library.py --check
```

Lệnh này báo món thiếu giấy phép, tệp không có trong sổ, món trùng, và danh sách đã cũ. Bỏ `--check` để viết lại hai tệp danh sách.
