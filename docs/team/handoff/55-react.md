# 55-react: zombie phản ứng khi trúng đạn (cho bản 5.5)

Cây `.tmp/ws/react`, gốc gộp `.tmp/ws/base-react` (không sửa gốc).
Lúc 15:27 `next` đã đổi 2 tệp trùng với tôi (`ZombieAnimator.cs` 14:45, `ZombieAnimBaker.cs` 14:53). Tôi đã gộp ba chiều
hai thay đổi đó vào cây `react`, 0 xung đột; mọi số biên dịch và test dưới đây chạy trên bản đã gộp.
Lúc 15:42 tôi thử gộp cả 8 tệp đã đổi vào `next`: 0 xung đột, kết quả trùng hẳn bản trong `react`. Nếu `next` chưa đổi thêm thì
chép thẳng từ `react` là được.

## Bắt buộc khi gộp

1. **Phải nướng lại zombie** (`GameZombie/Bake Zombies`, hoặc `full-build`) trước khi chạy game hay test trong Unity.
   Dữ liệu nướng cũ thiếu `BoneRest`; `ZombieAnimator` sẽ ném "The bodies are out of date: run GameZombie/Bake Zombies."
2. `Art/Shaders/Zombie/CS_ZombiePalette.compute` thay tệp cùng tên trong dự án chính (cùng guid). `next` không có bản nào
   của tệp này, nên phải chép riêng. Mã mới chạy với shader cũ (hoặc ngược lại) là hỏng hình.

## Tệp (dưới `Assets/GameZombie/`)

Mới (đều có `.meta`): `Scripts/Client/Views/Zombies/ZombieFlinch.cs`, `Tests/EditMode/ZombieReactTests.cs`,
`Art/Shaders/Zombie/CS_ZombiePalette.compute`.

Đổi: `Scripts/Client/Views/Zombies/{ZombieAnimationAsset,ZombieAnimator,ZombieRenderer}.cs`,
`Scripts/Editor/Art/{ZombieAnimBaker,ZombieStyles,ZombiePoseShots}.cs`, `Tests/EditMode/ZombiePoseTests.cs`.

Ngoài phần của tôi: `Tests/EditMode/SpecialZombieViewTests.cs`, 1 dòng (`_animator.Hit` giờ nhận cả sự kiện).

Enum `ZombieMotion` thêm 5 giá trị ở cuối. Không thêm từ khóa shader, không đụng tệp dựng cảnh, không đụng `Sim`, mạng, băm.

## Đã làm

1. **Loạng choạng khi bị đẩy**: 2 dáng mới và bản lật (ngửa ra sau, xoay quanh chân), cộng dáng gập cũ khi bị đẩy từ sau
   lưng. Chọn theo hướng đẩy, rồi theo seed từng con. Hai bàn chân được giữ trên mặt đất trong thế giới và bước theo từng
   chân, nên không còn trượt như búp bê. Bị đẩy tiếp giữa chừng thì sang bản lật. Máy khách thấy cú đẩy muộn hơn cú khựng
   thì vẫn chuyển đúng dáng. Mọi con đặc biệt (trừ con mũ bảo hiểm) giữ cú khựng cũ.
2. **Giật khi trúng đạn**: tính lúc chạy, cộng lên clip đang phát, không thêm clip. Trúng đầu thì đầu bật theo đạn; trúng
   thân thì vai bên bị trúng giật lùi và tay văng; trúng chân thì chân đó khuỵu một nhịp, bàn chân vẫn đứng yên. Mạnh nhẹ
   theo súng, sát thương và vóc người. Trúng liên tiếp thì cộng dồn có trần. Nguồn là `ZombieHit`, `ZombieKilled`,
   `Shoved` mà máy khách đã nhận; cú trúng cuối cũng làm xác giật. Gánh chỉ nghiêng nhẹ khoảng 6 độ; trùm và tượng chưa
   nứt không giật.
3. **Đòn vồ hai tay** (`AttackLunge`): 1/4 số con vồ hai tay, còn lại chia đều tay trái và tay phải. Lúc chạm vẫn ép
   theo `attackWindupSeconds`.

## Số đo (ngoài Unity)

- `csc.sh react`: 7/7, 0 lỗi, 2 cảnh báo cũ ở Editor (15:40).
- Test bằng bản nướng ngoài Unity: **24 đạt, 0 trượt** (12 `ZombieReactTests`, 12 ca của `ZombiePoseTests`), 15:40.
- Thử chèn 11 lỗi có chủ đích vào bản nháp (bỏ trần, đảo vai, đảo chân, chân theo clip, bỏ qua cú đẩy đến muộn, đọc ma
  trận cũ...): lần đầu lọt 3, tôi siết 3 test đó, giờ test bắt đủ 11/11. Chạy lại: `.tmp/react/mutate.py`.
- Đầu và ngực lệch nhiều nhất **12,0 cm** dù trúng bao nhiêu phát. Một phát vào ngực làm đầu lệch: 1 viên bi shotgun 2,6;
  tiểu liên 4,5; súng ngắn 5,3; súng trường 7,0; mã tấu 9,8 cm. Một phát vào đầu: 4,6; 5,6; 7,5; 9,3 cm (cùng thứ tự).
  Shotgun 5 viên bi vào ngực: 11,7 cm. Hết giật sau 0,3 s. Tay văng nhiều nhất 66 độ.
- Chân chạm đất trượt 0,00 m/s; một bước nhấc 11 cm.
- 0 byte cấp phát mỗi khung; nhiều nhất 32 con được tính trong một khung.
- Bảng xương: +134 khung mỗi thân, **+0,56 MB cho 4 thân** (trần 1,5 MB).
- Lệnh vẽ: không thêm; vẫn 1 lần dispatch. Compute shader biên dịch được bằng d3dcompiler_47 (cs_5_0).
- CPU, đo bằng **Mono của Unity** (`mono-bdwgc.exe`, đúng JIT của bản build), ngoài Unity, 150 con, trung vị 1360 khung:

  | mỗi khung | cây cũ | cây mới | thêm |
  |---|---|---|---|
  | không ai trúng | 71,3 µs | 71,9 µs | 0,001 ms |
  | 12 con cùng trúng | 71,8 µs | 109,0 µs | 0,037 ms |
  | 20 con cùng trúng | 72,0 µs | 133,6 µs | 0,062 ms |
  | 12 con loạng choạng và 20 con trúng (31 con được tính) | 71,3 µs | 167,9 µs | 0,097 ms |
  | 32 con cùng trúng (trần) | 72,3 µs | 169,7 µs | 0,097 ms |

  Khoảng 3 µs mỗi con đang giật, trần đề bài là 0,15 ms. Kiểu toán (`Vector3`, `Mathf`) là bản thay thế có gắn inline như
  Unity. Chưa gồm việc đẩy bảng ma trận lên GPU (nhiều nhất 21,5 KB mỗi khung). Chạy lại: `bash .tmp/react/h.sh bash
  .tmp/react/mono.sh [old]`.
- Giảm máu me và giảm nháy: có test. "Giảm rung màn hình" chỉ tác động camera; phần giật không chạm vào camera.

## Ảnh để xem (vẽ ngoài Unity, không có ánh sáng thật)

- `.tmp/react/push-old.jpg` và `push-new.jpg`: bị đẩy, trước và sau. Khác biệt rõ nhất ở đây.
- `.tmp/react/hits-old.jpg` và `hits-new.jpg`: trúng vai trái, vai phải, đầu, chân, loạt tiểu liên, shotgun.
- `.tmp/react/lunge-new.jpg`: vồ hai tay.

## Cần Unity (tôi chưa chạy được)

- Nướng lại, rồi EditMode: `ZombieReactTests`, `ZombiePoseTests`, `SpecialZombieViewTests`, `CablePorterViewTests`.
- `ZombiePoseShots.Capture`: thêm tấm "stagger", "lunge" và cảnh đám đông có 6 con vừa trúng đạn; ảnh ở `.tmp/shots/poses/`.
- Hình GPU thật của compute shader mới: shader mới chỉ được biên dịch, chưa chạy.
- fps và CPU trong bản build với 150 con. Chơi thử hai máy: đẩy và shotgun nhìn từ máy khách.

## Còn mở

- Clip Câu Điện và Gánh không đọc được ngoài Unity, nên khi nướng thử tôi dùng clip thế chỗ. Số MB tăng thêm là đúng, tổng
  dung lượng tuyệt đối phải lấy từ log nướng trong Unity.
- Độ mạnh: chỉ shotgun và bắn dồn mới chạm trần 12 cm; các súng khác còn chỗ để tăng. Muốn mạnh tay hơn thì chỉnh bảng
  `Leans` trong `ZombieFlinch.cs`, không cần nướng lại. Đề nghị: giữ số hiện tại tới khi chơi thử trong ánh sáng thật.
