# next: cây gộp bản 5.1 (ghế C)

**NEXT SẴN SÀNG CHẠY UNITY** (27/12 04:31, chưa có `corner`)

Cây `.tmp/ws/next`, gốc `.tmp/ws/next-base` (= `run` lúc 03:14). Gộp ba chiều bằng `python -B .tmp/run-c/rain/nx.py merge <ghế> [--apply]`; chạy lại chỉ lấy phần ghế đó mới sửa.

| Ghế | Tình trạng |
|---|---|
| replay, coop, rain, rain-gfx, rain-audio, guns-gfx (04:06) | đã gộp |
| corner (T) | chờ T báo |

- `NetProtocol.Version` = 9. `RunSaveStore.Format` = 2 (của replay; mưa và vũ khí không đổi khuôn tệp lưu).
- L-24: tấm cửa trượt 0,5 s (`GateWorld.Slide`); vật cản và NavMesh vẫn đổi ngay; thêm tiếng sập lúc chạm sàn.
- L-23: zombie trong phòng khi cửa đóng thì ngã chết tại chỗ, không ai được tính công; con ngoài cửa vẫn biến mất.
- Cầm mã tấu giữ nút ngắm: máy ảnh không phóng gần nữa.
- Art, Audio: đủ như `run`, thêm 68 tệp tiếng, 3 shader mới, 2 shader sửa, mô hình hai vũ khí (bản ngày 27/12 01:28, texture cuối thay sau).

## Đã kiểm (ngoài Unity)
- 7 assembly 0 lỗi. Test: 688 đạt, 1 hỏng (`RunnerStepsMatchRaises…`, cần GameObject, hỏng từ gốc).
- 20/20 trận băm trùng `run`, roguelite bật và tắt.
- Dấu vân tay ánh sáng: 7/7 CÒN MỚI.

## Chưa kiểm
- Chưa chạy trong Unity, chưa chạy exe. Trượt cửa và ngã trong phòng chưa ai nhìn.
- Chưa đo cân bằng gộp (ba mức đêm, mưa, vũ khí mới): làm sau `corner`.

## Lượt Unity
`bash .tmp/turn-unity.sh next51 bash .tmp/next51/turn.sh overlay csc build edit play rain fpv`; mỗi bước chạy riêng được, chi tiết ở đầu tệp.
- `overlay` mới chạy thử (`--dry`), chưa ghi gì vào `rogue-gfx`: 22 tệp từ dự án chính, 283 tệp mới và 151 tệp đổi từ `next`. Tệp bị đè được cất ở `.tmp/next51/backup`.
- `rogue-gfx` có `CFG_Boss` và `CFG_Run` cũ (khóa `enabled` tắt, số cũ như `safeAmmoShare` 0,7). `overlay` thay bằng bản gọn của dự án chính; bỏ bước này thì cả lượt chạy sai số.
- `overlay` ghi sổ giấy phép của `rogue-gfx` = sổ chính cộng hai dòng ở mục DÒNG SỔ.

## DÒNG SỔ
Bảng "Tự làm" của sổ chính:

| Đường dẫn | Script hoặc người tạo | Ngày | AI |
|---|---|---|---|
| Assets/GameZombie/Art/Weapons/Weapon_Smg/* | tools/blender/weapons2_build.py, tools/blender/weapons2_textures.py | 2026-12-27 | Dựng và vẽ hoàn toàn bằng script do Claude viết |
| Assets/GameZombie/Art/Weapons/Weapon_Machete/* | tools/blender/weapons2_build.py, tools/blender/weapons2_textures.py | 2026-12-27 | Dựng và vẽ hoàn toàn bằng script do Claude viết |

## 27-12 05:18 – ba việc phòng an toàn (QA bản 5), đã vào `next` và `rogue-gfx`
- (a) `CardBoardLogic`: chọn đường xong bảng thẻ tự mở một lần, tự đóng khi hết việc; không mở khi đang ở menu hay không còn lá.
- (b) `Goal.PickCards/PickTeamCard/WaitForCards`, tên phím từ `PlayerControls.BoardKey`; chữ cạnh Tab không tắt trong phòng an toàn.
- (c) `CardSystem.IsLate`: `RogueliteConfig.aloneVoteSeconds` 45, `aloneVoteWarnSeconds` 15; đếm ngược đi trong `VoteLeft` có sẵn nên giao thức vẫn là 9 (băm config đổi).
- Test mới: `StageFlowTests.OnePlayerAloneIsNotStuckOnTheCardOfTheTeam`, `CardBoardTests.TheCardsOpenOnceWhenTheRoadIsTaken`, `CardBoardTests.TheGoalOfTheSafeRoomNamesTheKeyAndTheMissingCards`, thêm vào `InterfaceTests.EveryObjectiveOfAStage`.

## 27-12 05:30 – Ảnh chặng trên màn nạp (ghế E), đã vào `next` và `rogue-gfx` (C phủ lúc 05:20; sau đó `next` chỉ đổi `Tests/PlayMode/InterfaceFlowTests.Loading.cs` để ảnh 1080p chụp đúng lúc, nên phủ lại tệp này trước khi chạy PlayMode nếu tiện)
- Màn nạp của chặng: bản đồ hiện trước ảnh nơi sắp tới (mờ), 2 giây sau bản đồ tan trong 0,4 giây và ảnh lộ rõ. Lý do: tờ bản đồ đục và che gần hết ảnh; trong exe bản 5 màn thường tải xong trong 2,5 giây nên nếu chỉ để ảnh phía sau thì gần như không ai thấy.
- `LoadingScreen.MapSeconds` 2,5 → 3 giây, tức mỗi chặng chờ thêm 0,5 giây. Muốn như cũ: để 2,5 (ảnh rõ chỉ còn 0,1 giây trước khi vào trận).
- Ảnh theo địa danh bản đồ (`RunMapLayout.PlaceOf`): Hẻm Gấp, Sân Chợ, Xóm Trọ hoặc Phố Quán, Bến Xe. Thiếu ảnh thì dùng ảnh chung; không có cả hai thì bản đồ đứng yên trên nền tối. Trận nhanh giữ ảnh chung và cửa cuốn.
- Chữ có nền riêng (`is-plated`, `gz-panel` 88 %) nên đọc được trên mọi ảnh.
- `MenuSceneBuilder.BuildShell` tự tìm `UI/Backdrops/T_Loading_<đoạn>_*.png`, gán vào `GameShell._placePictures` (theo `RoutePiece`); thiếu tệp thì ô trống.
- `ProjectBuilder.RenderBackdrops` gọi thêm `KeyArt.BuildStages()` (tự bỏ qua ảnh còn mới); lỗi thì ghi log, giữ ảnh cũ, build đi tiếp. Lần dựng 5.1 đầu tiên sẽ vẽ lại cả năm ảnh vì mã dàn cảnh đã đổi: thêm khoảng 5 phút. Không cần bước `keyart-stages` riêng nữa.
- Bộ nhớ: ảnh thật là 2560×1440 nén BC7, 3,7 MB mỗi ảnh, cả năm 18,4 MB. Giữ hết trong bộ nhớ từ lúc mở game.
- Tệp: `Scripts/Client/UI/{GameShell,Run/RunMapLayout,Screens/Backdrop,Screens/ResultsScreen}.cs`, `Scripts/Editor/{MenuSceneBuilder,ProjectBuilder}.cs`, mới `Tests/EditMode/LoadingPictureTests.cs`, `Tests/PlayMode/InterfaceFlowTests.Loading.cs`.
- Chạy trong Unity sau khi `BuildAll`: EditMode `LoadingPictureTests` (4 ca, 2 ca đã đạt ngoài Unity), PlayMode `TheWayIntoAStageShowsItsMapAndThenItsPlace` (30 ảnh `way-*` ở 1080p, 720p, 4:3).
- QA: `trip-map-*` chụp ở 1,6 giây là lúc còn bản đồ; muốn chụp ảnh nơi tới thì thêm một tấm ở 2,6 giây.

## 27-12 06:52 – đã gộp `corner` đợt 1 vào `next`
- 36 tệp, 0 xung đột, rồi `after-merge.py` của T (`wayZombies` theo mức đêm và theo mưa). 7 assembly 0 lỗi, `tn.sh` 706 đạt / 1 hỏng cũ, băm 20/20 trùng `corner` (`hash-corner.sh`; `hash-next.sh` so với `next-base` nay khác là đúng).
- Trước lần `build` tới: chép `CFG_Run.asset` bản gọn (486 byte) của dự án chính vào `rogue-gfx`; `overlay.py` không tự thay tệp Config đã có.
- `CardBoardLogic.SettleSeconds` 0,4 s: bảng tự mở bỏ qua 1/2/3/R lúc đầu.
- Còn chờ: số mặc định cuối của T (hạn 07:20), rồi cân bằng ba mức, mưa, vũ khí mới.

## 27-12 06:55 – Đọc 5.1 như người chơi mới (ghế G), đã vào `next`
Hướng dẫn chơi 5.1: `.tmp/next51/HUONG-DAN-CHOI.md` (phần 1 đọc 3 phút, phần 2 để tra). Tên nút đối chiếu bằng máy với `UiText` của `next`.

**Đã sửa** (07:19: `04-ui-spec.md` của roguelite và của coop đã sửa theo bảng này, mỗi dòng có "đổi 27/12". Bốn lá khóa và phòng chờ còn chữ cũ ở `07-ly-do-quay-lai.md` dòng 53 và 60, chưa sửa)

| Chỗ | Người mới vấp gì | Nay |
|---|---|---|
| Chọn kiểu đêm | "Tiệm cho đạn tới…" không ai hiểu "tiệm"; không biết lần đầu chọn gì | "Phòng an toàn cho đạn tới 85%"; Dạo Đêm thêm "Hợp cho lần đầu." |
| Phòng chờ, màn nạp | "Thẻ theo chủ phòng" | "Dùng bộ thẻ của chủ phòng" |
| Chuyến Hôm Nay | Không nói vì sao khác chuyến thường, không nói điểm từ đâu ra | "Mỗi ngày một chuyến, ai cũng như nhau."; dưới bảng điểm có một dòng cách tính; "đủ 15 thẻ" |
| Bảng điểm | "Chặng 1/4" đọc như đang ở chặng 1 | Cột "Đã qua", "Qua 1/4 chặng" |
| "Bỏ, sang hôm nay" | Nằm ngay dưới "Chơi tiếp", bấm là mất chuyến | Hỏi lại, tiêu điểm ở "Ở lại" |
| Bốn lá khóa | "Bắn rơi 5 cái nồi" sai luật (mũ rơi vì bấm F) | "Bấm F đẩy rơi 5 cái mũ của zombie Nón Bảo Hiểm."; "Bắn vỡ 3 cục loa của zombie Kẹo Kéo." |
| Thẻ mở màn | Phím R đổi thẻ không ghi ở đâu | Phím R nằm trên nút "Đổi 3 lá" |
| Lá Chân Đất | "Câu Điện của trùm" chưa ai thấy bao giờ | "Sóng điện của trùm đau gấp rưỡi." |
| Đóng cửa phòng an toàn | Máu, đạn được bù mà không báo | Báo lớn "An toàn rồi! Cả đội được bù máu, đạn và túi cứu thương." |
| Bảng thẻ tự mở | Đang bấm 1/2 đổi súng thì lấy nhầm thẻ | Bỏ qua 1/2/3 và R trong 0,4 giây đầu (ghế C) |
| Bìa "Im Ắng" | Đường này luôn đòi thêm Ông Gác mà bìa không nói | "…nhưng hay có Ông Gác và tiếng ồn vang xa hơn 30%" |
| Danh sách phòng | Bấm một lần không có gì xảy ra; nút "Vào" bên cạnh là của ô địa chỉ | Chỗ "Đang tìm…" đổi thành "Bấm đúp vào phòng để vào" khi đã có phòng |

**Lead đã quyết lúc 07:00, đã làm trong `next` và `replay`** (`edits-next/n18_first_night.py`; `04-ui-spec.md` đã sửa theo)
- Màn ảnh bỏ nút "Chép mã chuyến", còn ba nút. Mã vẫn in trên ảnh và ở màn kết quả. Khi làm "đi theo mã" thì thêm nút lại cùng chỗ nhập mã.
- Menu: "Chơi tiếp · Dạo Đêm · Chặng 2/4". `UiText.ContinueRun(difficulty, index, count)` thêm tham số đầu; `RunFlowTests` và `InterfaceFlowTests.Replay` đã sửa theo.
- Màn chọn đêm: tiêu điểm ở Dạo Đêm tới khi thắng chuyến đầu (mức nào cũng tính), sau đó là lựa chọn lần trước (`PlayerProfile.OfferedDifficulty`). Chỉ đổi tiêu điểm: "Chơi lại" và **Mức khó** trong phòng chờ vẫn theo `NextDifficulty`. `UiTour` bấm mũi tên phải hai lần mới tới Thức Trắng.
- Im Ắng giữ tối đa 1 Ông Gác.

**Đã kiểm** (07:10, cây đã có `corner` và mọi điều trên): 7 assembly 0 lỗi; test ngoài Unity 779 đạt, 1 hỏng (`RunnerStepsMatchRaises…`, cần GameObject, hỏng từ gốc); 92/92 ca chữ và bảng của giao diện bằng `bash .tmp/replay-g/text/run.sh` (`ReplayTextTests` 30, `CardTextTests` 16, `CardBoardTests` 19, `InterfaceTests` 27, bỏ 6 hàm cần Unity). Lệnh này chạy trên `next`, `S=<cây>/Assets/GameZombie` cho cây khác; nên chạy sau mỗi lần gộp vì `run.sh` và `tn.sh` không có `ReplayTextTests`, `CardTextTests`, `InterfaceTests`.
**Chưa kiểm trong Unity**: mọi chữ trên và ba thay đổi lúc 07:00 (ca PlayMode đã sửa, mới chỉ biên dịch); ảnh các màn đã xem bằng công cụ vẽ ngoài Unity, trừ bìa đường và danh sách phòng.

## 27-12 07:40 – Mặt người nói trong phụ đề: loa khu phố, bộ đàm, Bầu Sô (ghế E), đã vào `next`, CHƯA vào `rogue-gfx`
- Phụ đề của loa khu phố, bộ đàm và Bầu Sô nay có chân dung như sáu người sống sót (`T_Portrait_{Ward,Radio,Showman}_96.png` của họa sĩ). Ông Gác không có lời thoại nên `T_Portrait_Guard` chưa dùng.
- `GameShell._portraits` xếp theo `Speaker`, 9 ảnh thay vì 6. Phải chạy `BuildAll` sau khi phủ, trước `edit`: ca mới `LoadingPictureTests.EverybodyWhoSpeaksHasHisOwnFace` đọc `PF_GameShell`.
- Hàng phụ đề có ảnh cao 48 thay vì 38–41, nên chỗ đứng dịch vài điểm để hai hàng vẫn không chạm gì: khi mở bảng thẻ 206–310 (cảnh báo hết ở 200, vùng quanh tâm ngắm bắt đầu ở 312), ở màn kết quả cách đáy 12 thay vì 16.
- Mọi ảnh lật ngang để nhìn về phía chữ, riêng bộ đàm thì không vì màn hình của nó có số.
- Tệp: `Scripts/Client/UI/{GameShell,Hud/Portrait,Hud/SubtitlePanel}.cs`, `Scripts/Editor/MenuSceneBuilder.cs`, `Tests/EditMode/LoadingPictureTests.cs`, cộng 8 PNG và 8 `.meta` trong `UI/Portraits`. Dòng sổ của `UI/Portraits` ở sổ chính đã đổi, `overlay` tự chép sang.
- Đã kiểm: Client, Editor, hai bộ test biên dịch 0 lỗi (07:38); `BarkTests` 39 đạt, 2 ca cần engine. Chưa kiểm trong Unity: ca mới ở trên; PlayMode `Speech` (ảnh `speech-*` có cả chín người, `speech-of-two*`, `speech-over-cards*`).

## 27-12 07:49 – `corner` đợt 2 và cân bằng cuối trên `next` (6 bot cả chuyến, 150 chuyến mỗi hàng, seed 1–150)
| Mức | thắng cả chuyến | qua chặng 1/2/3, thắng trùm |
|---|---|---|
| Dạo Đêm (0), có tiểu liên và mã tấu | 71 % | 100/100/100, 71 % |
| Thường (1), có vũ khí mới | 41 % | 99/100/100, 41 % |
| Thường (1), không vũ khí mới | 37 % | 99/100/96, 39 % |
| Khó nhất (2), có vũ khí mới | 7 % | 93/80/63, 14 % |
Đường mưa ở mức Thường: 74/74 chặng qua, 1,5 lần gục (đông 1,9, quen và im ắng 1,2). Chuyến thắng dài 26 phút.
Chạy lại: `NIGHT=0|1|2 bash .tmp/run-c/rain/night.sh tên "Roguelite.foundGuns=1" 1-150`.

## 27-12 08:02 – Độ đọc (lead 07:38) và bảy lá thẻ (QA 07:41), ghế G, đã vào `next`
**Độ đọc**
- Bìa chọn đường: bìa hết trong mờ, chữ và hình `#100C08`, tên hai đoạn và phần thưởng `t-button`, dòng rủi ro đậm. Tương phản trên khung phim `tiem`: trước 3,2–3,4, nay 6,3 (1 % chỗ giấy tối nhất 4,65). Chữ nhỏ nhất ở 720p cao 17 px. Bìa đang ngắm có viền vàng 3 px thay cho cách cũ là đậm hơn bìa kia. `RouteBoards.cs`, `GameZombie.uss`.
- Thanh ở giữa trên (mục tiêu, trùm, báo động, treo máy, mất mạng): lớp `is-solid`. **Dự án pha màu tuyến tính**, nên nền 88 % trước biển sáng trông như (99, 98, 92); nền 98 % thì như (43, 45, 44). Muốn nền nào "trông như 88 %" thì ghi 0.98. Các bảng khác giữ `--c-scrim` 0.88.
- Bốn chân dung mới: bảng trùm, thẻ, nhật ký không có chỗ hiện chân dung, không đổi gì.

**Bảy lá** (trọn chuyến mỗi người được 7 lá, giao diện tính 4–5)
- Trang "Thẻ của đội": 8 ô thay vì 4, "Đang chọn…" lên hàng tên. `CardBoard.cs`.
- Bảng kết quả và ảnh chuyến: `CardCell.SizeFor` chọn một cỡ ô cho cả sáu người theo tay nhiều lá nhất; 7 lá là 40 và 34. Ảnh chuyến không còn bỏ lá thứ sáu trở đi.
- `CardRules`: Năm Viên Cuối và Chuyền Băng không còn sáng khi cầm mã tấu, không báo "chỉ nạp khi hết băng" nữa. Không đổi kết quả trận.
- `04-ui-spec.md` dòng 124, 143, 227 sửa theo ("đổi 27/12").
- Ca mới: `CardRuleTests.ABladeHasNoRoundsForTheCardsAboutRounds`, `CardTextTests.EveryHandFitsWhereItStands`; PlayMode `TheBoardStandsBelowTheAimAndShowsWhatIsOffered` (đủ 15 tên, không tên nào ra khỏi ô, cả 720p) và `TheResultsNameCardsAndTitles` (7 lá không chạm số 312).
- **Để lead quyết**: người mới có 8 lá cá nhân mở sẵn, chuyến cho 7 lượt rút, nên lượt cuối chỉ còn 2 lá. Chỉ xảy ra tới khi mở được lá đầu (1–2 chuyến). Đề xuất: giữ nguyên ở 5.1.

**Đã kiểm**: 7 assembly 0 lỗi (08:00). Test ngoài Unity 781 đạt, 1 hỏng (`RunnerStepsMatchRaises…`, cần GameObject, hỏng từ gốc). Ca chữ và bảng 93/93 (`text/run.sh`). Băm 20/20 trận trùng giữa `CardRules.cs` cũ và mới, khóa thẻ bật và tắt (`bash .tmp/replay-g/hash-g.sh`). Chạy lại trên `next` lúc 08:17, đã có `BotGaze` của T (08:08), chưa có lần sửa `BotBrain.cs` lúc 08:20: 7 assembly 0 lỗi, 785 đạt, cùng một ca hỏng cũ; ca chữ và bảng 93/93.
**Chưa kiểm trong Unity**: mọi điều trên; đã xem bằng công cụ vẽ ngoài Unity ở 1080p, 720p và 1024×768 (`bash .tmp/replay-g/look/roads.sh <rộng> <cao> "roads|seven|few"`).

## 27-12 08:28 – Quyết định của lead và hai lỗi shader mưa
- **Giữ nguyên số cân bằng của 5.1** (C 07:49, T 08:16): Đêm Thường 6 bot 35,5 %, người cẩn thận 31,5 %, chạy vượt 14 %. Không bù số.
- **L-30 giữ nguyên ở 5.1**: 8 lá cá nhân mở sẵn, 7 lượt rút; hết khi mở được lá đầu tiên.
- Bot không biết "tiếng động mới nhất" và chưa có quầy riêng trong phòng an toàn: giữ vậy cho 5.1.
- **Mưa trắng xóa**: `GZ_Rain.shader` có pass "Roofs" không tag LightMode nên URP vẽ nó phủ cả khung (SRPDefaultUnlit). Nay có `LightMode = GzRoofs`, ca chặn `RainViewTests.OnlyTheDropsAreDrawnWithTheStreet`. **Mọi pass phụ trong shader dùng cho vật liệu của mesh phải có tag LightMode riêng.**
- `GZ_LightOnDrops.hlsl`: chặn ánh sáng âm của probe trước phép chia (cực tại −1,667).
- Không chép `.meta` từ `next` sang `rogue-gfx`: GUID của `rogue-gfx` là chuẩn. GUID của `GZ_Rain.shader`, `GZ_WetGround.shader` trong `next` đã đổi theo `rogue-gfx`.

## 27-12 08:30 – gộp `BotGaze` + tiếng hú của T, và sửa bot kẹt ở công tắc
- 13 tệp của T vào `next` lúc 08:08. 7 assembly 0 lỗi, `tn.sh` 713 đạt / 1 hỏng cũ.
- Lỗi chặn: bot dẫn đầu xô zombie giữa lúc giữ công tắc thì lần bấm bị tính là đã dùng, bot giữ phím mãi, cổng không mở, chuyến không bao giờ kết thúc (seed 81, chặng 3). Sửa ở `BotBrain.LetGo`: giữ 0,5 s không có gì thì nhả một nhịp. Test `BotTests.ABotPressesAgainWhenAShoveHasEndedItsHold`.
- Đêm Thường, có vũ khí mới, seed 1–200: 71/200 = 35,5 %, không chuyến nào kẹt.
- `rogue-gfx` CHƯA có phần này (phủ 08:02).

## 27-12 08:47 – Thức Trắng `hordeScale` 1,2 → 1,1 (lead 08:34), giữ 1,1
6 bot, có vũ khí mới, sau khi gộp `BotGaze` và sửa công tắc: Dạo Đêm 69/100, Đêm Thường 71/200, Thức Trắng 12/150 = 8 % (qua chặng 99/96/89, trùm 9 %).
- 27/12 09:36 lead: đã gộp stage-fix vào next (ba chiều). Bản 5.1 nguyên trạng cất ở .tmp/ws/next-51.

## 27-12 11:46 – Sáu máy nghe cùng câu (`BarkMatchTests` rớt trong Unity), ghế E, đã vào `next`
- Gốc: trên máy khách, nhân vật của chính người chơi đi trước trận (dự đoán): máu, gục, đạn, chỗ đứng, sự kiện `ReloadStarted`. `BarkDirector` đọc luôn trạng thái đi trước đó nên hỏi `LowHealth`, `Reload`, `HelpMe`, `FriendlyFire` sớm hơn chủ phòng; một câu lệch kéo các câu sau lệch theo. Không phải do dịp mới của 5.1.
- Gốc phụ, cùng sửa: quyết định rơi vào giữa hai ảnh mạng (3 tick một ảnh), chủ phòng đo mịn hơn 1 cm của máy khách, sự kiện tới trễ kéo câu sau trễ theo, mất gói đúng ảnh có người gục.
- Sửa: `RemoteMatchView` thêm `Shared` (ảnh chung, không có phần đi trước), `Known`/`KnownCount` (bản của chủ phòng cho việc mình đã làm), `SnapshotTick`; `NetClient.ShowNow` ghi `Know`; `BarkDirector.cs`, `BarkDirector.Occasions.cs` xét mọi thứ theo tick chung, chỉ quyết định ở tick có ảnh, tính bằng cm, tin sự kiện khi ảnh còn cũ hơn. Không gửi mạng, không đổi mô phỏng, không đụng `BarkVoices.cs`.
- Người chơi nghe khác gì: câu có thể bắt đầu muộn hơn tối đa 2 tick; `FriendlyFire` đếm đủ 6 viên bay qua (ít nhất hai nhịp nhìn) thay vì chỉ hai nhịp.
- Đo ngoài Unity, trận 150 s, mất gói 1–5 %, trễ 40–120 ms. Trước (seed 1–200): 26 trận có máy dưới 0,9, xấu nhất 0,70, 111 trận có câu lệch. Sau (seed 1–600): 1 trận, xấu nhất 0,85, 592 trận giống hệt trên cả sáu máy; seed 1 và 2 đều 1,00. Chạy 20–30 khung hình/giây (seed 1–100): không máy nào dưới 0,9.
- Test: ngưỡng 0,9 giữ nguyên, thêm seed 14 và 16 (hai seed từng rớt); ca mới `NobodySpeaksWhoHasFallenInALostPicture`, `WhatIsSaidFollowsTheStepsOfThePictures`, `TheHostMeasuresNoFinerThanItsGuests`, `LateNewsDelaysNothingButItself`, `InTheSharedPictureThePlayerIsWhereTheOthersSeeHim`.
- Ai cần đọc thứ phải giống nhau trên mọi máy thì đọc `RemoteMatchView.Shared`, đừng đọc `View`.
