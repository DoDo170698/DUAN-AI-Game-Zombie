# 5.4 dáng zombie (ghế đồ họa)

Cây `.tmp/ws/poses`. Gốc `poses-base` không còn trên đĩa lúc 12:55; bản chưa sửa của `Scripts` và `Tests` nằm ở `.tmp/poses/base` (giống `.tmp/ws/next` lúc 12:46), dùng để gộp ba chiều.

## Lead chạy khi Unity trống
1. `Unity.exe -batchmode -quit -projectPath . -executeMethod GameZombie.Editor.ZombiePoseShots.Capture -logFile Logs\poses.log` (cần card màn hình, không `-nographics`).
   Hàm tự nướng lại hoạt ảnh (không đụng ánh sáng, cảnh), rồi ghi vào `.tmp/shots/poses/` (đổi bằng `GZ_SHOTS`, chặng bằng `GZ_STAGE`): `sheet-stand|walk|hurry|crowd|circle|strike|strike-old|old.png` và `crowd-start-150|185.png`, `crowd-lamp-150|185.png` (20 con, ánh sáng thật của `Stage_P01_P02`, dáng do chính `ZombieAnimator` chọn).
2. Test: `ZombiePoseTests`, `SpecialZombieViewTests`, `ZombieHeadwearTests`.
Các tệp `ZA_*.asset` và `Animations_Baked.txt` đổi sau bước 1, phải đưa vào git cùng mã. Enum `ZombieMotion` có thêm giá trị ở giữa nên bản nướng cũ không dùng được với mã mới.

## Đã làm
- Năm "tính khí" theo seed, đúng bảng `Runs` cũ (3/3/5/4/5 phần 20): giơ tay 15 %, buông thõng, gập người, với một tay, giật. Một con giữ một tính khí khi đứng, đi, `Hurry` và chạy: 5 dáng đứng, 5 dáng đi, 5 dáng `Hurry`.
- Đứng chen dưới 3 m: 7 dáng (`CrowdReach/Claw/Push` trái phải, `CrowdGrab` 10 %), người xoay về con mồi, vai chồm, chân cắm tại chỗ. Sau mỗi đòn vồ đổi dáng. Vào dáng đứng thì nhìn hàng xóm trong 1,6 m: trùng dáng thì lấy dáng khác, hết dáng thì lệch pha; nhịp riêng 0,85-1,15.
- Đi vòng chờ lượt: đo bằng mô phỏng thật, 30 con quanh người đứng yên thì 79 % thời gian con ở gần đang chạy vòng (`WaitTurn`, khoảng 2 m/s) và trước đây quay lưng hoặc nhìn nghiêng. Thêm 6 clip `Prowl*`: chân chạy theo hướng đi, ngực và mặt xoay về con mồi. Dưới 0,55 m/s thì bước ngang (`Circle*`).
- `AttackRight` lật lúc nướng, chia đôi theo seed, thời điểm chạm bằng bản gốc (0,53 s trong clip, vẫn ép theo `attackWindupSeconds`).
- Đặc biệt, tượng, trùm, lính gác, xác: vẫn dùng clip cũ, không đổi. Mô phỏng không đụng. Không thêm từ khóa shader, không thêm lệnh vẽ (chỉ thêm khung trong bảng xương).

## Số đo (nướng ngoài Unity bằng đúng mã của dự án; bản nướng cũ kiểu này khớp tệp Unity đã ghi, lệch khớp trung bình tối đa 1,8 mm)
- Bảng xương: trước 2556 khung, 2,69 MB; sau 8496 khung, 8,95 MB (4 thân). Tăng 6,3 MB bộ nhớ card và đĩa.
- Chân khi đứng và chen: xê dịch tối đa 8 mm (`Idle` cũ 4 mm). Chân khi đi và `Hurry`: giữ chân của clip gốc, độ trượt đo thô tương đương (đi 0,06-0,16 so với 0,06-0,15 m/s; `Hurry` 0,68-1,03 so với 0,88 m/s).
- Tay trong thân: 0-3 % số đỉnh bàn tay và cẳng tay (tay áo chạm áo khoác), sâu nhất dưới 8 cm từ đỉnh gần nhất.
- Đổi clip: trung bình 2,2 s một lần mỗi con, trước 0,63 s.

## Xem ảnh vẽ ngoài Unity (ánh sáng tạm, mỗi thân một bộ đồ)
`.tmp/poses/swarm-old.jpg` và `swarm-new.jpg` (cùng trận mô phỏng, trước và sau), `eye.jpg` (20 con như hàm chụp), `stand.jpg`, `walk.jpg`, `crowd.jpg`, `prowl.jpg`.

## Tệp
- Mới (có `.meta`): `Scripts/Editor/Art/ZombieStyles.cs`, `Scripts/Editor/Art/ZombiePoseShots.cs`, `Tests/EditMode/ZombiePoseTests.cs`.
- Sửa: `Scripts/Editor/Art/ZombieAnimBaker.cs`, `Scripts/Editor/Art/ZombieArtBuilder.cs` (1 dòng: `ZombieStyles` vào danh sách nguồn nướng), `Scripts/Client/Views/Zombies/ZombieAnimator.cs`, `Scripts/Client/Views/Zombies/ZombieAnimationAsset.cs` (enum).

## Lệnh đã chạy
- `bash .tmp/replay-g/csc.sh poses`: 7/7 cụm, 0 lỗi, 2 cảnh báo cũ (`EnvBakeSettings`, `EnvLevelLamps`).
- `NoBoard=1 R=.../.tmp/ws/poses/Assets/GameZombie bash .tmp/replay-g/run.sh`: 827 đạt, 1 hỏng. Test hỏng là `GateAndRescueTests.RunnerStepsMatchRaisesEventsAndDetachesBrains`, vì bộ chạy ngoài Unity không tạo được `GameObject`; không liên quan tới dáng.
- `bash .tmp/poses/Tests/tests.sh`: `ZombiePoseTests` 7/7 đạt ngoài Unity với bản nướng ngoài Unity.

## Chưa kiểm
Chưa mở Unity: chưa có ảnh ánh sáng thật, chưa chạy `ZombiePoseShots`, chưa đo fps, chưa chạy test trong Unity.

## Cần quyết (đã xong ở đợt 2: mũ bảo hiểm dùng dáng mới, loa kẹo kéo giữ cũ)
Đầu mũ bảo hiểm và loa kẹo kéo vẫn đứng, đi bằng clip cũ tay dang rộng, đúng yêu cầu "đặc biệt giữ nguyên". Nên cho riêng con mũ bảo hiểm dùng dáng mới sau khi xem ảnh: đổi điều kiện `Kind == None` trong `ZombieAnimator`.

---

# ĐỢT 2 (bắt đầu 13:39): mũ bảo hiểm, ảnh nền, kiểu chết

**Gộp.** Gốc của đợt này là `.tmp/poses/base2` (bằng `next` lúc 13:39). Từ 14:03 tới 14:12 `next` đã đổi ba tệp trùng với tôi (`ZombieAnimator.cs`, `ZombieAnimationAsset.cs`, `ZombieAnimBaker.cs`, phần Câu Điện và Gánh). Gộp ba chiều chỉ đụng 2 chỗ, đều ở chỉ số xương đầu trong `ZombieAnimator.cs`. Bản đã gỡ sẵn trên `next` 14:12 nằm ở `.tmp/poses/merged/` (đủ các tệp dưới đây, đúng đường dẫn con): chép đè được nếu ba tệp đó trong `next` không mới hơn 14:12. Cây `.tmp/ws/poses-merged` là `next` cộng thư mục này, chỉ để thử biên dịch, xóa được.

**Tệp so với `base2`**
- Sửa: `Scripts/Client/Views/Zombies/{ZombieAnimator,ZombieAnimationAsset}.cs`, `Scripts/Editor/Art/{ZombieAnimBaker,ZombiePoseShots,KeyArt,KeyArtStages}.cs`, `Tests/EditMode/ZombiePoseTests.cs`.
- Mới, có `.meta`: `Scripts/Editor/Art/KeyArtCast.cs`, `Tests/EditMode/KeyArtCastTests.cs`.
- Không đụng mô phỏng, cảnh, ánh sáng, từ khóa shader; số lệnh vẽ không đổi.
- `ZombieMotion` thêm 4 giá trị **ở giữa**, khác luật "enum chỉ thêm ở cuối": bản trái và phải phải đứng liền nhau, thứ tự phải trùng bảng nướng. Enum này chỉ dùng để hiển thị, không đi qua mạng, không lưu ra tệp ngoài `ZA_*.asset`. Vì vậy **phải nướng lại hoạt ảnh cùng lúc với mã**.

## 1. Mũ bảo hiểm
Đứng, đi, `Hurry`, chạy, chen, đi vòng, vồ và chết đều như zombie thường (`IsPlain` trong `ZombieAnimator`). Loa kẹo kéo, ma-nơ-canh, lính gác, trùm, Câu Điện, Gánh không đổi. Tay không xuyên mũ: gần nhất cách tâm mũ 2,48 lần bán kính mũ (đo mọi clip trên `Male_Adult_05`).

## 2. Ảnh nền menu, màn nạp chung và 5 màn nạp chặng
- Bỏ các dáng 100STYLE tay dang. Hàng đầu của từng ảnh đặt tay từng con (`KeyArtCast.cs`, bảng `Fronts`: chỗ đứng, dáng, thời điểm), đám phía sau rút từ 13 dáng mới, chỉ 1 dáng còn giơ cả hai tay. Seed cố định như cũ.
- Mỗi ảnh có một con cách ống kính 1,6-2,5 m, bị mép hình cắt, với tay về ống kính, mặt quay về ống kính. Hai con cạnh nhau (trên đất hoặc trong hình) không trùng dáng, không trùng thân người khi còn đủ thân.
- Máy quay, chỗ đứng của người sống, sương và đèn của từng chặng giữ nguyên, nên chỗ cho "Chặng n/4" và thanh nạp như cũ: giữa phía dưới không có con ở gần, chỉ có chân của hàng thứ hai như ảnh cũ.
- Ảnh menu thêm 2 đèn (mặt con ở gần, mặt đám đang tới); màn nạp chung thêm 2 đèn mỗi bên, giữa hình vẫn tối.
- Ảnh cũ tự bị coi là cũ: `ProjectBuilder.RenderBackdrops` sẽ chụp lại cả 7.

## 3. Kiểu chết
- Trước: 2 clip, chỉ theo hướng đạn (bắn trước thì ngửa, bắn sau thì sấp). Người chơi gần như luôn bắn từ phía trước nên thực tế chỉ thấy một kiểu.
- Nay: 3 bản diễn x 2 bên = 6 clip: ngửa ra sau, quay người rồi sấp, khuỵu gối rồi đổ. Con đang chạy có thể vấp chạy tiếp về phía người bắn (chỉ khi không ai trong 2,2 m quanh chỗ nó ngã tới). Hướng ngã xoay theo hướng đạn, lệch tối đa 20 độ; tốc độ ngã chênh 12 %.

| Bị bắn | ngửa | khuỵu | sấp | vấp chạy tiếp |
|---|---|---|---|---|
| từ trước, đứng hoặc đi | 40 % | 35 % | 25 % | - |
| từ trước, đang chạy | 30 % | 18 % | 17 % | 35 % |
| từ trước, shotgun | 75 % | - | 25 % | - |
| từ sau | 30 % | - | 70 % | - |

Trái và phải chia đôi trong từng ô. Nằm xuống sau khoảng 0,46-0,6 s. Chỉ là hình ảnh: máu, va chạm, điểm trúng không đổi.

## Làm thêm ngoài đề
- `Run` (15 % số con chạy): hai tay khép về phía trước thay vì dang ngang. `RunReaching`: tay buông không còn nằm trong đùi (trước 31 % số đỉnh bàn tay phải nằm trong thân, nay 0 %). Lính gác và Câu Điện khi chạy, ma-nơ-canh khi đi nhanh hơn 1 m/s cũng dùng các clip này.
- `ZombiePoseShots.Capture` ghi thêm `sheet-run.png` và `sheet-fall.png`.

## Lead chạy khi Unity trống
1. Nướng lại hoạt ảnh: `ZombiePoseShots.Capture` như đợt 1 (tự nướng), hoặc `BuildAll`.
2. Ảnh nền, cần card màn hình: `-executeMethod GameZombie.Editor.KeyArt.Build` (menu và màn nạp chung), `-executeMethod GameZombie.Editor.KeyArt.BuildStages` (5 chặng; chỉ một số thì thêm `-shots P01_HemGap,P03_BenXe`). `FullBuildPlayer` (bước ra exe của `ship.sh`) tự làm cả hai.
3. Tìm trong log: `no room for the one at`. Có nghĩa là chỗ đặt tay bị vật trong cảnh chắn và con đó vắng mặt: gửi tôi tên ảnh, tôi dời chỗ.
4. Test: `ZombiePoseTests`, `KeyArtCastTests`, `SpecialZombieViewTests`, `LoadingPictureTests`.

## Số đo
Bảng xương 8496 lên 9236 khung, 8,95 lên 9,72 MB cho 4 thân (trước đợt 1 là 2,69 MB; chưa tính clip của Câu Điện và Gánh). 0 byte cấp phát mỗi bước.

## Lệnh đã chạy, kết quả thật
- 14:20 `bash .tmp/replay-g/csc.sh poses`: 7/7 cụm, 0 lỗi, 2 cảnh báo cũ (`EnvBakeSettings`, `EnvLevelLamps`).
- 14:19 `bash .tmp/replay-g/csc.sh poses-merged` (bản gộp với `next`): 7/7 cụm, 0 lỗi, 2 cảnh báo.
- 14:20 `bash .tmp/poses/Tests/tests.sh`: `ZombiePoseTests` 12 đạt, 0 hỏng, ngoài Unity, với bản nướng ngoài Unity của mã cuối.
- 14:20 `KeyArtCastTests` ngoài Unity: 14 đạt, 0 hỏng.
- 14:02 `NoBoard=1 R=.../.tmp/ws/poses/Assets/GameZombie bash .tmp/replay-g/run.sh`: 827 đạt, 1 hỏng (`GateAndRescueTests.RunnerStepsMatchRaisesEventsAndDetachesBrains`, hỏng sẵn ngoài Unity). Sau đó chỉ sửa tệp trong `Editor/Art`, không có trong bộ này. Bộ này không chứa hai nhóm test trên.
- `run.sh` lúc đầu dừng vì `stage.py` không tự tạo `.tmp/replay-g/trees/<cây>/stage/Assets/GameZombie/{Scripts,Tests}`; tôi tạo tay cho `poses`, cây mới khác sẽ gặp lại.

## Lỗi của tôi, có thể làm hỏng lượt PlayMode 5.3
Tệp `quiet` có từ 13:48 tới 14:18 nhưng tôi vẫn chạy biên dịch, nướng, test và cả bộ test tới 14:07. Test hỏng `CoopFlowTests.ABotPlaysForTheHostUntilTheMenuCloses` (giới hạn 60 s, đo được 92 s) chạy từ 13:59:30 tới 14:01:20, đúng lúc đó tôi chạy nặng khoảng 48 trong 110 giây. Nên chạy lại riêng test này khi máy rảnh trước khi tìm lỗi trong mã. Test hỏng còn lại (`EverySentenceFitsOnItsCard`, thẻ C14 thừa dòng) là chuyện độ dài chữ, không do tải máy.

## Chưa kiểm
- Chưa mở Unity. Chưa thấy 7 ảnh trong ánh sáng và cảnh thật; chỗ đứng có bị vật cản hay không chỉ biết khi chạy. Chưa đo fps.
- Theo công thức đèn của URP, mặt con gần nhất ở ảnh chặng sáng gấp 1,5-1,8 lần hàng đầu cũ. Nếu cháy trắng thì hạ đèn cầm tay `42f` xuống `34f` trong `KeyArtStages.Render`.

## Ảnh xem trước (vẽ ngoài Unity, không có cảnh và ánh sáng thật)
`.tmp/poses/p3.jpg` (5 chặng và màn nạp chung), `.tmp/poses/p1.jpg` (menu, màn nạp, chặng 1 kèm vùng chữ), `.tmp/poses/dying-4.jpg` (kiểu chết: từ trước, đang chạy, shotgun, từ sau), `.tmp/poses/run1.jpg`; ảnh nền đang dùng: `.tmp/poses/backdrops-old.jpg`.

## Cần quyết
Zombie bị đẩy vẫn loạng choạng bằng một clip `Hit` duy nhất (0,4 s, dáng người khỏe). Đề nghị đợt sau thêm 2 dáng loạng choạng và bản lật.
