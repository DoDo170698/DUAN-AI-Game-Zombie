# 5.3 PHẦN A: TIẾNG ANH
Ghế G, 27/12/2026. Mã ở `.tmp/ws/lang` (gốc `.tmp/ws/lang-base`, chép từ `next` lúc 11:35). Không chạm `next`, dự án chính, Unity, exe. Không đổi `Sim`, `Host`, `Net`, giao thức, cảnh, prefab, USS.

## 1. Đã làm
- **Mọi chữ người chơi đọc đi qua `UiText.T(việt, anh)`** (hoặc cặp `Words` cho mảng). Chữ tiếng Việt giữ nguyên từng ký tự.
- **340 câu thoại có phụ đề tiếng Anh**, giữ giọng từng người theo `06-loi-thoai.md`. Giọng nói vẫn là tiếng Việt.
- **Khóa `language`** (`"vi"`, `"en"`) trong `settings.json`. Tệp cũ không có khóa thì giữ tiếng Việt. Chưa có tệp thì hỏi Windows: tiếng Việt nếu Windows hiển thị tiếng Việt, định dạng ngày số là `vi-…`, hoặc vùng là Việt Nam (GeoID 251); còn lại tiếng Anh. Log ghi một dòng `First start: Windows in …`.
- **Đổi là thấy ngay**, không mở lại game: hàng "Ngôn ngữ · Language" trên cùng của Cài đặt (tiêu điểm đầu vẫn ở Độ nhạy chuột nên không ai đổi nhầm bằng phím), và nút nhỏ dưới phải menu chính, ghi tên thứ tiếng kia ("English" / "Tiếng Việt"). Menu đang mở được dựng lại và giữ tiêu điểm; HUD trong trận tự dựng lại.
- **`-gz-language <vi|en>`** dùng được khi chơi thường, với `-gz-uitour` và mọi lượt chạy tự động; thắng `settings.json`, không ghi ngược. Không làm trận thành trận tự động (khác các `-gz-…` khác).
- Số thập phân, hàng nghìn, ngày tháng theo thứ tiếng: `5.318 điểm` / `5,318 pts`; `Chủ nhật, 27/12` / `Sunday, 27 Dec` (tháng viết chữ vì 5/6 đọc khác nhau ở Anh và Mỹ).
- Người không đặt tên hiện "Người chơi" hoặc "Player" theo máy người đọc; chữ đó không bao giờ bị lưu thành tên.

## 2. Test đã chạy (ngoài Unity, trên `.tmp/ws/lang`)
| Việc | Kết quả |
|---|---|
| Biên dịch 7 assembly bằng csc của Unity | @@CSC@@ |
| Toàn bộ test Edit mode chạy được ngoài Unity | @@ALL@@ |
| Test chữ (`ReplayText` 30, `CardText` 17, `CardBoard` 19, `Interface` 27, `Language` 25) | @@TEXT@@ |
| 340 câu × 2 thứ tiếng theo luật của `VoiceBankTests` (1–84 chữ, tốc độ đọc < 34 chữ/giây, xuống hàng ở 24/40/60 chữ) | 2684 hàng, 0 sai; dài nhất 2 hàng 60 chữ |
| Vẽ mọi màn bằng trình duyệt với USS thật, tiếng Anh, 1920×1080, 1280×720, 1024×768 | @@LOOK@@ |
| Đo mọi chữ HUD, so với câu tiếng Việt dài nhất cùng chỗ | Không câu nào vượt khung có bề rộng cố định. Bốn nhóm dài hơn tiếng Việt nhưng khung tự giãn: thẻ đồng đội "DOWN 28s · 45 m" 170/151, "Pick a card" 114/90, nhãn đường ở màn tải 435/343, gợi ý Ma-nơ-canh 828/806 (đơn vị màn 1920) |

`LanguageTests` (mới, 25 ca) soi toàn bộ `UiText` bằng reflection: chữ nào cũng có hai thứ tiếng, hai bên cùng các con số, tiếng Anh không còn chữ có dấu ngoài tên riêng (Tâm, Hạnh, Khoa, Bảy, Linh, Vinh, Bầu Sô, Mận, Chợ Khuya, hai chữ của nút đổi tiếng). Một ca quét mọi chuỗi trong `Sim`, `Host`, `Net`, `Client`: viết chữ Việt ngoài `UiText` là đỏ. Hàm mới của `UiText` có kiểu tham số lạ thì thêm mẫu vào `Samples`.

## 3. Test cần Unity (đã biên dịch, chưa chạy)
- Edit mode: `VoiceBankTests` (mỗi câu có `en`, cả hai thứ tiếng vừa hàng, câu thiếu `en` quay về tiếng Việt). **Chỉ xanh khi đã chép `lines.json` mới** (mục 5).
- PlayMode, tệp mới `InterfaceFlowTests.Language.cs`: đổi tiếng ở menu rồi đổi lại; đổi giữa trận qua Tạm dừng, Cài đặt; ô tên.
- PlayMode, chạy hai lần (thêm tham số `english`, tên test có đuôi `(True)`): menu, phòng, ba kiểu đêm, Chuyến Hôm Nay, bộ thẻ, kết quả, ảnh chuyến đi, màn tải, mọi thẻ (`EverySentenceFitsOnItsCard`), bảng chọn thẻ, zombie đặc biệt, kết quả có thẻ, bảng trùm, phụ đề, Cài đặt. Khoảng 20 ca nữa, mỗi ca cỡ ca tiếng Việt cùng tên.
- Hai ca cũ phải sửa vì có hàng và nút mới: `EverySettingHasARowThatChangesIt` (bỏ hàng đầu), `TheMenuHasOneMainButton…` (Tab: cột, tờ Chuyến Hôm Nay, rồi nút đổi tiếng).
- `PlayerFiles` đặt cài đặt của máy về tiếng Việt trong lúc test rồi trả lại, để test không đỏ khi ai đó để Editor ở tiếng Anh.

## 4. Tệp
Trong `Assets/GameZombie/`. **Mới** (kèm `.meta`): `Scripts/Client/Settings/WindowsLanguage.cs`, `Tests/EditMode/LanguageTests.cs`, `Tests/PlayMode/InterfaceFlowTests.Language.cs`.

**Sửa, `Scripts/Client/`:** `UI/UiText.cs`, `.Language`, `.Barks`, `.Boss`, `.Replay`, `.Rooms`, `.Run`, `.Voices`, `UI/Cards/UiText.Cards.cs` · `Settings/GameSettings.cs`, `SettingsStore.cs` · `Automation/AutomationOptions.cs`, `UiTour.Barks.cs` · `UI/GameShell.cs`, `MenuStack.cs`, `CombatHud.cs`, `VoiceSigns.cs`, `UI/Hud/HintPanel.cs`, `RogueHints.cs`, `UI/Run/TripPicture.cs` · `UI/Screens/` `MainMenuScreen`, `SettingsScreen`, `PauseScreen`, `LobbyScreen`, `CoopScreen`, `PlayerList` · `Audio/Barks/VoiceBank.cs`, `BarkVoices.cs`.
**Sửa, khác:** `Scripts/Editor/VoiceBankBuilder.cs`, `Tests/EditMode/VoiceBankTests.cs`, `Tests/PlayMode/PlayerFiles.cs`, `InterfaceFlowTests.cs`, `.Boss`, `.Cards`, `.Loading`, `.Replay`, `.Speech`.
**Ngoài `Assets`, `tools/audio/voice/`:** `lines.json` (thêm khóa `en`), mới `english.txt` (bản để sửa, `id|câu`), mới `add_english.py`.

## 5. Khi gộp
1. **Lời thoại:** `.tmp/next51/overlay.py` chép `tools/audio/voice/lines.json` từ **dự án chính**. Chép ba tệp của `.tmp/ws/lang/tools/audio/voice/` vào dự án chính trước, nếu không người chơi tiếng Anh đọc phụ đề tiếng Việt. Tôi đã so: 340 id và câu tiếng Việt hai bên giống hệt.
2. **Dựng lại `VoiceBank`** (bước nội dung của `BuildAll`, hoặc menu `GameZombie > Build Voice Bank`). Log phải không có dòng `whoever plays in English reads these in Vietnamese`.
3. **Với ghế phím:** các dòng có tên phím đã nằm ở `UiText.Keys.cs` của họ, `merge-keys.py` lấy phần còn lại từ `lang`. Sau 12:16 tôi đổi tiếng Anh của ba dòng trong `SpecialHints`, **cần chép tay sang `UiText.Keys.cs`**, vì câu cũ dài hơn khung gợi ý:
   - `"Mannequin: moves when nobody looks. Shove it to crack the shell, then shoot."`
   - `"Watchman: keep quiet, avoid his light. If he lifts the whistle, "` + phím + `" to shove."`
   - `"Bầu Sô: lure him with noise to a light ring, power it, shoot his speakers."`
4. Sửa câu tiếng Anh về sau: sửa thẳng ở `UiText*.cs`; với lời thoại sửa `english.txt` rồi `python -X utf8 -I tools/audio/voice/add_english.py`.

## 6. Ảnh cần nhìn
- Sau lượt PlayMode, `.tmp/test-results/pictures/` có bộ `…-en…` cạnh bộ tiếng Việt. Nhìn trước: `cards-tall-720p-en`, `cards-small-720p-en`, `menu-new-en-4x3`, `lobby-host-en-720p`, `daily-waiting-en-4x3`, `results-daily-en-1080p`, `boss-at-circle-720p-en`, `speech-of-two-720p-en`, `pause-en`, `settings-changed-en`.
- Tour trên exe: `tools\play.cmd -gz-uitour -gz-language en` (chọn thư mục ảnh khác với tour tiếng Việt, tên ảnh trùng nhau).
- Ảnh nháp tôi vẽ ngoài Unity: `.tmp/replay-g/look/out/en-1920x1080/`, `en-1280x720/`, `en-1024x768/`. Nền ảnh chọn đường là ảnh cũ có chữ Việt, không phải lỗi.

## 7. Bảng thuật ngữ
| Việt | Anh | Việt | Anh |
|---|---|---|---|
| chuyến; Chuyến đi (menu) | run; Full Run | Trận nhanh; trận | Quick Match; match |
| Chuyến Hôm Nay; tập | Daily Run; practice | chặng; đường | stage; road |
| Dạo Đêm / Đêm Thường / Thức Trắng | Night Stroll / Regular Night / All-Nighter | Đường Quen / Đông Người / Im Ắng / Mưa Lớn | Familiar Road / Crowded / Dead Quiet / Heavy Rain |
| Hẻm Gấp / Sân Chợ / Bến Xe | Crooked Alley / Market Yard / Bus Station | Xóm Trọ / Phố Quán | Boarding Row / Food Street |
| Nón Bảo Hiểm / Kẹo Kéo / Ma-nơ-canh | Helmethead / Taffy Man / Mannequin | Ông Gác / Bầu Sô | Watchman / Bầu Sô |
| Loa khu phố; Bộ đàm | Ward Speaker; Radio | bầy lớn; bầy bị bỏ lại | horde; the horde you skipped |
| gục; nhãn ngắn GỤC | down; KO | cứu; băng bó | revive; heal |
| đẩy; hạ; hạ đúng cách | shove; drop; countered | bị bỏ lại; thoát | Stranded; Escaped |
| túi cứu thương; hộp đạn | medkit; ammo box | viên; băng | round; mag (Hạnh nói "clip") |
| phòng an toàn; tủ đồ | safe room; locker | cầu dao; vòng đèn | breaker (throw the breaker); light ring |
| thẻ; đổi thẻ; hồi | card; redraw; cooldown | GIÁ | BUT |
| THƯỜNG / HIẾM / ĐỘC | COMMON / RARE / UNIQUE | Ồn / Im / Kề / Liều / Khéo | Loud / Quiet / Close / Risky / Crafty |
| còi báo động; thổi còi | siren; whistle | xe cứu hộ | (rescue) bus |
| phòng; phòng chờ; chủ phòng | room; lobby; host | Mời ra; Ở lại | Kick; Go back |
| Tiểu liên; Mã tấu | SMG; Machete | Ảnh chuyến đi | Souvenir photo |

Thẻ: Giọng Vàng = Golden Voice · Lưng Tựa Lưng = Back to Back · Chuyền Băng = Pass the Mag · Cứ Để Tôi = Leave It to Me · Thợ Khóa = Locksmith · Năm Viên Cuối = Last Five · Đô-mi-nô = Domino · Chung Mâm = Shared Table · Góp Đạn = Ammo Pool · Không Ai Ở Lại = All for One · Bắt Nhịp = On the Beat · Ném Vung = Pot Lid Toss · Chân Đất = Barefoot · Bịt Nòng = Muffled · Nín Thở = Not a Breath.
Danh hiệu: Đi Tới Cùng = Went the Distance · Giọng Vàng = Golden Voice · Nói Nhỏ Thôi = Inside Voice · Người Gác Cửa = Doorkeeper. Các danh hiệu còn lại ở `UiText.Cards.cs`, mảng `Titles`.
Đơn vị: `6 s`, `18 m`, `2x`. Chính tả Mỹ. BOT giữ nguyên. "BUT" thay cho "COST" vì câu sau nó là một câu trọn ("BUT You can't whistle.") và vừa ô chữ GIÁ.

## 8. Câu cần đổi trong `docs/`
- `first-playable/03-architecture.md` dòng 388, sau `-gz-weapon`: thêm `` `-gz-language <vi|en>` ``. Dòng 386: "`UiText.cs`" → "`UiText*.cs`, hai thứ tiếng cạnh nhau qua `T(việt, anh)`". Bảng 4.1 thêm hàng: `` | `language` | `"vi"`, `"en"` | `"vi"`; chưa có tệp thì theo Windows | 5.3 | ``.
- `first-playable/04-ui-spec.md` 4.1 thêm hàng 9: "dưới phải, trên dòng phiên bản | nút 200×52 ghi tên thứ tiếng kia". 4.2 thêm hàng đầu: "Ngôn ngữ · Language | 2 ô: Tiếng Việt, English | Ngay, cả HUD". Mục 6: thêm "Mỗi chữ có hai thứ tiếng; bảng thuật ngữ tiếng Anh" và chép bảng mục 7.
- `first-playable/01-requirements.md` QĐ-11: "Tiếng Việt và tiếng Anh từ 5.3; giọng nói tiếng Việt."
- `roguelite-run/06-loi-thoai.md` dòng 3: thêm "Khóa `en` là phụ đề tiếng Anh, sửa ở `english.txt` rồi chạy `add_english.py`."
- `first-playable/09-phat-hanh-steam.md` dòng 168: tiếng Việt (giao diện, giọng nói, phụ đề), tiếng Anh (giao diện, phụ đề). Mục 2.2: "Menus, voices and subtitles are in Vietnamese." → "Menus and subtitles in English and Vietnamese. Voices are Vietnamese."; tên trong trang phải trùng game: The Helmet → The Helmethead, The candy seller → The Taffy Man, The Night Guard → The Watchman, The Showman → Bầu Sô, the showman; "first win on Normal" → "first win on Regular Night".
- `HUONG-DAN-CHOI.md` mục cài đặt, thêm: "**Ngôn ngữ**: nút dưới phải menu chính, hoặc hàng đầu của Cài đặt. Giọng nói luôn là tiếng Việt."

## 9. Chưa làm, cần biết
- Chưa chạy gì trong Unity, chưa thấy trong game thật; ảnh ở mục 6 là vẽ bằng trình duyệt với USS thật.
- Chưa có người bản xứ đọc. Nên cho một người chơi nói tiếng Anh đọc 15 thẻ và 340 câu thoại trước khi lên Steam.
- Không dịch theo brief: biển hiệu, bản đồ vẽ tay, sổ giấy phép, tên nhân vật. Vì vậy màn tải và ảnh chuyến đi tiếng Anh vẫn có tên chặng tiếng Việt trên bản đồ, còn tên tiếng Anh nằm ở dòng chữ bên dưới.
- `HUONG-DAN-CHOI.md` chưa có bản tiếng Anh. Trailer cũng vậy.

## 10. Cần lead chốt
1. **Tên "Bầu Sô" giữ nguyên trong tiếng Anh** (theo brief). Đề xuất giữ; trang Steam ghi "Bầu Sô, the showman" một lần để người đọc hiểu.
2. **Bản đồ tiếng Việt trong bản tiếng Anh.** Đề xuất giữ ở 5.3: đúng chất, và mỗi chặng đều có tên tiếng Anh bằng chữ giao diện. Muốn đổi thì họa sĩ vẽ thêm một lớp chú thích.
