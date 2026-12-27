GUARD SẴN SÀNG GỘP

Ghế G, xưởng `.tmp/ws/run` (đường dẫn dưới `Assets/GameZombie/Scripts/` nếu không ghi khác). Mọi số dưới đây đo ngoài Unity. **Chưa mở lần nào trong Unity.**

## Đã bật trong asset (`Config/CFG_Cards.asset`, `CFG_Specials.asset`, sửa tay)
C02–C06 `enabled: 1`; `Guard.maxAlive: 1`, `guards: 1` ở đêm 0, 1, 3 (Ông Gác thay ba mũ nồi). Mặc định trong mã vẫn tắt. Muốn tắt lại: đặt các số đó về 0. Trùm và chuyến đi do T, C bật.

## Nghiệm thu
| Mã | Kết quả |
|---|---|
| GT-01 | 100 trận màn thật: 92% không xong còi (QA đo riêng: 50/50 khi 5 bot thấy ông ta); đẩy ngắt còi 100%; không lần nào gọi lại trong 25 s |
| GT-02 | `MarkTests` đạt; QA: 81/90 bot đổi mục tiêu ≤ 0,5 s (9 lần còn lại bị tường che), 10/10 không bỏ người đang cứu |
| GT-03 | Test luật, giá, trần đạt; QA 23/23. 300 seed, bỏ từng lá: C02 −2,7, C03 +4,7, C04 +0,3, C05 +1,7, C06 +5,7 điểm (trần 15) |
| Tắt khóa | Băm trùng nền: 200 trận tắt roguelite, 20 trận bật (nền = `run-base` + các chỉnh cân bằng lead đã duyệt) |
| EditMode ngoài Unity | 612 đạt, 2 trượt: một cần GameObject thật, một là `StageFlowTests.ARoadKeepsItsPromise` của C (đường cong chặng vừa đổi 120 → 300 s) |
| Giao diện với DLL Unity thật | `BossHudTests` 7/7, `RogueHudTests` 8/8, `InterfaceTests` 20 và `CardBoardTests` 14 đạt (5 test còn lại cần engine) |
| Biên dịch bằng csc của Unity | 7 assembly, 0 lỗi |

Phải chạy trong Unity: `InterfaceFlowTests.Boss.cs` (5 lượt PlayMode mới: thanh trùm ở 1080p và 720p, câu nhắc cầu dao, còi Ông Gác, dấu sau lưng) và ảnh `R-10*`, `R-11*`, `R-12*` của `UiTour`. Bố cục mới chỉ kiểm bằng hình vẽ thử `.tmp/run-g/mock/*.png`: mọi thứ kết thúc ở y 248/1080, tâm ngắm trống.

## Tệp mới
Sim: `Specials/GuardAbility`, `Survivors/{LidSystem,MarkSystem,MarkContracts}`, `Bots/{BotGuardWatch,BotLid}`. Giao diện: `UI/{BossGuide,UiText.Boss}`, `UI/Hud/{BossPanel,AlertPanel.Boss,MarkerLayer.Boss}`, `Automation/UiTour.Boss`. Test: `Cards/{CardKit,CardRuleTests,LoudAndQuietCardTests}`, `Specials/{GuardTests,BotGuardTests,BotNewCardTests,Interface/BossHudTests}`, `MarkTests`, `PlayMode/InterfaceFlowTests.Boss`. Hình `UI/Cards/T_Card_C02–C06`, `UI/Boss/*`; USS nối thêm ở cuối.
Sửa: `CardConfig`, `SpecialConfig`, `CardRules`, `CardSystem`, `WeaponSystem`, `DamageService`, `VoiceNoise`, `WhistleSystem`, `SpecialPlan`, `SpecialSystem`, `BotBrain`, `BotGunner`, `BotCardUse`, các tệp HUD, `PlayerControls` (chuột giữa).

## Đã thêm vào tệp của T
- `Director/SpecialDirector.PlaceMannequins`: đặt Ông Gác theo `Layout.LiveGuards`. `SpecialDirector.CountBig`: đang tuần thì không tính là con lớn.
- `Director/PacingSystem.Tick`: trước `_queue.Tick(dt)`, lấy số zombie còi gọi (`ZombieHorde.TakeCalled`) và xếp một lệnh `SpawnKind.Horde`.
- `Bots/BotRoles.StanceOf`: `case Guard`. `Zombies/ZombiePerception.Look`, `NearestCandidate`: bỏ qua người đang nín thở (C06).
- Trong tệp của tôi, giúp T: `SurvivorMovement.Thrown`, `LifeSystem.EnterDowned` xóa `Push`, `PushLeft` khi hết cú hất hoặc gục (trước đó còn sót 1e-8 làm C06 hỏng).

## Quyết định thiết kế nên biết
- Chữ của C02–C06 và HUD trùm chưa có trong `04-ui-spec.md`; bản đang dùng ở `UiText.Cards.cs`, `UiText.Boss.cs`.
- Tiếng súng, tiếng chân chỉ làm Ông Gác ngoái nhìn; giọng nói, còi, ánh đèn mới làm lộ. Có người thật còn sống thì bot không bao giờ tự bắn ông ta trước.
- Đèn soi 40° vì chùm sáng trong hình là 36°. "Phát đầu" của C04 tính mọi vùng trúng. 16 m của dấu hô đo từ người hô.
- Đang thấy trùm thì không vẽ dấu đè lên người hắn (che cục loa). Vật ở sau lưng luôn ghim ở mép dưới.

## Việc hở
- A: tiếng chân người có C04 và súng của người có C05 nên nhỏ hơn. H: chưa có hình cái nồi bay (`LidThrown`: Position = tay, Direction = tới chỗ rơi, Value = số giây).
- Cân bằng: năm lá mới làm đội 6 bot yếu đi. Trận nhanh màn thật, 200 seed: đủ 15 lá thắng 36%, chỉ 10 lá cũ thắng 50% (lệch 14 điểm, tức khoảng 28 trận trong 200). T và C nên đo chuyến với bộ 15 lá trong asset; bản 5.1 mở sẵn 11 lá nên phải đo thêm bộ đó.
