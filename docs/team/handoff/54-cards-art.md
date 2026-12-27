# Hình 9 thẻ còn thiếu (bản 5.4)

## Tệp giao, ở `.tmp/art/cards/`
- `T_Card_{C09,C10,C11,C16,D3,D4,D6,D7,D8}.png`: 1024×768, một kênh 8 bit (mode L), trắng = có mực. Kèm `.png.meta` cho từng tệp: thiết lập chép từ `T_Card_C01.png.meta`, guid theo đúng công thức của các thẻ cũ (md5 `GameZombie/rogue//UI/Cards/T_Card_X.png`).
- Chưa chép gì vào `Assets/` hay `.tmp/ws/*`.
- Tấm xem: `sheet_cards_24.png` (cả 24 hình, dưới cùng là cỡ 72×72: hàng trên cắt vuông 768 như HUD, hàng dưới cắt 640), `sheet_cards_new9.png` (9 thẻ mới trên đúng giấy từng độ hiếm, kèm hình thu).

| Thẻ | Hình |
|---|---|
| C09 Đỡ Hộ | Người gập lưng che trọn người đang ngồi co (để trắng); bàn tay zombie cào ba vệt trên lưng |
| C10 Máu Nóng | Bếp than tổ ong bùng lửa, giữa ngọn lửa hở một trái tim |
| C11 Chưa Xong Đâu | Bác bảo vệ ngồi bệt, ngả lưng, súng trường vẫn nổ, vỏ đạn văng |
| C16 Đèn Soi | Chùm đèn pin khoét trong nền đêm, zombie đội mũ bảo hiểm khựng lại, hai lòng bàn tay chắn sáng |
| Đ3 Mở Vội | Cửa cuốn kéo lên lệch, phía sau đã có sẵn một hàng chân zombie |
| Đ4 Kẻng Báo | Vỏ bom treo làm kẻng, nắm tay cầm búa gõ |
| Đ6 Loa Mồi | Thùng loa kéo treo trên lưỡi câu, hai tay zombie với lên |
| Đ7 Mối Quen | Tay thò ra từ cửa chớp, đưa túi có đồ hộp, viên đạn, cuộn băng |
| Đ8 Xả Kho | Vòi nước chảy ra đạn |

## Nối vào game
Không còn việc gì về tên: `GameZombie.uss` ở cả hai cây `cards-a` và `cards-b` đã có đủ 9 dòng `.gz-picture-*` trỏ tới đúng các tên tệp này. Lead chỉ cần chép 9 PNG và 9 `.meta` vào `Assets/GameZombie/UI/Cards/`.

## Script
- `tools/art/cards_render.py`: cảnh C09, C11, C16, D3, và `Fist` (nắm tay dùng cho Đ4, Đ7).
- `tools/art/cards.py`: phần in của 9 hình; `sheet` hoặc `all` dựng lại tấm 24.
- Dựng lại: `bash .tmp/turn-blender.sh cards cmd //c "tools\blender.cmd -t 6 -b --factory-startup --python-exit-code 1 --python tools\art\cards_render.py -- C09 C11 C16 D3 Fist"` rồi `python -X utf8 -I tools/art/cards.py C09 C10 C11 C16 D3 D4 D6 D7 D8 all`.
- C10 và Đ8 không cần Blender. Đ6 dùng lớp `C07hand` có sẵn.

## Đã kiểm (27/12, 13:24)
- 9 tệp: 1024×768, mode L; điểm ảnh xám 0,6–1,5 % mỗi hình, chỉ là khử răng cưa ở mép (10 hình đợt đầu: 0,6–1,8 %).
- 15 hình cũ in lại bằng script mới: 15/15 trùng MD5 với tệp trong `Assets/`.
- So từng cặp trong 24 hình ở 72×72: cặp giống nhau nhất chỉ có hệ số tương quan 0,38 (C03 với C13, đều là hình cũ); cặp có hình mới cao nhất 0,37 (C10 với C14). Đã xem bằng mắt trên tấm 24 và trên giấy Thường, Hiếm (hai mực lệch), Độc (âm bản).
- 9 hình mới không có dấu chữ thập, thương hiệu hay chữ; người chỉ là bóng dáng, không có mặt chi tiết. Bản nháp Đ7 của ghế trước có hộp in dấu cộng, đã đổi thành cuộn băng.
- **Chưa** xem trong Unity.
- **Chưa** render lại bằng Blender sau khi dọn `cards_render.py` (bỏ các nhánh thử dáng, giữ nguyên số). Đã chạy thử 5 cảnh ngoài Blender với khung xương giả lập: không lỗi, số máy quay khớp. Lượt render đối chiếu đã rút khỏi hàng đợi để nhường ghế mô hình; muốn chắc thì chạy lệnh ở mục Script rồi so MD5 dưới đây.

MD5 của 9 tệp giao:
```
a2c69ff7dac414339033e840fbcf1f49  T_Card_C09.png
e5cc97be185d33885742e8e4a6a97c1f  T_Card_C10.png
a30f86eafc08c4e2ee9c4a1074aac307  T_Card_C11.png
d54e8dfb6771f6e3bd2d9f96d97921f6  T_Card_C16.png
299fe2dae41b460ee48f546c340b2a8d  T_Card_D3.png
f5eac064ee04416510ef07098c04892f  T_Card_D4.png
d8a534586759bd2b2d5367246d5f8493  T_Card_D6.png
4c7cfc5147b714c547169e1c25aa03eb  T_Card_D7.png
e64e88d6e97c38e72f0a5806872eb25b  T_Card_D8.png
```

## Cần biết
- Hình tràn mép tệp: C09 (tay zombie, góc trên phải), Đ4 (cẳng tay, mép phải), Đ6 (dây câu ở trên, hai tay ở dưới). Cắt đúng khung như C01, C07, đừng thêm viền.
- Zombie trong dự án chỉ có 23 xương, không có xương ngón tay: `claw()` và `hand()` của `cards_rig.py` không dùng được cho zombie. C16 xoay cả bàn tay.
- Đ6 vẽ thùng loa kéo có tay cầm như của Kẹo Kéo, không vẽ loa tay, để khớp vật trong game và khỏi lẫn với biểu tượng nhóm "Ồn".

## Dự thảo sổ giấy phép (lead ghi khi chép vào Assets)
Bảng "Tự làm", cột cuối "Không có ảnh do AI sinh; script do Claude viết", ngày 2026-12-27:

| Đường dẫn | Script |
|---|---|
| Assets/GameZombie/UI/Cards/T_Card_{C10,D8}.png | tools/art/cards.py |
| Assets/GameZombie/UI/Cards/T_Card_{C09,C11,C16,D3,D4,D6,D7}.png | tools/art/cards_render.py, cards.py (bóng dáng từ các mô hình dưới đây) |

Thêm đường dẫn của hình vào cột tệp của các dòng đã có, giữ nguyên câu ghi công:

| Nguồn | Hình |
|---|---|
| TPA-082 Male_Adult_01, MIT | C16, D3 |
| TPA-083 Male_Adult_05, MIT | D3 |
| TPA-084 Female_Adult_01, MIT | D3 |
| TPA-085 Female_Adult_05, MIT | D3 |
| TPA-087 Medical_Female_01, MIT | C09 |
| TPA-088 Construction_Male_01, MIT | C09 |
| TPA-089 Security_Male_01, MIT | C11 |
| TPA-127 FP arms, CC BY 4.0 | C09, D4, D6, D7 |
| TPA-128 AKM, CC BY 4.0 | C11 |

Mũ bảo hiểm ở C16 là của `tools/blender/zombie_headwear.py`. Thùng loa, móc câu, kẻng, búa, vòi nước, bếp than, túi, cửa đều vẽ bằng mã.
