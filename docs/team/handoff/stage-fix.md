# STAGE-FIX (ghế d2, 27/12)
Mã: `.tmp/ws/stage-fix`; gốc để gộp: `.tmp/ws/stage-fix-base`. Biên dịch sạch cả 7 assembly. **Chưa chạy trong Unity.**

## Đổi gì
| Lỗi | Nguyên nhân | Sửa |
|---|---|---|
| Biển và mái che đè nhau | Lượt ngẫu nhiên chỉ xét biển ngang cùng tường | `StageTidy` chạy sau `EnvLevelArt.Dress`: dời biển dọc tối đa 7 m dọc tường, hết chỗ thì gỡ. Quanh biển phòng an toàn 3 m: gỡ biển, mái; ban công tầng dưới đổi thành cửa sổ |
| Xe đổ nổi | Nghiêng cứng 80 độ, nâng 0,3 m: điểm thấp nhất cách đất 9,7 cm | Tìm thế nằm có trọng tâm thấp nhất từ đỉnh lưới thật, đặt điểm thấp nhất chạm đất, đẩy khỏi tường theo bề rộng thật |
| Mảng đen ở `P01_P05/second.png` | Bóng trăng của ban công (tính ra mép bóng khớp ảnh); không đèn nào tới. Không phải UV2 hay lightmap | Thêm bóng đèn hiên ở góc tường V0 (`P05PhoQuan.cs`) |
| Phòng gạch P02 tối | Gian sau 12 m chỉ có một ống đèn ở tường đông; ở cửa giữa phòng cách đèn khoảng 9 m | Thêm ống đèn yếu (3) ở tường tây, chỉ trong chặng (`StageLayout.cs`) |

Mới: `Editor/Art/Pieces/{SignSight,StageTidy}.cs`, `Tests/EditMode/Level/SignSightTests.cs` (chưa có `.meta`, Unity tự tạo).
Sửa: `Editor/StageBuilder.cs` (1 dòng gọi), `Editor/Art/EnvBake.cs` (hai tệp mới vào mã băm của 5 chặng), `Editor/Art/Pieces/{StageLayout,P05PhoQuan}.cs`, `Editor/LevelRogueBuilder.cs` (hình vật đổ hạ xuống chạm đất, hộp va chạm giữ nguyên; có tác dụng cả ở `Level_M1`), `Editor/Art/StageShots.cs` (thêm ảnh `close-*`), `Tests/EditMode/Level/StageTests.cs` (2 ca mới).

Không đổi: hộp va chạm, NavMesh, điểm sinh, vật phẩm, đường đi, seed, thứ tự ngẫu nhiên.
Đổi kèm: âm thanh. Gỡ mái che thì chỗ đó hết tiếng mưa trên mái; thêm một ống đèn thì thêm một tiếng rè.

## Phải nướng lại
5 cảnh `Stage_*` (lần trước 1.981 giây cộng lại, chưa tính chụp ảnh). `Level_M1` và `PerfHorde` không đổi đầu vào nên giữ ánh sáng cũ.

## Chạy và chụp
Trong dự án đã gộp, qua hàng đợi Unity:
```
GZ_CHECK_ALL=1  unity-batch.cmd stage-a -quit -executeMethod GameZombie.Editor.StageShots.Prepare
GZ_SHOTS=<thư mục>  GZ_STAGE=Stage_P01_P02,Stage_P02_P01,Stage_P04_P02,Stage_P01_P05,Stage_P03
                unity-batch.cmd stage-b -executeMethod GameZombie.Editor.StageShots.BakeAndCapture -quit
EditMode: -testFilter Tests\.[SL][tei][avg]
```
Nhìn trước: `close-fallen`, `close-safe-sign`, `close-signs`, `close-balcony`, `close-kitchen`, `second`, `joint-1`.

## Đã kiểm ngoài Unity
Chạy chính `SignSight.cs` trên vị trí thật đọc từ 5 tệp cảnh: 41 xung đột còn 0. Dời 16, gỡ 20 trên 312 biển và mái. 6 ca `SignSightTests` đạt.
Công cụ: `bash .tmp/env-work/tidy/run.sh`.

## Chưa kiểm được
- `StageTidy.cs` (phần đụng cảnh) và 2 ca mới của `StageTests`: cần Unity.
- Hai đèn mới sáng vừa hay chưa: chỉ biết sau khi nướng.
- Xe ở mối nối lùi khoảng 16 cm ra đường, nên hình chìa khỏi hộp va chạm khoảng 20 cm phía lòng đường. Hộp giữ nguyên theo ràng buộc.
- `Level_M1` có 5 chỗ biển bị che cùng loại (2 mái, 1 biển phải đổi). Không sửa vì phải nướng lại cảnh đó.
