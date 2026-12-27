# 5.4 GHẾ GÓC NHÌN THỨ NHẤT

## 1. Nhãn tay cầm PlayStation: XONG phần mã (cây `.tmp/ws/keys2`, gốc `.tmp/ws/base-53`), CHƯA chạy trong Unity
Khi thiết bị đang dùng là `DualShockGamepad` (DualSense là lớp con) thì nhãn đổi theo, đổi cả khi thay tay cầm Xbox bằng tay cầm PlayStation.
| Nút | Trên nhãn | Trong câu (Việt / Anh) |
|---|---|---|
| A B X Y | vẽ bằng `Painter2D`: chéo, tròn, vuông, tam giác | nút X, nút tròn, nút vuông, nút tam giác / Cross, Circle, Square, Triangle |
| LB RB LT RT | L1 R1 L2 R2 | như nhãn |
| Menu | Options | Options |
| View | Create (DualSense), Share (DualShock) | như nhãn |
"Chữ thập" trong tiếng Việt đã là phím điều hướng, nên nút dưới cùng gọi là "nút X" trong câu. Nhấn cần vẫn viết "nhấn cần trái/phải", không dùng L3/R3.

Tệp sửa (không có tệp mới): `Client/Input/{DeviceChoice,PlayerDevices}.cs`, `Client/UI/{UiText.Keys,UiKit}.cs`, `Client/Automation/{VirtualPad,UiTour.Keys}.cs`, `Tests/EditMode/KeysTests.cs`.

Đã chạy: `csc.sh keys2` 7 assembly 0 lỗi. Test chữ ngoài Unity: KeysTests 65, ReplayTextTests 30, CardTextTests 17, CardBoardTests 21, InterfaceTests 27, LanguageTests 33, 0 trượt. (`.tmp/replay-g/text-keys/Program.cs` nay chạy được test có nhiều tham số `[Values]`.)

Cần Unity: `-uiTour` có thêm ảnh `K-12-playstation` (bảng nút ở menu Tạm dừng) và 2 kiểm tra. Chưa thử với tay cầm thật.
Giới hạn: qua Steam Input hoặc trình giả lập, Windows báo là tay cầm Xbox nên nhãn vẫn là A B X Y.

## 2. Bị giật điện, bị hất: XONG phần mã (cây `.tmp/ws/spec`), CHƯA chạy trong Unity
### Người chơi thấy gì
| | Bị giật (`ShockArc`, 0,45 s) | Bị hất (`SurvivorThrown`, đứng vững lại sau khoảng 1,2 s) |
|---|---|---|
| Tay, súng | co lại 3 cm và run khoảng 15 lần mỗi giây | tay trái buông súng quờ tìm chỗ vịn; súng nảy lên 4,9 cm lúc bay, chúi xuống 4,2 cm lúc chạm đất. Đang ngắm thì súng chỉ chìm xuống, không che tâm |
| Khung hình | rung 1,3° | hất sang bên: nghiêng 7,6–8° theo hướng bay; hất ra sau: ngửa 2,9°, chạm đất thì lảo đảo sang bên 4,9°. Mắt lệch tối đa 12 cm (người dày 35 cm nên không chui vào tường) |
| Khác | đèn pin tắt ba lần trong 0,32 s rồi sáng lại; viền điện xanh lạnh ở mép; viền đỏ không hiện, để không lẫn hai thứ | ngẩng/cúi tối đa 3° vì đạn đi theo hướng ngắm, không theo khung hình |
| Đồng đội (góc nhìn thứ ba) | nửa thân trên run, khuỵu nhẹ, đèn của họ cũng chớp | nhấc khỏi đất 17 cm, đổ theo hướng bay (đầu lệch 0,58–0,64 m), khuỵu gối rồi đứng lại |

Đồng đội: bộ động tác không có động tác bị hất, nên làm bằng mã trên dáng đang có (đứng, chạy, bắn đều được). Số đo của đồng đội lấy từ khung xương giả lập với hoạt ảnh thật, chưa đo trên nhân vật thật.
**Giảm rung**: khung hình còn 25 %. **Giảm chớp sáng**: đèn dịu một lần còn 60 %, không tắt; quầng xanh còn 30 % và tia đứng yên. Bình thường đèn không bao giờ tắt quá ba lần trong một giây, kể cả khi bị giật liên tiếp (ngưỡng an toàn cho người nhạy cảm với ánh sáng chớp).

### Tệp (tính từ `Assets/GameZombie/`)
- Mới, kèm `.meta`: `Scripts/Client/Views/{ShockTremor,Stagger}.cs`, `Scripts/Client/UI/Hud/ShockRim.cs`, `Tests/EditMode/ReelingTests.cs`.
- Sửa trong phần được giao: `Scripts/Client/Views/WeaponViewModel.cs`, `Scripts/Client/Views/Survivors/{SurvivorAnimator,SurvivorBody}.cs`, `Scripts/Client/Camera/FirstPersonCamera.cs` (dự án không có tệp `CameraEffects`).
- **Sửa ngoài phần được giao** (đèn, viền và cài đặt nằm ở đó): `Scripts/Client/Graphics/Flashlight.cs`, `Scripts/Client/UI/CombatHud.cs`, `Scripts/Client/Config/GameFeelConfig.cs` (thêm `shockShake`, `thrownRoll`, `thrownPitch`), `Scripts/Client/Automation/MatchSession.cs` (1 dòng `_flashlight.Calm`), `Scripts/Client/Automation/UiTour.cs`, `Scripts/Editor/Art/ViewModelPreview.cs`, `Tests/EditMode/TeammateBodyTests.cs`. Ghế T cũng đang sửa `MatchSession.cs` (dòng `OnlySpecial`), hai chỗ không đè nhau.
- Bản trước khi sửa của mọi tệp trên: `.tmp/fpv/react/before/`.

### Sửa thêm một lỗi có sẵn
Hoạt ảnh trúng đòn của đồng đội kết thúc đột ngột: đầu nhảy 18–21 cm trong một khung hình ở mỗi lần bị đánh. Nay dịu dần, tối đa 2,8 cm mỗi khung hình.

### Đã chạy (ngoài Unity)
- `csc.sh spec`: 7 assembly, 0 lỗi (2 cảnh báo cũ ở `Editor`).
- `bash .tmp/fpv/react/go.sh` (biên dịch đúng mã của cây `spec` với lớp giả): 64 đạt, 0 trượt, trong đó `ReelingTests` 52.
- Test chữ trên `spec`: KeysTests 54, ReplayTextTests 30, CardBoardTests 21, InterfaceTests 28 đạt hết. **Trượt 4 vì `UiText.Special` chưa có tên cho Câu Điện và Gánh** (`Scripts/Client/UI/Cards/UiText.Cards.cs:186`, `IndexOutOfRangeException`): CardTextTests 1, LanguageTests 3. Không do phần này; trong game, dòng "đã hạ …" của hai con đó cũng sẽ văng lỗi, nên phải thêm tên trước khi dựng exe (`5.4.md` xếp việc này vào tệp mới `UiText.Cable.cs`, cây `spec` chưa có tệp đó lúc 13:28).
- Sửa công cụ chung `.tmp/replay-g/text-keys/Text.csproj`: thêm `Boss/BossStage.cs`, vì test mới của ghế T cần nó.
- Khoảng cách gần nhất từ mắt tới tay và súng (dưới 0,0857 m là bị cắt): không ngắm thì súng săn 0,292, súng trường 0,282, dao 0,279, tiểu liên 0,229, súng ngắn 0,197; đang ngắm thì súng ngắn 0,361, súng săn 0,115, tiểu liên 0,105, súng trường 0,094 (ít dư nhất, lúc bị giật). Tính bằng mô hình Python của khung tay, `ViewModelAimTests` trong Unity mới là kết luận.

### Cần Unity
1. EditMode: `ReelingTests`, `TeammateBodyTests` (2 test mới cần prefab, chưa chạy lần nào), `ViewModelAimTests`.
2. `-uiTour`: ảnh `H-12-shock` (viền điện). `ViewModelPreview.Run`: các ảnh `shock`, `thrown back/right 160/440 ms`, ghi vào `.tmp/shots/fpv`.
3. Chơi thật với Câu Điện và Gánh, xem hai điều số không nói được: nghiêng 8° có gây chóng mặt không (chỉnh `thrownRoll`), và đèn chớp trong ngõ tối.

### Ảnh để xem trước
Dựng từ số của mã thật, KHÔNG phải khung hình Unity: `.tmp/fpv/react/seen-smg.jpg` (toàn cảnh, súng tiểu liên), `rim-sheet.jpg` (viền điện theo thời gian), `bodies.png` (dáng đồng đội).

### Chưa làm, giới hạn
- Màu viền là (0.36, 0.64, 1), lõi (0.86, 0.95, 1). Tia điện của ghế đồ họa chưa có trong cây này; nên lấy cùng màu.
- Đang xem đồng đội (đã chết): thấy viền điện và đèn chớp của người đó, khung hình không rung.
- Sóng hất của trùm chưa dùng `Stagger`; nối vào chỉ cần gọi `Throw(hướng, mét)` ở ba chỗ đã nghe `SurvivorThrown`.
