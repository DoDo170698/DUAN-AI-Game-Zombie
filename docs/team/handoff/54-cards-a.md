# 5.4: bốn thẻ cá nhân C09 Đỡ Hộ, C10 Máu Nóng, C11 Chưa Xong Đâu, C16 Đèn Soi
Ghế A. Bản sao `.tmp/ws/cards-a`, gốc `.tmp/ws/base-53`. Lần sửa mã cuối: 13:39 ngày 27/12.

**Trạng thái 14:36: XONG. Mã, chữ, test, số cân bằng đều đã có; lead đã gộp vào `next` lúc 13:45 (58 trên 59 tệp của tôi trong `next` trùng từng byte với bản gộp thử của tôi; `Flashlight.cs` có đủ phần của phim lẫn của C16). Từ lúc đó tôi không sửa mã nào nữa.**

## Gộp
- `CardId`, `NetProtocol.Version = 11`: cùng một dòng như lead đã chốt.
- `CardConfig._cards` và `CFG_Cards.asset`: thẻ của tôi nằm **đúng chỗ theo số** (C09, C10, C11 sau C08; C16 sau C15). `_unlocks`: bốn dòng của tôi ở **đầu** danh sách.
- Gộp ba chiều với `cards-b` (13:43): 22 tệp chỉ tôi đổi, 33 tệp chỉ ghế C đổi, 37 tệp gộp. **Chỉ bốn tệp xung đột, lấy khúc của `cards-a`** (đã ghi gồm cả phần của cards-b): `Sim/Cards/CardUnlocks.cs`, `Client/Automation/UiTour.Replay.cs`, `Tests/EditMode/ReplayTextTests.cs`, `Tests/PlayMode/InterfaceFlowTests.Replay.cs` (số ghi sẵn cho **đủ 24 thẻ**: 11/24 mở, 13 khóa, huy hiệu 13, lưới 8 cột).
- **Chép kèm hình**: `T_Card_{C09,C10,C11,C16}.png` và `.meta` từ `.tmp/art/cards/` vào `UI/Cards/`; `GameZombie.uss` đã trỏ tới.
- **Khi gộp `spec`**: tôi gộp thử (`.tmp/cards-a/trymerge2.py`, ra `.tmp/ws/cards-abt-try`), chạm nhau tám chỗ. `DamageService`: lấy dòng C04 của `spec` (có `Shock`), giữ phần `ShieldOf` … `Hurt` của tôi, nên C09 đỡ cả đòn giật và đòn quét. `SurvivorAnimator`: `Reel(yaw)`, rồi `LieDown` có thêm tham số hai tay của tôi, rồi `Tremble()`; `Gun.LeftHold = hold * Mathf.Max(…, _both) * (1f - _stagger.LetGo)`. `EventStream`: lấy bản đếm từ enum. `GameplayEvent`, `BotGunner`, `CardTextTests`, `Flashlight`: giữ cả hai bên. Còn `RogueNetTests` phải gỡ tay. Bản gộp này chưa biên dịch.

## Luật đã chốt khi viết mã
- **C09**: "người gần nhất" là đồng đội còn đứng gần chủ thẻ nhất trong 5 m. Mọi đòn của zombie và trùm vào người đó: chủ thẻ chịu nửa (làm tròn xuống), người kia chịu phần còn lại, đòn đẩy của chủ thẻ hồi ngay. Đòn đỡ hộ không chuyển tiếp cho người thứ ba; hai người cùng đỡ thì người gần hơn đỡ. Người đang gục không được đỡ (họ mất giây chờ cứu, không mất máu). Chủ thẻ có thể gục vì đỡ; bot dưới 40 HP thì thôi đỡ (`CFG_Bot.botShieldHealth`).
- **C10**: tính khi máu < 30 (cả lúc gục, máu là 0), súng lục và mã tấu không tính. Shotgun cần 4 viên bi vào đầu. Trúng mũ bảo hiểm không phải trúng đầu. Trần 60 HP áp cho mọi cách hồi: túi cứu thương, thẻ Đ1, phòng an toàn, lúc được cứu. Đang hơn 60 thì giữ nguyên, chỉ không hồi thêm.
- **C11**: gục thì giữ nguyên súng đang cầm và đổi súng được; mã tấu và súng hết sạch đạn thì vẫn chuyển sang súng lục. Có Đ5 thì cứu chủ thẻ mất 2,5 × 6/4 = 3,75 giây, để cái giá không biến mất.
- **C16**: **ngắm (ADS) là bật đèn soi**, không thêm phím mới. Đèn nòng súng vẫn sáng như cũ cho mọi người; thẻ thêm chùm soi hẹp và mạnh khi ngắm. Không chậm trùm, không tác dụng lên ma-nơ-canh còn giả làm hàng thật. Hai con mới của ghế T (Câu Điện, Gánh) tự động nằm trong luật. Ánh đèn trượt ra một chút thì mất đúng chút đó, không tính lại từ đầu. Đèn sáng thì không nín thở được (C06).
- **Tắt một thẻ**: đổi `enabled` của nó trong `Config/CFG_Cards.asset` (id 16, 17, 18, 19). Trong mã thì cả bốn mặc định tắt.

## Mở khóa (cộng dồn, BOT không tính)
C09 cứu đồng đội 10 lần · C10 hạ 40 zombie khi dưới 30 máu · C11 hạ 10 zombie khi đang gục · C16 canh ma-nơ-canh 60 giây.

## Người chơi thấy gì
- C09: lần đầu trong trận có dòng báo cho người được đỡ và người đỡ (sự kiện `HitBlocked` với `Param = 1`, `Param2` = người đỡ).
- C10: phím túi cứu thương khóa khi đã tới trần 60. C11: ô súng chính vẫn hiện lúc gục, câu nhắc đổi thành "Cứ bắn: mỗi mạng thêm giờ chờ cứu". C16: thanh trên ô thẻ chạy lùi 3 giây khi zombie đang chậm.
- C11 góc nhìn thứ ba: nằm ngửa, hai tay giữ súng dài, chống gối trái thay vì gối phải để nòng không đâm vào gối (`SurvivorAnimator`). Góc nhìn thứ nhất vốn vẽ theo súng đang cầm nên không phải sửa.

## Mạng
Thêm một trường 6 bit cho mỗi người (thời gian C16 còn lại). Gói đầy nhất trong giả định "mọi thứ mới cùng lúc" chở ít hơn một zombie: ngưỡng của `BossNetTests.TheFullestWorldFitsOnePacket` từ 150 − 8 xuống 150 − 7, cùng dòng với cards-b. **Gộp cả hai cây thì còn 6 con (144 con phải đợi): ngưỡng phải là 150 − 6**, và chạy lại sau khi gộp `spec`. Gói vẫn 1192 B, dưới mức 1200; chỉ gói đầu tiên của người mới vào là đầy tới mức đó.

## Đã chạy (số thật)
- `csc.sh cards-a` 13:39: 7/7 cụm, 0 lỗi, 2 cảnh báo cũ. Cây gộp thử `cards-ab-try` 13:43: 7/7, 0 lỗi.
- Test EditMode thuần C# trên `cards-a` 13:39: **866 đạt, 1 hỏng** (`GateAndRescueTests.RunnerStepsMatchRaisesEventsAndDetachesBrains`, hỏng từ trước vì ngoài Unity không có `GameObject`).
- Băm bước với `base-53` khi tắt cả thẻ mới (13:23): 20 trận roguelite bật và 20 trận tắt **đều trùng**.
- Test EditMode thuần C# trên cây gộp hai ghế 13:53: 879 đạt, 5 hỏng: ca cần `GameObject` ở trên, ca ngưỡng gói nói ở mục Mạng, và 3 ca `DailyRunsTests` hỏng giả vì bộ chạy chung còn giữ `RunContent.cs` của cây khác (lead đã sửa bộ chạy lúc 13:57).
- Test chữ trên cây gộp: Keys 54, ReplayText 30, CardText 21, CardBoard 21, Interface 27, Language 33, 0 trượt. (Riêng `cards-a` thì `LanguageTests` trượt 3 vì tên D3… nằm ở `cards-b`.)

## Cân bằng (6 bot, Đêm Thường, seed 1 đến 60, cùng seed với bản gốc)
| Bản | Thắng cả chuyến | Lệch so với đủ bốn thẻ | Bot có thẻ mỗi chuyến |
|---|---|---|---|
| Đủ bốn thẻ | 31/60 (52 %) | | |
| Không có cả bốn (`cb-none` của ghế C, cùng seed) | 31/60 (52 %) | 0 điểm | 0 |
| Bỏ C09 | 32/60 (53 %) | +2 điểm (95 %: −13 đến +17) | 2,35 |
| Bỏ C11 | 33/60 (55 %) | +3 điểm (95 %: −11 đến +18) | 2,52 |
| Bỏ C16 | 37/60 (62 %) | +10 điểm (95 %: −5 đến +25) | 2,28 |
| Cho bot lấy C10 (bản giao thì bot không lấy) | 24/60 (40 %) | −12 điểm (95 %: −26 đến +2) | 2,13 |

- **Không thẻ nào lệch quá 15 điểm**, nên không chỉnh số nào. 60 chuyến mỗi bên chỉ thấy được lệch lớn: sai số khoảng ±15 điểm, nên con số của C16 và C10 chưa loại trừ được một lệch thật lớn hơn 15.
- C16 lệch nhiều nhất nhưng các số phụ gần như y nhau khi có và không có thẻ: máu mất mỗi chặng 384 và 377, zombie săn cùng lúc nhiều nhất 58,0 và 57,7, Kẹo Kéo sống 22,7 và 23,7 giây. Tôi không tìm thấy đường nào để thẻ kéo thua nhiều như vậy, nên nghiêng về nhiễu. Nên xem lại một lần khi đo bản gộp có hai zombie mới; vẫn thấy thẻ kéo thua thì hạ `CardConfig.lampSeenRange` (40 m).
- C10: bản giao có `botRefuses = 1` nên trận toàn bot không đổi. Phép đo trên là ép bot lấy để thử mức nặng nhất, khoảng 2 bot mỗi chuyến.
- Kết quả từng chuyến: `.tmp/cards-a/bal/*.jsonl`; so lại bằng `python -X utf8 -I .tmp/cards-a/compare.py noC16=C16`.
- **Đêm Thường đang thắng 52 % ngay cả khi không có thẻ mới**, cao hơn mức muốn giữ 30–45 %. Theo đề bài thì chỉnh bằng hai con zombie mới và bảng `nights`.

## Cần Unity, cần mắt
- Chưa mở Unity, chưa chạy exe. Cần chạy: `TeammateBodyTests.DownedWithALongGunHoldsItWithBothHands` (mới), PlayMode `InterfaceFlowTests.Replay` (đã sửa số và thứ tự, chưa chạy).
- Nhìn: dáng gục cầm súng dài từ góc nhìn đồng đội (mới tính bằng số: tay trái tới ốp lót 0,40 đến 0,53 m, báng cách vai phải 0,07 đến 0,13 m, gối cách nòng ít nhất 0,11 m); chùm đèn C16 của mình và của đồng đội (cường độ × 2,2, góc 34°); bốn hình thẻ trên giấy.
- Chưa có tiếng cho C16 (bật đèn, zombie bị chậm) và cho đòn đỡ hộ C09: hai chỗ này hiện chỉ có hình và chữ.

## Tệp
- Mới, kèm `.meta`: `Scripts/Sim/Cards/LampSystem.cs`, `Scripts/Client/UI/Cards/UiText.Cards24.A.cs`, `Tests/EditMode/Cards/PersonalCard24Tests.cs` (37 ca).
- Sửa, Sim: `Bots/{BotBrain,BotCardUse,BotGunner}`, `Cards/{CardContracts,CardRules,CardSystem,CardUnlocks}`, `Combat/{DamageService,WeaponSystem}`, `Config/{BotConfig,CardConfig}`, `Core/GameplayEvent`, `Match/MatchSimulation`, `Run/RunRules`, `Specials/{GuardAbility,SpecialContracts}`, `Survivors/{InteractionRules,InteractionSystem,LifeSystem,SelfPrediction}`, `Zombies/{HordeData,ZombieBehaviour,ZombieHorde,ZombieLocomotion,ZombiePerception}`.
- Sửa, Net: `EventStream`, `NetProtocol`, `RogueState`, `WorldLayout`.
- Sửa, Client: `Automation/UiTour.Replay`, `Graphics/Flashlight`, `Profile/PlayerProfile`, `UI/Cards/{CardFace,UiText.Cards}`, `UI/Hud/{AlertPanel,CardRowPanel,PromptPanel,RogueHints,SelfPanels}`, `UI/UiText.Replay`, `Views/Survivors/SurvivorAnimator`.
- Sửa, khác: `Config/CFG_Cards.asset`, `UI/Uss/GameZombie.uss`, test `Cards/{CardUnlockTests,Interface/CardTextTests}`, `Net/{BossNetTests,RogueNetTests}`, `Profile/ProfileTests`, `ReplayTextTests`, `Run/{DailyRunTests,RunVariantTests}`, `TeammateBodyTests`, `PlayMode/InterfaceFlowTests.Replay`.

## Dự thảo cho `docs/HUONG-DAN-CHOI.md`, mục "Thẻ" (thay gạch đầu dòng cuối)
> - Lúc đầu có 11 trong 24 lá. Mười ba lá còn lại mở bằng thử thách: xem ở **Bộ thẻ** ngoài menu, lá nào cũng ghi phải làm gì và đã làm được bao nhiêu. Cộng dồn qua mọi trận, BOT không tính. Lá vừa mở dùng được từ chuyến sau.
> - **Đèn Soi** không có phím riêng: ngắm (chuột phải) là soi. Giữ ánh đèn trên một zombie đặc biệt 1,5 giây là nó chậm lại, nhưng đèn còn sáng thì zombie ở xa cũng thấy bạn.
