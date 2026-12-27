# 5.5: cân bằng trên cây gộp `.tmp/ws/next55` (ghế T từ 15:53, ghế cân bằng 2 từ 16:08, ngày 27/12/2026)

## Chốt (17:05)
| Số | Cũ | Mới | Mã (`next55`) | Tệp cấu hình của dự án chính |
|---|---|---|---|---|
| `Boss.runChorusScale` | 1,11 | **1,04** | `Scripts/Sim/Config/BossConfig.cs` | `CFG_Boss.asset`, dưới `_values:` thêm `    <runChorusScale>k__BackingField: 1.04` |
| `Run.difficulties[0].chorusScale` (Dạo Đêm) | 0,95 | **0,98** | `Scripts/Sim/Config/RunConfig.cs` | `CFG_Run.asset`, mục đầu của `_difficulties:` sửa thành `      <chorusScale>k__BackingField: 0.98` |
| `Roguelite.botRerolls` | chưa có | **tắt** | `Scripts/Sim/Config/RogueliteConfig.cs` | không cần dòng nào |

Hai dòng asset do `.tmp/next55/config55.py go` ghi (đã thử trên bản sao, chạy hai lần không đổi thêm). **Dòng thứ hai là bắt buộc**: lượt dựng nội dung lúc 16:32 đã ghi mọi trường của `CFG_Run.asset`, nên sửa mã thôi thì game vẫn chạy 0,95.

| Đêm, 6 bot | Trước (1,11) | **Sau** | Qua chặng cuối | Chuyến thắng, phút | Mục tiêu của lead |
|---|---|---|---|---|---|
| Dạo Đêm | 118/160 = 73,8 % (66–80) | **114/160 = 71,2 % (64–78)** | 71,2 % | 24,0–28,3 | không quá 80 % |
| Đêm Thường | 96/320 = 30,0 % (25–35) | **124/320 = 38,8 % (34–44)** | 124/285 = 43,5 % (38–49) | 24,4–29,3 | 36–40 % |
| Thức Trắng | 8/160 = 5,0 % (3–10) | **8,8 % (6–12)**, 160 seed, chặng cuối chơi hai lần: 28/320 | 28/210 = 13,3 % | 25,4–29,4 | 7–12 % |

- So từng cặp seed ở chặng cuối: Đêm Thường +9,8 điểm (±8,1), Thức Trắng +5,7 (từ −1,0 đến +12,4), Dạo Đêm −2,5 (±9,3).
- Vì sao chỉnh riêng Dạo Đêm: với 1,04 mà giữ 0,95 thì Dạo Đêm lên 130/160 = 81,2 % (74–87), quá trần 80 %.
- Mã và cấu hình cuối đã chạy lại: 60/60 chuyến Đêm Thường trùng mọi con số với loạt đã đo (`same_fork.py`); Dạo Đêm 160 chuyến là đo thẳng trên bản cuối.
- Các số này đúng khi `CFG_Run.asset` có `morePairs: 1` và `CFG_Roguelite.asset` có `jobs: 1`. Lúc 16:57 dự án chính đang là `morePairs: 0`, vì cảnh mới chưa có trong danh sách dựng; `OfferRuns` phải bật lại. **Xem dòng này trước khi đóng gói.**
- Kiểm: `csc.sh next55` 7/7, 0 lỗi (16:57; `Tests.EditMode` biên dịch lại 17:08). Bộ test ngoài Unity 17:11: **1054 đạt, 1 hỏng** là lỗi đã biết `RunnerStepsMatchRaisesEventsAndDetachesBrains`. `RunVariantTests` có khóa số của Dạo Đêm, đã đổi sang ×0,98 với bầy 36/45/54 (bầy cũ 16/20/24 làm tròn mất 2 %).

## Cách đo
- 6 bot, trọn chuyến 4 chặng, mỗi seed một chuyến. Số lấy từ **tệp cấu hình của bản phát hành**: `CFG_*.asset` của dự án chính, `CFG_Cards` và `CFG_Specials` của `next55` (`.tmp/spec-t/config-55`; bản cuối `config-55f`, có hai dòng ở trên).
- 24 thẻ, sáu nghề, Câu Điện, Gánh, 8 cặp chặng, Kẹt Xe 35 %, mưa, trùm: bật hết.
- Màn: `.tmp/spec-t/level55`. Sàn và tường của P06 và chỗ xe Kẹt Xe là **dựng từ bản vẽ**, không phải NavMesh Unity: đo lại một lượt ngắn khi có cảnh thật.
- Chạy lại một đêm: `CONFIG=config-55f TAG=n55x bash .tmp/spec-t/fork55.sh <tên> <đêm 0|1|2> <seed đầu> <seed cuối> .tmp/spec-t/var-final.txt`; đọc: `python -X utf8 -I .tmp/spec-t/fork55.py base=.tmp/spec-t/trips55/n1.jsonl,.tmp/spec-t/trips55/n1b.jsonl .tmp/spec-t/trips55/<tên>.jsonl` (nền `n0`, `n1`, `n2` theo đêm).
- `fork55` chạy chặng 1–3 một lần rồi chặng 4 với nhiều giá trị từ cùng trạng thái; 36/36 chặng cuối trùng với chạy trọn.

## Vì sao thua ở chặng cuối
- Đêm Thường, 285 trận tới trùm: loa 1 vỡ 100 %, loa 2 vỡ 98 %, hạ trùm 35 %. **182/189 trận thua (96 %) nằm ở loa thứ ba**; chờ xe chỉ 2 trận. Thức Trắng 85 %, Dạo Đêm 95 %: cùng một chỗ.
- Cú sập cuối bắt đầu trung vị 129 s sau khi trùm ra, tức 15 s sau một đợt đồng ca. Gục vì zombie thường 54 %, vì sóng của trùm 46 %. Lúc loa hai vỡ, đội thắng và đội thua giống nhau: 5,5 người đứng, 53 máu, 3 túi.
- Hết đạn là hiện tượng đi kèm, không phải nguyên nhân: bớt 12,6 % bầy thì tỉ lệ trận cạn đạn vẫn 67 % mà qua chặng cuối tăng từ 34 % lên 61 %.

## Các núm đã thử, Đêm Thường, 320 seed cùng cặp với nền
| Giá trị | Cả chuyến | Qua chặng cuối | Lệch theo cặp |
|---|---|---|---|
| nền | 96/320 = 30,0 % (25–35) | 33,7 % | |
| **`runChorusScale` 1,04** | **124/320 = 38,8 % (34–44)** | 43,5 % | +9,8 điểm (±8,1) |
| `runChorusScale` 0,97 | 173/320 = 54,1 % (49–59) | 60,7 % | +27,0 (±7,5) |
| `chorusSize[2]` 54 → 48 | 143/320 = 44,7 % (39–50) | 50,2 % | +16,5 (±6,9) |
| `chorusSize[2]` → 42 | 182/320 = 56,9 % (51–62) | 63,9 % | +30,2 (±6,9) |
| `callAmmoShare` 0,70 → 0,85 | 149/320 = 46,6 % (41–52) | 52,3 % | +18,6 (±7,6) |

Độ dốc để chỉnh sau này: bớt 1 % bầy của trùm là thêm khoảng 2 điểm tỉ lệ thắng.

## Luật bot tự đổi thẻ: có trong mã, mặc định tắt
- Bật thì 85/320 = 26,6 % (22–32), tắt 96/320 = 30,0 %; theo cặp −3,4 điểm (±6,8): không có lợi. Có hại cho người vào sau: lượt đổi thuộc về thân nhân vật, sau chặng 1 có 1752/1920 = 91 % số thân đã hết lượt.
- Tắt thì trận trùng mã cũ: 20/20 chuyến, 76 chặng cùng băm.
- Tệp: `BotCards.cs`, `CardSystem.cs`, `CardContracts.cs`, `RogueliteConfig.cs`, `BotBrain.cs`, `CardTurnTests.cs` (+4 test, tự bật luật). Không đụng mạng.
- **CHƯA LÀM: luật gốc ở GD 3.1**, "người thật được đổi thẻ của một bot một lần ở mỗi phòng an toàn". Cần nút trên bàn thẻ và một lệnh mạng mới.

## Đo thêm, không sửa gì
- **"Báo trước lâu hơn", Đêm Thường, 160 seed cùng cặp**: 102/160 = 63,7 % (56–71) so với 59/160 = 36,9 % (30–45), tức +26,9 điểm (±9,8). Ba chặng đầu không đổi (tới chặng cuối 143 và 145 trận); toàn bộ phần thêm nằm ở trùm (71,3 % so với 40,7 %), vì sóng của trùm báo trước 1,05 s thay cho 0,7 s. Độ dài chuyến thắng không đổi (26,8 phút).
- **Thẻ nghề, Đêm Thường, bản cuối**: 629 chuyến, mỗi chuyến bật ngẫu nhiên một nhóm nghề, ước lượng cả sáu lá cùng lúc. Không lá nào lệch quá 8 điểm: Y tá C06 +4,1; Thợ máy C13 +2,7; Công nhân C15 −0,4; Bảo vệ C12 −2,3; Bác sĩ C09 −4,2; Bán hàng C01 −4,3. Sai số mỗi lá ±7,7, nên không lá nào khác 0 rõ ràng, và lệch thật tới khoảng 12 điểm vẫn chưa loại trừ được. Cả loạt thắng 250/629 = 39,7 %, khớp với 38,8 % ở trên.
- Chạy lại thẻ nghề: `CONFIG=config-55f bash .tmp/spec-t/jobs55.sh <tên> 1 <a> <b> "jobmask=64" n55x`, đọc bằng `jobs55.py`. Lượt rút không có nghề nào (1/64) không khởi động được và được bỏ qua.

## Thấy thêm, chưa sửa
- `tools/qa/agent/RogueBoss.cs:125` còn chờ `runChorusScale` 1,11: đổi thành 1,04 khi kiểm bản 5.5, nếu không QA báo lỗi giả.
- `Boss.waveGapSeconds` 0,6 s (sóng thứ hai của pha 3) không dài ra khi bật "Báo trước lâu hơn", cũng không ở Dạo Đêm; chỉ `waveWarningSeconds` dài ra.
- Mục kiểm CR-03 (mỗi chặng không quá 45 % số trận thua) chưa đạt: Đêm Thường 161/196 = 82 % trận thua ở chặng cuối. Muốn chia đều phải làm chặng 2–3 khó hơn, không phải nới chặng 4.
- Hiếm: cả đội gục trong khoảng 7 s trước khi gọi được radio, 3 lần trong khoảng 550 chặng cuối (Dạo Đêm seed 159; Thức Trắng seed 111, 120).
