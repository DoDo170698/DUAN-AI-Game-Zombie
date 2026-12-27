# Lời thoại "Chuyến Đêm": giọng nhân vật và luật nói

Câu chữ nằm ở `tools/audio/voice/lines.json` (496 câu ở bản 5.5: 340 câu đầu, 60 câu cho Câu Điện và Gánh, 96 câu nhanh), là nguồn duy nhất cho cả tạo tiếng lẫn phụ đề. Khóa `en` là phụ đề tiếng Anh (5.3): sửa ở `tools/audio/voice/english.txt` rồi chạy `python -X utf8 -I tools/audio/voice/add_english.py`. Tài liệu này chỉ ghi ai nói, giọng ra sao, nói lúc nào. Mọi con số là giá trị khởi điểm, chưa chơi thử. Kiểm dữ liệu: `python -X utf8 -I .tmp/ws/spec-voice/check_lines.py`.

## 1. Chuyện trong một đoạn
Gánh lô tô Không Ngủ tới khu Chợ Khuya đúng đêm xảy chuyện. Chủ gánh là Bầu Sô: mù, nghe được hết, nhại được mọi giọng qua dàn loa. Ông gọi người ta mở cửa bằng tiếng người quen, rồi tiếng nhạc dắt họ đi theo xe. Không ai giải thích chuyện bắt đầu từ đâu. Sáu người chỉ muốn kịp chuyến xe cuối. Ông Bầu lại còn thiếu nợ đúng nửa đội (Vinh tiền sửa loa, Linh tiền áo kim tuyến, Bảy tiền giữ xe), nên cách dụ trùm là hét lên đòi nợ.

## 2. Hồ sơ giọng
Vùng miền nằm ở **chữ**, không ở giọng máy: bộ giọng đang thử chỉ có 10 giọng dựng sẵn, không chọn được giọng vùng.

| | Tâm (S1) | Hạnh (S2) | Khoa (S3) |
|---|---|---|---|
| Tuổi, nghề | 34, thợ hồ, ở xóm trọ | 46, y tá trưởng ca đêm | 37, bác sĩ da liễu |
| Chất giọng | Trung, trầm, ít lời | Bắc, dứt khoát, ra lệnh | Bắc, lịch sự, hụt hơi |
| Xưng hô | tui; chị Hạnh, bác sĩ, chú Bảy | chị; Tâm, bác sĩ Khoa, bác Bảy | tôi; chị Hạnh, bác Bảy |
| Nhìn zombie như | việc tăng ca | người nhà bệnh nhân quá giờ thăm | ca bệnh, nước da |
| Câu cửa miệng | "Tăng ca rồi bà con!", "Răng chừ?" | "Cấm…", "Đủ sáu chưa?" | "Ngoài da thôi!" |
| Muốn | kịp xe về với con gái | không mất ai trong ca này | được việc một lần |
| Sợ | lỡ hẹn với con | đếm lại thấy thiếu người | phòng cấp cứu: từng mất một bệnh nhân rồi bỏ khoa |
| Tật | ngại nhờ ai | không biết nghỉ | nói "bình tĩnh" đúng lúc đang hoảng |

| | Bảy (S4) | Linh (S5) | Vinh (S6) |
|---|---|---|---|
| Tuổi, nghề | 61, bảo vệ chợ đêm | 28, bán quần áo ở chợ | 22, thợ sửa xe, ráp loa |
| Chất giọng | Nam, già, khàn, chậm | Nam, cao, nhanh | Nam, trẻ, nhanh |
| Xưng hô | chú; bây, tụi bây | em; anh Tâm, chị Hạnh, chú Bảy | em; "con" với chú Bảy |
| Nhìn zombie như | khách vào chợ sau giờ đóng cửa | khách hàng khó tính | máy hỏng, xe rồ ga |
| Câu cửa miệng | "Chợ nghỉ rồi!", "Quỷ thần ơi" | "Chốt đơn!" | "cái rẹt", "đề lại" |
| Muốn | giữ được cái chốt của mình | giữ vốn | được trả tiền công |
| Sợ | gặp lại bạn gác ca đêm (Ông Gác) | ma-nơ-canh của chính tiệm mình | ma; zombie thì không |
| Tật | hay quên | trả giá cả lúc sắp chết | lỡ ráp dàn loa cho Bầu Sô, giấu mãi mới nói |

| | Loa phường (`Ward`) | Bộ đàm (`Radio`) | Bầu Sô (`Showman`) |
|---|---|---|---|
| Ai | cô Mận, khoảng 60, đọc loa khu Chợ Khuya | chị trực tổ xe đêm, khoảng 40 | chủ gánh lô tô, khoảng 55 |
| Giọng | Bắc, kiểu phát thanh, hiền | Nam, ấm, mệt mà tỉnh | Nam, ngọt, vang như trên sân khấu |
| Xưng hô | tôi; bà con | chị; mấy em | Bầu; cưng |
| Muốn / sợ | tìm con mèo mướp / tiếng gọi ngoài cửa | chở đủ sáu người / im sóng | khán giả / sự im lặng |
| Tên trên phụ đề | Loa khu phố | Bộ đàm | Bầu Sô |

## 3. Mạch chuyện qua loa phường
`Announce` phát đúng thứ tự số, mỗi câu một lần mỗi chuyến. "Rè" là mức méo tiếng 0–1 cho bộ lọc loa.

| Chặng | Câu | Phát khi | Người chơi biết thêm | Rè |
|---|---|---|---|---|
| 1 Ra Hẻm | 01 | vào màn 6 s | Cô Mận hiền, đang tìm mèo | 0,1 |
| | 02 | `GateOpened` + 5 s | Có người đi theo tiếng nhạc | 0,15 |
| | 03 | người đầu tiên cách cầu dao điểm giữ 25 m | Ngoài hẻm đông mà không ai nói | 0,2 |
| 2 Giữa Phố | 04, 05, 06 | ba mốc như chặng 1 | Gánh lô tô bị từ chối; "con mèo" đứng ngoài cửa gọi tên cô; cô dặn đừng mở cửa | 0,35 |
| 3 Sâu Trong Chợ | 07, 08, 09 | ba mốc như chặng 1 | Cô đã mở cửa; "con mèo" đang cầm micro; loa mời mọi người ra đường | 0,6 → 0,75 |
| Cuối, Kịp Chuyến | 10 | vào màn 6 s | Giọng cô Mận nhưng lời của Bầu Sô ("nghen, mấy cưng") | 0,8 |
| | 11 | người đầu tiên cách bộ đàm 30 m | Bầu Sô giữ cái loa | 0,9 |
| | 12 | **cảnh thắng**, lúc màn hình tối dần | Cô Mận còn sống, mèo về thật | 0,3 |

- Lời giải nằm ở trùm, không ai phải giảng: Bầu Sô kêu "Meo… meo… mở cửa cho mèo đi cưng." chính là "con mèo" của cô Mận. "Ba ơi…" nhắm vào Tâm, "Bác sĩ ơi…" nhắm vào Khoa, "Đổi ca nè, Bảy ơi…" nhắm vào Bảy.
- Cảnh thua dùng `RadioLost`: "Sáu chỗ, chị vẫn chừa nha." Hai cảnh kết đối nhau.
- Trận lẻ trên `Level_M1` chỉ dùng: 01 lúc vào màn, 03 trước bầy lớn đầu tiên, 05 khi cổng mở, rồi 11 khi tới gần bộ đàm và 12 ở cảnh thắng. Trận không có trùm thì thay 11 và 12 bằng 06.

## 4. Luật chung
1. **Hai làn.** Người sống một làn, mỗi lúc một người nói. Loa phường, bộ đàm, Bầu Sô chung làn kia. Mỗi làn một chỗ phụ đề.
2. **Mức 3** phải nghe: cắt câu mức 0–1 cùng làn, được nói đè lên làn kia (làn kia hạ 9 dB). Gặp câu mức 2–3 cùng làn thì chờ như mức 2. **Mức 2**: chờ tới 1,5 s rồi bỏ. **Mức 1**: làn mình bận thì bỏ. **Mức 0**: tán gẫu, cả hai làn phải im đã 2 s và không trong đợt lớn. Không xếp hàng dài hơn thế.
3. Hai câu cùng làn cách nhau ít nhất 0,6 s. Mỗi người nghỉ ít nhất 6 s giữa hai câu, trừ mức 3 và `HelpMe`.
4. **Chọn người**: còn sống, trong 25 m, đúng vai trong bảng; bot trước, nhân vật do người thật điều khiển sau. Người đúng vai không có câu cho bark đó thì lấy người gần kế tiếp có câu; riêng câu về chính mình (đạn, máu, băng bó) thì im.
5. **Người thật**: nhân vật của họ chỉ tự nói câu trạng thái (`Reload`, `LowAmmo`, `OutOfAmmo`, `LowHealth`, `HelpMe`, `Thanks`, `Reviving`) với nửa xác suất, hoặc khi không còn bot nào nói được. Cài đặt cần nút tắt "Nhân vật của tôi tự nói".
6. **Chọn câu**: xáo bài trong các câu của người đó, hết lượt mới lặp. Chủ phòng chọn rồi gửi số thứ tự câu, để mọi máy nghe giống nhau.
7. **Chỉ là hiển thị**: không phát `NoiseEvent`, không dùng luồng ngẫu nhiên của mô phỏng. Zombie không nghe lời thoại.
8. Có Ông Gác chưa bị động trong 30 m thì chỉ còn `SeeGuard` và `QuietNow`.
9. **Đuôi `_ToN`** trong `id` là câu gọi tên nhân vật SN: chỉ phát khi SN còn sống, và SN đáp bằng `Answer`.
10. **Phụ đề**: `text`, tối đa 2 dòng 42 ký tự, tên người nói là nhãn màu riêng không tính vào đó; giữ ít nhất 1,5 s.

## 5. Bảng luật nói
"Nghỉ" là số giây tối thiểu giữa hai lần dùng cùng bark, tính cho cả đội trừ khi ghi khác.

| Bark | Phát khi | Ai nói | Mức | Nghỉ | Xác suất |
|---|---|---|---|---|---|
| **Trong trận** | | | | | |
| `HordeComing` | `HordeWarning` + 0,8 s | người gần hướng bầy nhất | 3 | 20 | 100% |
| `Reload` | `ReloadStarted`, có zombie trong 15 m | người nạp | 1 | 5; mỗi người 14 | 35% |
| `LowAmmo` | đạn cả súng lẫn dự trữ dưới 15% | người đó | 1 | mỗi người 45 | 60% |
| `OutOfAmmo` | hết sạch đạn | người đó | 2 | mỗi người 45 | 100% |
| `LowHealth` | xuống dưới 30 HP | người đó | 2 | mỗi người 40 | 60% |
| `FriendlyFire` | 3 viên của đồng đội xuyên qua người trong 2 s (chưa có sự kiện, bên hiển thị tự đếm) | người bị bắn qua | 1 | 25 | 50% |
| `SeeHelmet`, `SeeSpeaker`, `SeeMannequin` | `SpecialRevealed`, hoặc lần đầu thấy rõ trong 25 m | người thấy trước | 3 lần đầu, sau 2 | 20 mỗi loại | 100%, sau 60% |
| `SeeGuard` | như trên, khi ông ta chưa bị động | người thấy trước, thầm | 3 | 20 | 100% |
| `HelmetOff` | `SpecialPartBroken`, Nón Bảo Hiểm | người đẩy | 2 | 6 | 90% |
| `SpeakerBroken` | `SpecialPartBroken`, Kẹo Kéo | người bắn | 2 | 6 | 90% |
| `SeeCable`, `SeePorter` | lần đầu thấy rõ trong 25 m, khi nó còn nguy hiểm | người thấy trước | 3 lần đầu, sau 2 | 30 mỗi loại | 100%, sau 60% |
| `CableCharge` | `SpecialWindup` của Câu Điện, trừ lần phóng lúc chết | người bị nhắm, không thì người gần nhất | 3, không chờ | 12 | 100% |
| `PorterWindup` | `SpecialWindup` của Gánh | người gần nhất | 3, không chờ | 12 | 100% |
| `Shocked` | `ShockArc`, chỉ mắt xích đầu, + 0,25 s | người bị giật | 1 | 30; mỗi người 45 | 80% |
| `Thrown` | `SurvivorThrown` + 0,35 s | một người bị hất | 1 | 20; mỗi người 45 | 80% |
| `BasketBroken` | `SpecialPartBroken` của Gánh, thúng thứ nhất | người bắn vỡ | 2 | 60 | 70% |
| `BasketsGone` | thúng thứ hai, khi Gánh còn sống | người bắn vỡ | 2 | 60 | 100% |
| `CableDead`, `PorterDead` | `SpecialKilled` + 0,7 s | người hạ | 1 | 90 mỗi loại | 60% |
| **Đồng đội** | | | | | |
| `Downed` | `SurvivorDowned` | đồng đội gần nhất | 3 | 3 | 100% |
| `HelpMe` | gục được 2,5 s, rồi mỗi 9 s | người gục | 2 | mỗi người 9 | 100% |
| `Reviving` | `ReviveStarted` | người cứu | 2 | 6 | 80% |
| `Revived` | `SurvivorRevived` | người cứu | 1 | 10 | 50% |
| `Thanks` | `SurvivorRevived` + 1,2 s, hoặc `Healed` nhờ người khác | người được cứu | 1 | 10 | 70% |
| `HealingYou` | `HealStarted` cho người khác | người băng | 1 | 15 | 80% |
| `MateDied` | `SurvivorDied` + 1 s | đồng đội gần nhất | 3 | 5 | 100% |
| `LastAlive` | chỉ còn một người Khỏe | người đó | 3 | 1 lần mỗi chặng | 100% |
| `Answer` | 0,3 s sau câu `_ToN` | SN, còn Khỏe, trong 20 m | 1 | 10 | 80% |
| **Đồ đạc, đường đi** | | | | | |
| `FoundAmmo`, `FoundMedkit` | `PickupTaken` | người nhặt | 0 | 30 | 45% |
| `GateOpening` | `GateActivated` + 1 s | người bấm | 2 | 1 lần mỗi cổng | 100% |
| `CabinetOpen` | `CabinetOpened` | người mở | 0 | 20 | 70% |
| `CardPicked` | `CardTaken` | người nhận | 0 | 20 | 50% |
| `HoldTheLine` | `StageHoldStarted`, và đợt cuối của điểm giữ | người đứng giữa đội nhất | 2 | 30 | 80% |
| `AlmostThere` | điểm giữ còn 15 s | người đứng giữa đội nhất | 2 | 1 lần mỗi chặng | 100% |
| `SafeRoom` | sau `SafeDoorOpened` | người vào đầu tiên | 1 | 1 lần mỗi chặng | 100% |
| `CloseTheDoor` | từ 3 người đã vào mà cửa còn mở | người gần cửa nhất | 2 | 8 | 100% |
| `RouteChoice` | `RouteVoteStarted` + 2 s | bất kỳ | 0 | 1 lần mỗi phòng | 100% |
| `RadioFound` | người đầu tiên cách bộ đàm 10 m | người đó | 1 | 1 lần | 100% |
| `RescueHere` | `RescueArrived`, sau `RadioArrive` | người gần xe nhất | 3 | 1 lần | 100% |
| `RunToIt` | 4 s sau `RescueHere`, còn người Khỏe ngoài vùng xe | người gần xe nhất | 3 | 8 | 100% |
| **Lúc yên** | | | | | |
| `Relief` | `PacingChanged` sang Nghỉ + 1,5 s | bất kỳ | 1 | 40 | 80% |
| `QuietNow` | Nghỉ đã 8 s, không có zombie trong 20 m | bất kỳ | 0 | 45 | 50% |
| `Joke` | Nghỉ đã 14 s hoặc trong phòng an toàn, không ai đang gục | bất kỳ | 0 | 75 | 45% |
| **Trùm, người sống nói** | | | | | |
| `SeeShowman` | ngay khi `Greeting` dứt | hai người, lần lượt | 3 | 1 lần | 100% |
| `BossLure` | `WhistleBlown` khi trùm trên sân | người thổi còi | 2 | 12 | 70% |
| `BossSwitch` | trùm bước vào vòng đèn chưa có điện | người gần cầu dao đó nhất | 3 | 6 | 100% |
| `BossShoot` | `BossShorted` + 0,5 s | người gần trùm nhất | 3 | mỗi lần chập một câu | 100% |
| `BossLidded` | 8 viên trúng loa lúc trùm không khựng | người đứng gần người bắn | 2 | 20 | 100% |
| `BossEnraged` | sau câu `Rage` | một người | 2 | mỗi câu `Rage` một lần | 100% |
| `BossDead` | `BossKilled` + 3,5 s | hai người lần lượt, Vinh trước | 3 | 1 lần | 100% |
| **Loa phường, bộ đàm** | | | | | |
| `Announce` | các mốc ở mục 3 | | 2 | 1 lần mỗi câu | 100% |
| `RadioAnswer` | `RescueCalled` + 0,2 s; có trùm: chỉ câu 02; không trùm: 01 rồi 02 | | 3 | 1 lần | 100% |
| `RadioWait` | 01 chỉ khi có trùm: `BossArrived` + 0,5 s; 02 khi chờ quá 40 s | | 2 | 1 lần mỗi câu | 100% |
| `RadioHalf` | nửa thời gian chờ; có trùm: 10 s sau khi vỡ loa thứ nhất | | 1 | 1 lần | 100% |
| `RadioNear` | còn 20 s; có trùm: 10 s sau khi vỡ loa thứ hai | | 2 | 1 lần | 100% |
| `RadioArrive` | `RescueArrived` | | 3 | 1 lần | 100% |
| `RadioLost` | `MatchEnded` khi thua | | 3 | 1 lần | 100% |
| **Bầu Sô** | | | | | |
| `Greeting` | ngay khi `RadioWait` 01 dứt | | 3 | 1 lần | 100% |
| `Taunt` | đang theo một người; câu 03 chỉ ngay sau `BossLure` của Bảy, Linh, Vinh | | 1 | 14 | 60% |
| `Lottery` | đang đi | | 1 | 28 | 70% |
| `LureVoice` | 5 s không ai gây tiếng động; câu 01, 02, 03 cần Tâm, Khoa, Bảy còn sống | | 1 | 25 | 80% |
| `Hurt` | `BossShorted` | | 3 | mỗi lần chập một câu | 100% |
| `SpeakerDown` | `BossSpeakerBroken` thứ nhất và thứ hai | | 3 | mỗi loa một câu | 100% |
| `Rage` | 0,5 s sau khi câu `SpeakerDown` dứt | | 3 | mỗi loa một câu | 100% |
| `Chorus` | `BossChorus` | | 2 | theo nhịp điệp khúc | 100% |
| `Death` | `BossKilled` | | 3 | 1 lần | 100% |
| **Câu nhanh (bản 5.5)** | | | | | |
| `QuickGo`, `QuickWait`, `QuickFollow`, `QuickCareful`, `QuickMedkit`, `QuickThanks`, `QuickSorry`, `QuickQuiet` | người chơi chọn trong vòng câu nhanh | nhân vật của người đó, nói nhỏ | không tranh lượt với ai | mỗi người 2 | 100% |

**Trình tự vào trùm**, khớp `BossConfig` hiện tại (trùm vào sân 4 s sau khi gọi xe, đứng vặn nhạc 3 s, điệp khúc đầu ở giây 19): giây 0,2 `RadioAnswer` 02 → giây 4,5 `RadioWait` 01, chị trực nghe thấy nhạc qua bộ đàm → khoảng giây 9 `Greeting` → khoảng giây 13 `SeeShowman` hai người → giây 19 `Chorus`.
**Trình tự kết**: `Death` → 3,5 s sau là `BossDead` → giây 7 xe tới, `RadioArrive` → `RescueHere` → `RunToIt`.

## 6. Cho ghế tạo tiếng
- `tone` luôn mở đầu bằng mức giọng: **thầm, nói, gọi, hét**, rồi tới sắc thái. `say` không có thẻ biểu cảm, để còn so được với bản chép lời.
- Cắt lặng đầu câu: mẫu thử của Supertonic 3 im 0,35–0,66 s trước tiếng đầu tiên, câu gọi trong trận sẽ nghe trễ.
- Điểm bắt đầu cho tốc độ: câu gọi trong trận 1,25–1,4; câu đùa, lúc yên 1,15–1,25; bộ đàm 1,1; loa phường 1,05; Bầu Sô 1,0. Đã thử 18 câu ở các tốc độ này, sau khi cắt lặng đều dưới `maxSeconds`. Chỉ mới đo độ dài, chưa kiểm máy đọc có đủ chữ không.
- Máy đọc sót hay sai chữ thì thêm, bớt dấu phẩy trong `say`; muốn viết khác âm thì khai thêm vào `SPOKEN` trong script kiểm. Không đổi `text`, `id`.
- Gợi ý giọng, xếp theo cao độ đo được, **chưa ai nghe**: Tâm M3, Hạnh F5, Khoa M1, Bảy M5, Linh F2, Vinh M4 (cao thêm 1–2 nửa cung), cô Mận F3, bộ đàm F4, Bầu Sô M2.

## 7. Ghi chú khi dịch
- "Thay băng!" (Hạnh): băng vết thương và băng đạn. "Sắp hết thuốc rồi đấy!": thuốc men và thuốc súng.
- "Ai canh đấy?" (Hạnh): "canh" vừa lặp âm ma-nơ-**canh**, vừa là lệnh phải có người nhìn chừng nó.
- "Đúng hàng nghĩa địa" (Vinh): tiếng lóng chỉ đồ cũ nhập về, và nghĩa địa thật.
- "Chốt đơn!", "Ai chốt?", "Y như mới bóc tem" (Linh): tiếng rao bán hàng qua mạng.
- "Số không!" (Bầu Sô): lồng lô tô không có số 0, nên nghe là biết có chuyện.
- Tên hai con mới: Câu Điện là "Live Wire" (nam, "he"), Gánh là "Shoulder Pole" (nữ, "she"). Bản Việt để Tâm gọi cả hai là "hắn", kiểu miền Trung không phân biệt nam nữ.
- "Tất cả tránh ra! Sốc điện!" (Hạnh): câu hô trước khi sốc tim. "Điện tim phẳng! Lần này thật!" (Khoa): bác sĩ da liễu từng mất một bệnh nhân ở phòng cấp cứu.
- "Khỏi câu trộm điện chợ nữa!" (Bảy): "câu điện" là câu móc trộm điện, nên tên con này đã là một câu chửi.
- Câu nhanh: câu 01 của mỗi ý là câu trơn để ai cũng hiểu ngay, câu 02 có tính người nói. "Coi chừng có hàng giả" (Linh): hàng nhái, và ma-nơ-canh giả người. "Thắng lại", "xì nhớt" (Vinh): chữ của thợ xe. "Chưa cho xuất viện" (Hạnh): coi cả đội là bệnh nhân.
- Năm câu rao lô tô là lục bát tự viết, vần ở chữ thứ sáu, kết bằng con số. Bản dịch nên giữ vần và giữ con số.

## 8. Chỗ còn mở
- `BossLidded` chưa được định nghĩa ở đâu. Đang hiểu là "loa chưa chập, bắn chỉ phí đạn"; nếu nghĩa khác thì đổi 4 câu.
- Các câu về người gục, người chết không gọi tên, vì hợp đồng không có trường cho người đích. Muốn có "Chú Bảy gục rồi!" thì thêm khoảng 30 câu.
