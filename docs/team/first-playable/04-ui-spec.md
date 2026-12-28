# Đặc tả giao diện M1

Ngày: 2026-12-25. Đầu vào: `01-requirements.md` (**01**), `04-game-design.md` (**04**), `03-architecture.md` (**03**), `06-art-direction.md` (**06**). 03 thắng khi có mâu thuẫn. Chưa có màn nào được dựng hay chụp theo tài liệu này.
Người dựng: engineer. Nhãn **[L5]** làm ở lát 5, **[G6]** từ lát G6, **[G7]** ở lát G7; không có nhãn là L5. Mục chưa tới lát thì **không hiện**, không để nút mờ.

## 1. Mục tiêu và nguyên tắc
Người chơi một mình cùng 5 bot, trong cảnh tối và đông zombie, phải trả lời được trong một cái liếc: mình còn sống được bao lâu, còn đạn không, ai cần cứu, đi đâu. Đạt khi AC-25 đạt và người chơi thử vòng 1 (04 mục 11.3) không phải hỏi "giờ làm gì".

| # | Nguyên tắc | Cách kiểm |
|---|---|---|
| N1 | Vòng tròn bán kính 180 px quanh tâm chỉ có tâm ngắm, dấu trúng, cung bị đánh | Ảnh H-01 |
| N2 | Mọi trạng thái có **chữ hoặc hình** ngoài màu | Đổi ảnh sang xám vẫn phân biệt được |
| N3 | Chữ nhỏ nhất 20 px ở 1080p và không dưới 16 px thật ở 720p | Mục 2.2 |
| N4 | Chữ luôn nằm trên nền tối của khối. Chữ không có nền phải có viền đen 1,5 px | Ảnh dưới đèn cao áp |
| N5 | Chỉ hiện thứ đang cần: gợi ý, lời nhắc, cảnh báo tự biến mất | – |
| N6 | Không vẽ máu bắn lên màn hình. Không nháy quá 3 lần mỗi giây | – |
| N7 | HUD chỉ đọc `IMatchView` và `GameplayEventRaised`, không ghi gì vào trận | AC-06 |

**Nét riêng.** Hai hình gốc từ con hẻm Việt Nam: **biển số nhà** (tấm xanh men, viền trong mảnh) cho mục tiêu và tiêu đề màn; **cửa cuốn** (các nan ngang kéo lên) cho cổng và màn tải. Ngoài hai hình đó, mọi thứ phẳng và tối.

## 2. Hệ thiết kế
### 2.1 Màu
| Token USS | Mã | Dùng cho |
|---|---|---|
| `--c-ink` | `#0E1418` | Nền gốc, chữ trên nền sáng |
| `--c-scrim` | `rgba(14, 20, 24, 0.88)` | Nền mọi khối HUD |
| `--c-surface` / `--c-surface-hover` | `#1C262B` / `#2A373D` | Bảng, nút / khi rê chuột |
| `--c-text` / `--c-text-2` | `#F4F1EA` / `#B9C2C4` | Chữ chính / chữ phụ |
| `--c-line` | `#8A9599` | Viền nút, rãnh thanh trượt, chữ bị khóa |
| `--c-action` | `#7CFF9B` | **Chỉ** cho tương tác: phím E, vật phẩm, vùng cứu hộ, tiến độ giữ phím |
| `--c-warn` | `#FFD23F` | Cảnh báo mức vừa, viền tiêu điểm |
| `--c-danger` | `#FF3B30` | **Chỉ** cho hình và mảng: biểu tượng gục, thanh máu thấp, cung bị đánh |
| `--c-danger-text` | `#FF7A70` | Chữ nguy hiểm trên nền tối |
| `--c-danger-fill` | `#B3261E` | Nền nút phá bỏ, chữ `--c-text` |
| `--c-plate` | `#17405F` | Nền biển số nhà, viền trong 2 px `--c-text` |

Tương phản đã tính theo WCAG, trộn alpha trong không gian tuyến tính (dự án chạy Linear), chữ trên `--c-scrim`:
| Nền phía sau | `--c-text` | `--c-text-2` | `--c-warn` | `--c-danger-text` | `--c-action` |
|---|---|---|---|---|---|
| Nền đêm `#0E1418` | 16,4 | 10,2 | 12,8 | 7,3 | 14,7 |
| Tường xi măng `#8C8578` | 11,0 | 6,9 | 8,6 | 4,9 | 9,9 |
| Đèn cao áp `#FFA64D` | 8,1 | 5,0 | 6,3 | 3,6 | 7,3 |

`--c-danger-text` trên đèn cao áp dưới 4,5, nên chữ màu này phải từ 28 px trở lên, hoặc đi kèm biểu tượng và phần chữ chính màu `--c-text`. Chữ trên `--c-plate` đạt 9,6; trên `--c-danger-fill` đạt 5,8.

### 2.2 Chữ và co giãn
Hai họ font (03 mục 4.1), chỉ ba tệp `.ttf`: **Be Vietnam Pro** (Regular, Bold) cho câu chữ; **Barlow Condensed SemiBold** cho số và tiêu đề. Đã đọc bảng ký tự của ba tệp `.ttf` này: đủ 134 chữ có dấu tiếng Việt và đủ ký tự của 16 dòng ghi công hiện có. **Be Vietnam Pro không có ký tự `∞`**: đạn dự trữ là nhãn riêng lớp `.t-number`, hiện `Infinite` khi `Reserve` < 0.

| Lớp USS | Font | 1080p | Bản gọn | Dùng cho |
|---|---|---|---|---|
| `.t-display` | Barlow | 88 | 88 | Tiêu đề kết quả, tên game |
| `.t-ammo` | Barlow | 72 | 72 | Số đạn trong băng |
| `.t-title` | Barlow | 48 | 48 | Tiêu đề màn, "BẠN ĐÃ GỤC", số máu |
| `.t-number` | Barlow | 36 | 36 | Đồng hồ, đạn dự trữ |
| `.t-label` | Barlow | 28 | 30 | Tên súng, tiêu đề cột |
| `.t-button` | Be Vietnam Bold | 26 | 28 | Nút, mục tiêu, lời nhắc |
| `.t-body` | Be Vietnam Regular | 22 | 26 | Thông báo, cài đặt, ghi công |
| `.t-small` | Be Vietnam Regular | 20 | 24 | Trạng thái đồng đội, chú thích, phím |

- `PS_Hud.asset` đã đặt đúng: `Scale With Screen Size`, 1920×1080, `Match` = 1 (theo chiều cao). **Giữ nguyên.** 1440p tự phóng 1,33 lần.
- Chiều cao cửa sổ dưới 900 px: gắn lớp `gz-compact` ở gốc để dùng cột "Bản gọn" (24 × 0,667 = 16 px thật ở 720p). Xét lại khi đổi cỡ cửa sổ.
- Màn hình rộng: vùng HUD rộng tối đa 2592 px (tỉ lệ 2,4, bằng `spawnViewAspect`), căn giữa. Hẹp nhất phải dùng được là 4:3 (1440 px quy đổi).
- Số của Barlow **không đều bề rộng** (số 1 hẹp hơn). Nhãn số phải có `width` cố định và căn phải, nếu không số sẽ rung khi đổi.
- Nhãn chữ hoa có dấu chồng (Ẫ, Ộ): `overflow: visible`, chiều cao dòng tối thiểu 1,3 lần cỡ chữ.

### 2.3 Khoảng cách, hình khối, chuyển động
| Nhóm | Giá trị |
|---|---|
| Khoảng cách | 4, 8, 12, 16, 24, 32, 48 px. Lề an toàn 48 (`hudSafeMargin`) |
| Bo góc | 4 px cho khối HUD, nút, thanh; 8 px cho bảng và biển số |
| Viền | 2 px thường; 3 px tiêu điểm |
| Hiện / ẩn | Mờ dần 120 ms / 200 ms. Không trượt, không nảy trong trận |
| Thanh máu | Đổi tức thì; phần vừa mất để lại vệt `--c-text-2` tan trong 400 ms |
| Nhịp cảnh báo | Độ mờ 100% ↔ 60%, chu kỳ 0,9 s (`heartbeatInterval`) |
| Khi bật "Giảm chớp sáng" | Mọi chỗ ghi "nháy" hoặc "đập" trong tài liệu này giữ **màu tĩnh**, đủ độ mờ 100%, cùng thời lượng; viền đỏ nhân `reducedFlashScale`. Chữ, biểu tượng, cung bị đánh không đổi |

**Giới hạn của USS:** không có `gap`, `grid`, `outline`, `z-index`, `box-shadow`, `calc()`. Khoảng cách dùng `margin`; viền tiêu điểm là `border` 3 px luôn có, bình thường trong suốt, để không đẩy bố cục.

### 2.4 Biểu tượng
Vẽ bằng `Painter2D` trong một lớp `GzIcon`, lưới 24×24, nét 2, đầu nét vuông. Không dùng chữ thập đỏ (biểu trưng được bảo hộ).
| Tên | Hình | Tên | Hình |
|---|---|---|---|
| `medkit` | Túi 18×14 bo 2, quai trên 8×4, dấu cộng ở giữa, một màu chữ | `ammo` | Ba viên đứng cạnh nhau: thân 4×12, đầu tròn |
| `downed` | Tam giác đặc cạnh 20, dấu "!" khoét màu nền | `reviving` | Hai mũi tên hướng lên chồng nhau |
| `dead` | Vòng tròn 18, gạch chéo chữ X bên trong | `healthy` | Vòng tròn đặc 12 |
| `gate` | Khung 20×18, 4 nan ngang; số nan còn lại giảm theo `Progress` | `radio` | Hộp 12×16, ăng-ten xiên, hai vạch loa |
| `bus` | Khung 20×14 bo 3, ba ô cửa, hai bánh | `target` | Hình thoi 14, chấm giữa |
| `horde` | Ba đầu tròn 6 xếp tam giác, vai cong | `arrow` | Tam giác nhọn 12×14, xoay được |

### 2.5 Thành phần dùng chung
| Thành phần | Kích thước | Thường | Rê chuột | Tiêu điểm | Nhấn | Khóa |
|---|---|---|---|---|---|---|
| Nút `.gz-button` | cao 60, rộng ≥ 280 | Nền surface, viền line | Nền surface-hover | Viền 3 px warn | Nền ink | Chữ line, không nhận tiêu điểm |
| Nút chính `.is-primary` | cao 72 | Nền text, chữ ink | Nền `#FFFFFF` | Viền warn và tam giác `arrow` bên trái | Nền text-2 | – |
| Nút phá bỏ `.is-danger` | cao 60 | Nền danger-fill | Sáng hơn 10% | Viền warn | Tối hơn 10% | – |
| Ô chọn một `.gz-segment` | cao 56 | Viền line | Nền surface-hover | Viền warn | – | – |
| ↳ ô đang chọn | | Nền text, chữ ink, **dấu tích trước chữ** | như thường | Viền warn | – | – |
| Thanh trượt `.gz-slider` | rãnh 360×8, núm 28 | Phần đã kéo màu text | Núm `#FFFFFF` | Viền warn quanh cả hàng | – | – |
| Bật/tắt `.gz-toggle` | 120×48 | Chữ "Tắt", núm trái | Nền surface-hover | Viền warn | – | – |
| ↳ đang bật | | Chữ "Bật", núm phải, nền text | như thường | Viền warn | – | – |
| Phím `.gz-key` | cao 36, rộng ≥ 36 | Viền 2 px text, chữ Bold 22 | – | – | Khi đang giữ: nền action, chữ ink | Viền line |
| Khối HUD `.gz-panel` | – | Nền scrim, bo 4 | – | – | – | – |
| Biển số `.gz-plate` | – | Nền plate, viền trong 2 px cách mép 4 px | – | – | – | – |

## 3. HUD trong trận
Tọa độ ở 1920×1080, gốc trên trái, `rộng × cao`. "Neo" là góc phải bám khi đổi tỉ lệ. Toàn bộ HUD đặt `pickingMode = Ignore`.
```
┌────────────────────────[ MỤC TIÊU ]──────────────[ thông báo ]┐
│                        [ đồng hồ / cổng ]        [ thông báo ]│
│                        [ cảnh báo lớn ]                       │
│[ đồng đội 1 ]                                                 │
│[ đồng đội 2 ]                  ·                              │
│[   …  5     ]                 tâm                             │
│                        [ lời nhắc / gục ]                     │
│                        [ gợi ý ]                              │
│[ máu, túi ]            [ xem đồng đội ]            [ đạn ]    │
└───────────────────────────────────────────────────────────────┘
```
| Mã | Phần tử | Neo | x, y | Cỡ |
|---|---|---|---|---|
| H1 | Máu và túi cứu thương | Dưới trái | 48, 928 | 400 × 104 |
| H2 | Đạn và súng | Dưới phải | 1532, 904 | 340 × 128 |
| H3 | Dải đồng đội | Dưới trái, ngay trên H1 | 48, 674 | 5 hàng 38, cách 4; rộng 188, thành 316 khi có trạng thái |
| H4 | Mục tiêu | Trên giữa | căn giữa, 48 | tự co, tối đa 560 × 52 |
| H5 | Đồng hồ hoặc cổng | Trên giữa | căn giữa, 108 | 440 × 68; khi `Boarding` 560 × 68 |
| H6 | Cảnh báo lớn | Trên giữa | căn giữa, 188 | tự co × 56 |
| H7 | Thông báo | Trên phải | mép phải 1872, 48 | tối đa 420 × 44 mỗi dòng, cách 6 |
| H8 | Lời nhắc tương tác | Giữa | căn giữa, 732 | tự co, tối thiểu 320 × 84 |
| H9 | Khi mình gục, khi chết | Giữa | căn giữa, 732 | 640 × 128 |
| H10 | Gợi ý ngữ cảnh | Dưới giữa | căn giữa, 872 | tự co × 48 |
| H11 | Xem đồng đội | Dưới giữa | căn giữa, 960 | tự co, tối đa 760 × 72 |
| H12 | Tâm ngắm, dấu trúng, cung bị đánh, viền đỏ | Tâm | 960, 540 | – |
| H13 | Mốc trong không gian | Theo vật | giới hạn trong x 360–1560, y 270–690 | – |

### 3.1 H1 Máu và túi cứu thương
Hàng trên: số máu `.t-title` rộng 88, thanh máu 280×16. Hàng dưới: phím `4`, biểu tượng `medkit`, "×{n}".
| Trạng thái | Điều kiện | Hiển thị |
|---|---|---|
| Ổn | `Health` > 60 | Số và thanh màu text |
| Bị thương | 30–60 | Số và thanh warn; thanh có vạch chia ở 30 |
| Nguy kịch | < 30 | Số danger-text, thanh danger, đập theo nhịp, biểu tượng `downed` 24 px trước số; viền đỏ màn hình (3.8) |
| Gục | `Life` = Downed | Thay số bằng "GỤC", thanh rỗng; H9 lo phần còn lại |
| Còn túi, dùng được | `Medkits` > 0 và thiếu ≥ `medkitMinMissingHealth` | Phím `4` sáng đủ |
| Còn túi, chưa cần | `Medkits` > 0, thiếu ít hơn | Phím `4` kiểu Khóa, biểu tượng vẫn sáng |
| Hết túi | `Medkits` = 0 | Biểu tượng mờ 40%, gạch chéo, "×0" |

### 3.2 H2 Đạn và súng
Hàng trên căn phải: băng `.t-ammo` rộng 88, " / ", dự trữ `.t-number` rộng 64 (súng lục "∞"). Hàng dưới: hai ô súng, phím `1` + súng chính, phím `2` + "Súng lục"; ô đang cầm chữ text và gạch chân 3 px, ô kia chữ text-2.
| Trạng thái | Điều kiện | Hiển thị |
|---|---|---|
| Thường | – | Màu text |
| Sắp hết băng | Băng ≤ 25% `magazineSize`, còn dự trữ | Số băng màu warn, phím `R` hiện bên trái số |
| Đang nạp | `Reloading` | "Đang nạp…" thay phím `R`; thanh 340×4 dưới số = 1 − `ReloadLeft` / `reloadSeconds`. Shotgun: không có thanh, số băng tăng từng viên |
| Hết sạch | Băng = 0 và dự trữ = 0 | "Hết đạn" danger-text 28 px, phím `2` nháy nền action trong 2 s |
| Khi gục | Downed | Chỉ hiện ô súng lục |

### 3.3 H3 Dải đồng đội
Năm người còn lại, thứ tự cố định theo `Id`, không sắp lại. Mỗi hàng: biểu tượng 22 | tên `.t-small` Bold | chữ phải `.t-small` | thanh 4 px ở đáy. (26/12: thu nhỏ và dời xuống dưới trái sau khi xem ảnh thật, vì bản cũ che tầm nhìn.)
| Trạng thái | Điều kiện | Biểu tượng | Chữ phải | Thanh, nền |
|---|---|---|---|---|
| Khỏe | Healthy, máu ≥ 30 | `healthy` | trống | Máu; text, từ 60 trở xuống warn |
| Máu thấp | Healthy, < 30 | `healthy` màu warn | "Máu thấp" | Máu; danger |
| Gục | Downed, `ReviverId` = −1 | `downed` danger, đập | "GỤC {s}s · {m} m" + `arrow` xoay theo hướng so với camera | `BleedoutLeft`; danger; viền trái hàng 4 px danger |
| Đang được cứu | Downed, `ReviverId` ≥ 0 | `reviving` action | "Đang được cứu" | `ActionProgress` của người cứu; action |
| Chết | Dead | `dead`, line | "Đã chết", tên gạch ngang | Không có; cả hàng mờ 55% |

Mẫu số của thanh gục là `BleedoutLeft` đọc ở khung hình đầu tiên người đó gục, vì mỗi lần gục có thời gian khác nhau.

### 3.4 H4 Mục tiêu, H5 đồng hồ và cổng, H13 mốc
Mục tiêu nằm trên `.gz-plate`. Đổi mục tiêu: biển nháy viền warn một lần trong 600 ms.
| Điều kiện (xét từ trên xuống) | Mục tiêu | H5 | Mốc H13 |
|---|---|---|---|
| `Boarding` | "Vào vùng cứu hộ!"; mình chưa chết và đang ở trong vùng: "Bạn đang ở trong vùng" | Trái "Xe rời đi sau {s} giây", phải "{n}/{m} người trong vùng" `.t-small`; thanh `PhaseTimeLeft / boardingSeconds`; ≤ 10 s: chữ danger-text, đập | `bus` tại `RescueZoneCenter` |
| `Holdout` | "Cầm cự chờ cứu hộ" | "Cứu hộ đến sau {m:ss}", thanh `PhaseTimeLeft / HoldoutSeconds` | `bus` tại `RescueZoneCenter` |
| Cổng 0 `Closed`, cách công tắc > 12 m | "Đi theo con hẻm tới cổng chợ" | ẩn | `gate` tại công tắc |
| Cổng 0 `Closed`, ≤ 12 m | "Mở cổng chợ" | ẩn | như trên |
| Cổng 0 `Opening` | "Chờ cổng chợ mở" | "Cổng mở sau {s} giây", biểu tượng `gate`, thanh `Progress` | ẩn |
| Cổng 1 `Closed`, > 12 m | "Băng qua chợ tới bến xe" | ẩn | `gate` tại công tắc |
| Cổng 1 `Closed`, ≤ 12 m | "Mở cổng bến xe" | ẩn | như trên |
| Cổng 1 `Opening` | "Chờ cổng bến xe mở" | như cổng 0 | ẩn |
| Còn lại | "Dùng bộ đàm gọi cứu hộ" | ẩn | `radio` tại `RadioPosition` |

- Đã chuyển sang câu "Mở cổng…" thì chỉ quay lại khi xa hơn 16 m. Thời gian cổng còn lại = (1 − `Progress`) × `gate1OpenSeconds` hoặc `gate2OpenSeconds`. `UiText.Objective` hiện tại hiện "Mở cổng chợ" khi cổng **đã** đang mở; sửa theo bảng này.
- Trong vùng hay không: chỉ hỏi `RescueZone.Contains(view, position)`, không tự tính ở Client. `m` là số người chưa chết, gồm người gục; `n` là số trong đó đang ở trong vùng.
- Mốc: biểu tượng 32 px trên đĩa scrim 44 px, dưới là "{m} m". Mục tiêu dùng viền text, vùng cứu hộ dùng viền action.
- **Người gục:** đĩa 52 px viền danger, vòng `BleedoutLeft` chạy quanh, `downed` ở giữa, nhãn "{tên} · {m} m". Đang được cứu: vòng action, `reviving`. Đặt ở 1,0 m trên vị trí người gục.
- Khuất hoặc sau lưng: ghim vào mép vùng giới hạn, thêm `arrow` chỉ hướng. Điểm sau camera phải đảo dấu x, y trước khi ghim. Người gục luôn vẽ trên mục tiêu; hai mốc cách nhau dưới 56 px thì dời mốc sau xuống 56 px.
- Mốc nằm trong vòng 180 px quanh tâm: mờ còn 35%, ẩn khi đang ngắm (`AdsProgress` > 0,5).
- Tên đồng đội khỏe: `.t-small` viền đen, chỉ hiện khi tâm ngắm lệch dưới 4°, gần hơn 25 m và không bị `World` che.

### 3.5 H8 Lời nhắc tương tác và giữ phím
Hàng trên: "Giữ" (nếu là thao tác giữ), phím `E`, câu. `E` và `4` ở mục này là phím mặc định: từ 5.3 ô phím ghi phím đang gán, hoặc nút tay cầm (X, chữ thập lên). Hàng dưới: thanh 100%×8, chỉ hiện khi đang giữ. Bỏ vòng tiến độ 34 px quanh tâm trong `CombatOverlay`.
| `InteractKind` | Trước khi giữ | Đang giữ (`Action`) |
|---|---|---|
| `Revive` | Giữ `E` Cứu {tên} | Đang cứu {tên} |
| `HealOther` | Giữ `E` Băng bó cho {tên} | Đang băng bó cho {tên} |
| `Pickup` | `E` Nhặt túi cứu thương / Nhặt hộp đạn | – |
| `OpenGate` | Giữ `E` Mở cổng | Đang mở cổng |
| `CallRescue` | Giữ `E` Gọi cứu hộ | Đang gọi cứu hộ |
| phím `4` (`HealSelf`) | không có lời nhắc | Đang băng bó, phím hiện là `4` |

| Tình huống | Hành vi |
|---|---|
| Đang giữ | Lấy câu theo `Action` và `ActionTargetId`, không theo `FindFocus`; phím chuyển sang kiểu đang giữ; thanh = `ActionProgress`, màu action |
| Buông, đi xa, bị hủy | Thanh biến mất ngay, không tua ngược; hiện lại câu trước khi giữ nếu còn trong tầm |
| Nhặt khi đã đầy | `FindFocus` vẫn trả vật phẩm: phím kiểu Khóa, câu đổi thành "Đã mang đủ" hoặc "Đạn đã đầy" **trước khi** bấm |
| `CommandRejected` của mình | Hiện câu ở bảng dưới 1,5 s, màu warn, có "!" ở đầu. Lý do khác: không hiện |

`NoMedkit` → "Không có túi cứu thương". `HealthFull` → "Chưa cần băng bó". `Busy` → "Đã có người cứu", **chỉ khi** `Param2` = `Revive`, vì đẩy lùi đang hồi chiêu và vũ khí cũng phát `Busy`. `MedkitFull` → "Đã mang đủ". `AmmoFull` → "Đạn đã đầy".

### 3.6 H9 Khi mình gục, chết; H11 xem đồng đội
| Trạng thái | Hiển thị |
|---|---|
| Gục, chờ cứu | "BẠN ĐÃ GỤC · còn {s} giây" `.t-title`; thanh 592×12 danger; "Dùng súng lục để cầm cự". Bị đánh: thanh tụt ngay và nháy một lần. Còn ≤ 10 s: đập theo nhịp |
| Gục, đang được cứu | "{tên} đang cứu bạn"; thanh đổi sang action, chạy theo `ActionProgress` của `ReviverId`; dòng phụ "Thời gian chờ đã dừng" |
| Được cứu dậy | H9 ẩn, H1 hiện máu mới |
| Vừa chết, 0–1,5 s | "BẠN ĐÃ CHẾT", "Đồng đội vẫn đang chiến đấu". Ẩn H1, H2, H8, H10, tâm ngắm |
| Từ 1,5 s | Chuyển camera sang người Khỏe gần nhất, không có thì người Gục. H11: "Đang theo dõi {tên} · Chuột trái/phải để đổi người" |

- Khi xem: H1 hiện máu của người đang theo dõi, trên đầu có tên; H2, H8, H10 và phản hồi bắn ẩn; H3 vẫn là 5 người ngoài người chơi, hàng đang theo dõi có viền text. Không ghi nhận chuột trong 0,5 s đầu.
- Chuột trái sang người kế theo `Id`, chuột phải lùi lại, bỏ qua người chết. Người đang theo dõi chết: giữ 1 s rồi tự chuyển. Camera theo giới hạn ở 03 mục 3.4.
- Tự chơi (`AutoPlay`): vào thẳng chế độ xem, không có màn "BẠN ĐÃ CHẾT".

### 3.7 H6 cảnh báo, H7 thông báo, H10 gợi ý
H7 tối đa 4 dòng (`noticeMaxLines`), mỗi dòng 4 s, mới nhất ở trên; đầy thì bỏ dòng cũ nhất, trừ dòng "đã gục", "đã chết" chưa đủ 2 s. H6 mỗi lần một câu, 3 s; câu mới thay câu cũ.
| Sự kiện | Nơi | Câu | Biểu tượng |
|---|---|---|---|
| `SurvivorDowned`, người khác | H7 | "{tên} đã gục!" | `downed` danger |
| `SurvivorRevived` | H7 | "{A} đã cứu {B}"; có mình: "{A} đã cứu bạn", "Bạn đã cứu {B}" | `reviving` |
| `SurvivorDied`, người khác | H7 | "{tên} đã chết" | `dead` |
| `HealStarted`, mình là `TargetId`, `ActorId` là người khác | H7 | "{tên} đang băng bó cho bạn" | `medkit` |
| `GateOpened` | H6 | "Cổng chợ đã mở" / "Cổng bến xe đã mở" | `gate` |
| `HordeWarning` | H6 | "Bầy lớn đang kéo tới!" chữ danger-text 28 px; `Param` = 1 thì thêm mũi tên | `horde` danger |
| `RescueCalled` | H6 | "Còi đã hú. Zombie sẽ kéo tới!" | `radio` |
| `RescueArrived` | H6 | "Xe cứu hộ đã tới!" | `bus` action |

`SurvivorDied` và `SurvivorDowned` lấy nạn nhân ở **`TargetId`**. `ActorId` = −1 nghĩa là không có người gây ra (lát 4 sửa `SurvivorDied` theo quy ước này); không tra tên với giá trị đó.

**Mũi tên bầy:** `arrow` 24 px bên phải câu, chỉ hướng từ camera đang dùng tới `Position` trên mặt phẳng ngang (lên = trước mặt), xoay theo camera trong 3 s câu hiện. `Param` ≥ 2: chỉ có câu, **không** vẽ mũi tên, vì `Position` chỉ là nhóm đông nhất. Không ghim mốc bầy vào không gian.

Gợi ý H10 theo bảng cuối 04 mục 9, mỗi câu một lần mỗi trận, tắt khi làm xong hoặc sau `hintSeconds`; mỗi lúc một câu, xếp hàng, bỏ câu đã hết điều kiện. Không hiện khi gục hoặc đang giữ phím. Ba câu đầu bắt buộc, còn lại [P2].

### 3.8 H12 Quanh tâm
Giữ hành vi và thời lượng hiện có của `CombatOverlay` (khóa ở `GameFeelConfig`), chỉ đổi các điểm sau.
| Phần | Đặc tả |
|---|---|
| Tâm ngắm | Bốn vạch 9×2 màu text, viền đen, nở theo `SpreadDeg`; chấm 3 px. Ngắm: chỉ còn chấm. Đang giữ thao tác, chết, tạm dừng: ẩn hết |
| Trúng thân | Dấu X màu text, 0,12 s |
| Trúng đầu | Dấu X màu warn, lớn 1,4 lần, **thêm chấm tròn 5 px ở giữa** |
| Hạ | Dấu X danger, 0,25 s, **thêm bốn vạch ngắn ở trên, dưới, trái, phải**. Hạ bằng trúng đầu: có cả chấm giữa |
| Bị đánh | Cung 50° bán kính 140, đổi màu sang danger, viền ngoài đen 2 px, **mũi nhọn ở giữa cung hướng ra ngoài**; tối đa 4, tan trong 1 s |
| Viền đỏ | Giữ như hiện có; ẩn khi chết và khi mở bảng |

### 3.9 Thứ tự ưu tiên khi chồng nhau
Đang mở bảng (tạm dừng, kết quả) thì HUD ẩn hết. Trong trận: H9 thay H8 và H10. H6 không đẩy H5. Lớp vẽ từ dưới lên: viền đỏ → H13 → khối góc → H12 → H8, H9 → H6. `sortingOrder` của tài liệu: HUD 0, menu và bảng 10, hộp xác nhận 20, màn tải 100.

## 4. Màn hình
### 4.1 Menu chính
Nền `--c-ink`; nửa phải (x 960–1920) là hình cửa cuốn: nan ngang cao 48, xen `#1C262B` và `#161E22`, một vệt đèn cao áp `#FFA64D` mờ 12% từ góc trên. Cột nội dung x 120, rộng 640.
| Thứ tự | y | Phần tử |
|---|---|---|
| 1 | 120 | Tên game `.t-display`: `Application.productName.ToUpperInvariant()`. Vẫn là tên tạm; không ghi tên trong `UiText`, UXML hay scene |
| 2 | 300 | Nhãn "Súng chính" |
| 3 | 344 | Hai ô chọn 312×112: tên súng `.t-label`, dòng phụ `.t-small` lấy số từ `WeaponConfig`. Mặc định Súng trường |
| 4 | 496 | Nút chính "Chơi", 640 rộng. **Tiêu điểm ban đầu** |
| 5 | 592 | "Cài đặt" |
| 6 | 668 | "Ghi công" [G7] |
| 7 | 744 | "Thoát" |
| 8 | dưới phải | Phiên bản `.t-small`, lấy từ `Application.version` |
| 9 | dưới phải, trên dòng phiên bản | Nút 200×52 ghi tên thứ tiếng kia: "English" hoặc "Tiếng Việt" (5.3) |

"Thoát" đóng ngay, không hỏi. Lỗi tải màn chơi: quay lại menu, dòng "Không tải được màn chơi. Hãy thử lại." danger-text 28 px dưới nút "Chơi".

### 4.2 Cài đặt
Bảng 880 px, neo **phải**, cao hết màn hình, nền surface. Mở từ menu hoặc tạm dừng; "Quay lại" trả về đúng nơi mở, tiêu điểm trả về nút "Cài đặt". Mỗi hàng cao 84: nhãn trái, điều khiển phải, giá trị rộng 72.
| Hàng | Lát | Điều khiển | Khoảng, bước | Mặc định | Hiệu lực |
|---|---|---|---|---|---|
| Ngôn ngữ · Language | 5.3 | 2 ô: Tiếng Việt, English | – | Theo Windows ở lần chạy đầu; máy đã có cài đặt thì giữ tiếng Việt | Ngay, cả HUD. Tiêu điểm ban đầu vẫn ở Độ nhạy chuột |
| Độ nhạy chuột | L5 | Trượt, "1,0" | 0,2–3,0; 0,1 | 1,0 = 0,08 độ/px (`_degreesPerPixel`) | Ngay |
| Âm lượng | L5 | Trượt, "80%" | 0–100; 5 | 80 | Ngay, phát tiếng thử khi nhả |
| Chú thích tiếng động | 5.5 | Bật/tắt, có chú thích; ngay sau "Phụ đề" | – | Tắt | Ngay |
| Báo trước lâu hơn | 5.5 | Bật/tắt, có chú thích | – | Tắt | Từ chặng sau; trong phòng theo chủ phòng |
| Giảm chớp sáng | L5 | Bật/tắt, có chú thích | – | Tắt | Ngay |
| Giảm rung màn hình | L5 | Bật/tắt, có chú thích | – | Tắt | Ngay |
| Mức đồ họa | G7 | 4 ô: Thấp, Vừa, Cao, Rất cao | – | Cao | Ngay, qua `GraphicsTierApplier.Apply` |
| Độ sáng | G7 | Trượt, "50" | 0–100; 5 | 50 = 0 EV | Ngay, qua `BrightnessVolume.Set` (±1 EV) |
| Đèn pin | G6 | Bật/tắt | – | Bật | Ngay |
| Giảm máu | G7 | Bật/tắt, có chú thích | – | Tắt | Ngay |

- Cuối bảng: "Đặt lại mặc định" (cần xác nhận; không đổi súng chính, ngôn ngữ, phím và tay cầm) và "Quay lại".
- **Màn Điều khiển (5.3)** mở bằng nút cùng tên ở dòng tiêu đề. 21 hàng (5.5 thêm "Câu nhanh"), mỗi hành động một hàng với phím đang dùng: bấm hàng rồi nhấn phím hoặc nút chuột mới, `Esc` là thôi. Phím đã có chủ thì hai hành động đổi chỗ và dòng dưới bảng nói rõ, nên không hành động nào mất phím. Không gán được `Esc`, phím Windows, phím menu, phím in màn hình. Nhóm Tay cầm: tốc độ xoay 0,2–3,0, đảo trục dọc, trợ ngắm, rung; ai đang cầm tay cầm thì nhóm này đứng trên. "Về mặc định" hỏi lại rồi trả cả phím lẫn tay cầm.
- **Hai hàng trợ năng chỉ đổi hiển thị** (BR-33, AC-37), phạm vi theo 03 mục 4.1: rung nhân `reducedShakeScale`, không đổi độ giật nòng; chớp sáng gồm lửa nòng, nháy trắng của zombie, viền đỏ và phần HUD ở mục 2.3.
- Tên khóa, kiểu và khoảng: bảng `GameSettings` ở 03 mục 4.1. Tệp nằm cạnh exe; trong Editor là `.tmp/settings.json`. Chạy tự động không đọc, không ghi tệp.
- **Độ sáng chỉnh cảnh 3D, không chỉnh UI**, nên menu không cho thấy thay đổi. Mở từ menu: hiện chú thích "Vào trận rồi bấm Esc để vừa chỉnh vừa nhìn cảnh." Mở từ tạm dừng: khi hàng này có tiêu điểm hoặc đang kéo, bỏ lớp phủ tối ở phần cảnh bên trái bảng.
- Lưu vào `settings.json` khi nhả thanh trượt, đổi lựa chọn hoặc rời màn; không lưu theo từng điểm kéo. Không ghi được: giữ giá trị trong phiên và báo "Không lưu được cài đặt." Tệp hỏng hoặc thiếu khóa: lấy mặc định; số ngoài khoảng: kẹp lại; không báo người chơi, ghi cảnh báo vào log.
- `-gz-quality` thắng `settings.json` nhưng **không** được ghi ngược vào tệp.

### 4.3 Tạm dừng
Lớp phủ `rgba(14, 20, 24, 0.72)`, cảnh vẫn thấy. Cột trái x 120: "TẠM DỪNG" trên biển số, rồi "Tiếp tục" (chính, tiêu điểm ban đầu), "Cài đặt", "Bỏ trận" (phá bỏ). Bên phải x 1080, rộng 720: bảng phím ở 6.2, hai cột phím và việc.
- Mở bằng Esc, nút Menu của tay cầm, khi cửa sổ mất tiêu điểm, hoặc khi rút tay cầm lúc chơi một mình (dưới biển số có dòng báo). Có tiêu điểm lại hoặc cắm lại **không** tự tiếp tục.
- "Bỏ trận" mở hộp xác nhận 640 px: "Bỏ trận này?", "Trận sẽ kết thúc và không có kết quả.", nút "Ở lại" (tiêu điểm ban đầu) và "Bỏ trận". Đồng ý thì `AbortMatch()` rồi về menu.
- Trở lại trận: khóa chuột và bỏ qua nút bắn cho đến khi chuột trái được nhả, để cú bấm "Tiếp tục" không bắn một phát.
- Trận đã `Ended`: Esc không mở tạm dừng.

### 4.4 Kết quả
Hiện 1,0 s sau `MatchEnded` (AC-23 cho tối đa 2 s), nền `--c-ink` 0,94. Nút khóa thêm 0,5 s để không bấm nhầm khi đang bắn.
| Vùng | y | Nội dung |
|---|---|---|
| Tiêu đề | 96 | Thắng: "ĐÃ THOÁT!". Thua `TeamDown`: "CẢ ĐỘI ĐÃ NGÃ XUỐNG". Thua `ZoneEmpty`: "XE ĐÃ ĐI MÀ KHÔNG CÓ AI" |
| Dòng phụ | 212 | Thắng: "{n}/6 người lên xe" (`EscapedCount`). Thua: "Zombie đã hạ: {n}" (`ZombiesKilled`) |
| Bảng | 288 | Rộng 1200, 6 hàng cao 60, theo `Id`; hàng của mình có viền trái 4 px text và "(bạn)" |
| Dưới bảng | 744 | "Thời gian {m:ss}" (`Elapsed`), "Mã trận {seed}" (chuỗi tối đa 20 số) |
| Nút | 880 | "Chơi lại" (chính, tiêu điểm ban đầu), "Về menu" |

Cột: Tên 360 · Zombie hạ 200 · Lần gục 200 · Lần cứu 200 · Kết cục 240; số căn phải. Kết cục: `Escaped` "Thoát" + `bus`; `LeftBehind` "Bị bỏ lại" + `downed`; `Dead` "Đã chết" + `dead`. Thắng và thua khác nhau ở chữ và biểu tượng, không đổi màu nền. "Chơi lại" giữ súng chính, seed mới, trừ khi có `-gz-seed`.

### 4.5 Ghi công [G7]
Tiêu đề "Ghi công" trên biển số; vùng cuộn 1200 px căn giữa, y 200–920; mỗi dòng của `UI/Credits.json` là một nhãn `.t-body`, cách nhau 20 px, theo đúng thứ tự tệp. Nút "Quay lại" luôn thấy ở y 960.
- **Nguyên văn:** `enableRichText = false`, không dịch, không cắt, không sửa dấu, không viết hoa lại; `white-space: normal`. Địa chỉ web dài phải tự xuống dòng; không có chỗ ngắt thì chèn điểm ngắt **chỉ lúc vẽ**, không đổi chuỗi gốc dùng để so ở AC-35.
- Đầu vùng cuộn có câu "Trò chơi có dùng tác phẩm của các tác giả sau." Cuối có câu "Toàn văn giấy phép nằm trong thư mục Licenses cạnh tệp trò chơi."
- Cuộn bằng con lăn, kéo thanh cuộn, phím lên/xuống (66 px), Page Up/Down, Home/End. Không tự chạy. Thanh cuộn rộng 16 px, luôn hiện.
- Thiếu tệp hoặc đọc lỗi: "Không đọc được danh sách ghi công." và ghi Error vào log.

### 4.6 Màn tải
Nền `--c-ink`, cửa cuốn phủ kín, kéo lên theo tiến độ tải; giữa là "Đang tải…" và thanh 480×8, dưới là bảng phím. Hiện ở "Chơi", "Chơi lại", "Về menu". Tài liệu này phải sống qua lúc đổi scene. Không cố kéo dài; ẩn sau khi trận đã vẽ khung hình đầu. Khóa mọi phím, kể cả Esc.

## 5. Luồng và điều hướng
```
Menu ─Chơi→ Tải → Trận ─MatchEnded→ Kết quả ─Chơi lại→ Tải → Trận
 ├ Cài đặt        │ Esc ⇄ Tạm dừng ⇄ Cài đặt      └Về menu→ Tải → Menu
 ├ Ghi công       └ Tạm dừng → Bỏ trận → Xác nhận → Tải → Menu
 └ Thoát
```
| Phím | Menu và bảng | Hộp xác nhận | Trận |
|---|---|---|---|
| Lên/Xuống, W/S, Tab | Chuyển tiêu điểm, quay vòng | Chuyển trong hộp, không lọt ra ngoài | Theo phím chơi |
| Trái/Phải, A/D | Đổi giá trị thanh trượt, ô chọn, bật/tắt | Chuyển giữa hai nút | – |
| Enter | Bấm nút có tiêu điểm | như trái | – |
| Esc | Cài đặt, Ghi công: quay lại. Tạm dừng: tiếp tục. Menu, Kết quả: không làm gì | Đóng, như "Ở lại" | Tạm dừng |
| Chuột | Rê chỉ đổi màu nền, không cướp tiêu điểm; bấm thì nhận | như trái | Khóa trong cửa sổ |
| Tay cầm (5.3) | Chữ thập hoặc cần: chuyển tiêu điểm, đổi giá trị. A: bấm. B: lùi một tầng. Menu: như Esc. Giữ Y: nói | như trái | Bảng "Tay cầm" trong `docs/HUONG-DAN-CHOI.md` |
| Tay cầm PlayStation (5.5) | Như trên. Ô phím vẽ chéo, tròn, vuông, tam giác; LB, RB, LT, RT ghi L1, R1, L2, R2; Menu là Options, View là Create hoặc Share | như trái | Qua Steam Input thì Windows báo tay cầm Xbox, nên chữ vẫn là A, B, X, Y |

- Mỗi lần nhấn Esc chỉ lùi **một** tầng. `MenuStack` là nơi duy nhất đọc phím `Pause` (03 mục 4.1): đóng bảng trên cùng, không có bảng thì mở Tạm dừng. Bỏ qua `NavigationCancelEvent`, nếu không một lần Esc sẽ lùi hai tầng.
- Mở màn nào cũng phải đặt tiêu điểm ban đầu; đóng thì trả về nút đã mở nó. Không lúc nào mất viền tiêu điểm.
- Chuột ẩn trong trận, hiện ở mọi bảng, menu, kết quả. Đang dùng tay cầm thì ẩn cả ở đó, nhích chuột là hiện lại (5.3).
- Trình đọc màn hình không thuộc phạm vi M1.

## 6. Chuỗi chữ (đưa hết vào `UiText*.cs`)
**Từ 5.3:** mỗi chữ có hai thứ tiếng cạnh nhau, viết bằng `T(việt, anh)`; thuật ngữ tiếng Anh ở mục 6.3. Phím trong mọi câu và hình của tài liệu này là phím mặc định: người chơi đổi được, chữ thật nằm ở `UiText.Keys.cs` và theo phím đang gán hoặc nút tay cầm.

Giọng: câu ngắn, động từ trước, không cảm thán ngoài các câu báo động. Số thập phân dùng dấu phẩy. `{0}`, `{1}` là tham số.
### 6.1 Khóa và chữ
Thứ tự: chung và menu, HUD, thông báo và gợi ý, cài đặt, tạm dừng, kết quả, ghi công.

| Khóa | Chữ | Khóa | Chữ | Khóa | Chữ |
|---|---|---|---|---|---|
| `Play` | Chơi | `PrimaryWeapon` | Súng chính | `Settings` | Cài đặt |
| `RifleInfo` | Tự động · {0} viên mỗi băng | `Credits` | Ghi công | `ShotgunInfo` | Từng phát · {0} viên mỗi băng |
| `Quit` | Thoát | `WeaponPistol` | Súng lục | `Back` | Quay lại |
| `WeaponRifle` | Súng trường | `Loading` | Đang tải… | `WeaponShotgun` | Shotgun |
| `LoadFailed` | Không tải được màn chơi. Hãy thử lại. | `Version` | Phiên bản {0} | `SurvivorNames` | Tâm, Hạnh, Khoa, Bảy, Linh, Vinh |
| `Count` | ×{0} | `Infinite` | ∞ | `Reloading` | Đang nạp… |
| `OutOfAmmo` | Hết đạn | `SelfDownedShort` | GỤC | `MateLowHealth` | Máu thấp |
| `MateDowned` | GỤC {0}s · {1} m | `MateReviving` | Đang được cứu | `MateDead` | Đã chết |
| `Distance` | {0} m | `DownedMarker` | {0} · {1} m | `RescueIn` | Cứu hộ đến sau {0} |
| `LeavesIn` | Xe rời đi sau {0} giây | `GateOpensIn` | Cổng mở sau {0} giây | `GoalGate1Go` | Đi theo con hẻm tới cổng chợ |
| `GoalGate1Open` | Mở cổng chợ | `GoalGate1Wait` | Chờ cổng chợ mở | `GoalGate2Go` | Băng qua chợ tới bến xe |
| `GoalGate2Open` | Mở cổng bến xe | `GoalGate2Wait` | Chờ cổng bến xe mở | `GoalRadio` | Dùng bộ đàm gọi cứu hộ |
| `GoalHoldout` | Cầm cự chờ cứu hộ | `GoalBoard` | Vào vùng cứu hộ! | `ZoneSelf` | Bạn đang ở trong vùng |
| `ZoneCount` | {0}/{1} người trong vùng | `Hold` | Giữ | `PromptRevive` | Cứu {0} |
| `DoingRevive` | Đang cứu {0} | `PromptHeal` | Băng bó cho {0} | `DoingHeal` | Đang băng bó cho {0} |
| `PromptMedkit` | Nhặt túi cứu thương | `PromptAmmo` | Nhặt hộp đạn | `PromptGate` | Mở cổng |
| `DoingGate` | Đang mở cổng | `PromptRadio` | Gọi cứu hộ | `DoingRadio` | Đang gọi cứu hộ |
| `DoingHealSelf` | Đang băng bó | `RejectNoMedkit` | Không có túi cứu thương | `RejectMedkitFull` | Đã mang đủ |
| `RejectAmmoFull` | Đạn đã đầy | `RejectHealthFull` | Chưa cần băng bó | `RejectBusy` | Đã có người cứu |
| `SelfDowned` | BẠN ĐÃ GỤC · còn {0} giây | `SelfDownedTip` | Dùng súng lục để cầm cự | `SelfReviving` | {0} đang cứu bạn |
| `BleedoutStopped` | Thời gian chờ đã dừng | `SelfDead` | BẠN ĐÃ CHẾT | `SelfDeadTip` | Đồng đội vẫn đang chiến đấu |
| `Spectating` | Đang theo dõi {0} · Chuột trái/phải để đổi người | `NoticeDowned` | {0} đã gục! | `NoticeRevived` | {0} đã cứu {1} |
| `NoticeRevivedYou` | {0} đã cứu bạn | `NoticeYouRevived` | Bạn đã cứu {0} | `NoticeDied` | {0} đã chết |
| `NoticeHealingYou` | {0} đang băng bó cho bạn | `AlertGate1` | Cổng chợ đã mở | `AlertGate2` | Cổng bến xe đã mở |
| `AlertHorde` | Bầy lớn đang kéo tới! | `AlertRescueCalled` | Còi đã hú. Zombie sẽ kéo tới! | `AlertRescueArrived` | Xe cứu hộ đã tới! |
| `HintMove` | WASD để đi, Shift để chạy | `HintShove` | F để đẩy lùi | `HintHeal` | Giữ 4 để tự băng bó |
| `HintHead` | Nhắm vào đầu để hạ nhanh hơn | `HintReload` | R để nạp đạn | `HintRevive` | Lại gần và giữ E để cứu |
| `Sensitivity` | Độ nhạy chuột | `Volume` | Âm lượng | `ReduceFlashes` | Giảm chớp sáng |
| `ReduceFlashesNote` | Dịu lửa nòng và viền đỏ, HUD không nháy. | `ReduceShake` | Giảm rung màn hình | `ReduceShakeNote` | Bớt rung khi bắn và bị đánh. Độ giật súng giữ nguyên. |
| `Quality` | Mức đồ họa | `QualityNames` | Thấp, Vừa, Cao, Rất cao | `Brightness` | Độ sáng |
| `BrightnessNote` | Vào trận rồi bấm Esc để vừa chỉnh vừa nhìn cảnh. | `Flashlight` | Đèn pin | `ReduceGore` | Giảm máu |
| `ReduceGoreNote` | Bớt máu và vết thương. Không đổi luật chơi. | `On` / `Off` | Bật / Tắt | `ResetDefaults` | Đặt lại mặc định |
| `ResetAsk` | Đặt lại mọi cài đặt về mặc định? | `ResetYes` | Đặt lại | `Cancel` | Hủy |
| `SaveFailed` | Không lưu được cài đặt. | `Paused` | TẠM DỪNG | `Resume` | Tiếp tục |
| `Abandon` | Bỏ trận | `AbandonAsk` | Bỏ trận này? | `AbandonNote` | Trận sẽ kết thúc và không có kết quả. |
| `Stay` | Ở lại | `Won` | ĐÃ THOÁT! | `TeamDown` | CẢ ĐỘI ĐÃ NGÃ XUỐNG |
| `ZoneEmpty` | XE ĐÃ ĐI MÀ KHÔNG CÓ AI | `EscapedCount` | {0}/6 người lên xe | `TotalKills` | Zombie đã hạ: {0} |
| `ColName` | Tên | `ColKills` | Zombie hạ | `ColDowns` | Lần gục |
| `ColRevives` | Lần cứu | `ColOutcome` | Kết cục | `You` | (bạn) |
| `OutEscaped` | Thoát | `OutLeft` | Bị bỏ lại | `OutDead` | Đã chết |
| `MatchTime` | Thời gian {0} | `MatchSeed` | Mã trận {0} | `PlayAgain` | Chơi lại |
| `ToMenu` | Về menu | `CreditsIntro` | Trò chơi có dùng tác phẩm của các tác giả sau. | `CreditsLicenses` | Toàn văn giấy phép nằm trong thư mục Licenses cạnh tệp trò chơi. |
| `CreditsFailed` | Không đọc được danh sách ghi công. |  |  |  |  |
### 6.2 Bảng phím (`Controls`)
Phím mặc định. Từ 5.3 bảng ghi phím đang gán; người chơi vừa dùng tay cầm thì bảng đổi sang nút tay cầm.

| Phím | Việc | Phím | Việc |
|---|---|---|---|
| W A S D | Di chuyển | Chuột trái | Bắn |
| Shift | Chạy | Chuột phải | Ngắm (bật/tắt) |
| Space | Nhảy | R | Nạp đạn |
| Ctrl | Ngồi (giữ) | F | Đẩy lùi |
| E | Tương tác, giữ để cứu | 1 / 2 / lăn chuột | Đổi súng |
| 4 | Băng bó (giữ) | Esc | Tạm dừng |

Các bản sau thêm: T thổi còi, Tab bảng thẻ, V nói (giữ), nút giữa chuột chỉ mục tiêu, Q câu nhanh (giữ, 5.5; tay cầm: giữ chữ thập xuống).

### 6.3 Thuật ngữ tiếng Anh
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

## 7. Danh sách kiểm cho QA
Chụp ở 1920×1080 bằng bản build. Ảnh có dấu * chụp thêm ở 1280×720 và 2560×1440.
| Mã | Cảnh | Phải thấy |
|---|---|---|
| H-01* | Vào trận, máu 100, đứng dưới đèn cao áp | Đủ H1–H4, tâm trống, chữ đọc được trên nền sáng |
| H-02 | Máu 60, 45, 29 | Ba kiểu khác nhau cả khi đổi ảnh sang xám |
| H-03 | Ba súng; băng ≤ 25%; đang nạp; hết sạch | Phím `R`, "Đang nạp…", "Hết đạn", "∞" không thành ô vuông |
| H-04 | Còn túi, chưa cần, hết túi | Ba trạng thái phím `4` |
| H-05* | Dải đồng đội đủ 5 trạng thái | Chữ không tràn; hướng và số mét đúng |
| H-06 | Người gục trước mặt, sau lưng, bên hông; hai người gục gần nhau | Mốc ghim đúng phía, không chồng nhau |
| H-07 | Từng lời nhắc ở 3.5, trước và đang giữ; buông giữa chừng | Câu và phím đúng; thanh về 0 ngay |
| H-08 | Nhặt khi đầy; bấm `4` khi hết túi, khi đủ máu | Câu từ chối đúng |
| H-09 | Cổng 1 và 2: xa, gần, đang mở, đã mở | Bốn câu mục tiêu, số giây giảm, thông báo |
| H-10* | Cầm cự 2:30, 0:05; xe chờ 30 s, 10 s | Đồng hồ và thanh khớp log |
| H-11 | Trúng thân, trúng đầu, hạ, hạ bằng đầu | Bốn hình khác nhau khi đổi sang xám |
| H-12 | Bị đánh từ trước, sau, trái, phải; 4 hướng cùng lúc | Cung đúng hướng |
| H-13 | Mình gục: chờ, ≤ 10 s, đang được cứu | Thanh dừng khi được cứu |
| H-14 | Chết, xem đồng đội, đổi người, người đang xem chết | Chuyển trong 3 s (AC-24); không kẹt camera |
| H-15 | Bốn thông báo cùng lúc với cảnh báo bầy | Không che mục tiêu hay nhau |
| H-16 | Khung 21:9 và 4:3 | Khối bám góc, không chồng |
| H-17 | Bầy một hướng: xoay người đủ một vòng khi câu còn hiện; bầy hai hướng | Mũi tên luôn chỉ về `Position`; hai hướng thì không có mũi tên |
| H-18* | `Boarding`: mình ngoài vùng, trong vùng; có người gục trong vùng, có người chết | Hai câu mục tiêu đúng; `n/m` khớp trạng thái, người chết không tính |
| S-01* | Menu, hai lựa chọn súng, tiêu điểm trên từng nút | Tên game khớp `productName`; viền tiêu điểm thấy rõ; vào trận đúng súng đã chọn |
| S-02* | Cài đặt từ menu và từ tạm dừng | Không cắt chữ; mở lại game giá trị còn nguyên |
| S-03 | Độ sáng 0, 50, 100 từ tạm dừng | Thấy cảnh đổi khi kéo |
| S-04 | `settings.json` hỏng, thiếu khóa, chỉ đọc | Game vẫn mở; câu báo khi không lưu được |
| S-05* | Tạm dừng, hộp bỏ trận | Tiêu điểm ở "Ở lại"; tiếp tục không bắn phát nào |
| S-06* | Kết quả: thắng, thua cả đội, thua vùng trống | Số khớp log (AC-26); mã trận 20 số không bị cắt |
| S-07* | Ghi công: đầu, giữa, cuối | Đủ và đúng từng dòng (AC-35) |
| S-08 | Màn tải; Alt+Tab trong trận | Không nháy trắng; tự tạm dừng |
| S-09 | Đi hết mọi màn chỉ bằng bàn phím, rồi chỉ bằng chuột, rồi chỉ bằng tay cầm (5.3; trừ ô tên và ô địa chỉ) | Không kẹt; Esc và B lùi đúng một tầng |
| S-10 | Chuỗi thử `ẮẰẲẴẶ ẾỀỂỄỆ ỐỒỔỖỘ ỨỪỬỮỰ ỲỴỶỸ Đđ` ở mọi lớp chữ | Không cắt dấu, không ô vuông |
| S-11 | "Giảm chớp sáng" tắt, bật: bắn, trúng zombie, máu 20, gục, xe chờ ≤ 10 s | Khi bật: lửa nòng và viền đỏ dịu hẳn, HUD không nháy, chữ và biểu tượng vẫn đủ |
| S-12 | "Giảm rung màn hình" tắt, bật: bắn shotgun, bị đánh, đẩy | Khi bật: rung còn khoảng 1/4; độ giật nòng như cũ |
| S-13 | Đổi hai hàng trợ năng từ tạm dừng, thoát, mở lại; rồi "Đặt lại mặc định" | Có hiệu lực ngay, được nhớ, về Tắt; súng chính giữ nguyên |

## 8. Quyết định kiến trúc đã nhận
K1–K5 đã chốt ở 03 mục 3.5, 3.6 và 4.1, và đã đưa vào các mục trên. Không còn điểm nào chờ kiến trúc.
| Mã | Chốt | Dùng ở | Cần có trước |
|---|---|---|---|
| K1 | Hai họ font; "∞" bằng Barlow | 2.2, 3.2 | Artist đổi TPA-117, TPA-118 sang "Được dùng" trước khi chép vào `UI/Fonts` |
| K2 | `HordeWarning`: `Position`, `Param` | 3.7 | Lát 4 |
| K3 | `RescueZone.Contains` | 3.4 | Lát 4 |
| K4 | Khóa `settings.json`, `SettingsStore` | 4.2 | Lát 5, đủ khóa ngay từ đầu |
| K5 | `BrightnessVolume` | 4.2 | Lát G7 |

## 9. Lệch và giả định
**Lệch có chủ ý so với 04 mục 9:** phím tách thành hình thay cho "[Giữ E]" trong chuỗi; thêm hai câu "Chờ cổng … mở" vì cổng mở mất 20–30 s mà câu "Mở cổng" lúc đó không còn đúng; thêm câu báo cổng, bầy, cứu hộ; tiến độ giữ phím là thanh trong H8 thay cho vòng quanh tâm.

**Giả định:** âm lượng mặc định 80%; độ nhạy 0,2–3,0; ngưỡng 12 m và 16 m của mục tiêu cổng; nhớ súng chính lần trước; đèn pin chỉ đổi ở Cài đặt, không có phím riêng vì 04 chưa gán; HUD không có màu riêng cho từng nhân vật.

**Không làm ở M1:** viền sáng quanh đồng đội (07 có nhắc, 04 không có); tên và mốc đã đủ để nhận ra.
