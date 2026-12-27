# Lý do quay lại (viết cho bản 5.1, số theo bản 5.5)

Nền: `04-game-design.md` mục 5 và 8.2. Tên trường lấy từ `Sim/Config` của xưởng `run`. Áp cho **Chuyến Đêm** (lượt 4 chặng); trận nhanh luôn là Đêm Thường, đủ mọi lá (15 lá, từ 5.5 là 24). Không chỉ số vĩnh viễn, không tiền, không chuỗi ngày.

**Một chỗ áp duy nhất**: `RunVariant { byte Difficulty; uint CardPool }` và hàm thuần `RunVariant.Apply(MatchConfig goc)` trong `Sim/Run/` (setter là `internal`). Hàm trả về **bản sao**, không sửa asset; áp hai lần từ cùng cấu hình gốc phải ra cùng kết quả. Màn rút thẻ mở đầu, `MatchSimulation` và máy khách đều dùng bản đã áp. `RulesHash` và `contentHash` vẫn băm cấu hình **gốc**.

## 1. Ba độ khó
| Trường | Dạo Đêm (0) | Đêm Thường (1) | Thức Trắng (2) | Cách áp |
|---|---|---|---|---|
| `Roguelite.spawnMultiplier` | 0.92 | 1.15 | 1.265 | nhân ×0.8 / ×1 / ×1.1 |
| `Run.stages[0..3].specialBudget` | 4, 7, 11, 4 | 6, 12, 18, 6 | 8, 17, 25, 8 | nhân ×0.6 / ×1 / ×1.4, làm tròn gần nhất |
| `Run.stages[0..3].maxAlive` | giữ | 100, 110, 120, 90 | 115, 126, 138, 103 | nhân ×1.15, bỏ phần lẻ, chặn ở `Director.hardMaxAlive` |
| `Run.safeAmmoShare` | 1.0 | 0.85 | 0.5 | thay |
| `Run.stages[0..3].wayZombies` | 176, 160, 168, 56 | 220, 200, 210, 70 | 242, 220, 231, 77 | nhân ×0.8 / ×1 / ×1.1, làm tròn gần nhất |
| `Boss.chorusSize[0..2]` | 35, 44, 53 | 36, 45, 54 | 43, 54, 65 | nhân ×0.98 / ×1 / ×1.2 (`chorusScale`), làm tròn gần nhất; ở cuối chuyến còn nhân `runChorusScale` 1.04 |
| `Specials.Helmet` / `Mannequin` / `Guard` / `Cable` / `Porter` `.windupSeconds` | 0.585 / 0.65 / 1.95 / 1.56 / 0.91 | 0.45 / 0.5 / 1.5 / 1.2 / 0.7 | giữ | nhân ×1.3; bật "Báo trước lâu hơn" thì nhân thêm ×1.5 ở mức nào cũng vậy (5.5) |
| `Boss.waveWarningSeconds` | 0.91 | 0.7 | giữ | nhân ×1.3 |
| **Mục tiêu thắng, 6 bot** | **50–70%** | **20–40%** | **0–15%** | đo, không áp |

- Bảng ghi số theo cấu hình hiện tại; code phải **nhân từ cấu hình gốc**, không chép số. Mức 1 không đổi trường nào.
- Không đụng `Specials.budget` (đổi số lần lặp công thức đêm), `Director.humanCountSpawnMultiplier` (nhân đôi lên dàn đồng ca), máu và sát thương zombie. `maxAlive` phải tăng ở mức 2, nếu không trần số con sẽ nuốt phần ×1.1.
- **Khóa**: Dạo Đêm và Đêm Thường mở sẵn. Màn chọn kiểu đêm để sẵn Dạo Đêm cho tới chuyến thắng đầu tiên, sau đó để sẵn mức chơi gần nhất. Thức Trắng mở khi thắng Đêm Thường một lần: `MatchEnded` với `Result = Won` lúc mình đang điều khiển một nhân vật. Tính cả phòng nhiều người, Chuyến Hôm Nay và lượt tập.
- **Phòng**: chủ phòng chọn; chỉ chủ phòng cần đã mở khóa. Mọi người thấy mức trước khi vào. Không đổi mức giữa lượt; Chơi tiếp dùng mức đã lưu.
- **[ĐO]** bản 5.5, 6 bot, 27/12/2026: Dạo Đêm 114/160 (71%), Đêm Thường 124/320 (39%), Thức Trắng 28/320 (9%); chuyến thắng dài 24–30 phút. Dạo Đêm nhỉnh hơn khung nhưng dưới trần 80%. Chỉnh tiếp thì dùng `Boss.runChorusScale` cho cả ba mức, `chorusScale` cho riêng một mức.

## 2. Chuyến Hôm Nay
- **Seed** = FNV-1a 64 bit của chuỗi ASCII `yyyymmdd|N`. Ngày = `UtcNow + 7 giờ`. N = hằng `RunContent.Version`, bắt đầu từ 1, tăng tay khi đổi mảnh màn, thẻ hoặc cấu hình; bản 5.5 là 3. Vectơ kiểm: `20261227|1` → `36627a8ab383e570`; `20261228|1` → `d860538a7ea0f07d`; `20261228|3` → `d860518a7ea0ed17`.
- **Luật**: chơi một mình với 5 bot, Đêm Thường, **đủ mọi lá bất kể đã mở khóa gì** (15 lá, từ 5.5 là 24). Cùng ngày và cùng N thì cùng bản đồ, dấu đường, kế hoạch zombie đặc biệt, dãy thẻ, và cùng một nghề (5.5, `DailyRun.JobOf`; cả hai lá của nghề đó đều chọn được). Ngày chốt lúc bấm Bắt đầu; qua nửa đêm vẫn tính cho ngày đó.
- **Một lượt tính điểm mỗi ngày**: bấm Bắt đầu là ghi ngay một dòng 0 điểm rồi mới tải màn. Mỗi `StageEnded` cập nhật dòng; `MatchEnded` hoặc thoát giữa chặng thì chốt. Máy sập vẫn còn điểm của chặng trước.
- **Chơi tiếp** giữa hai chặng: tệp riêng `run-daily.json` (thêm một `RunSaveStore`), không đè lượt thường. Tiếp được cả khi đã sang ngày mới. Nếu tệp hỏng hoặc khác phiên bản thì chốt dòng ở điểm đang có. Nút "Bỏ, sang hôm nay" xóa tệp và chốt dòng cũ ở điểm đang có, chưa dùng lượt của hôm nay.
- **Tập**: sau khi dùng lượt tính điểm, cùng seed, không giới hạn, không lưu giữa chặng, không vào bảng; cuối lượt vẫn hiện điểm kèm nhãn "Tập". Bản 5.1 chỉ tập được ngày hôm nay; ngày cũ (GD 5.2) để sau, vì seed đổi theo N nên có thể không còn đúng chuyến của ngày đó.
- **Đồng hồ máy đổi**: chỉ xét "ngày này đã có dòng chưa". Có rồi thì là lượt tập, chưa có thì là lượt tính điểm. Không chặn, không cảnh báo, vì bảng chỉ nằm trên máy.

**Điểm** (nguyên, không dưới 0) = 1.000 × chặng đã qua + 200 × người lên xe + 50 × đặc biệt hạ đúng cách + 2 × giây dư − 50 × lần gục.
| Thành phần | Lấy từ |
|---|---|
| Chặng đã qua | số lần `Result = StageCleared`; thắng thì là 4 |
| Người lên xe | `MatchState.EscapedCount`, chỉ khi thắng |
| Đặc biệt hạ đúng cách | số `SpecialKilled` có `Param2 = 1` của cả đội, cộng dồn vào dòng điểm sau mỗi chặng |
| Giây dư | `max(0, 1800 − tổng Elapsed)`, bỏ phần lẻ, chỉ khi thắng (`RunCarry.Elapsed` + `MatchState.Elapsed` của chặng cuối) |
| Lần gục | tổng `SurvivorStats.TimesDowned` của 6 nhân vật (số này đã cộng dồn qua các chặng) |

Sửa so với GD 5.2: 5 → **50** điểm mỗi con đặc biệt; với 5 điểm thì hạ đúng cách gần như không đáng kể so với một lần gục.

**Bảng trên máy**: 30 ngày mới nhất, xếp theo ngày; cột ngày, điểm, chặng, kết quả, thời gian, lần gục; đánh dấu điểm cao nhất. **Trạng thái cho UI**: chưa chơi · đang dở (Chơi tiếp) · đã chốt (hiện điểm, nút Tập) · chưa có dòng nào.

**Giờ trong game lúc kết thúc** (mọi Chuyến Đêm, chỉ để hiển thị) = giờ đầu + (giờ cuối − giờ đầu) × `min(1, t / T)`, bỏ phần lẻ phút; t = `MatchState.Elapsed` của chặng đang chơi. Chặng 1: 22:00–23:30, T = 360 s; chặng 2: 23:45–01:30, 375 s; chặng 3: 01:45–03:45, 390 s; chặng 4: 04:00–05:00, 500 s.

## 3. Mở khóa theo chiều rộng
**Mở sẵn 11 lá**: cá nhân C01, C04, C06, C07, C08, C12, C13, C15; đội Đ1, Đ2, Đ5. Thẻ đội không khóa vì mỗi lần mời cần đủ 3 lá, mà chỉ có đúng 3 lá. Từ 5.5 có thêm chín lá, cả chín đều khóa: 11 lá mở sẵn trong 24, và ba lá đội mở sẵn vẫn đủ một lần mời.

| Lá khóa | Thử thách (cộng dồn qua mọi lượt) | Đo bằng |
|---|---|---|
| C03 Ném Vung | Bấm F đẩy rơi 5 cái mũ của zombie Nón Bảo Hiểm (đổi 27/12) | `SurvivorStats.HelmetsKnocked` |
| C02 Bắt Nhịp | Bắn vỡ 3 cục loa của zombie đeo loa | `SurvivorStats.SpeakersBroken` |
| C14 Năm Viên Cuối | Hạ 120 zombie bằng phát trúng đầu | `SurvivorStats.Headshots` |
| C05 Bịt Nòng | Hạ 150 zombie ở khoảng cách dưới 8 m | sự kiện `ZombieKilled`: `ActorId` là mình, `Value` < 8 |
| C09 Đỡ Hộ (5.5) | Cứu đồng đội gục dậy 10 lần | `ChallengeKind.Revives` |
| C10 Máu Nóng (5.5) | Hạ 40 zombie khi dưới 30 máu | `ChallengeKind.HurtKills` |
| C11 Chưa Xong Đâu (5.5) | Hạ 10 zombie trong lúc đang gục | `ChallengeKind.DownedKills` |
| C16 Đèn Soi (5.5) | Canh Ma-nơ-canh tổng cộng 60 giây | `ChallengeKind.WatchSeconds` |
| Đ3 Mở Vội (5.5) | Cùng đội mở 8 cánh cổng hoặc cầu dao | `ChallengeKind.Gates` |
| Đ4 Kẻng Báo (5.5) | Hạ 12 zombie đặc biệt | `ChallengeKind.Specials` |
| Đ6 Loa Mồi (5.5) | Bắn vỡ 5 cục loa của Kẹo Kéo | `ChallengeKind.Speakers`, chung số đếm với C02 |
| Đ7 Mối Quen (5.5) | Nhặt 30 túi cứu thương, hộp đạn hoặc súng | `ChallengeKind.Finds` |
| Đ8 Xả Kho (5.5) | Còn đứng vững khi đội giữ xong 6 điểm giữ | `ChallengeKind.Stands` |

- **Của ai**: chỉ đếm phần tăng khi mình đang điều khiển nhân vật; lấy lại mốc lúc vào chặng và khi `BodyTaken` đổi nhân vật, để không nhận công của bot. Đếm ở mọi độ khó, phòng, trận nhanh và lượt tập. Không đếm khi chạy `-gz-*` hoặc tự chơi.
- **Khi nào**: ghi tiến độ khi `StageEnded`, `MatchEnded` hoặc thoát trận. Lá vừa mở báo ở màn kết quả và dùng từ **lượt sau**; không đổi bộ thẻ giữa lượt.
- **Chơi mạng: dùng bộ thẻ của chủ phòng cho cả đội.** Lý do: chủ phòng là máy quyết định, chỉ gửi một mặt nạ bit và mọi máy rút ra cùng dãy thẻ. Khách vẫn cộng tiến độ thử thách vào hồ sơ của mình; phòng ghi "Dùng bộ thẻ của chủ phòng" (đổi 27/12).
- `CardPool` dùng bit của `CardOffers.Bit`. `Apply` chỉ **tắt** lá ngoài mặt nạ, không bật lá mà cấu hình gốc đang tắt.
- Ngưỡng là số khởi điểm. Mục tiêu: người mới mở lá đầu trong 1–2 lượt, đủ 4 lá đầu trong 5–8 lượt. Chín lá của 5.5 cần bao nhiêu lượt thì chưa đo: tiến độ không tính cho bot, nên chỉ có số khi người thật chơi.
- **Lá thứ hai của nghề (5.5):** thắng một chuyến bằng nghề nào thì mở lá thứ hai của nghề đó, ở mọi kiểu đêm và cả Chuyến Hôm Nay; Trận nhanh không tính. Lá nghề dùng được kể cả khi còn khóa trong Bộ thẻ.

## 4. `profile.json`
Nằm cạnh `settings.json`, đọc ghi theo mẫu `SettingsStore` (ghi qua `.tmp` rồi `File.Replace`; trường sai về mặc định kèm cảnh báo; chạy tự động thì đường dẫn null, không đọc không ghi). Tệp hỏng hẳn: đổi tên thành `profile.bad.json` rồi tạo mới.

| Trường | Kiểu, mặc định | Ghi chú |
|---|---|---|
| `format` | int, 1 | |
| `lastDifficulty` | int, 1 | mức đã khóa thì về 1 |
| `wins` | int[3], 0 | theo mức; Thức Trắng mở khi `wins[1]` ≥ 1 |
| `helmetsKnocked`, `speakersBroken`, `headshots`, `closeKills` | int, 0 | lá mở được **suy ra** từ số này, không lưu cờ riêng |
| `revives`, `hurtKills`, `downedKills`, `watchSeconds`, `gatesOpened`, `specialsKilled`, `itemsFound`, `standsHeld` (5.5) | int, 0 | như trên; hồ sơ cũ thiếu các dòng này vẫn là hồ sơ lành |
| `jobWins` (5.5) | int[6], 0 | số chuyến thắng theo nhân vật; lá thứ hai của nghề mở khi ≥ 1 |
| `lastJob`, `lastSecond` (5.5) | int, 0; bool, false | nghề và lá chọn lần trước, để sẵn cho lần sau |
| `cardsSeen` | uint, 0 | bit như `CardOffers.Bit`; lá đã mở mà chưa có bit thì hiện tem "MỚI". Hồ sơ mới: đặt sẵn 11 lá đầu là đã xem. Chỉ để hiển thị |
| `daily[]` | tối đa 30 dòng | `day` (int yyyymmdd), `version`, `score`, `stages`, `escaped`, `countered`, `downs`, `seconds`, `won`, `closed` |

## Cần thêm trong code (không cần loại sự kiện mới)
| Chỗ | Thêm |
|---|---|
| `RunCarry`, `RunRules.IsValid` | `Difficulty` (0–2), `CardPool` (≥ 3 lá cá nhân và 3 lá đội); tăng `RunSaveStore.Format` (bản 5.5 là 3), tệp cũ coi như không có lượt |
| Tin vào phòng và tin sang chặng | `RunVariant`, gửi trước khi máy khách tải màn; tăng `NetProtocol.Version` |
| `RunContent.Version` | hằng số 1; bản 5.5 là 3 |

## 5. Tiêu chí nghiệm thu
| Mã | Kiểm bằng máy |
|---|---|
| RP-01 | `Apply` mức 0, 1, 2 cho đúng bảng mục 1, qua `ConfigValidator.Validate`, cấu hình gốc không đổi (băm trước = sau); mức 1 đủ thẻ cho cùng băm với gốc |
| RP-02 | Cùng seed, mức, bộ thẻ và input: hai lần chạy ra cùng trạng thái cuối, ở cả 3 mức |
| RP-03 | 6 bot, 120 seed mỗi mức: tỉ lệ thắng nằm trong khung mục 1 và mức dễ hơn luôn cao hơn ít nhất 10 điểm phần trăm |
| RP-04 | Thức Trắng khóa khi `wins[1]` = 0, mở ngay sau một `Won` ở mức 1; thắng mức 0 không mở |
| RP-05 | Máy khách vào phòng mức 0 và mức 2, gồm cả vào giữa trận, có cùng băm cấu hình đã áp như chủ phòng |
| RP-06 | Lưu rồi Chơi tiếp giữ nguyên mức và bộ thẻ, kể cả khi hồ sơ vừa mở thêm lá |
| RP-07 | Seed khớp các vectơ ở mục 2; 16:59:59 UTC và 17:00:00 UTC cho hai ngày khác nhau |
| RP-08 | Hai hồ sơ khác nhau cùng ngày cho cùng `StagePlan` 4 chặng, cùng `SpecialPlan`, cùng dãy lời mời khi chọn giống nhau |
| RP-09 | Bấm Bắt đầu rồi tắt tiến trình: mở lại thấy dòng của hôm nay, lần sau là lượt tập và không đổi dòng đó |
| RP-10 | Thắng, 5 người lên xe, 6 đặc biệt đúng cách, 1.590,4 giây, 8 lần gục → **5.318** điểm; thua ở chặng 2 với 0 đặc biệt, 3 lần gục → **850** |
| RP-11 | Lùi rồi tiến đồng hồ: không lỗi, mỗi ngày đúng một dòng, không quá 30 dòng |
| RP-12 | Hồ sơ mới: đúng 11 lá; 1.000 seed × 4 lượt rút, mỗi lời mời đủ 3 lá khác nhau và không có lá khóa |
| RP-13 | Mỗi thử thách: thiếu 1 thì còn khóa, đủ thì mở; công của bot trước và sau `BodyTaken` không được tính |
| RP-14 | Khách đủ mọi lá vào phòng của chủ 11 lá: không lời mời nào có lá còn khóa của chủ (C02, C03, C05, C14, từ 5.5 thêm chín lá mới); thử thách của khách vẫn tăng |
| RP-15 | `profile.json` thiếu trường, sai kiểu, hỏng hẳn hoặc chỉ đọc: game vẫn vào menu; chạy `-gz-*` không tạo và không sửa tệp |
