# QA (ghế game QA)
Cập nhật sau mỗi bước. Kết luận nằm ở `docs/team/first-playable/05-test-report.md` (bản nháp, đang điền).

## Cách làm
- `tools/qa/qa.py prepare Builds/Windows merged`: chép bản build vào `.tmp/qa/merged`, biên dịch `tools/qa/agent/*.cs` thành một DLL kiểm thử và tiêm vào BẢN SAO (thêm tên vào `ScriptingAssemblies.json`, `RuntimeInitializeOnLoads.json`). Ba DLL của game giữ nguyên (đối chiếu SHA-256). Không sửa `Assets/`.
- DLL kiểm thử tên `GameZombie.Tests.PlayMode` để dùng được phần `internal`; bản build không có DLL này.
- Bàn phím và chuột ảo nằm trong tiến trình game, không đụng máy người dùng.
- Kết quả: `.tmp/qa/out/<bản sao>/<lượt>.json|.log|.jsonl` và thư mục ảnh.

## Một lượt giữ suất (qua `bash .tmp/turn.sh qa ...`)
| Lệnh `python -I tools/qa/qa.py ...` | AC | Lần mở exe | Thời gian đo thử |
|---|---|---|---|
| `player merged` | 02, 03, 15 (không tham số, `settings.json` thật, thoát game, tệp cài đặt hỏng) | 3 | ~1 phút |
| `suite merged` (replay, ends, controls, revive, idle, toggles, hud, screens, credits, options, areas, fuzz) | 01–03, 06, 09, 10, 17, 22–26, 31–35, 37, 38 | 1 | ~6 phút |
| `walk merged`, thêm `--weapon shotgun` | 03, 14, 31, CB-15 | 1 | ~3 phút |
| `bots merged --seeds 1-12` (thêm `--variants tệp`) | 13, 14, 17–20, 32, cân bằng | 1 | 4 giây mỗi trận |
| `soak merged --seeds 1-3` | 27 | 3 song song | 5 phút |
| `memory merged` | 28 | 1 | 30 phút |
| `tour merged` | 02, 24, 25 (ảnh) | 1 | ~5 phút |
| `assets` | 36 | 0 | 1 giây |

## Mốc
- 14:35 đọc xong yêu cầu, test có sẵn và mã tự động.
- 14:54 kịch bản `controls` trên bản gameplay: 55 đạt, 0 hỏng.
- 15:05 `bots` 12 seed trên bản gameplay (khối hộp): thắng 4/12, không vi phạm luật nào. Mọi trận hết sạch đạn ở giây 270–300; 1/10 hộp đạn được nhặt.
- 15:10 `suite` trên bản gameplay: chỉ còn lỗi chữ tràn ở menu 1024×768.
- 15:27 lead yêu cầu: không mở exe mới tới khi `integrate.md` có "XONG build"; báo cáo phải tách **lỗi so với AC** và **lệch cân bằng so với CB**; CB-03/CB-11 đề xuất tối đa 3 khóa, kèm số trước/sau trên cùng 12 seed.
- 15:27 đã nhắn lead mục `screens` trượt: chữ trên thẻ súng ở menu tràn khi cửa sổ 1024×768 (USS bản gộp dòng 85 có vẻ đã sửa, phải kiểm lại); `UiKit.cs:23` không đổi cỡ chữ khi chuyển 1920×1080 ↔ 1280×720.
- 15:38 quét cân bằng `sweep1` trên bản khối hộp (`.tmp/qa/variants/v1.txt`, 12 seed mỗi biến thể), xem bảng dưới. Chuẩn bị `.tmp/qa/variants/v2.txt` cho bản hợp nhất.
- 15:38 `qa.py suite <bản> screens,hud,credits --size 1280x720 --name small`: mở thẳng ở cỡ nhỏ (đổi cỡ giữa chừng che mất lỗi).
- 16:04 có "XONG build". 16:05–16:16 bản hợp nhất `.tmp/qa/merged` (3 DLL game giữ nguyên SHA): `player` 6/6; `suite` 216 đạt / 1 trượt (đèn pin = chờ bản sau); 0 exception, 0 Error. 16:14 gửi lead 3 lỗi (ngắm súng trường bị khối thước ngắm che, biển cổng 2, hộp cuốn che biển).
- 16:18 `small` (mở thẳng 1280×720) 20/20. 16:20 `sound` 8/9 (bước chân mình bằng mức nền). 16:24 `base30`: 210/210, thắng 14/30. 16:28 gửi lead 10 lỗi thấp.

## Bản hợp nhất, 30 seed, 6 bot (`.tmp/qa/out/merged/base30.txt`)
Thắng 14/30 = 47 % (CB-02 đạt). 14.091 lần sinh, 0 vi phạm. Trận thắng 362 s (CB-03 lệch), hạ 473 (CB-06 hơi cao), gục 8, cứu được 66 %, còn 62 % đạn lúc gọi bộ đàm, cuối trận 5/6 súng chính hết đạn, 1,0 chu kỳ (CB-11 lệch). 10 seed đầu trùng từng số với bản khối hộp, nên bảng dưới dùng được cho bản hợp nhất.

## Quét cân bằng trên bản khối hộp (12 seed, 6 bot)
| Biến thể | Thắng | Trận thắng (s) | Bộ đàm (s) | Hạ khi thắng | Gục khi thắng | Đạn dự trữ lúc bấm bộ đàm | Chu kỳ |
|---|---|---|---|---|---|---|---|
| base (cấu hình hiện tại) | 4/12 | 360 | 112 | 471 | 9 | 61 % | 1,1 |
| botSeekAmmoPercent 75 | 7/12 | 366 | 115 | 474 | 9 | 79 % | 1,4 |
| + botPickupRange 20 | 6/12 | 385 | 126 | 481 | 10 | 82 % | 1,5 |
| botSeekAmmoPercent 90, botPickupRange 20 | 5/12 | 382 | 131 | 477 | 5 | 80 % | 1,9 |
| nhịp thiết kế (cổng 180/330 s, bộ đàm 390 s) | 11/12 | 556 | 392 | 470 | 5 | 45 % | 3,0 |
| nhịp thiết kế + botSeekAmmoPercent 75, botPickupRange 20 | 12/12 | 557 | 393 | 470 | 4 | 54 % | 3,0 |
| gate1/gate2OpenSeconds 45, holdoutMax 300 | 3/12 | 455 | 148 | 590 | 13 | 67 % | 2,0 |
| như trên + botSeekAmmoPercent 75, botPickupRange 20 | 4/12 | 461 | 151 | 580 | 9 | 86 % | 2,0 |
| finalWaveSize 36 | 9/12 | 365 | 112 | 463 | 7 | 61 % | 1,1 |

Xong 15:43: 108 trận, 52.232 lần sinh, 0 vi phạm luật, 0 lỗi, 0 lần đưa bot về (`.tmp/qa/out/build-gameplay/sweep1.json`). 12 seed mỗi biến thể nên tỉ lệ thắng chỉ cho biết hướng (4/12 = khoảng 14–61 % ở mức tin cậy 95 %).

Đọc: bot chạy thẳng nên gọi cứu hộ ở giây 112 thay vì 390; cầm cự thành 240 s thay vì 150 s, cả đội hết đạn ở khoảng giây 160–220 sau khi bấm bộ đàm rồi thua. Đi đúng nhịp thiết kế thì gần như mọi chỉ số CB nằm trong mục tiêu nhưng bot thắng 92 %.

## 17:15 — trạng thái trên bản dựng 2 (`.tmp/qa/merged`)
- `rules` 33/33 (AC-04, 07, 08, 09, 11, 12, 13, 15, 16, 21, 33, 34); AC-11 100/100 trong 2 giây, chậm nhất 0,7 s.
- `leak` 2/2: heap sống sau GC ở đầu 9 trận liền 10,06 → 10,62 MB (0,07 MB mỗi trận), số GameObject, texture, mesh, material, clip không đổi. Đo 30 phút có bộ theo dõi của QA: heap 8,9 MB (phút 5) → 11,2 MB (phút 30) = +25 %; phải đo lại không có bộ theo dõi (`memory` nay không gắn bộ theo dõi, lấy thêm private bytes từ ngoài).
- `tour` 33/33, `sights` xem ảnh, `sound` 8/9 (bước chân). Soak seed 3 đạt; seed 1, 2 đang chạy trong `.tmp/qa/turn4.sh`.
- Cân bằng: lead đã áp phương án A (`botLeaderClearRadius` 4, `botLeaderMaxWaitSeconds` 15, `rescueEarliestArrival` 500). Đo trước trên luật mới (`.tmp/qa/out/next/n0..n3.txt`, 30 seed): 37 % → 57 % thắng, 364 → 513 s, 1,1 → 2,0 chu kỳ.
- `qa.py rules-of-today merged next`: bản sao dùng liên kết cứng, `GameZombie.Sim.dll` biên dịch từ `Assets/` hiện tại, để đo luật trước khi có bản dựng.

- 17:30: soak 3 seed đạt (AC-27). Scenario `list` 8/9: S-12 đo sai cách, đã sửa, chạy lại trên bản 3; `player` 7/8 (VSync, lỗi 6 đã biết).
- 17:33: lead duyệt `botLeaderMaxWaitSeconds` 15 → 12 (đo trên mã đã có bản vá bot, `.tmp/qa/out/next2/p1..p7.txt`: 15 s thắng 67–69 %, 12 s 45 % ở 60 seed, 10 s 40 %).
- Từ 17:30 tới "XONG build 3": chỉ làm việc nhẹ, không chạy exe.
- 17:38: registry của Unity trên máy này đang nhớ kiểu cửa sổ, màn thứ hai (do các lượt chạy tự động); lead đã sửa `tools/play.cmd` để luôn mở toàn màn hình. Lượt cuối của kịch bản b3 mở toàn màn hình nên trả lại trạng thái đúng.
- Lead bảo nghỉ tới khi có "XONG build 3"; QA không còn tiến trình game nào.
- Mới viết, đã biên dịch, CHƯA chạy: scenario `cast` (`tools/qa/agent/QaCast.cs`: ảnh màn tải, vật phẩm, đồng đội, zombie, cái chết, giảm máu), `qa.py compare` (hai bản dựng cạnh nhau), `qa.py code-of-today`, `player --size full` (mở như `play.cmd`), `twin` (bản sao ở thư mục có dấu và khoảng trắng), `walk --extra "-qa-timescale 3"` (người chơi bằng kịch bản, nhanh gấp 3, để ước lượng CB-01, CB-07, CB-08).

## Kế hoạch bản dựng 3
Lead báo ở `.tmp/handoff/build3.md` ("XONG build 3"). Trước đó: tối đa 2 tiến trình game. Khi có: `bash .tmp/turn.sh qa bash .tmp/qa/turn-b3.sh` (khoảng 60 phút, bộ nhớ chạy song song; tiến độ ở `out/b3/progress.txt`), kết quả ở `.tmp/qa/out/b3/`.

### Kiểm lại lỗi
| Lỗi | Cách kiểm trên bản 3 |
|---|---|
| 1 chữ hàng gục ở 1280×720 | `small` (HUD crowded), xem ảnh |
| 2 nhãn mốc sau lời nhắc "Giữ E Cứu" | `suite` hud (gate-opening, boarding-downed), `tour` H-06, H-18 |
| 3 ô theo dõi đè bảng máu ở 4:3 | `suite` hud spectating-1024x768 |
| 4 lời từ chối che lời nhắc sau | `looks` list: "the answer to a refused item does not hide the offer of the next thing" |
| 5 cỡ chữ sau khi đổi cỡ cửa sổ | so ảnh `suite/*-1280x720` với `small/*-1280x720` |
| 6 VSync | `player`: "a player gets no more pictures than the screen shows"; `list`: chạy tự động không bị giữ |
| 7 đèn bảng công tắc cổng | ảnh `areas`, `controls-gate-*` |
| 8 bước chân | `feel` sound: alone walking/running so với ambience |
| 9 DLL MCP và test trong bản dựng | `out/b3/dlls.txt` phải trống |
| 10 góc tối W02 | ảnh `area-W02-*`, độ sáng trung bình so với bản 2 |
| 11 bot chờ đủ máu mới gọi | `extra` biến thể `not-ready`: bộ đàm gọi muộn hẳn hoặc không gọi trước giây 600 (mã mới: 8/8 seed không gọi) |
| 12 shotgun khi ngắm; 1a súng trường khi ngắm | `looks` sight-*, xem ảnh |
| Biển cổng 2, hộp cuốn che biển | ảnh `areas`, `walk` |
| Màu phim mới | `python -I tools/qa/qa.py compare merged/suite b3/looks area-` và `route-` |
| Vật phẩm, đồng đội, zombie, giảm máu | `looks` thing-*, mate-*, zombie-*, death-* |
| Nền menu, nền màn tải | `suite` S-menu-*, `looks` loading |
| Bảng đồng đội ở góc trái dưới (H3) | `tour` H-05, `suite` hud ở 4 cỡ |

### 38 AC
| AC | Lượt trên bản 3 |
|---|---|
| 01, 02, 03, 06, 10, 17, 22–26, 31, 32, 35, 37 | `suite`, `player`, `tour`, `small` |
| 04, 07, 08, 09, 11, 12, 13, 15, 16, 21, 33, 34 | `suite` (rules) + XML của lead |
| 05, 06, 36 | XML của lead, `check-ledger`, `qa.py assets` |
| 14 (người chơi), 03 cả màn, 31, CB-15 | `walk` súng trường seed 1 và shotgun seed 2 |
| 13, 14, 17–20, 32, CB-02..16 | `base30`, `extra` (người đứng yên) |
| 27 / 28 | `soak` 3 seed / `memory` 30 phút, `leak` |
| 29 | `tools/perf-gate.py` khi lead báo máy rảnh |
| 30 | log dựng, exe mở khi Editor đóng |
| 38 | ảnh `looks`, `walk`, `tour`; đồng đội và vật phẩm phải là mô hình thật |
| 25 (mục 7 của 04-ui-spec: H-01..H-18, S-01..S-13) | `tour`, `suite` hud, screens, list; `player` S-04 |

## 19:45 — bản dựng 3 (`.tmp/qa/b3`) và 3b (`.tmp/qa/b3b`, 3b khác 3 ở phần hiển thị; Sim và Host trùng SHA)
Đang giữ suất: `turn-b3.sh` (tiến độ `out/b3/progress.txt`), việc chen vào: `.tmp/qa/urgent.txt` (3b: `spots`, `looks`, `player`, `walks`, rồi `b3u` = 3b với DLL kiểm mới nhất: `safe,dim`).

| Đã xong | Kết quả |
|---|---|
| `player` b3 | 7/8; mục trượt là phím điều hướng của QA (menu có thêm mục), đã sửa, chạy lại trên 3b |
| `looks` b3 | 11/11, 211 ảnh, 0 lỗi |
| `suite` b3 | 242 đạt, 7 báo hỏng, 0 lỗi log. 5 cái là phép đo của QA (màn Cài đặt nay cuộn được; ngưỡng thanh độ sáng), 1 là máy bận (248 ms trong 1 khung hình), 1 là lỗi thật: chỗ đứng bất tử |
| `small` b3 (1280×720) | 19/20, mục trượt cùng nguyên nhân cuộn |
| `crowd` b3t | phím E: 4/120 lần thành băng bó cho bot, mất túi (cổng 2, bot còn 60 máu) |
| `base30` b3 | thắng 14/30 = 47 %, 510 s, cầm cự 218 s, 0 vi phạm |
| `extra` b3 | người chơi đứng yên: bot trụ 6,5–10,6 phút; `botLeaderReadyHealth` 101: 10/10 seed bot chờ (L-04 xong) |
| `memory` b3 | AC-28 đạt: heap +6,4 % (phút 5–30), +1,9 % sau trận đầu; working set giảm; private bytes nhảy một bậc 1,80 → 2,10 GB khi nạp trận 2 rồi đứng yên |
| `glare` 3b | cháy sáng: 234 hướng nhìn, xấu nhất 3,4 % (cột ô ở bộ đàm); đồng đội ≤ 1,6 %, zombie ≤ 0,8 %, lúc bắn ≤ 1,3 % |
| `spots` 3b | 3/3 chỗ: zombie không đánh được người đứng yên 40 s (lỗi CAO, đã báo 19:39) |

Lỗi mới đã báo: tường và đồng đội cháy trắng trong đèn pin (bản 3, 3b đã hết); chỗ đứng bất tử (`ZombieHorde.cs:113`, `:232`); phím E ưu tiên sai; chữ đang chọn ở ô tên màn "Chơi cùng bạn" không thấy (chỉ khi ô được chọn).

## 20:35 — bản 3c (`.tmp/qa/b3c`) và bản vá của lead cho bản 4 (`.tmp/qa/patched` = 3c + `NearbyGround.cs`, `TechConfig.cs` của `.tmp/ws/lead`)
Đang giữ suất: `turn-b3c.sh` (tiến độ `out/b3c/progress.txt`): `patched safe` với `-qa-height 2.6`; 3c: `options,safe,crowd`, `player`, hai lượt đi hết màn, `looks`, `suite`, `small`, `tour`, `base6`, âm thanh.

| Đã xong | Kết quả |
|---|---|
| 3b: quét chỗ đứng an toàn (`b3u/safe3`) | 126 chỗ thử, 33 chỗ zombie không đánh được; đã gửi danh sách 20:10 |
| Luật của 3c (`now` = 3b + Sim biên dịch từ mã 20:11) | quét: còn 28/126 (25 chỗ cao ≥ 1,99 m, 3 chỗ thấp), đã gửi 20:23; phím E 120/120 đúng; `fuzz` 5/5; `rules` 31/31; `base30` thắng 14/30 = 47 % |
| Nguyên nhân còn lại | `NearbyGround.LookAround` dò ở độ cao của người đứng, vòng dò 0,75 m không chạm nền; nâng giới hạn 2,6 m một mình không đủ. Lead đã sửa trong `.tmp/ws/lead` |
| `SafeSpotTests.cs` (`.tmp/qa/tests/`) | chạy trong bản dựng 3c (luật `now`): hỏng đúng như mong đợi, 5 chỗ, 42 s. Đã viết lại: đọc giới hạn từ cấu hình, dò cao hơn 1 m, thêm chỗ tì ở mép nền; chưa chạy bản mới |
| 20:40 bản vá của lead (`patched`, giới hạn 2,6 m) | `out/patched/safe.json`: 126 chỗ thử, **0 chỗ an toàn**, chỗ chậm nhất bị đánh sau 2 s (kệ cao 2,4 m cũng bị đánh) |
| 20:43 bản 3c `options` | 4/4: thanh sáng 0/20/40/50/60/70/80/100 = 0,170/0,204/0,242/0,262/0,283/0,305/0,327/0,375; 50 → 70 sáng thêm 16 % (lỗi thanh sáng hết) |
| 20:49 bản 3c `repaired` | chỗ đứng an toàn 28/126 (3 thấp, 25 cao); phím E 120/120 |
| 20:49 bản 3c `looks` | gần đen 9,7 % (3b 11,0 %), W08 tây 54 %; `list` trượt H-17, S-12 khi máy quá tải, phải chạy lại |
| 20:51 bản 3c `player` | 9/9, lần mở thứ hai giữ cài đặt, tệp cài đặt hỏng vẫn mở được |
| 20:56 bản 3c đi hết màn, súng trường seed 1 | trọn vẹn, 0 lỗi, hai cổng, thua ở giây 290 khi cầm cự |
| 20:57 `SafeSpotTests.cs` bản cuối | 8 s; trên luật 3c hỏng 32 chỗ, trên bản vá đạt 312/312 chỗ; đã báo lead chép |
| 21:00 bản 3c đi hết màn, shotgun seed 2 | lần 1 hỏng ở giây 151 "could not call the rescue" (kịch bản dừng ngoài tầm với bộ đàm), lần 2 (`b3w/again`) trọn vẹn, thua giây 299; đã báo lead sửa `WalkthroughDriver.Hold` |
| 21:02 `base6` bản 3c | giống hệt 6 seed đầu của `now/base30` nên 47 % áp dụng cho 3c |
| 21:05 âm thanh 3c | 8/9; tiếp đất −40 dB dưới nền −37 dB |
| 21:10 `suite` 3c | 257/258, 0 lỗi log; trượt: đồng hồ cổng 279 ms trong 1 khung hình lúc máy quá tải |
Công cụ mới: `walk` ghi thêm chỗ đứng cuối của người chơi, khoảng cách tới bộ đàm và các khung hình dài hơn 0,1 s (`hitches`).

## 22:25 — chuẩn bị cho bản 4 (chưa mở exe, chưa dùng Unity)
| Thứ | Ở đâu | Tình trạng |
|---|---|---|
| Bộ kiểm luật roguelite (22 nhóm, 84 kiểm) | `tools/qa/agent/Rogue{Stage,Rules,Specials}.cs`; chạy ngoài Unity: `bash .tmp/qa/bench/run.sh rules` | 84/84 đạt trên mã 21:33; thử phá luật 64 kiểu, bộ kiểm bắt được 64/64 |
| Kiểm trong exe | `qa.py suite b4 opening,board,cabinet,plain,cards,layouts,speciallooks,specialsounds,hordecalls` | biên dịch sạch với DLL 21:31, **chưa chạy lần nào trong exe** |
| Đo cân bằng ngoài Unity trên màn thật | `bash .tmp/qa/bench/run.sh play ...`, đọc bằng `tools/qa/rogue.py` | xong 700 trận luật 22:03 |
| Hàng đợi bản 4 | `.tmp/qa/start-b4.sh` (chép bản dựng, bước 1 và 2 của lead), `.tmp/qa/queue/b4-2.txt` (cân bằng), `b4-3.txt` (ảnh, âm thanh, sáu máy) | sẵn |
| Máy rảnh, MỘT lệnh ≤ 25 phút | `bash .tmp/turn.sh qa python -I tools/qa/qa.py quiet b4` | sẵn; tự đo máy có rảnh không, chạy phút đầu lần nguội (gỡ đệm tệp + cất bộ đệm PSO rồi trả lại) và lần ấm, `controls,list` (0,2 s, đồng hồ cổng, H-17, S-12), AC-29 ba góc × 3 lần trên `Builds\Windows` |
| Sáu máy | `qa.py net6 b4`, `net6 b4 50,2` | sẵn; 5 máy khách không vẽ hình để đủ RAM |

### Ảnh giao diện mới phải có ở 1920×1080 và 1280×720
`tour` (của game) và `opening,board,cabinet,screens` (của QA) chụp ở cả hai cỡ:
1. Chọn thẻ mở màn: 3 thẻ, sau khi đổi lá (nút đổi mờ), chữ dài nhất; đủ 10 thẻ, cả thẻ xám; ba độ hiếm phân biệt được khi bỏ màu.
2. Bảng Tab: lá của mình, sau khi lấy, lượt thứ hai, trang phiếu, phiếu đang chạy, hòa phiếu có tên, trang đội; giữa bầy zombie thì tâm màn phải trống; đang mở mà gục.
3. Hàng thẻ trên súng: 1, 5, 7 ô cùng biểu tượng micro và mạng; nhấp nháy khi hồi; dòng nhắc trước và sau 30 giây; gợi ý "Bạn còn thẻ chưa chọn".
4. Lời nhắc: không cho nạp (C14), tủ khóa, tủ mở, "Cả đội lấy …", người khác chọn.
5. Dấu con mắt Ma-nơ-canh: chỉ mình, mình và người khác, một người, nhiều người, không ai, đã nứt; ghim ở mép màn có mũi tên.
6. Gợi ý lần đầu gặp, trúng và vỡ của từng loại đặc biệt; "đồng đội đã hạ".
7. Kết quả: thẻ và danh hiệu từng người, thẻ của đội, tên 16 ký tự, nút Chơi lại.
8. Menu, tạm dừng, cài đặt, ghi công không đổi so với bản 3c.

## 22:38 — cân bằng luật 22:03, ngoài Unity, 100 seed mỗi dòng (`.tmp/qa/out/bench/{slice1b,hurried}.txt`)
| Đội | Thắng | Ghi chú |
|---|---|---|
| 6 bot | 50 % (40–60) | trận thắng 513 s, gọi bộ đàm 282 s, cạn đạn ở 400 s |
| 1 người cẩn thận + 5 bot | 47 % | |
| 1 người vơ hết đạn | 32 % | bot nhường thùng đạn; không nhường thì 43 % |
| 1 người chạy thẳng, không mở tủ, không nhặt | 25 % | luật M1: 65 % |
| như trên, không cứu ai | 21 % | luật M1: 64 % |
| như trên, `Rescue.holdoutMax` 210 / 180 | 45 % / 74 % | bot với 210: 52 % |
| không thẻ | 22 % | thẻ = +28 điểm |
| bot chọn thẻ ngẫu nhiên | 58 % | |
Đã nhắn lead lúc 22:38: đề xuất `holdoutMax` 210, chờ số trên exe.

## 23:26 — bản 4, đang chạy (`.tmp/qa/queue/b4-1.txt.log`)
- `player` 9/9, 0 lỗi. `suite` 262 đạt / 3 hỏng / 0 lỗi log (`.tmp/qa/out/b4/suite.json`): 2 × AC-25 là một khung hình 246/452 ms khi máy 100 % CPU (chạy lại lúc rảnh); 1 × AC-13 nghi script (tủ có 2 thùng đạn cạnh nhau), đã sửa phần kiểm, bản `b4t`.
- Chạy thẳng seed 1: thua giây 265. Bộ đếm "đứng yên 11,7 s" của game tính cả Tượng đang bị nhìn; phần kiểm mới (`QaStill.cs`, bản `b4s`, `b4t`) tách riêng.
- Con đặc biệt, ngoài Unity: xem `.tmp/qa/out/bench/scary.txt`, `scary2.txt`. Đề xuất đã gửi lead: phản xạ bot 2 → 6; cho loại mới ra trong Rest; mắt bot không làm Tượng đứng im khi còn người thật.

## 23:47 — bản 4, số trên exe (`.tmp/qa/out/b4/*.txt`, JSON ở `.tmp/qa/out/{b4,b4s,b4t,b4u}/`)
Lead 23:34 đã duyệt cho bản 5: phản xạ bot 2 → 6, loại mới ra cả trong Rest, mắt bot không giữ Tượng, `holdoutMax` 210. Từ 23:40 chỉ chạy 1 exe một lúc.
| Lượt | Kết quả |
|---|---|
| Luật thẻ, con đặc biệt, tủ trong exe (`again-1`) | cards 84/84, cabinet 8/8, rules 31/31 |
| Giao diện thẻ (`rogue-ui`) | 55 mục đạt; 1 mục hỏng do script, chạy lại đạt trong `again-1` |
| Cùng seed cùng trận (RT-02) | 6/6 (`qa.py same b4s/twice b4s/base-a`); 200 đêm liền không đêm nào giống hai đêm trước |
| Sắp xếp màn (RT-10, `layouts-2`) | 11/11; lối hẹp nhất từ tường tới tường 1,65 m (nhóm vật cản 1, ngõ có xe bánh mì) |
| Chỗ đứng an toàn (L-11), nhóm vật cản 1 | 138 chỗ thử, **0 chỗ an toàn** (`safe-1`); nhóm 2, 3 đang chờ |
| 6 bot, 30 seed | thắng 50 % (15/30) |
| Người cẩn thận, 30 seed | 47 % (14/30) |
| Người vội, `holdoutMax` 240 / 210 | **17 % (5/30) / 47 % (14/30)** |
| Tắt roguelite, 10 seed | 50 % (5/10); so băm với luật cũ đang chờ `patched10` |

AC-20, 1 trong 136 trận: zombie thường đứng yên 12,1 s dù còn đường (người cẩn thận, seed 1, giây 393, tại (28,59; 126,77)).
Nguyên nhân đã tìm ra: nó đứng đúng trên đỉnh góc của lỗ khoét NavMesh; `NavMesh.Raycast` từ đỉnh trả về ngay chỗ cũ nên `NavMeshQuery.MoveAlong` không nhúc nhích, tìm đường lại cũng ra đường cũ, và gỡ kẹt sau 8 s không xóa nó vì đội đang nhìn.
Bản vá thử 2 dòng: `.tmp/qa/patch-corner/Host/NavMeshQuery.cs`. Đang đo 30 seed (`b4/corner.txt`).

## 00:45 — bản 4 nốt, và luật bản 5 kiểm trên mã `run` (ngoài Unity)
Lead 00:22: bỏ `base-b`; sau `safe-5` thì nhả lượt exe. Các lượt `b4-2` (chạy thẳng) và `b4-3` (ảnh, AC-27, AC-28, sáu máy) dời sang bản 5; danh sách gốc giữ ở `.tmp/qa/queue/b4-{2,3}.full.txt`.

### Lệnh chụp lại tay cháy sáng (cùng khung hình với bản 4)
```
bash .tmp/turn.sh qa python -I tools/qa/qa.py suite b5 aimed --name aimed --limit 700 && python -I tools/qa/aimed.py .tmp/qa/out/b5/aimed
```
Ảnh bản 4: `.tmp/qa/out/b4v/aimed/aimed-{Rifle,Shotgun}-{station,radio}-1-all.png` (bảng chung `.tmp/qa/out/b4v/aimed-sheet.jpg`). Cột cần nhìn trong bảng số: `near` = % điểm ảnh của tay ≥ 225. Mốc lead: ≤ 3 %.
| Chỗ | Súng trường, bản 4 | Súng săn, bản 4 |
|---|---|---|
| bến xe (tâm vùng cứu hộ) | 23,0 % | 4,7 % |
| cạnh bộ đàm | 22,0 % | 19,5 % |
| sân | 0,1 % | 0,1 % |
| ngõ | 0 % | 0 % |
Tắt đèn `_hands` chỉ giảm 1–3 mức trên 160 ở bến xe, tắt chớp nòng giảm 1–7: nguồn là ánh sáng tại chỗ. Cột dù cạnh bộ đàm cháy trắng: xem `aimed-Rifle-radio-1-all.png`.

### Bản 4 trên exe, thêm
| Lượt | Kết quả |
|---|---|
| RT-01: tắt roguelite so với bản trước (`qa.py same b4s/off patched/base10`) | 10/10 trận trùng băm |
| `corner` (vá đỉnh góc), 30 trận người cẩn thận | đứng yên lâu nhất 3,5 s, 0 lỗi |
| 6 bot, `holdoutMax` 210, 30 seed | thắng 53 % (240: 50 %) |
| Chỗ đứng an toàn, nhóm vật cản của seed 3 (`safe-3`) | 0 chỗ an toàn |

### Luật bản 5 trên mã `run`, ngoài Unity (`bash .tmp/qa/bench/run.sh D:/DuAn/DUAN-AI/Game-Zombie/.tmp/qa/snap rules <tên,...>`)
| Nhóm | Tệp | Kết quả |
|---|---|---|
| Bầu Sô (BT-02 chưa tính, BT-04, BT-05) | `tools/qa/agent/RogueBoss.cs` | 10/11 nhóm; hỏng `Lured`: ép tường, T đang vá riêng cho thân trùm |
| C02–C06, bộ rút 12 thẻ, 100 đêm (GT-03 phần luật) | `RogueLoud.cs` | 23/23 sau khi G sửa C06 và cú văng (kiểm lại 00:22) |
| Ông Gác (GT-01) | `RogueGuard.cs` | 18/18; đẩy ngắt còi 20/20; 5 bot thấy ông ta: 50/50 còi không xong; còi kế sau 25,0 s |
| Dấu chỉ (GT-02) | `RogueGuard.cs` | 10/10; có hô: 81/90 bot đổi mục tiêu ≤ 0,5 s (9 lần còn lại bị tường che), không hô 6/30; 10/10 lần không bỏ người đang cứu |
Zombie thường không cần câu vá ép tường: 30 trận có 25 lần đứng yên quá 2 s (lâu nhất 4,6 s) khi chưa vá, 21 lần (5,2 s) khi vá.

## 27/12 01:36 — sẵn sàng cho bản 5

**Khi lead báo có exe**
1. `bash .tmp/qa/prepare-b5.sh` (không cần suất exe, khoảng 5 phút): chép bản dựng, cắm bộ kiểm, lấy lại hình học năm màn chặng, đọc cấu hình trong tệp.
2. `bash .tmp/turn.sh qa python -I .tmp/qa/queue.py .tmp/qa/queue/b5-1.txt` (chạy nền, `timeout: 7200000`; hết giờ thì chạy lại sau khi bỏ các dòng đã xong). Dòng đầu là `config`: đọc cấu hình bên trong exe, gửi lead danh sách bật/tắt ngay.
3. `quiet b5` chỉ khi lead báo máy rảnh.

**Thời lượng hàng đợi bản 5 (một exe, ước tính từ bản 4)**
| Nhóm | Nội dung | Phút | Cộng dồn |
|---|---|---|---|
| 1 | cấu hình 1, `player` 3, chuyến đi từ menu và mở lại 9, tắt mọi luật mới 3, giao diện thẻ 4, chạy thẳng 8, bộ kiểm M1 (trùm tắt) 34 | 62 | 62 |
| 2 | trùm (hình, chữ, tiếng) 8, luật thẻ/trùm/Ông Gác/chuyến 5, 30 trận 6 bot 14, chỗ đứng an toàn 10 | 37 | 99 |
| 3 | năm màn với 27 bộ cửa 8, 30 chuyến 6 bot 21, hai máy 6 | 35 | 134 |
| 4 | lời thoại, phụ đề | 5 | 139 |
| 5 | 30 trận × bot, cẩn thận, vội, treo máy 48, chỗ an toàn seed 3 và 5 20 | 68 | 207 |
| 6 | tay cháy sáng 3, ảnh 30, tiếng 6, 9 lượt chạy thẳng 36 | 75 | 282 |
| 7 | 6 máy 9, 3 × 5 phút 18, bộ nhớ 31 | 58 | 340 |
Hết nhóm 4 (khoảng 2 giờ 20) là đủ để nói bản 5 có lỗi chặn hay không.

**Bộ kiểm M1 chạy với `Boss.enabled=0`**: trận nhanh ở `Level_M1` cũng có trùm khi `CFG_Boss` bật, nên giờ giữ 150–210 s của AC-22/23 không còn trong bản mặc định. Trùm được kiểm riêng ở `boss`, `bots-boss`, `walk-*`.

**Bộ kiểm mới trong `tools/qa/agent/`** (biên dịch 0 lỗi với mã main 01:06, CHƯA chạy trên exe nào)
| Kịch bản | Tệp | Kiểm gì |
|---|---|---|
| `config` | `QaRunSweep.cs` | công tắc, scene trong bản dựng, mọi số khác mã, băm luật |
| `trip`, `tripagain` | `QaRun.cs` | menu → bản đồ → cổng, cầu dao, cửa, bìa, thẻ bằng phím; bỏ dở, chơi tiếp, tệp lưu hỏng, thua, thắng; tắt game mở lại |
| `trips` | `QaRunSweep.cs`, `RogueTripStats.cs` | 30 chuyến 6 bot trên scene thật, đọc bằng `tools/qa/trips.py` |
| `stages` | `QaRunSweep.cs` | 4 màn × 27 bộ cửa: cổng đóng chặn đường, mở thì tới được cầu dao, phòng, vật phẩm, tủ, chỗ sinh zombie; ảnh từng đoạn đường và từng chỗ cửa; luật chuyến đi trên màn thật |
| `hosting`, `visiting` (`qa.py trip2`) | `QaRoom.cs` | hai máy: màn chờ, chết rồi nhấn E, phiếu của khách, đổi chặng, đội giống nhau ở hai máy, chủ phòng thoát, bản lưu của chủ phòng còn nguyên |
| `boss`, `bosssound` | `QaBossShow.cs` | gọi, tới, thanh trùm, theo ai, vòng 4 trạng thái, sóng, chập điện, bắn loa bằng chuột, vỡ, chết, xe tới; tiếng của từng việc |
| `barks` | `QaBossShow.cs` | mọi dòng có tiếng, đủ chữ, vừa một hàng; nói trong trận; ba công tắc trong Cài đặt |

**Ngoài Unity**
- `bash .tmp/qa/bench/run.sh <thư mục tuyệt đối> rules|play|trips|config …`. `QA_ASSETS=<Config>`: dùng số của tệp cấu hình. `QA_STAGES=D:/DuAn/DUAN-AI/Game-Zombie/.tmp/qa/bench/level`: chuyến đi chạy trên hình học của năm màn THẬT (`extract_stage.py` đọc scene). Không có biến này thì `Level_M1` thế chỗ cho mọi chặng.
- `-qa-set "Mục.số=giá trị;…"` đổi cấu hình trong bộ nhớ của một lượt chạy exe.

**CT-03 (6 bot, 40 chuyến, 5 màn thật, mã main 01:06, trùm cũ)**
| Bộ số | Thắng | Thua ở chặng 2 / 3 / trùm | Lượt thắng dài |
|---|---|---|---|
| như mã (`safeAmmoShare` 0,7) | 38 % (24–53) | 13 / 11 / 1 | 1.559 s |
| 0,85 | 50 % | 9 / 7 / 4 | 1.556 s |
| 1,0 | 58 % | 5 / 9 / 3 | 1.556 s |
| chặng 2 bắt đầu từ phút 4 | 48 % | 5 / 14 / 2 | 1.562 s |
Con số 7 % tôi báo lúc 00:50 đo trên `Level_M1` thế chỗ: bỏ. Trùm cũ quá dễ khi đội còn đủ (15/16); T đang chỉnh. Nếu trùm còn 55 % thì 0,7 cho 22 % cả chuyến, 0,85 cho 33 %. Không cửa kẹt, ≤ 2 lần dịch chuyển mỗi chặng.

**Luật chuyến đi (CT-01, CT-02), ngoài Unity**: 39/39 trên `Level_M1` và trên màn thật.

**Còn chờ**: T ghi "SỐ TRÙM CHỐT" → chạy lại đủ luật, BT-02 (phải viết lại, băm cũ không phủ trận trùm), BT-03/04/06 100 seed, GT-01, GT-03, CT-03 40 chuyến. Danh sách 5.1: AC-17 lộ 22 % thân ở 43 m (1/17.000); người treo máy giữ cả đội ngoài cửa (C làm: 20 s không thao tác thì bot cầm, chạm phím lấy lại ngay; mục kiểm mới); 1 con đứng 12,3 s ở góc Stall 22 của `Stage_P04_P02` (1/120 chuyến).

## 27/12 02:30 — trước khi dựng exe bản 5

**`tools/qa/config_check.py`** (lead gọi ngay trước khi dựng player): `python -X utf8 -I tools/qa/config_check.py [dự án] [--all-on] [--allow a,b] [--list]`. Biên dịch cấu hình của dự án bằng dotnet, so 1.358 con số trong 18 tệp với mặc định của mã, in công tắc BẬT/TẮT. Mã thoát 0 đạt, 1 lệch, 2 không so được. Đã thử bốn trường hợp, gồm đúng lỗi lần này.

**Lỗi CAO bắt được trước khi dựng (01:52)**: `CFG_Boss.asset` giữ `chorusSize` 16/20/24, mã mới 37/46/56 (nay 36/45/54). Unity giữ số trong tệp cũ, trường chưa có trong tệp thì lấy mặc định của mã. Lead xóa `CFG_Boss`, `CFG_Run` cho sinh lại.

**Luật của trùm viết lại theo cấu hình** (`RogueBoss.cs`): `Choir`, `PerBullet`, `InOneGo`, `Plenty` đọc từ `Config.Boss`; con số đã chốt nằm riêng ở nhóm `NumbersOfHim`. Nhóm mới: `WhomHeCounts`, `Ammunition`, `SomebodyMustCall`, `EndOfTheRoad` (bầy ×1,07 chỉ ở cuối chuyến), `WhoseBox` (thùng đạn và túi cứu thương cạnh người chơi). `SameFight` nay là trận trùm thật của 6 bot.

**Chạy trên cảnh thật ngoài Unity**: đặt `QA_STAGES`; từ 02:00 cả trận nhanh `Level_M1` cũng đọc từ scene (`stage-Level_M1.json`). Lần đầu chạy đủ luật trên cảnh này lộ ra 9 mục hỏng do bộ kiểm (đã sửa): Ông Gác đặt ra thì đi tuần chứ không đứng đợi; đội đứng ở chỗ xuất phát nằm trong đèn ông ta khi đi về; Ma-nơ-canh từ lát 2 chỉ tính mắt bot khi hết người thật (GD 6.3); số mới của C: đạn phòng nghỉ 85 %, đường đông +15 %.

**Túi cứu thương (lỗi VỪA, báo T 02:21, T sửa 02:25)**: luật "đạn rơi trong trận trùm chỉ giữ cho người chơi 6 giây" cũng áp vào túi cứu thương; người còn 40 máu mất túi cách 4,6 m sau 0,5 giây.

**AC-20 ở góc tường**: `ZombieLocomotion.PassedCorner` coi là đã qua góc khi còn cách 0,45 m, chân sau đâm thẳng vào tường. Bản vá ở `.tmp/qa/snapfix/Scripts/Sim/Zombies/ZombieLocomotion.cs`: đi thêm 0,25 m qua góc rồi mới rẽ. 40 chuyến: đứng lâu nhất 14,4 → 5,2 s. T chọn để 5.1 vì nó đổi băm BT-01.

**GT-03** (100 seed, trận nhanh có trùm): không thẻ mới 52 %, đủ năm thẻ 52 %, từng thẻ 52–59 %: lệch tối đa 7 điểm, đạt.

**SỐ TRÙM CHỐT (T, 02:25)**: 36/45/54, cuối chuyến ×1,07. T đo seed 1–300, QA đo 301–500 và trận nhanh. Kết quả ghi ở dưới.

**Số chốt lần cuối (T, 02:39): `runChorusScale` 1,11.** QA đo ngoài Unity, màn thật, mã `run` 02:39:
| Phép đo | Kết quả | Tệp trong `.tmp/qa/out/bench/` |
|---|---|---|
| Chuyến 6 bot, seed 301–500 | 80/200 = 40 %; trùm 80/195 = 41 %, 172 s; thắng 1.550 s; ba chặng đầu qua 98 % | `trips-111.jsonl` (1,07: `trips-final.jsonl`, 46 %) |
| Trận nhanh có trùm, 6 bot, seed 1–300 | 178/300 = 59 % (gộp với T: 283/500 = 57 %) | `quick-final.jsonl`, `quick-final-2.jsonl` |
| Cẩn thận / vội / đứng yên từ đầu | 41 / 66 / 0 trên 100 (cẩn thận gộp với T 135/300 = 45 %) | `quick-final.jsonl` |
| BT-06, bỏ máy sau khi gọi (`person stand=0`) | hạ trùm 52/100 | `quick-away.jsonl` |
| Bộ luật trên scene thật | 225/225 | `rules-0236.txt` |
`.tmp/qa/prepare-b5.sh [bản dựng] [dự án]` nay lấy cả hình học `Level_M1` và chạy `config_check --all-on`.

## 27/12 03:10 — trong lúc chờ exe bản 5

- **Lead 03:00**: AC-13 (đạn giữ 6 giây trong trận trùm) được duyệt, đã ghi vào `05-test-report.md`. Exe bản 5 dựng ở dự án chính, `Builds\Windows`, khoảng 04:15–04:30, lấy nguyên `run` sau 03:15.
- **CT-03 gộp 400 chuyến** (seed 1–200 của T, 301–500 của QA; `python -I .tmp/qa/pool.py <hai tệp>`): 146/400 = 36,5 % (32–41), trùm 147/381 = 38,6 %, trung vị 171 s, dài nhất 275 s, nhiều nhất 1 lần đưa về.
- **AC-17 tái hiện ngoài Unity**: `bash .tmp/qa/bench/run.sh <nguồn> sight seed=9 from=43.00,-0.01,140.04 feet=24.8,0.025,96.8` → lộ 22,9 %, năm điểm dò đều bị che. Đã gửi T, đề nghị thêm hai điểm ±0,15 m ở 1,0 m.
- **Người vội 66, cẩn thận 41**: tách từng yếu tố trong `out/bench/why-hurried.jsonl` (5 biến thể × 100 seed). Tới muộn −12 điểm, mở tủ thẻ với người thật −7, nhặt đồ không ảnh hưởng. Phần gục thêm nằm ở bot ghế 4 và 5. Đã gửi T cho 5.1.
- **Mục kiểm mới**: `qa.py film b5` (cảnh `film` trong `QaFilm.cs`): 1.200 khung phải bằng 20,00 s trận, bằng độ dài tiếng, và nhật ký không vượt phim; đã xếp vào `b5-1.txt` sau `barks`. `qa.py player` thêm lượt thứ tư: tệp cài đặt của bản 4 phải giữ nguyên mọi giá trị khi mở bằng bản 5.
- **Biên dịch thử agent** với mã cuối: ổ D nghẽn nên dùng `.tmp/qa/compile_in_place.py b5x .tmp/ws/run/Assets/GameZombie/Scripts` (không chép tệp). Kết quả ở `out/agent-b5x.txt`.
- **03:15 Sửa người giả lập** (`Person.cs`): không chuyển tiếp `Boss`, `Marks`, `Run` nên không thấy trùm; nay bench dừng ngay nếu thiếu phần nào của `IMatchView`. Trong chuyến đi người đó tự đóng cửa phòng an toàn và chọn đường. Số trận nhanh đo lại (`quick-people.jsonl`): cẩn thận 42, vội 63, vội chờ tới muộn 45, cẩn thận bỏ tủ 53, 6 bot 66 trên 100.
- **03:30 Chuyến đi có người dẫn** (`trip-people.jsonl`, đọc bằng `.tmp/qa/people.py`): cẩn thận 23 %, ngắm kém 20 %, vội 29 % và chỉ 714 s một lượt thắng (6 bot 1.544 s). Đã báo T và lead, để 5.1.
- **L-23, L-24** (cửa phòng an toàn): đã báo C. Cảnh `trip` chụp thêm `trip-doorstep-0…4` lúc cửa đóng.
- `QA_ASSETS` trỏ vào `run` thì trùm và chuyến đi TẮT (ở đó không có `CFG_Boss`, `CFG_Run`): chạy `trips` phải bỏ biến này.
- **Vì sao vội có lợi trong chuyến đi** (đếm từ `trip-people.jsonl`): zombie sinh ra mỗi chặng 162/172/228 (vội) so với 385/372/441 (cẩn thận); bầy 3,1/3,1/4,2 so với 4,0/4,5/5,2; chặng có lúc cạn đạn 0/2/38 % so với 35/86/95 %. Đã gửi T.
- **Hàng đợi `b5-1.txt` xếp lại** (03:31): nhóm đầu là cấu hình, người chơi thường, chuyến đi bằng phím, trùm, năm cảnh chặng, đi hết màn; bot và chuyến 6 bot chỉ 12 và 10 seed trước, phần còn lại ở nhóm 5; bỏ lượt tắt hết khóa. Đủ để kết luận lỗi chặn sau khoảng 2 giờ. Bản cũ: `b5-1.0330.txt`.
- **03:50 Riêng `safeAmmoShare` gần như không đổi độ khó** (`trips-levels.jsonl`, 6 bot, seed 1–200): 0,70 → 32 % (26–39), 0,85 → 36,5 % (400 chuyến), 1,00 → 41 % (34–48). Ở cả ba mức đội hết chặng 4 còn 5 % đạn. Đã gửi G; G đang đo nguyên bộ số ba mức đêm ở `.tmp/merge-g/trips/nights.jsonl`.
- **Bản 5 đang dựng**: 03:42:42 lead chạy `full-content` ở dự án chính. Mã `Scripts/{Sim,Host,Net,Client}` của dự án chính trùng `run` và trùng ảnh chụp `.tmp/qa/snap` (so lúc 03:34).
- **03:58 Cảnh và cấu hình của bản 5 (sau BuildAll 03:57)**: `config_check --all-on` ĐẠT (1.360 số, mọi khóa bật). Hình học 5 cảnh chặng + `Level_M1` trùng hoàn toàn với bộ đã dùng để đo cân bằng, chỉ khác thứ tự trong tệp và mã số đối tượng (`.tmp/qa/geodiff2.py`). Mọi số đo ngoài Unity vẫn dùng được cho exe này.
- **04:05 Tranh màn tải từng chặng** (`UI/Backdrops/T_Loading_P01…P05`, sinh 04:02) đã xem ở cỡ thật: rõ, không vật liệu lỗi, chữ biển đọc được. Hai điểm thấp: ở P03 ban công có chậu cây chắn trước biển "BẾN XE BẾN SƯƠNG" (dòng "PHÒNG VÉ · KHU CHỜ" bị che một phần); ở P04 cột nước ốp gạch trắng sáng hơn hẳn xung quanh. Xem lại hai chỗ này trong ảnh `stage-*` của exe.
- **04:27 Exe bản 5 xong** (`Builds\Windows`, 1.422 MB, dựng 1.214 s, 0 `error CS`). 04:28 đã chép vào `.tmp/qa/b5`, DLL của game giữ nguyên SHA-256. Hàng đợi `b5-1.txt` (49 lượt) chạy từ 04:29; thêm `trip-1280`, `trip-43`, `boss-1280` vào nhóm 6.

## 27/12 05:23 — bản 5 trên exe, nhóm 1 và 2 (chưa có lỗi chặn)

Hàng đợi `.tmp/qa/queue/b5-1.txt` (rút gọn theo lệnh lead 04:28; bản đủ: `b5-1.0429-full.txt`, chạy trên 5.1). Nhật ký `b5-1.txt.log`. Từ 05:21 lead đặt `lanes=0` để đo AC-29; lead tự bật lại, QA không đụng dòng này và không chạy dotnet trong lúc đó.

| Lượt | Kết quả | Ghi chú |
|---|---|---|
| `b5/config-exe` | 2 đạt | băm luật `c4d16ead1dd10b40`, 8 cảnh |
| `b5u/player` | 10 đạt | không tham số, giữ cài đặt cũ của bản 4 |
| `b5/trip-r1` | 68 đạt, 1 hỏng (bộ kiểm) + 8 đạt sau khi mở lại | cả chuyến bằng phím, chơi tiếp, `run.json` hỏng |
| `b5t/stages` | 52 đạt, 2 hỏng (bộ kiểm: luật chạy trong cảnh chặng 2) | cả 5 cảnh, 27 bộ cửa mỗi cảnh; ảnh ghép `.tmp/qa/view/st-*.jpg` |
| `b5t/boss`, `b5u/boss` | 37 đạt 1 hỏng (bộ kiểm); tiếng 15 đạt | sóng đẩy đủ 4 m sau khi sửa phép đo |
| `b5/walk-rifle-1` | cổng, bộ đàm đạt; người chơi kịch bản gục ở đợt trùm hai | chưa tới màn kết quả |
| `b5/bots-boss` 1–12 | thắng 8/12, 80 đạt 4 hỏng | AC-17 seed 8, 10 (Ông Gác đặt sẵn), AC-13 seed 9 (ngoại lệ trùm), AC-14 seed 11 (trận trùm) |
| `b5/trips` 1–10 | bộ kiểm dừng ở chuyến xong đầu tiên | trùng tệp nhật ký, đã sửa; chạy lại `b5t/trips` ngay sau `suite` |

- Hai nghi vấn của lead 04:46 (chặng 1 không kết thúc; giữ E ở cầu dao không có tác dụng) đều do bộ kiểm.
- PlayMode của lead: 46/50. Không ca nào chặn: `CoopFlow` quá hạn 5,002/5 s vì máy bận; hai ca HUD mức thấp; `AC37` lệch 0,12 micromet ở độ cao điểm sinh nhịp 2 → AC-37 ghi "hỏng, mức thấp", đề nghị làm tròn điểm lưới đi 1 mm ở Host.
- Lỗi mới: **L-25** (thùng loa đang hở không được đánh dấu), **L-26** (phòng an toàn: không nói phải bấm Tab để bầu lá của đội), **L-27** (con đặc biệt đặt sẵn đứng trong tầm mắt lúc vào trận; đã gửi G 05:22). Chờ lead quyết: AC-17 cho con đặt sẵn, AC-14 trong trận trùm.
- Nhìn ảnh cảnh chặng: ở `Stage_P04_P02` biển dọc "PHỞ BÒ TÁI" che chữ "Ạ" của biển "TẠP HÓA CÔ MẬN" (thấp); đèn pin chiếu trụ tường sáng cách 1 m vẫn cháy trắng, 5,4 % điểm ảnh ≥ 240 (L-13 còn).
- **Bộ kiểm 5.1**: `tools/qa/agent/QaNext.cs` (`nights`, `nightsagain`, `daily`, `dailyagain`, `dailygoeson`, `profile`) đã biên dịch với mã `.tmp/ws/next`, chưa chạy. Còn phải viết: `qa.py nights`, cảnh mưa, súng mới, treo máy và mời ra trên hai máy, RP-05/RP-14, `prepare-b51.sh`, `b51-1.txt`.
- **Lead quyết 05:26**: (1) AC-17 cho con đặt sẵn từ nhịp 1: bắt sửa trong 5.1, đã giao G (L-27); bản 5 ghi lỗi thấp, không chặn. (2) AC-14 trong trận trùm: duyệt ngoại lệ ("lead duyệt 27/12"), ngoài trận trùm giữ nguyên.
- **`b5/suite` xong 05:25** (12 cảnh kiểm, 760 s): 261 đạt, 4 hỏng, 0 lỗi log. Cả 4 đều do bộ kiểm: phép đếm "zombie lúc đầu trận" chưa cộng Ông Gác (đã sửa trong `QaCore.AtTheStart`). AC-26 khớp 6/6 trận, AC-35 đủ 61 dòng.

## 27/12 05:40 — bộ kiểm 5.1 đã viết đủ (chưa biên dịch lại, chờ lead đo xong AC-29)

- `tools/qa/agent/QaWeather.cs`: `rain` (2.000 chuyến có đúng nửa số lần chọn gặp mưa; vào mưa bằng phím; bốn giường tiếng mưa; sấm; trong nhà khô; cặp ảnh mưa/khô cùng chỗ) và `guns` (tiểu liên, mã tấu: đặt chỗ, đổi bằng E, nhịp bắn, chém ba con, tay đồng đội). `tools/qa/rain.py <thư mục ảnh>` đo độ nhìn thấy zombie trong mưa so với khô.
- `tools/qa/agent/QaIdle.cs` + `qa.py idle2 <bản>`: hai máy một phòng (RP-05, RP-14, hỏi ở 15 s, bot ở 20 s, phím nào cũng lấy lại, không giữ đội ở cửa phòng an toàn, "Mời ra").
- `tools/qa/agent/QaSafe.cs`: `alone` (L-26: thẻ tự mở, mục tiêu nêu phím, 45 s không bầu thì tự chốt) và phép kiểm khung quanh thùng loa hở (L-25) trong `boss`.
- `qa.py nights <bản>`: mười một lượt mở game không tham số cho RP-01, 04, 06–13, 15.
- `.tmp/qa/prepare-b51.sh [bản dựng] [dự án]`, rồi `bash .tmp/turn.sh qa python -I .tmp/qa/queue.py .tmp/qa/queue/b51-1.txt` (nhóm 1–4 khoảng 1 giờ 50, đủ để kết luận).
- **T báo 05:36**: AC-20 ở (17,54; 107,74) của `Stage_P02_P01` là góc `Stall_Closed`, nhánh `corner` đã sửa (bản 5: 180 lần đứng ≥ 2 s trong 60 chuyến, lâu nhất 14,4 s; `corner`: không quá 2,3 s). Khi có exe 5.1 chạy lại `trips --seeds 1-10` và xem chuyến 10.

## 27/12 06:55 — bản 5: KHÔNG CHẶN, báo cáo đã ghi; đang soạn hàng đợi cho exe 5.1

- `05-test-report.md` đã điền cột bản 5: AC đạt 31, hỏng mức thấp 2 (AC-17 = L-27, AC-20 = L-19), chờ 5 (AC-25, 27, 28, 29, 38). Trên exe 1.157 mục kiểm, 1.076 đạt, 81 trượt (phân loại ở mục 1 của báo cáo). Điền lại bằng `python -X utf8 -I .tmp/qa/fill5.py write` (chữ ở `STATE`).
- L-20 (tay cháy sáng) hết trên bản 5: 18 cặp ảnh, 0,0 % điểm ảnh của tay ≥ 225 (`tools/qa/arms.py .tmp/qa/out/b5/aimed`, nhẹ hơn `aimed.py` nhiều).
- Gói mạng: theo thiết kế, 45/45 kiểm đạt trên `next` (`bash .tmp/qa/bench/run.sh D:/DuAn/DUAN-AI/Game-Zombie/.tmp/ws/next/Assets/GameZombie packets seeds=1-3 for=60 loss=0.1 delay=0.1`).
- AC-29: bản vá đo (giữ xác, bot quay đầu khi kẹt) đã ở trong `next` từ 06:39; thử ngoài Unity bằng `run.sh … perf view=holdout|market-wide|boss`. Vá từ gốc dự án: `git apply --directory=.tmp/ws/next`, đừng đứng trong `next` (git bỏ qua trong im lặng).
- Đã xóa 1.975 ảnh và nhật ký dài của bản 3 trở về trước (5 GB), giữ JSON, bảng tóm tắt, nhật ký ngắn.
- Đã trả lời T (AC-13 là ma-nơ-canh, AC-20 chạy lại ở 5.1, chỗ đứng 12,6 s ở `Stage_P03`) và G.
- Việc tiếp: (1) `Person.cs` chuyển tiếp `Rain`, AC-17 bỏ ma-nơ-canh ở `Stage_P02_P01`, số ×0,95 của đêm dễ, ảnh 1280×800; (2) một hàng đợi duy nhất cho 5.1, việc có khả năng chặn đi trước; (3) RP-03 200 seed mỗi mức khi `corner` vào `next`.

## 27/12 07:09 — hàng đợi 5.1 đã sẵn sàng; bộ kiểm khớp `next` lúc 07:08

- **Chạy khi có exe 5.1** (hai lệnh, từ gốc dự án):
  1. `bash .tmp/qa/prepare-b51.sh [bản dựng] [dự án]` (chép, cắm bộ kiểm, so cấu hình với mã, hình học các màn vào `.tmp/qa/bench/level51`, bộ luật ngoài Unity). Phải thấy `QA_NEXT` và `QA_BEHIND`; thiếu nghĩa là bản dựng chưa có mã 5.1.
  2. `bash .tmp/turn.sh qa python -I .tmp/qa/queue.py .tmp/qa/queue/b51-1.txt` (chạy nền, `timeout` 7200000; hết giờ thì chạy lại lệnh cũ sau khi bỏ các dòng đã xong).
- **Hàng đợi `b51-1.txt`, một exe một lúc.** Nhóm 1 trả lời câu "có chặn không" trong khoảng 30 phút: cấu hình, mở như người chơi, cả chuyến bằng phím + lưu + mở lại, **sáu chuyến có mưa trên ba kiểu đêm** (`trips … --extra "-qa-nights 0,1,2 -qa-rain 2"`, mới), súng máy và mã tấu, hai máy, sáu máy, trùm, bầy bị bỏ lại (`behind`, mới). Nhóm 2–4 (hết khoảng 1 giờ 45) là phần mới kỹ hơn và tiêu chí M1; nhóm 5–8 là việc dài. Thứ tự cũ: `b51-1.old.txt`.
- **`corner` đã được tính tới**: `RogueBehind.cs` (LB numbers, stand, boss, shelf), các cảnh cũ gọi `TheWayIsClear()` để không bị cộng thêm đợt. Bộ luật ngoài Unity trên `next` 06:53: **230 đạt, 0 hỏng** (`.tmp/qa/out/bench/rules-51c-2.txt`).
- **Ba thay đổi của G lúc 07:01 đã theo kịp**: "Chơi tiếp · Dạo Đêm · Chặng 2/4", tiêu điểm đầu ở Dạo Đêm tới khi thắng chuyến đầu, bỏ nút chép mã. Kiểm 0,4 giây đầu của bảng thẻ và câu hỏi lại ở "Bỏ, sang hôm nay" cũng đã có.
- Ảnh thêm cỡ 1280×800; Ông Gác ở 2/8/25 m trong `speciallooks` (HT-01); `trip` chụp cả ảnh nơi tới ở 2,6 giây.
- `trips.py` chấm theo kiểu đêm (RP-03: 50–70 / 20–40 / 0–15 %), dưới 10 chuyến thì chỉ in chứ không chấm tỉ lệ.
- **Còn chờ**: số mặc định cuối của T (07:20) rồi mới chạy RP-03 (200 seed mỗi đêm, một tiến trình, `variants/b51-nights.txt` và `b51-people.txt`). Lúc 07:07 CPU 99 % (T, Unity, Blender) nên chưa chạy gì.

## 27/12 07:42 — số cuối của T, thử ngẫu nhiên, và năm điểm về thẻ

- **Số cuối của T đã vào `next` lúc 07:21** (`runChorusScale` 1,11; `botSlotRefreshSeconds` 3: đồng đội không chạy theo mỗi lần người chơi ngó nghiêng). Ảnh nguồn mới `.tmp/qa/snap51d` (giống `next` lúc 07:39). Bộ luật ngoài Unity: 229 đạt, 1 hỏng do phép kiểm còn ghi 1,1 (đã sửa, chạy lại đạt).
- **Thử ngẫu nhiên** (`bash .tmp/qa/bench/run.sh <nguồn> fuzz seeds=1-240 threads=2 twice=10`, mới): 1–6 "người" bấm loạn mọi phím, dịch chuyển, gửi số NaN, bỏ máy rồi quay lại, trên mọi kiểu đêm, đường, bộ thẻ, chặng và trận nhanh; sau mỗi bước kiểm máu, đạn, túi, súng không sinh ra hay mất đi, thẻ, số zombie, mưa. `snap51c`: 240 lượt, 24,9 giờ chơi. `snap51d`: 240 lượt, 17,8 giờ chơi. **0 lỗi, 20 lượt chạy đôi trùng băm.** Chỉ kiểm ngoài Unity (`.tmp/qa/out/bench/fuzz-51d-2.txt`).
- **Thẻ, đã báo G 07:41**: chuyến trọn cho 7 lá mỗi người, giao diện tính 4–5.
  - L-28 THẤP: trang "Thẻ của đội" chỉ hiện 4 lá mỗi người; bảng kết quả 7 ô chạm số "Zombie hạ" khoảng 4 px; ảnh chuyến vẽ 5 lá. Đọc từ mã và ảnh bản 5, chưa chụp trên exe.
  - L-29 THẤP: C14 luôn sáng khi cầm mã tấu (đã chạy ngoài Unity, hỏng).
  - L-30 THẤP–VỪA (thiết kế): người mới có 8 lá cá nhân, chuyến cho 7 lượt rút, lượt cuối còn 2 lá; cuối chuyến ai cũng có 7/8 lá.
- Luật mới `RogueGuns.cs`: mã tấu hạ mọi loại zombie đúng số nhát theo máu (ma-nơ-canh sau khi đẩy), trùm không mất gì, "Đổi Băng" và "Góp Đạn" bỏ qua người cầm mã tấu, hộp đạn không bị mất. 6/7 đạt, cái hỏng là L-29.
- Bộ kiểm exe có thêm: trang đội đủ 7 lá, hàng 10 lá trên súng, lời mời 2 lá (phím 3 không làm gì), bảng kết quả khi mỗi người 7 lá, thẻ đè chữ ở mọi màn. Biên dịch với `next` lúc 07:40: đạt (`b5x`).
- C đang đo ba mức đêm và súng mới bằng bộ mô phỏng của mình (`.tmp/run-c/trips/n0…n2.jsonl`), nên QA chưa chạy RP-03 để không tranh máy; khi C xong QA đối chiếu bằng seed khác (201–400).

## 27/12 08:10 – sửa bộ đo, kiểm lại mã cuối của 5.1
- **Lỗi của bộ đo QA (không phải của game):** `bench/src/Play.cs` và `Fuzz.cs` áp mức đêm rồi `MatchSimulation` lại tự áp lần nữa. Đêm Thường không đổi gì; đêm dễ thành quá dễ, đêm khó thành quá khó. Hệ quả: trong `people-51d` **chỉ hai dòng đêm Thường dùng được** (cẩn thận 18/60 = 30 %, ngắm kém 8/60 = 13 %); các dòng đêm 0 và đêm 2 BỎ, tệp đổi tên thành `people-51d-BO-ap-hai-lan.jsonl`. Chưa báo số nào trong đó cho ai. Bộ đo của C chỉ áp một lần (`RunCarry.Begin(seed)` không mang mức đêm), số của C dùng được. Fuzz: 0 lỗi vẫn đúng, chỉ là các chuyến đêm 0/2 ở đó cực hơn hoặc nhẹ hơn thật.
- Đã sửa hai tệp trên. Danh sách đo lại: `.tmp/qa/variants/b51-people3.txt` (đêm dễ người mới, đêm khó).
- Mã `next` 08:03 = mã đang dựng 5.1 trong `rogue-gfx` (so từng tệp, không khác). Ảnh chụp `snap51e`. Bộ kiểm + Sim + Host + Net + Client biên dịch: đạt 08:04:30. Bộ luật ngoài Unity: **238/238** (`out/bench/rules-51e.txt`), có cả: Năm Viên Cuối và Đổi Băng không sáng khi cầm mã tấu (L-29 đã hết, mới kiểm ngoài Unity).
- Lượt dựng 5.1: `next51` giữ khóa Unity từ 08:02, bước build từ 08:03.
- 08:16 thêm vào bộ kiểm (biên dịch với mã 08:03: đạt): (1) `tools/qa/contrast.py` đo tương phản WCAG của mọi dòng chữ trên ảnh chụp từ exe, mỗi ảnh có `<ảnh>.texts.json` đi kèm; thử với đáp số biết trước đúng 21 / 4,54 / 3,03. (2) `qa.py nights <bản> upgrade`: `settings.json` và `run.json` của bản 5 nằm cạnh exe mới. (3) kịch bản `rainlook`: ba cảnh có mưa, bốn hướng nhìn, chấm phần trắng/đen/độ sáng (phố khô của bản 5, 77 ảnh: trung bình 24–99, trắng nhiều nhất 6 %). (2) và (3) nằm trong nhóm 1 của hàng đợi `b51-1.txt` vì có thể chặn. Lý do có (3): ảnh thử của d1 lúc 07:56 cho cảnh mưa sáng trung bình 0,90, d1 đang truy.
- `.tmp/qa/tags51.py <bản>`: bảng số mục theo nhãn, dùng cho mục 6.4 của báo cáo.

## 27/12 08:22 – đo lại đêm dễ, đêm khó; trả lời T
- **Nội dung 5.1 trong `rogue-gfx` (dựng 08:10) đã soát trước khi có exe:** cấu hình ĐẠT, 1.505 con số, chỉ `foundGuns` khác mã, đúng chủ ý (`out/b51/config-truoc-exe.txt`); hình học sáu cảnh trùng bản 5, chỉ khác thứ tự và mã tệp (`bench/level51`).
- **Chuyến có người giả lập dẫn, 60 seed (201–260), `snap51e`, mức đêm áp đúng một lần** (`out/bench/people-51e.jsonl`):
  - Đêm dễ, người mới (11 thẻ): cẩn thận 34/60 = 57 %; ngắm kém 17/60 = 28 %. Chỉ rơi ở trận trùm.
  - Đêm Thường (từ `people-51d`, hai dòng này không dính lỗi áp hai lần): cẩn thận 30 %, ngắm kém 13 %.
  - Đêm khó: cẩn thận 0/60, ngắm giỏi gấp đôi 0/60, 6 bot 2/60 (C: 10/150). RP-03 chỉ đặt khung cho 6 bot (0–15 %) nên vẫn đạt, nhưng tay nghề người chơi không đổi được kết quả. Đang thử hạ từng hệ số (`variants/b51-kho.txt`).
- **T (08:17):** `MoveAlong` trong `RealWorld.cs` đã là bản mới từ 06:53, hằng số khớp. Không ca nào của QA đo "3 s từ tiếng hú". Chỗ (−20,86; 55,94) ở `P03` nằm trong lượt `trips 1-10`, sẽ báo T.
- Thêm `tools/qa/agent/QaGaze.cs`: đếm bot đứng nhìn tường (thước của T: tia 2,5 m, đứng yên) trong mọi lượt `trips`, `bots`, `walk`; kịch bản `waiting` (đứng 30 s ở chỗ hẹp nhất của ba màn, sáu ảnh mỗi màn, rồi 12 zombie tới). Đã vào hàng đợi nhóm 3.

## 27/12 08:30 – hiệu năng 5.1 cần chỉnh trước khi đo; hàng đợi cuối
- **`tools/perf-gate.py` dòng 13 vẫn đòi `renderScale` 0,77** (cũng ghi ở mục 5.1 của `01-requirements.md`), còn mức "Cao" của 5.1 là 0,86: mọi lượt AC-29 của 5.1 sẽ bị loại với lý do "setup: renderScale=0.86". Tệp của lead, QA không sửa.
- **Lần mở đầu trên GTX 1660 SUPER tự chọn "Rất cao"** (`GraphicsTierApplier.Suggested`: từ 5.600 MB), trong khi AC-29 chỉ đo "Cao". Số "Rất cao" của bản 5 do lead đo một lượt mỗi góc (`.tmp/perf/b5x`): horde-close 78,0 (1 % thấp 53,4), market-wide 106,4 (59,4); holdout 130,5 (90,1, thiếu xác), boss 122,9 (81,8). 5.1 nặng thêm (đèn bù của đèn pin, gương nước, mưa) và không góc đo nào có mưa.
- `qa.py quiet <bản>` xếp lại, tối đa 35 phút: AC-29 ba góc ba lượt trước; rồi mỗi góc một lượt "Rất cao"; rồi kịch bản mới `rainspeed` (một con phố, 100 zombie đang đuổi, khô rồi mưa, "Cao" rồi "Rất cao", đòi ≥ 60 / 1 % thấp ≥ 45 và mưa tốn ≤ 1,2 ms); rồi hình dài phút đầu, AC-25, H-17, S-12. Đã biên dịch với mã 08:03, chưa chạy.
- Đã soát trước khi có exe: sổ giấy phép có đủ 50 tệp nguồn mới của 5.1; hướng dẫn chơi của lead khớp mã và cấu hình; chữ giao diện mới không lỗi chính tả.

## 27/12 09:36 – sau lần máy tắt 08:48: chờ exe 5.1, chỉ chạy nhóm 1
- Tệp của QA nguyên vẹn (không tệp nào có byte 0; `qa.py` biên dịch được). `kho4`, `kho5` và lượt `fuzz` trên `snap51f` mất, theo lệnh lead không chạy lại.
- Lead chốt 08:34: `perf-gate.py` đổi sang 0,86; card 6 GB mở lần đầu ở "Cao" (mốc 6.500 MB); đêm khó `hordeScale` 1,1 (6 bot 27/250 = 10,8 %; người giả lập 6/100 trong `out/bench/kho3-51f.jsonl`).
- Mới trong `qa.py`: mọi lượt chạy đọc bảng TCP/UDP của tiến trình 5 lần mỗi giây (`<lượt>.sockets.json`, nối ra ngoài máy là hỏng; thử với tiến trình mẫu có và không nối ra ngoài: đúng); `rainroad <bản>` chạy chặng 2 bằng `-gz-road mua`, chấm độ sáng ba ảnh (0,05–0,6).
- `prepare-b51.sh` chia bước: `copy code config geometry rules`. Đã làm trước `code` và `config` trên dự án chính 09:31: mã = `snap51f` + `hordeScale` 1,1 = cây `next`; cấu hình ĐẠT (1.512 số); `submitAnalytics` 0.
- Hàng đợi tách đôi: `queue/b51-g1.txt` (nhóm 1) rồi DỪNG, báo lead; `queue/b51-g2.txt` (nhóm 2–8) chỉ chạy khi lead cho suất.
- Chỉ dừng tiến trình của mình bằng `.tmp/qa/stop-mine.ps1` (không có `-Stop` thì chỉ liệt kê).

## 27/12 10:35 — exe 5.1, nhóm 1 (đang chạy, hàng đợi `.tmp/qa/queue/b51-g1.txt`)

**Chưa thấy lỗi chặn.** Mọi lượt: 0 lỗi trong log của game, 0 exception, không mở cổng TCP/UDP nào khi chơi một mình.

| Việc | Kết quả |
|---|---|
| chép bản dựng, bốn DLL | đạt |
| `config-exe` | 2/0; 994 số, 9 số khác có chủ ý; băm cấu hình `bae2617d29c113d8` |
| `player` + `stored` + `damaged` + `old` | 10/0; menu sau 2,9 s; lần mở đầu chọn mức Cao |
| `upgrade` | b51 3/1 (bộ kiểm sai: tệp mẫu có bit không thể có, mong nhòe chuyển động bật), b51t 4/0 |
| `trip` | 76/1, `trip-r1` 76/1, `trip-r1-again` 8/0. Mục trượt là giới hạn 2,9 s của tôi quá chặt (đo 2,885 s), đã sửa |
| `rainroad` | đạt: độ sáng 0,287 / 0,211 / 0,205; trắng ≤ 0,2 % |
| `panels` | 1/0 |
| `rainlook` | 3/0 |
| `trip2` | đạt |
| `net6` | đạt: 8,4 KB/s mỗi khách, gói lớn nhất 1.193/1.200, không rơi gói |
| `trips-rain` | 0/6 tới cầu dao: DO BỘ KIỂM, xem dưới |
| `guns` | hỏng sau 1 s: bộ kiểm chạy trước khi menu lên, đã sửa |
| `auto` (`-gz-run -gz-seed 2`, đồng hồ của game, không bộ kiểm) | chặng 1 qua ở 398,5 s, chặng 2 qua ở 398,4 s |

**Báo động nhầm lúc 10:26 (đã rút 10:31).** Sáu chuyến kẹt ở cổng chặng 1 (20; 60). Từ 5.1 cánh cổng chỉ trượt trong `MatchRunner.Update` khi không `Paused`; bộ kiểm tua nhanh bằng `Paused = true` + `StepTicks`, cánh có `BoxCollider` riêng nên chắn thật. Lead đã sửa `GateWorld.Apply` (tắt collider của cánh khi Open). Bộ kiểm: `QaCore.SlideByHand` trượt theo từng bước; đã biên dịch vào `b51t`.

**Lỗi thấy trên 5.1**
- L-31 VỪA (G, lead đã sửa trong `next`): "Ảnh chuyến đi" trống. Gốc: `UIDocument` của ảnh là con của giao diện chính.
- L-32 THẤP–VỪA (d1, đang sửa): vân lưới bóng đèn pin trên tường góc xiên, `.tmp/qa/out/b51/rainroad/autoplay-3.png`.
- N6 còn sót: "Giữ [E] Chưa đóng được, còn người ở ngoài"; "nghỉ lần chót" chạm đầu lâu trên bản đồ.

**Lệnh lead 10:31:** bỏ `auto` seed 9; chạy `boss`, `behind`, `guns` trên b51t rồi báo cáo nhóm 1. Unity đang chạy ở dự án chính; từ 10:45 mỗi lần một exe, không `net6`. Exe kế tiếp có: mã cổng, ảnh chuyến đi, đèn pin trễ ≤ 1,5°, hình các chặng (biển hiệu, ban công, bếp, sạp), thoại theo khoảng cách (VC-01…VC-08, `.tmp/handoff/voice-chat.md`, mã ở `.tmp/ws/voice-chat`). Soạn trước phép kiểm cho năm thứ này; exe mới chạy đủ nhóm 1–4 và khối đo máy rảnh (`qa.py quiet`).

## 27/12 10:47 — nhóm 1 trên exe 5.1 xong: KHÔNG CHẶN (đã báo lead 10:40)

326 phép kiểm: 321 đạt, 5 trượt, cả 5 do bộ kiểm (đã sửa). 0 lỗi trong log của game, 0 exception, chơi một mình không mở kết nối nào.
Thêm sau bảng 10:35: `auto` seed 2 hết chuyến, exit 0 (398 + 398 + 430 giây, chặng 3 trong mưa, thua ở trùm giây 343); `boss` 50/0 + `bosssound` 21/0; `behind` 7/0; `guns` 17/0. Sáu chuyến có mưa, bảng ba mức đêm từ menu và nhóm 2–8 để cho exe sau.

**Lỗi thêm:** L-33 THẤP (d2 hoặc C) tiểu liên nằm trên nền gạch bếp tối ở `Level_M1`, 3 m gần như không thấy: `.tmp/qa/out/b51t/guns/gun-Smg-lies-3m.png`. L-34 THẤP (d1) cột trắng mảnh gần người chơi cháy trắng dưới đèn pin: `.tmp/qa/out/b51t/boss/boss-called.png`, `.tmp/qa/out/b51u/rainlook/street-Stage_P02_P01-0.png`.

**Phép kiểm mới, đã thử trên 5.1 để chắc nó bắt được lỗi (bản `b51u`):**
| Kịch bản | Trên 5.1 | Trên exe sau phải |
|---|---|---|
| `lamp` | TRƯỢT đúng như mong: đèn pin trễ tới 21,4°, 12 khung hình sau khi dừng còn 4,9° | ≤ 1,6° và ≤ 0,35° |
| `tools/qa/grid.py` trên ảnh `lamp` | 1/40 ảnh có vân lưới (`lamp-2-quick-00.png`, khung hình đầu sau khi quay nhanh; 2 khung sau đã hết) | 0 ảnh từ khung thứ 2 trở đi |
| `stages` (quét cả thân người qua cổng) | TRƯỢT đúng như mong: cổng và cửa đã Open vẫn chắn thân người tới khi cánh trượt xong | 0 bộ cửa sai |
| `rainlook` có thêm 15 ảnh ngoài phố | 3/0; mưa trên ba chặng nhìn được, không trắng không đen | như cũ |


## 27/12 11:16 — chuẩn bị xong cho exe kế tiếp (`b52`); đang thử sớm mã `next` trên bản xem trước `b52p`

- **Hình học không đổi:** sáu cảnh của dự án chính sau BuildAll 10:41 (đã có stage-fix) trùng bản 5 về hộp va chạm, NavMesh, điểm sinh, vật phẩm, cổng, cửa (`python -X utf8 -I .tmp/qa/geo_same.py .tmp/qa/bench/level <thư mục trích>`; chỉ khác thứ tự và số hiệu vật thể). Phải chạy lại sau lượt nướng của d2.
- **Chạy khi có exe:** `NAME=b52 bash .tmp/qa/prepare-next.sh copy code config geometry` (hình học tự so với bản 5, mã tự so với exe 5.1 ở `.tmp/qa/scripts-51`), rồi `bash .tmp/turn.sh qa python -X utf8 -I .tmp/qa/queue.py .tmp/qa/queue/b52-g1.txt` (nhóm 1–4). Nhóm 5–8: `b52-g5.txt`, chỉ chạy một lần trên bản cuối. Máy rảnh: `qa.py quiet b52`.
- **Phép kiểm mới** (mã ở `tools/qa/agent/{QaVoice,QaSigns,QaLamp}.cs`, `tools/qa/voice.py`):
  | Lệnh | Kiểm gì |
  |---|---|
  | `voice b52 b51u` | thoại hai máy: công tắc, micro, phím; nghe theo khoảng cách; thì thầm/nói/hét; loa trái phải khi quay người; tắt tiếng từng người; gói giả, gói lặp, tràn gói; bộ đàm; kết quả; khách khác phiên bản bị từ chối |
  | `net6 b52 "" 6 --talk synth:-20` | sáu người cùng nói: độ trễ, mất gói, băng thông; và (mọi lượt `net6`) lời thoại nhân vật có giống nhau trên mọi máy không, cùng mức với `SixMachinesHearTheSameLines` |
  | `lamp b52` | đèn pin trễ tối đa 1,5 độ, vân lưới trên ảnh |
  | `guns` | thêm dấu trên súng nằm đất (có ở 3–8,8 m; không ở 1,2 m, 11 m, sau tường, khi ngắm), ảnh chạy khi cầm mã tấu |
  | `nights … nights` | dòng "Mở khóa" dài nhất trong mọi tổ hợp thẻ, năm cỡ cửa sổ |
  | `trip` | không còn chữ "Giữ" khi cửa phải đợi người |
- `queue.py` luôn gọi `python -X utf8`.
- `stages` trên b51u: 47/6. Bốn mục trượt đúng như mong (cánh cổng 5.1), hai mục do bộ kiểm tua nhanh không gọi `Physics.SyncTransforms`, đã sửa, chưa chạy lại.
- `b52p` = cảnh và asset của exe 5.1 + bốn DLL biên dịch từ cây `next` lúc 11:15 (không trường serialize nào đổi). Hàng đợi `.tmp/qa/queue/b52p.txt`.

## 27/12 11:30 — bản xem trước `b52p`: thoại hai máy ĐẠT, súng nằm đất ĐẠT; dừng exe theo lệnh lead, phép kiểm cho 5.2 đã soạn xong

**Lệnh lead 11:20:** không mở exe nào cho tới khi lead báo (d2 đang nướng sáng bằng card màn hình). Bốn lượt còn lại của `b52p.txt` đã rút (`#cho-lead`).

**Thoại, hai exe thật, âm thanh thật (`.tmp/qa/out/b52p/voice.txt`, 30/1 trong game, 22/0 trên dây):**
| Tiêu chí | Đo được |
|---|---|
| VC-02 độ trễ | giữa 107 ms, 95 % dưới 178 ms, dài nhất 305 ms; đường êm mất 0/1.841 gói |
| VC-03 ai nghe | loa phải hơn loa trái 24,6 dB khi chủ phòng ở bên phải, ngược lại khi ở bên trái, 0,1 dB khi ở sau; 8 m nhỏ hơn 2 m 10,3 dB (trung bình cả câu); 18 m im. Thì thầm/nói/hét: 8/16/28 m, trùng tầm zombie |
| VC-03 riêng tư | tắt công tắc, tắt micro, nhả phím V: 0 gói rời máy; ngoài tầm: chủ phòng không gửi gói nào |
| VC-04 gói giả | lặp 196, mạo danh 54, rác 76, tràn 308 gói bị chủ phòng bỏ; trận chạy tiếp, 0 lỗi, không có tiếng của ai khác |
| VC-06 băng thông | gói 335 byte, nhiều nhất 25 gói mỗi giây |
| VC-08 | rời phòng: không nghe, không gửi |
| Khác | bộ đàm khi chết (45 m), màn kết quả, tắt tiếng một người bằng bàn phím, khách khác phiên bản: đạt |

**Lỗi mới**
- L-35 THẤP (ghế thoại hoặc G): phòng chờ 1280×720, nút micro ép hàng tên: tên súng dính vào "✓ Sẵn sàng" / "Chưa xong"; chữ "Mời ra" cần 88,5 điểm, ô có 84. `.tmp/qa/out/b52p/voice-speaking/S-voice-lobby-host.png`, `voice-hearing/S-voice-lobby-guest.png`.
- L-36 THẤP (họa sĩ): bản đồ mới (10:35) đã hết lỗi "nghỉ lần chót" chạm đầu lâu, nhưng mũi tên "đang ở đây" che 26 % nét chữ "còn đạn" ở tạp hóa 1 (và chạm "nhớ kéo cửa cuốn" ở tạp hóa 2). `python -X utf8 -I tools/qa/map.py Assets/GameZombie/UI/Run`, ảnh `.tmp/qa/view/map-crop.jpg`.
- L-33 (tiểu liên khó thấy) hết trên `b52p`: có dấu ở 3, 6 và 8,8 m, không có ở 1,2 m, 11 m, sau tường và khi ngắm.

**Phép kiểm viết thêm sau 11:16:** `tools/qa/map.py` (ghi chú trên bản đồ); `nights … upgrade` có thêm tệp của 5.1 (cài đặt có micro bật, hồ sơ, chuyến dở `out/b51/kept-run.json`); `net6 … --talk` tính gói mất thật (bỏ những gói chủ phòng cố ý không gửi vì quá xa); đường xấu `50,5` có mức riêng.

**Chưa chạy lần nào trên exe thật:** `net6 --talk` (sáu máy, đường xấu), dòng "Mở khóa" dài nhất, nâng cấp từ 5.1, chữ "Giữ" khi cửa chờ, ảnh chạy với mã tấu.
**Máy không kiểm được:** micro thật, nghe bằng tai (chất tiếng, vọng loa), hai máy tính khác nhau qua mạng thật.

**Thứ tự trên exe 5.2** (`queue/b52-g1.txt`, 33 lượt): 1a 12 phút (mở, tệp cũ, trọn chuyến, cổng, thoại hai máy), 1b ~29 phút, nhóm 2 ~25, nhóm 3 22, nhóm 4 30. Máy rảnh: `qa.py quiet b52` 35 phút.

## 27/12 11:45 — Ảnh chặng 5.2 (lead 11:32: xem ngay từng chặng, báo lỗi đáng nướng lại; vẫn KHÔNG mở exe)

- Công cụ mới: `bash .tmp/qa/view/stage_look.sh <chặng>` (bảng ảnh 2x2 + bảng sáng/cháy/đen, `levels.py`); `python -X utf8 -I tools/qa/signs.py [chặng…]` (lưới thật của mọi mảnh: bao nhiêu chữ của tên biển bị vật treo gần che, từ các chỗ đứng trong phố; năm chặng hết khoảng 50 giây).
- Đã xem bằng mắt: `Stage_P01_P02` 20 ảnh, `Stage_P02_P01` 21, `Stage_P04_P02` 20.
- **L-37 (THẤP–VỪA, d2), đã nhắn lead 11:41 và đính chính 11:42:** `Stage_P02_P01`, biển chỉ đường "CÀ PHÊ VÕNG ÚT LÀNH" (10; 4,6; 67,8) bị lồng sắt `Upper_Window_4m` (8,8; 4,0; 68,0) che 39 % chữ ở chỗ xấu nhất, trung bình 14 %. Ảnh `.tmp/shots/stages52/Stage_P02_P01/joint-1-north.png`. Số sạch đã kiểm: `p.At(10f, 3.45f, Depth - 0.28f)`, cỡ 1,0 (0 % che, không vật nào chọc qua). 3,35 m cỡ 1,15 thì mái đúc đâm qua mép dưới. Ba chặng kia dùng tường chắn mái, 0 %.
- Xe đổ: thế nằm đúng vật lý (gương, gác chân, baga chạm đất; bánh trước hở khoảng 24 cm). P01_P02 và P04_P02 không có bóng dưới xe nên trông như nổi. Thấp, không cần nướng lại.
- N7 còn: hộp cầu dao đè lên cửa chớp ở `Stage_P02_P01/close-safe-sign.png`; ở P01_P02 đè lên cửa ra vào. Thấp.
- Hình học sáu cảnh dựng lúc 11:17–11:21 so với bản 5: giống hệt (`.tmp/qa/out/b52/geometry.txt`, 11:42). Không phải chạy lại bước `geometry` sau khi nướng, trừ khi cảnh được dựng lại.
- Bản đồ: bản vẽ mới trong `next` PASS sáu trường hợp (`tools/qa/map.py`, lead đã đổi hai ô NOTES). Dự án chính còn bản cũ 11:14.
- **11:52, đủ năm chặng (93 ảnh), đã báo lead.** P01_P05 và P03 không có gì bắt buộc nướng lại.
  - Biển BẾN XE lớn ở P03 (3,4; 5,35; 79,5): 0 % chữ mất ở cổng, bộ đàm, hai vòng điện; 34 % ở (−5; 75), 39 % ở (9,6; 77). Để nguyên. Nếu nướng lại vì việc khác: đổi `Upper_Balcony_4m` (2; 4; 80) thành `Upper_Window_4m`, còn 0 % ở 151 chỗ (`.tmp/qa/sign_benxe.py`).
  - **L-38 (THẤP):** hai biển "BIA TƯƠI" ở P05 bị mái đúc đâm ngang. Sửa đã kiểm: `P05PhoQuan.cs` dòng 138–139, cao 3f thành 3.4f ở (−1,16; 10,4) và (−0,84; 39,6) (`.tmp/qa/sign_bia.py`).
  - So với lần nướng trước (`.tmp/qa/view/compare_bakes.py .tmp/shots/stage2 .tmp/shots/stages52`, 79 góc): sáng trung bình 61,2 và 61,3; không góc nào tối đi quá 4/255.
- **Lead 11:46:** L-37 sửa đúng số của QA trong `Editor/Art/Pieces/AlleySign.cs`, nướng lại riêng `Stage_P02_P01`; ảnh sẽ ở `.tmp/shots/stages52b/Stage_P02_P01`, việc của QA: xem `joint-1-north.png` ngay, chú ý cháy sáng vì hai đèn "Sign". Bóng dưới xe đổ: để lại, ghi vào báo cáo mức thấp.

## 27/12 11:58 — Bàn bộ đàm ở P03, hướng dẫn chơi, khung báo cáo cuối

- **Bàn bộ đàm với cây dù (`Stage_P03`, lead hỏi lúc 11:32):** đo bằng lưới thật (`.tmp/qa/view/radio_table.py`) và nhìn `way-7.png`. Bàn, bộ đàm, dù không xuyên nhau: cột dù qua mặt bàn kiểu bàn ngoài trời, cách bộ đàm 6 cm, chân đế ở đất.
  - **L-40 (THẤP, d2):** bóng đèn `Lamp_Bulb` (−11,95; 2,45; 62) treo hụt 11 cm dưới vải dù (vải ở đó cao 2,56 m). Sửa: cao 2,45f thành 2,56f ở `P03BenXe.cs` hàng `Place(yard, "Lamp_Bulb", …)`. Không đáng một lượt nướng riêng.
- **Hướng dẫn chơi** `.tmp/next52/HUONG-DAN-CHOI.md`: mọi con số và mọi tên nút, tên mục khớp mã và cấu hình của `next` (kiểm bằng đọc, `.tmp/qa/guide_words.py`).
- **Khung báo cáo cuối:** `.tmp/qa/05-draft52.md` (còn chỗ `{{…}}` chờ số của exe 5.2); bảng 38 tiêu chí tự điền bằng `python -X utf8 -I .tmp/qa/fill52.py b52 [b52t…]`, `… write TỆP b52 …` thay phần giữa hai dấu `<!-- AC -->`.
- `tools/qa/signs.py Stage_P02_P01` trên cảnh vừa dựng lại: biển L-37 ra khỏi danh sách (dưới 25 % ở mọi chỗ đứng).

## 27/12 12:28 — L-37 đóng, phần đo máy rảnh vào chuỗi, phép kiểm 5.3, bốn test PlayMode đỏ

- **Lệnh lead 11:59:** L-37 nướng lại xong, nhìn lại một lần là đóng (đã xem 12:01: đọc trọn tên, không cháy: ĐÓNG). L-38, L-40 vào danh sách 5.3. BẾN XE ở P03 để nguyên. Vẫn KHÔNG mở exe tới khi lead báo có exe 5.2.
- **Máy rảnh ngay sau nhóm 1b:** `bash .tmp/turn.sh qa bash .tmp/qa/b52-run.sh` chạy nhóm 1 (1a, 1b) → đo máy rảnh 35 phút (`.tmp/qa/out/b52/quiet-run.txt`, báo cáo từng góc ở `.tmp/perf-build/b52`) → nhóm 2, 3, 4. `quiet.sh` giữ khóa `unity`, `blender` và đặt `.tmp/locks/quiet`; Unity bận thì phần đo lùi sau nhóm kế. Góc điểm giữ (`holdout`) đo đầu tiên, và một lượt thử ở đầu 1b để biết sớm nếu lại thiếu xác. Dừng: tạo `.tmp/qa/b52.stop`.
- Hàng đợi đã tách: `b52-g1.txt` … `b52-g4.txt`; `b52-g5.txt` (nhóm 5–8, AC-27, 28) một lần trên bản cuối.
- **Test 5.2 trong Unity (đọc, không phải tôi chạy):** EditMode 1422/1422. PlayMode 12:05: 62/66, bốn đỏ đều do phép thử, không phải game:
  - `AutoPlayTests` seed 1–3 "AC-17 sight 1": zombie đặt sẵn ở (4,2; 29,2), t = 0,02 s. Máy đếm nhìn cả điểm vai cách tâm 30 cm, thân thật rộng 26 cm. Lead đã sửa 12:24 (`VisibilityCheck.ShowsBody`); tôi thử ngoài Unity 16 trận, 6.234 lần sinh: 0 (`QA` bench verb `seen`: `bash .tmp/qa/bench/run.sh D:/DuAn/DUAN-AI/Game-Zombie/Assets/GameZombie seen seeds=1-16`).
  - `TheResultsShowThePointsAndWhatWasUnlocked`: mã giới hạn 53 chữ, câu mong đợi cũ dài 57. Lead đã sửa test.
  - Lượt PlayMode lại bắt đầu 12:25 (`.tmp/next52/turn-2.out`), xanh hết thì tự dựng exe.
- **Phép kiểm cho 5.3** ở `.tmp/qa/agent53` (bản sao của `tools/qa/agent`, KHÔNG gộp vào `tools/qa/agent` trước khi nhóm 1 của 5.2 xong). Biên dịch thử: `python -X utf8 -I .tmp/qa/compile53.py .tmp/ws/<lang|keys>/Assets/GameZombie/Scripts [agent]` (bản `b5x`, không có exe). Cả hai đã qua biên dịch 12:26, chưa chạy trên exe nào.
  - Mọi kịch bản cũ chạy được bằng phím khác (`-qa-hands other`: cả 20 hành động ở phím khác) hoặc bằng tay cầm ảo (`-qa-hands pad`), và bằng tiếng Anh (`-gz-language en`).
  - Trong mọi kịch bản, bốn lần một giây đọc mọi chữ trên màn hình: chữ Việt trong bản Anh và ngược lại, tên phím cũ sau khi đổi, tên phím cho người cầm tay cầm, nhãn lạ.
  - Kịch bản mới: `rebind`, `rebindagain`, `rows` (QaKeys.cs), `pad`, `padmenus` (QaPad.cs), `tongue`, `tonguestart` (QaTongue.cs).

## 27/12 14:12 — Ghế QA mới: khối kiểm `b53` sẵn sàng, danh sách ca chuyển sang 5.4, phép kiểm 5.4 ngoài Unity

**Chạy khối 5.3 (khi có exe ở `Builds\Windows`):**
```
NAME=b53 bash .tmp/qa/prepare-next.sh copy code config geometry            # chép exe thành b53, bản sinh đôi b53t bằng hard link
RAM_MB=6000 bash .tmp/turn.sh qa bash .tmp/qa/b53-run.sh b53 "1a"          # ~16 phút, phán quyết ngay: .tmp/qa/out/b53/verdict-1a.txt
RAM_MB=6000 bash .tmp/turn.sh qa bash .tmp/qa/b53-run.sh b53 "own perf 1b" # riêng 5.3 ~35 phút, tốc độ khung hình một lượt mỗi góc ~5 phút, phần còn lại ~17 phút
```
- Hai exe chạy cùng lúc (`b53` và `b53t`) cho phép kiểm không đo giờ; dòng `alone` chạy một mình. Dừng: tạo `.tmp/qa/b53.stop`. Nhật ký `.tmp/qa/queue/b53-run.log`, kết quả từng lượt `.tmp/qa/out/b53/*.txt`.
- Mới: `mean2` (khách đã sửa game gửi số lệnh lớn nhất rồi hàng trăm gói rác; chủ phòng phải chơi tiếp, không đứng quá 1 giây) cho lỗi 1 trong `54-review.md`.
- Phép kiểm 5.3 (đổi 20 phím, tay cầm ảo, hai thứ tiếng, đọc chữ trên màn hình) đã qua biên dịch với mã 5.3 lúc 12:47; **chưa chạy lần nào trên exe thật**. Chạy thử trên bản ghép `b53p` tự bắt đầu khi exe đang được dựng và đèn bảy cảnh đã xong (`.tmp/qa/try53.sh`).

**Ca chuyển từ 5.3 sang 5.4 (không bỏ ca nào):**
| Ca | Ở 5.3 | Ở 5.4 |
|---|---|---|
| AC-29 đủ: ba góc, 3 lượt hợp lệ mỗi góc, mức Cao; thêm mức Rất cao, khựng lần đầu, AC-25, H-17, S-12 | một lượt mỗi góc (`perf`) | `quiet`, ~35 phút lúc máy rảnh |
| Nhóm 2: ba kiểu đêm, chuyến trong ngày, hồ sơ (cả hồ sơ lạ) bằng tiếng Việt; khách rời tay bằng phím mặc định; một mình; mưa đủ | tiếng Anh (`nights-en`), khách rời tay hai thứ tiếng (`idle2-mixed`) | `b53-g2` |
| Nhóm 3: bot 12 trận có trùm, 10 chuyến đủ bốn chặng trên cảnh thật, chờ lâu, một trận bằng bàn phím | 200 chuyến giả lập có mưa (`trips-rain`), hai trận tự chơi | `b53-g3` |
| Nhóm 4: bộ M1, màn thẻ tiếng Việt, 48 lượt thẻ, phòng an toàn đông người, thoại tiếng Việt, phim, súng khi ngắm | bản tiếng Anh của màn hình, thẻ, thoại; súng bằng phím khác | `b53-g4` |
| Nhóm 5 đến 8: chạy lâu (AC-27, AC-28), sáu máy đường xấu dài, cửa sổ 1280×720 và 4:3, ảnh và tiếng toàn bộ, bảy trận bàn phím | không | `b53-g5`, một lần trên bản cuối |
| Chỉ chạy một lần ở 5.3 vì trùng nhau | `trip2` nằm trong `trip2-mixed`, `idle2` trong `idle2-mixed`, `guns` trong `other-keys`, `behind` trong `suite-en`, góc `holdout` trong `perf` | – |

**Phép kiểm 5.4 ngoài Unity, dùng chung cho mọi ghế:** `SEAT=<ghế> bash .tmp/qa/bench/check54.sh <cây trong .tmp/ws> [cable|porter|nights|cards|all|Tên,Tên]` (số viết từ bản thiết kế, không đọc từ cấu hình; cần khoảng 900 MB, tự dừng khi có `quiet`).
- `cable`, `porter`, `nights`: ghế T đã chạy trên `spec` lúc 13:33.
- `cards` (mới 14:10): mỗi thẻ một phép kiểm, `CoverForHim` C09, `HotBlood` C10, `NotDoneYet` C11, `LampOnHim` C16, `GateInAHurry` Đ3, `BellBefore` Đ4, `HornInTheStand` Đ6, `StashOfThree` Đ7, `SpreeAtTheStand` Đ8, `WholeDeck` bộ 24 lá.
- Cân bằng: `bash .tmp/qa/bench/run.sh D:/…/.tmp/ws/<cây>/Assets/GameZombie trips seeds=1-60 threads=3 out=<tệp>.jsonl`, rồi `python -X utf8 -I tools/qa/trips.py <tệp> --kinds --cards [--against <biến thể>]`: đòn phóng, mắt xích, bị đẩy ngắt, đòn quét, người bị hất, Câu Điện và Gánh cùng lúc trong `P01`, loại mới ra một mình, thẻ nào có mặt trong chuyến thắng và thua.

## 27/12 14:30 — Phép kiểm 5.4 trên exe đã viết, hàng đợi `b54-*`

**Kịch bản mới** (`tools/qa/agent/QaLooks54.cs`, `QaViews.cs`; **chưa biên dịch, chưa chạy** khi ghi dòng này, xem dòng sau):
| Kịch bản | Kiểm gì | Ảnh |
|---|---|---|
| `looks54` | Câu Điện: nạp rồi phóng qua ba người, bị đẩy thì mất đòn, chết phóng thêm một lần; đèn đường cạnh nó chớp tối đa 3 lần/giây, "Giảm chớp sáng" thì đứng yên, đi khỏi thì sáng lại như cũ. Gánh: gồng, quét, hất người, vỡ từng thúng, tay không | `look-Cable-*`, `look-Porter-*` (2, 8, 25 m giữa zombie thường), dải `film-cable-*`, `film-porter-*`, `hud-shocked*`, `hud-thrown*` |
| `sounds54` | 13 tiếng của hai con mới đo tại tai người chơi so với tiếng nền; thẻ D4 nghe Câu Điện ở 38 m | – |
| `cards54` | tên và số của chín thẻ đúng bản thiết kế; C09 báo hai chiều; C16 soi làm chậm; C11 gục bắn súng dài và được thêm giờ; D7 dấu, câu báo, số zombie gọi tới | `card-C09-*`, `card-C11-*` (có súng ngắn nằm cạnh để so), `card-C16-*`, `card-D7-*` |
| `team54` | điểm giữ của trận nhanh: kẻng trước 8 giây và dấu ở mép màn hình, 20 giây không tốn đạn, loa mồi từ lúc sẵn sàng tới hết pin | `card-D4-*`, `card-D6-*`, `card-D8-*` |
| `views` | ảnh dọc một chặng và vài món chỉ định: `-qa-scene Stage_P01_P05 -qa-things St_Sign_Bia` (lead 13:31) | `view-*` |

- `python -X utf8 -I tools/qa/strips.py <thư mục ảnh> --all`: mỗi động tác một tờ, ảnh lẻ gom 12 tấm một tờ.
- `config` có thêm dòng "5.4: hai loại mới bật, đủ 24 thẻ, 8 thẻ đội".
- Chạy: `NAME=b54 BEFORE=.tmp/qa/scripts-53 bash .tmp/qa/prepare-next.sh copy code config geometry`, rồi `RAM_MB=6000 bash .tmp/turn.sh qa bash .tmp/qa/b53-run.sh b54 "1a own"`, sau đó `"quiet 1b g2 g3 g4"`, cuối cùng `"g5"`. Máy "bản cũ" cho phép thử bị từ chối là `b53u` (chép tay từ `b53`).

## 27/12 14:45 — Bộ kiểm trong exe biên dịch sạch với 5.3; ảnh PlayMode 5.3; chữ dài của thẻ 5.4

- **Bộ kiểm trong exe** (`tools/qa/agent`, đủ phần thoại, đổi phím, tiếng Anh) biên dịch với mã 5.3 ở `Assets/`: đạt 14:37 (399 giây vì máy bận, không phải vì mã).
- **Ảnh PlayMode 5.3** (`.tmp/test-results/pictures`, 13:48–14:18): đã xem 51 trên 472 tấm, chọn theo `lang.md` mục 6 và `keys.md` mục 6–7: tay cầm, đổi phím, phím dài, tiếng Anh ở 1080p, 720p, 4:3, 5:4, trùm, thoại, ảnh chuyến đi, phòng chờ. Tờ ghép ở `.tmp/qa/look53/`. Không lỗi nặng.
  - **L-41 (NHẸ):** bảng Chuyến Hôm Nay viết dính "27/12(hôm nay)", "5 Feb(today)" ở cả hai thứ tiếng và mọi cỡ cửa sổ: dấu cách đầu nhãn bị nuốt (`DailyScreen.cs:161`, `UiText.Replay.cs:65`). Sửa: lề trái 6 px cho nhãn đó.
  - Bảng "Thẻ của đội": cột thẻ sát nhau ("Lưng Tựa Lưng" chạm hình của cột sau). Cùng loại với L-28.
- **Chữ dài của thẻ 5.4 (VỪA, đã nhắn lead 14:40):** `.tmp/qa/card_lines.py` tính số dòng từ phông và `GameZombie.uss`, khớp với kết quả PlayMode thật của 5.3 (chỉ C14 tiếng Anh). Trong `next` còn 5 thẻ quá khung: GIÁ 3 dòng ở C04 (vi, en), C16 (vi, en), D3 (en); câu tác dụng 4 dòng ở thẻ lớn 1080p: C09 (en), D4 (en). Đề nghị câu ngắn hơn đã gửi.
- Phép kiểm mới cho 5.4: `poses` (`tools/qa/agent/QaPoses.cs`, dáng zombie mới): đám 22 con vây một người trong 16 giây (số dáng khác nhau, hai con cạnh nhau có làm cùng một động tác cùng lúc không, bao lâu đổi dáng một lần, còn dáng dang tay cũ không), ba nhóm đi ở 1,2, 2,2 và 4,4 m/s, 72 con ngã từ trước, từ sau, lúc chạy; ảnh `poses-*`. Đã vào `b54-own`.

## 27/12 16:20–… — Ca kiểm nhanh exe 5.3 (ghế QA mới)

- Chuẩn bị: `b53`, `b53t` chép xong 16:19:39 (không có tệp người chơi trong bản chép); hình học 6 cảnh giống bản 5. Bước `code` của `prepare-next.sh` đã chạy đúng lúc lead chép mã 5.5 vào `Assets/`, nên `.tmp/qa/scripts-53` được dựng lại từ `.tmp/qa/src/b53p` (383 tệp, giao thức 10); cấu hình 5.3 đúng nằm ở `.tmp/lead-check/config53.txt`.
- Lệnh đang chạy từ 16:22:31: `RAM_MB=4000 bash .tmp/turn.sh qa bash .tmp/qa/b53-run.sh b53 "fast1 fast2 fast3 fast4"`. Xem nhanh số phép: `python -X utf8 -I .tmp/qa/t/sum.py b53 [phần tên]`. Ghép nhiều ảnh một tờ: `python -X utf8 -I .tmp/qa/t/sheet.py <ra.jpg> <rộng> <số cột> <ảnh…>`.
- Máy lúc chạy: CPU 81–100 %, hàng đợi đĩa 14–33, RAM trống 700–870 MB; mỗi lần mở game 20–150 giây thay vì 13. Không đo tốc độ khung hình.

| Lượt | Đạt / hỏng | Ghi chú |
|---|---|---|
| config-exe | 3 / 0 | 166 giây |
| version53: đổi phím 35/0, mở lại 8/0, thứ tiếng 45/1, sáu kiểu lần mở đầu 12/0, tệp cài đặt đúng cả | 100 / 1 | phép hỏng là báo nhầm của bộ kiểm (dòng giấy phép tiếng Anh ở Ghi công), đã sửa bộ kiểm cho 5.5 |
| player: lần mở đầu, cài đặt còn sau khi mở lại, tệp cài đặt hỏng, tệp cài đặt bản 4 | 11 / 0 | không mở cổng mạng nào khi chơi một mình (593 lần nhìn) |
| submitAnalytics | 0 | đúng |

Lỗi 5.3 đã thấy: **NHẸ** trang Ghi công tiếng Anh còn một câu tiếng Việt "Giọng nói trong game do máy tạo (Supertonic 3)" (`THIRD_PARTY_ASSETS.md:214`).

## 27/12 17:30–18:00 — 5.3 dừng ở lệnh giữ máy; phố dày kiểm ngoài exe; bộ `b55-*` xếp lại

- **5.3**: `trip` chạy 268 giây (17:24:48–17:29:16) thì có `.tmp/qa/hold`, chưa ra kết quả nên không tính. Hàng đợi `b53-rest` đã dừng hẳn để nhả suất và vé RAM. Muốn chạy lại: `rm .tmp/qa/b53.stop; RAM_MB=4000 bash .tmp/turn.sh qa bash .tmp/qa/b53-run.sh b53 rest`. Chưa chạy trên 5.3: chuyến đủ bốn chặng, hai máy (thoại, gói tin lạ), sáu bot, `best` (bị cắt), `reach`, nâng cấp.
- **Phố dày (`Level/Dress`), tính ngoài exe** từ 24 chuyến sáu bot đêm Thường, 90 chặng, đủ chín cảnh (`python -X utf8 -I .tmp/qa/t/walk/dress.py`, 2 phút; bản vẽ lấy từ `.tmp/dense/plan` lúc 17:41):

| Ai | Tâm người nằm trong đồ | Vai (0,2 m) chạm đồ |
|---|---|---|
| zombie đang đuổi | 0,04 % | 0,73 % |
| zombie đi dò tiếng | 0,10 % | 1,65 % |
| zombie đang đánh | 0,05 % | 0,49 % |
| zombie đứng, đi dạo | 1,4 % | 14 % |

  Lối đi chính không ai xuyên đồ. Zombie rảnh đứng lẫn trong đồ sát tường khoảng 5 lần mỗi chặng (từ 3 giây trở lên). Không món nào dưới 2,6 m lơ lửng hay lún quá 4 cm; chỗ sinh của sáu người trống hết.
- **L-45 (NHẸ–VỪA, đã báo lead 17:48):** từ giây 17 của chặng, một bot đứng 11–24 giây ở x = ±3,7, z = 0,5 ngay trong chồng ghế nhựa hoặc xe máy cạnh cửa thứ nhất: `P01_P05` 6/10 chuyến, `P04_P02` 7/11, `P04_P06` 3/7. Sửa ở `LevelDress.cs` hàm `Common`, thêm điểm giữ trống bán kính 0,4 m.
- **L-46 (NHẸ, đã báo lead 17:48):** 198/227 dây phơi treo cách lan can 0,41 m không có gì đỡ (cao 5,1 và 8,3 m), giá dây điện trên ban công hở cùng khoảng đó. Sửa ở `LevelDressWires.cs:511` và `:158`.
- **Phép kiểm mới** `tools/qa/agent/QaDress.cs` (biên dịch sạch với `next55` 17:51): kịch bản `dress` xem mọi cảnh trong exe (từng món đứng vững, ảnh bốn góc đông nhất, một ảnh dọc phố, một ảnh lên dây điện, hai ảnh cạnh cửa thứ nhất ở giây 24); `trips` nay đo thêm bot và zombie có đi xuyên đồ không.
- **Bộ `b55-*` xếp lại theo thứ tự lead 17:30**, 6 phần, `check_queue.py` 0 câu hỏi: 1 = mở game, hai thứ tiếng, nghề, chuyến sáu bot qua chín cảnh, chuyến trọn, nâng cấp, hai máy (phán quyết tạm, 25–30 phút); 2 = từ chối bản cũ, vào giữa chừng, gói tin lạ, `reach`, ảnh, phố dày, sáu máy; 3 = nội dung mới còn lại; 4 = hai thứ tiếng, tay cầm, cỡ màn; 5 = tiêu chí cũ; 6 = chạy lâu.
- `nights … upgrade`: không có chuyến do chính 5.3 lưu nên dùng chuyến của 5.1. `RunCarry.cs`, `RunVariant.cs`, `SurvivorState.cs` và phần ghi của `RunSaveStore.cs` của hai bản giống hệt nhau.

## 27/12 18:20: cảnh thật của 5.5, kiểm ngoài Unity

Đọc 9 cảnh Unity dựng lúc 18:02–18:04 (`.tmp/qa/t/walk`: `extract55.py`, `realdress.py`, `realgeo.py` → `level-real/`, `real/`, `real/geo/`). Chạy lại sau mỗi lần `content`:
`python -X utf8 -I extract55.py; realdress.py; realgeo.py`, rồi với `PLAN=.tmp/qa/t/walk/real/ PLANOUT=.tmp/qa/t/walk/real-run/ GEO=.tmp/qa/t/walk/real/geo/`: `loose.py` (lơ lửng), `rails2.py`, `rails3.py` (dây phơi), `arms.py` (tay đỡ dây điện), `hide.py` (che chỗ phải dùng, gần 3 phút), `rule.py`.
- **L-47, nhẹ, đã báo lead 18:20**: `LevelDressWires.cs:124,133,512` lấy ban công nhà đối diện làm của mình: 92/521 dây phơi và 146/645 tay đỡ dây điện không có gì giữ. Sửa: thêm `b.Near < 0.3f`.
- Đạt: L-45, L-46; dưới 2,6 m không có vật lơ lửng; 252 chỗ phải dùng không bị che; lối chính không ai xuyên qua đồ (24 chuyến, 93 chặng: thân bot trong đồ 0,19 %, zombie đuổi 0,04 %).

## 27/12 18:50: ảnh thật của 4 chặng mới, chữ bị che, số nhà

- Một lệnh cho mọi phép đọc cảnh: `bash .tmp/qa/t/walk/scenes55.sh [runs]` (khoảng 10 phút; `runs` thêm 24 chuyến đi xuyên đồ). Kết quả ở `.tmp/qa/t/walk/scenes/`.
- `cover.py`: chữ trên tường bị đồ che (trước bản sửa: 26/1.732 tấm từ 10 %). `numbers.py`: số nhà.
- L-48 (vỏ xe, gương che chữ) và L-49 (mọi nhà số 7/12) đã báo lead 18:37 và 18:49.
- Cân bằng trên hình học cảnh thật, 160 hạt mỗi đêm: Dạo Đêm 74 %, Đêm Thường 44 %; `trips160/`.
- Đã xem đủ 106 ảnh `.tmp/shots/stages55` có lúc 18:41. Không có lỗi chặn.
