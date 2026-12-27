# Đặc tả giao diện M3 lát 1: thẻ và zombie đặc biệt

Ngày: 2026-12-26. Luật lấy từ `04-game-design.md` cùng thư mục (**GD**). Token, lớp chữ, khối HUD H1–H13 và cách co giãn lấy từ `docs/team/first-playable/04-ui-spec.md` (**UI-M1**); micro H14 và chơi mạng từ `docs/team/coop-network/04-ui-spec.md` (**UI-NET**). Tọa độ ở 1920×1080. Chữ trong ngoặc kép là câu cuối cùng, đưa vào `UiText*.cs`, mỗi câu hai thứ tiếng (UI-M1 mục 6.3). Phím trong tài liệu này (`E`, `4`, `F`, `R`, `T`, Tab, `1` `2` `3`) là phím mặc định: từ 5.3 người chơi đổi được, chữ thật nằm ở `UiText.Keys.cs` và theo phím đang gán hoặc nút tay cầm. Riêng `1` `2` `3` ở màn thẻ mở màn và màn kiểu đêm là cố định. † là giá trị khởi điểm.
## 1. Ngôn ngữ hình của thẻ
**Ý tưởng:** mỗi thẻ là một tờ rao vặt dán tường hẻm. Giấy thật, mực in lụa rẻ tiền, dán vội. Không khung vàng, không ngọc, không cuộn giấy, không hào quang. Người chơi phải nghĩ "bóc từ cột điện xuống". Không dùng số điện thoại, thương hiệu, câu quảng cáo thật.
### 1.1 Lớp và tệp giao
| Lớp, dưới lên | Do ai | Quy cách |
|---|---|---|
| Giấy | Họa sĩ, 3 tệp (mỗi độ hiếm một) | PNG 720×1080 có alpha, mép rách nằm trong tệp, không bóng đổ. Tên `T_Card_Paper_Common/Rare/Unique` |
| Hình minh họa | Họa sĩ, 10 tệp | PNG 1024×768, **một kênh**: trắng = có mực, đen = không; engine tô màu mực. Tên `T_Card_C01` … `T_Card_D5` (Đ viết là D) |
| Chữ, biểu tượng, phím, dấu độ hiếm | Engineer, UI Toolkit | Chữ sống, **không nướng vào ảnh**, để sửa câu và dịch được |
### 1.2 Hai khổ
| | Khổ đứng (menu, xem kỹ) | Khổ gọn (trong trận) |
|---|---|---|
| Cỡ | 360×540, lề trong 24 | 330×304, lề trong 16 |
| Đầu | Dải 40: biểu tượng nhóm 28 + tên nhóm; phải là dấu độ hiếm | Dải 72: hình thu 72×72 trái; phải là tên thẻ, dưới là nhóm + dấu độ hiếm |
| Hình | 312×234, y 72 | Cắt vuông giữa hình gốc |
| Tên | Barlow 44, y 316, một dòng | Barlow 32 |
| Tác dụng | Be Vietnam 22, y 368, tối đa 4 dòng (bản gọn 24 px: 5 dòng) | như trái, y 92 |
| Giá phải trả | Dải đáy cao 72, tràn hai mép | Dải đáy cao 66 |
| Nghiêng | Chỉ **tờ giấy** nghiêng −2°, +1°, −1°; chữ luôn thẳng | Không nghiêng |

- **Vùng an toàn của hình:** nội dung chính nằm trong ô vuông giữa 640×640 (x 192–832, y 64–704) để cắt khổ gọn không mất ý. Phải nhận ra ở 72×72.
- **Vùng an toàn của giấy:** rách, băng keo, vết ố chỉ ở 40 px ngoài cùng; phần trong đủ phẳng, chênh sáng tối đa 8% để chữ đọc được.
- **Giá phải trả** luôn là dải **đảo màu** (nền mực, chữ giấy), mở đầu bằng chữ "GIÁ" Barlow 28, rồi câu `.t-button`. Thẻ không có giá thì không có dải.
- **Thẻ đội:** thêm con dấu chữ nhật "CẢ ĐỘI" đè góc trên phải của hình và **viền kép**. Thẻ cá nhân không có viền.
### 1.3 Độ hiếm: khác chất liệu, mực, dấu chấm
| | Thường | Hiếm | Độc |
|---|---|---|---|
| Giấy | Giấy in rẻ ngả vàng, nhăn, mép dưới xé tay | Tờ rơi giấy màu hồng, đáy cắt **tua rua** kiểu mẩu xé mang về (tua để trống) | Đề-can nhựa **đen bóng**, bốn góc bo, một góc bong lên |
| Dán bằng | Một miếng băng keo trong ở góc | Bốn miếng băng keo giấy ở bốn góc | Tự dính, bọt khí nhỏ ở mép |
| In | Một mực, thiếu mực lấm tấm | Hai mực, bản thứ hai **lệch 4 px** sang phải | Một mực nhũ sáng trên nền tối (âm bản) |
| Dấu | "THƯỜNG" + 1 chấm | "HIẾM" + 2 chấm | "ĐỘC" + 3 chấm |
| Đổi sang xám | Nền sáng | Nền trung bình, có tua | Nền đen |

Lát 1 không có thẻ Độc, nhưng vẽ sẵn giấy Độc để khóa bộ ba. Bản lệch của Hiếm do engine vẽ lại cùng hình với màu mực 2.
### 1.4 Màu
| Token | Mã | Dùng | Tương phản |
|---|---|---|---|
| `--card-common` / `--card-common-ink` | `#D9CBA3` / `#1D2A3A` | Giấy / mực và chữ thẻ Thường | 9,0 |
| `--card-rare` / `--card-rare-ink` | `#E3A08F` / `#3A0F22` | Giấy / mực và chữ thẻ Hiếm | 7,6 |
| `--card-rare-ink2` | `#17405F` | Chỉ cho bản in lệch, không dùng cho chữ | – |
| `--card-unique` / `--card-unique-ink` | `#16181A` / `#F2E6B8` | Đề-can / mực thẻ Độc | 14,2 |

Không dùng `#7CFF9B` và `#FF3B30` trên thẻ: hai màu này dành cho tương tác và nguy hiểm. Màu không mang nghĩa nhóm; nhóm chỉ đọc bằng biểu tượng và chữ.
### 1.5 Biểu tượng nhóm (vẽ trong `GzIcon`, lưới 24, nét 2, một màu mực)
| Nhóm | Hình | Nhóm | Hình |
|---|---|---|---|
| "Ồn" | Loa tay chĩa phải, ba vạch ngắn tỏa ra | "Liều" | Que diêm đang cháy, ngọn lửa đặc |
| "Im" | Chiếc dép tổ ong nhìn từ trên, gạch chéo | "Khéo" | Cờ lê chéo, một răng cưa |
| "Kề" | Hai nửa người tựa lưng, vai chạm nhau | | |
### 1.6 Phong cách hình minh họa
In lụa một mực: mảng đặc và khoảng trống, **không xám**, không chuyển sắc. Tối cần thì dùng chấm tram thô 8–12 px. Nét dày nhất 24 px, mảnh nhất 8 px trên tệp 1024. Một chủ thể, tối đa hai vật phụ, chiếm 70–85% ô an toàn. Người là bóng dáng, không có mặt chi tiết. Đồ vật đời thường ở hẻm. Không chữ trong hình. Không vẽ máu.

| Mã | Tên | Chủ thể | Bố cục, điểm nhấn |
|---|---|---|---|
| C01 | Giọng Vàng | Bàn tay cầm còi nhựa kề miệng, chỉ thấy từ mũi tới cằm | Còi ở giữa, năm vệt âm tỏa phải; ba bóng đầu zombie nhỏ ở mép phải cùng quay về còi |
| C07 | Lưng Tựa Lưng | Hai người đứng tựa lưng, mỗi người một súng chĩa ra ngoài | Đối xứng; khe giữa hai lưng là vạch trắng; một bàn tay zombie bị chặn ở mép trái |
| C08 | Chuyền Băng | Hai bàn tay chuyền nhau một băng đạn | Chéo từ dưới trái lên trên phải; băng đạn trắng trên nền đặc, ba viên lộ rõ |
| C12 | Cứ Để Tôi | Một người nhìn từ sau, giang tay chặn trước đám đông | Người nhỏ ở giữa, bóng một zombie to đội mũ xe máy phủ kín phía trên |
| C13 | Thợ Khóa | Chùm chìa khóa và một chiếc cắm nghiêng vào ổ công tắc | Ổ công tắc tròn ở giữa; ba vạch tóe ngắn báo tiếng kêu |
| C14 | Năm Viên Cuối | Băng đạn cắt dọc, chỉ còn đúng năm viên | Năm viên đặc xếp dọc, phần băng trên rỗng chỉ có viền; đếm được ở 72 px |
| C15 | Đô-mi-nô | Bốn bóng zombie đổ dây chuyền từ trái sang | Con đầu nghiêng 60°, con cuối còn đứng; bàn tay đẩy ở mép trái |
| Đ1 | Chung Mâm | Mâm tròn nhìn từ trên, túi cứu thương ở giữa thay món ăn | Sáu cái chén quanh mâm, sáu đôi đũa hướng vào tâm |
| Đ2 | Góp Đạn | Hộp đạn mở nắp, ba bàn tay thò vào từ ba phía | Tay dưới to nhất (người nhặt), hai tay trên nhỏ hơn; đạn thành cụm chấm |
| Đ5 | Không Ai Ở Lại | Người khoác vai dìu một người đi về phía cửa sáng | Hai bóng đen trong khung cửa trắng chữ nhật, bóng đổ dài về người xem |

Bắt buộc phân biệt ở 72 px: C07 với Đ5 (hai người đứng yên, đối xứng / hai người bước đi trong khung cửa); C08 với C14 (hai bàn tay / không có tay).
### 1.7 Chữ trên thẻ
| Mã | Nhóm, độ | Tác dụng | Giá |
|---|---|---|---|
| C01 | Ồn, Thường | "Thổi còi (T): zombie thường trong 25 m đuổi theo bạn 4 giây. Hồi 20 giây." | "Bạn thành mục tiêu thật." |
| C07 | Kề, Thường | "Có đồng đội sau lưng trong 2 m: chặn 1 đòn từ sau, mỗi 6 giây." | "Đứng một mình thì vô dụng." |
| C08 | Kề, Thường | "Nạp đạn cách đồng đội dưới 3 m: chỉ mất 60% thời gian." | "Người đó mất 5 viên dự trữ." |
| C12 | Liều, Thường | "Bạn hạ được zombie đặc biệt thì nó rơi nửa hộp đạn." | "Zombie đặc biệt luôn nhắm bạn." |
| C13 | Khéo, Thường | "Công tắc cổng và bộ đàm chỉ cần giữ 0,5 giây." | "Lúc bấm kêu to, vang 20 m." |
| C14 | Khéo, Hiếm | "5 viên cuối băng súng chính: trúng thân như trúng đầu. Shotgun chỉ 2 viên." | "Súng chính chỉ nạp được khi hết băng." |
| C15 | Khéo, Thường | "Zombie bị đẩy sẽ xô khựng mọi con nó chạm phải." | "Đẩy hồi chậm hơn: 1,6 giây." |
| C09 (5.5) | Kề, Hiếm | "Người gần nhất trong 5 m trúng đòn: bạn chịu một nửa, và đẩy lại được ngay." | "Bạn mất máu thay." |
| C10 (5.5) | Liều, Hiếm | "Dưới 30 máu: súng chính bắn trúng đầu không tốn viên đó." | "Không hồi được quá 60 máu." |
| C11 (5.5) | Liều, Độc | "Gục vẫn dùng súng chính. Mỗi mạng thêm 1,5 giây chờ cứu, tối đa 40 giây." | "Cứu bạn mất 6 giây." |
| C16 (5.5) | Khéo, Hiếm | "Ngắm là bật đèn. Soi zombie đặc biệt 1,5 giây: nó chậm 40% trong 3 giây." | "Đèn sáng thì zombie cách 40 m cũng thấy bạn." |
| Đ1 | Kề, Thường | "Ai dùng túi cứu thương cũng hồi 25 máu cho mọi người trong 4 m." | "Người dùng hồi 40, không phải 60." |
| Đ2 | Kề, Thường | "Nhặt hộp đạn: người nhặt được 50%, hai người gần nhất mỗi người 35%." | "Đi lẻ chỉ được một nửa." |
| Đ5 | Liều, Hiếm | "Có người gục: cứu chỉ 2,5 giây, cả đội nạp nhanh gấp rưỡi." | "Chỉ còn 25 giây để cứu." |
| Đ3 (5.5) | Khéo, Thường | "Cổng mở nhanh gấp đôi." | "Bầy do cổng gọi tới đông thêm 30%." |
| Đ4 (5.5) | Im, Hiếm | "Báo bầy trước 8 giây, chỉ rõ hướng. Nghe zombie đặc biệt xuyên tường 40 m." | "Quãng nghỉ giữa hai bầy chỉ còn 12 giây." |
| Đ6 (5.5) | Ồn, Hiếm | "Mỗi điểm giữ có một loa: bật lên, zombie trong 35 m bỏ theo nó 12 giây." | "Đợt kế tiếp đông thêm 20%." |
| Đ7 (5.5) | Khéo, Thường | "Thêm 3 vật phẩm mỗi chặng, có dấu riêng." | "Nhặt một món là gọi 4 tới 6 zombie." |
| Đ8 (5.5) | Liều, Độc | "20 giây đầu mỗi điểm giữ, nạp đạn không tốn đạn dự trữ." | "Bớt 2 hộp đạn mỗi chặng." |

Số trong câu phải đọc từ cấu hình thẻ, không gõ cứng. Phím trong câu của C01 và C03 là phím đang gán (5.3); C01 bỏ phần trong ngoặc khi tên phím dài hơn 6 chữ hoặc đang dùng tay cầm. GD chưa gán nhóm cho thẻ đội; Đ1, Đ2 Kề và Đ5 Liều suy từ GD mục 3.4.
## 2. Chọn thẻ
### 2.1 Thẻ mở màn
**Từ 5.5, màn chọn nghề (mục 8.1) thay màn này.** Tắt nghề (`Roguelite.jobs = 0`) thì màn dưới đây trở lại.

Bấm "Chơi" hoặc "Chơi lại" thì qua màn này rồi mới tải. Biển số "CHỌN MỘT THẺ MỞ MÀN"; ba thẻ khổ đứng căn giữa, cách 48, y 220; dưới mỗi thẻ là phím `1` `2` `3`. Tiêu điểm ban đầu ở thẻ 1; Trái/Phải chuyển, Enter, 1/2/3 hoặc bấm chuột để lấy và vào trận. Thẻ có tiêu điểm: viền warn, nhích lên 8 px. Phím `R` ghi ngay trên nút "Đổi 3 lá" (đổi 27/12). Tab: ba thẻ → "Đổi 3 lá" → "Quay lại". Esc về menu. Tay cầm (5.3): chữ thập chuyển, A lấy, X đổi 3 lá, B như Esc; dưới thẻ không hiện số.
Dòng `.t-small` dưới cùng: "Tỉ lệ ra: Thường {a}% · Hiếm {b}%", đọc từ cấu hình; lát 1 không có Độc nên không ghi con số Độc. Chơi mạng: không mở màn này, mọi người nhận lượt chọn khi vào trận, theo 2.3.
### 2.2 Tủ đồ
Cạnh mỗi cổng, khóa tới khi cổng `Open`. Nhìn vào khi khóa: H8 "Tủ mở khi cổng mở xong" kiểu Khóa. Khi mở được: mốc H13 biểu tượng `cabinet` (tủ hai cánh, viền action), H8 `E` "Mở tủ đồ". Một người mở là **cả đội** nhận một lượt thẻ cá nhân và một lượt thẻ đội; H6 "Tủ đồ đã mở. Giữ Tab để chọn thẻ." Mở rồi: hết mốc, hết lời nhắc.
### 2.3 Bảng chọn trong trận (giữ Tab)
```
              vùng nhìn, tâm và zombie phía trước: để trống
          [Thẻ của bạn  ·  R: đổi 3 lá (còn 1)     lăn chuột: thẻ của đội]
          [ 1  thẻ      ][ 2  thẻ      ][ 3  thẻ      ]
[máu, túi]                                              [đạn, súng]
```
| Mục | Đặc tả |
|---|---|
| Bố cục | Ba thẻ khổ gọn tại x 453, 795, 1137; y 728; dải tiêu đề 1014×40 ở y 684 nền scrim. Không phủ tối, không che vòng 140 px quanh tâm (mép trên dải tiêu đề cách tâm 144 px). H8, H10 ẩn; máu, đạn, cung bị đánh, H6 vẫn hiện |
| Phím | Đang giữ Tab: `1` `2` `3` lấy thẻ, `R` đổi lá, lăn chuột đổi trang; các phím này **không** đổi súng hay nạp đạn. Đi, nhìn, bắn, đẩy, `E`, `4` vẫn chạy. Bảng tự mở ở phòng an toàn thì bỏ qua `1` `2` `3` `R` trong 0,4 s đầu (đổi 27/12) |
| Giữ hay chạm | Chạm Tab dưới 0,2 s: bảng ở lại, chạm lần nữa hoặc Esc thì đóng. Mất tiêu điểm cửa sổ: đóng |
| Tay cầm (5.3) | View mở và đóng, không phải giữ. Chữ thập trái, phải chọn lá (viền như tiêu điểm, dưới lá đó ghi `A`), lên, xuống đổi trang; A lấy, X đổi 3 lá, B đóng. Cần, RT, LT, RB, LB vẫn là của trận nên tay không rời cần |
| Vừa lấy | Thẻ được lấy nháy viền 150 ms ("Giảm chớp sáng": viền tĩnh), hai thẻ kia ẩn; 0,5 s sau tới lượt kế. Phải nhả phím số rồi mới nhận lần bấm mới |
| Thứ tự | Lượt cá nhân cũ nhất trước, rồi thẻ đội. Tiêu đề: "Thẻ của bạn", "Thẻ của cả đội", thêm "(còn {n} lượt)" khi trên 1 |
| Đổi lá | "Đổi 3 lá (còn 1)"; dùng rồi: "Đã đổi", kiểu Khóa. Chỉ áp dụng thẻ cá nhân |
| Gục hoặc chết | Không mở lượt chọn, chỉ xem được trang "Thẻ của đội" khi đã chết; lượt được giữ lại |
| Chờ chủ phòng | Thẻ đã bấm hiện "Đang lấy…"; bị từ chối thì trở lại như cũ |

**Thẻ đội, bỏ phiếu.** Một người thật: bấm là lấy ngay. Từ hai người thật: 1/2/3 là bỏ phiếu, đổi được tới khi đóng; tên người đã bỏ hiện dưới dải giá, thẻ mình chọn có dấu tích. Lá phiếu đầu tiên bắt đầu đếm "Còn {s} giây" từ 20; đủ phiếu thì đóng sớm. Hòa: lấy lá chủ phòng chọn, chủ phòng không bỏ phiếu thì theo seed. Xong: H7 "Cả đội lấy {thẻ}". Chưa ai bỏ phiếu thì giữ lại, không đếm. BOT không bỏ phiếu: "BOT theo ý các bạn."

**BOT chọn** 2 s sau khi mọi người thật chọn xong, hoặc sau 30 s†. Gộp một dòng H7: "BOT đã chọn thẻ. Giữ Tab để xem." Không hiện năm dòng.

**Quên chọn.** Bảng không bao giờ tự bật. Còn lượt: ô nhắc ở đầu hàng thẻ (mục 3) có phím `Tab`, "Chọn thẻ" và số lượt. Sau 30 s ô thu lại chỉ còn phím và số. Mỗi khi vào pha nghỉ, H10 nhắc "Bạn còn thẻ chưa chọn. Giữ Tab." 6 s, tối đa 3 lần mỗi trận, cách nhau ít nhất 60 s. Hết trận mà chưa chọn thì bỏ.
## 3. Thẻ đang có
**H15, một hàng** ngay trên H2 và chỉ báo mạng: mép phải 1872, y 780, xếp từ phải sang, ô 56×56 cách 6. Thẻ cá nhân bên phải, khe 14, thẻ đội bên trái. Trên 5 ô thì ô còn 44. Mỗi ô: nền giấy theo độ hiếm, hình cắt vuông, chấm độ hiếm ở góc; ô thẻ đội viền kép. Mờ 70% khi không có gì xảy ra. Ẩn khi gục, chết, mở menu.
| Trạng thái | Hiển thị |
|---|---|
| C01 sẵn sàng | Rõ 100%, phím `T` nhỏ trên đầu ô |
| C01 đang kéo zombie, 4 s | Viền warn, thanh 4 px ở đáy cạn dần |
| C01 đang hồi, 20 s | Phủ mực 60% quét theo kim đồng hồ, số giây Barlow 28 ở giữa. Xong: viền text 0,5 s |
| Bấm `T` khi đang hồi | Còi vẫn thổi như thường (GD mục 4.1) nhưng không kéo zombie; ô giữ số giây |
| Thẻ có điều kiện đang có tác dụng (C07 có người sau lưng, C08 đủ gần, C14 đang cầm súng chính và còn ≤ 5 viên, Đ1 có người trong 4 m, Đ5 có người gục) | Rõ 100%, vạch text 4 px trên đầu ô |
| C07 vừa chặn đòn | Như đang hồi, 6 s; H7 lần đầu mỗi trận: "Lưng Tựa Lưng đã chặn một đòn" |
| C09 vừa đỡ hộ (5.5) | H7 lần đầu mỗi trận. Người được đỡ: "{tên} chịu hộ bạn một phần đòn". Người đỡ: "Bạn vừa chịu hộ {tên}. Đẩy được ngay!" |
| C11 khi đang gục (5.5) | Ô súng chính vẫn hiện, câu nhắc là "Cứ bắn: mỗi mạng thêm giờ chờ cứu" |
| C16 đang làm chậm, Đ6 đang hút, Đ8 đang xả (5.5) | Thanh 4 px ở đáy ô cạn dần |
| Đ4 báo bầy (5.5) | H6 "Kẻng báo! Bầy tới sau {8} giây"; nhiều hướng thì "Kẻng báo! Bầy tới từ {n} hướng sau {8} giây". Mỗi hướng một dấu `horde` 44 px đếm giây |
| Đ6 ở điểm giữ (5.5) | Dấu chỉ chỗ loa, H8 `E` "Bật loa mồi". Bật rồi, H7: "{tên} đã bật loa. Đợt sau đông hơn!" |
| Đ7, món có dấu (5.5) | Biểu tượng `horde` trên món đồ trong 15 m, H8 thêm " (gọi zombie tới)". Nhặt rồi, H7: "{tên} lấy đồ mối quen: {n} zombie tới!" |

**Trang "Thẻ của đội"** (Tab khi không còn lượt, hoặc lăn chuột): cùng vùng với ba thẻ, dải tiêu đề ghi thẻ đội: "Cả đội: {thẻ} · {thẻ}". Dưới là lưới 3×2 ô 330×148: tên + nhãn "BOT", rồi tối đa 8 tên thẻ `.t-label` hai cột, hàng cao 26, kèm biểu tượng nhóm (đổi 27/12: trọn chuyến mỗi người được 7 lá). Chưa có: "Chưa có thẻ". Còn lượt: "Đang chọn…" ở mép phải hàng tên (đổi 27/12). Lát 1 không có nút đổi thẻ của BOT.
## 4. Zombie đặc biệt
**Gợi ý gặp lần đầu:** khi con đó cách dưới 25 m, trong khung nhìn, không bị che 0,5 s. Dùng H10, 6 s, chen lên trước gợi ý khác, không dừng trận. Mỗi loại một lần mỗi trận; đội khắc chế đúng cách một lần thì loại đó không nhắc nữa ở các trận sau (`specialsLearned`).
| Con | Gợi ý | Phản hồi |
|---|---|---|
| Nón Bảo Hiểm | "Nón Bảo Hiểm: bấm F đẩy cho rơi mũ, rồi bắn đầu." | Bắn trúng mũ: dấu trúng thành **vòng cung rỗng** màu text-2, không phải X; lần đầu có chữ "Mũ chặn đạn" dưới tâm 1 s. Đẩy rơi: "Rơi mũ!" tại đầu nó 0,8 s |
| Kẹo Kéo | "Kẹo Kéo: bắn vỡ loa để choáng cả bầy." | Trúng loa: X có thêm khung vuông. Loa vỡ: H6 "Loa vỡ! Bầy đang choáng." với `horde` gạch chéo, thanh cạn trong 3 s. Hạ khi loa còn: không có câu nào |
| Ma-nơ-canh | "Ma-nơ-canh: phải có người nhìn thì nó mới đứng im. Đẩy cho nứt vỏ rồi bắn." | Bảng dưới |
| Câu Điện (5.5) | "Câu Điện: hắn nạp điện thì tản ra hoặc bấm F đẩy. Hạ xong đừng lại gần." | Bị giật: viền điện xanh ở mép màn hình, đèn pin chớp ba lần trong 0,32 s; không hiện viền đỏ. "Giảm chớp sáng": đèn dịu một lần, tia đứng yên |
| Gánh (5.5) | "Gánh: bắn vỡ cả hai thúng trước rồi mới bắn thân. Thấy gồng lên thì lùi lại." | Trúng thúng: như trúng loa. Bị hất: khung hình nghiêng theo hướng bay tối đa 8°, "Giảm rung màn hình" còn 25% |

**Dấu canh mắt:** đĩa scrim 44 px trên đầu Ma-nơ-canh, trong 30 m, **chỉ sau khi nó đã đi hoặc tấn công lần đầu**, để không lộ con đang giả tượng.
| Trạng thái | Hình | Chữ |
|---|---|---|
| Mình đang canh | Mắt mở, viền text dày 4 px | "Bạn đang canh"; nếu chỉ có mình: "Chỉ có bạn canh. Đừng rời mắt!" |
| Người khác canh | Mắt mở, viền 2 px | "{tên} đang canh"; nhiều người: "{n} người canh" |
| Không ai canh | Mắt nhắm gạch chéo, viền danger; khuất thì ghim mép kèm mũi tên | "Không ai canh!" |
| Nứt vỏ, 3 s | Mắt đổi thành vết nứt hình chớp, vòng cạn dần | "Nứt vỏ! Bắn!" |

Trạng thái canh lấy từ chủ phòng, không tính ở máy khách. Đổi trạng thái phải giữ 0,2 s để không nhấp nháy, riêng "Không ai canh!" hiện ngay. H7: "{tên} đã hạ {con}" cho cả ba loại.
## 5. Màn kết quả
Sửa bảng ở UI-M1 mục 4.4: hàng cao 72, bảng y 280–760, sáu cột: Tên 380 · Thẻ 260 · Zombie hạ 130 · Lần gục 110 · Lần cứu 110 · Kết cục 210. Danh hiệu `.t-small` màu warn nằm **dưới tên**, có biểu tượng ngôi sao giấy. Cột Thẻ là các ô 44 cách 4; tay nhiều hơn 6 lá thì cả bảng dùng ô nhỏ hơn cho vừa 304 px, 7 lá là ô 40 (đổi 27/12). Dưới bảng, y 780: "Thẻ của cả đội: {…}"; y 820: thời gian và mã trận; nút ở y 896. Lên/Xuống hoặc rê chuột vào một hàng thì dòng y 780 đổi thành "{tên}: {tên các thẻ}". Không có thẻ: "–".

Danh hiệu: mỗi người một, không trùng, chọn chỉ số lệch nhất so với trung bình đội; chỉ số bằng 0 thì không xét; hết cái hợp lệ thì "Đi Tới Cùng".
| Danh hiệu | Chỉ số | Danh hiệu | Chỉ số |
|---|---|---|---|
| "Giọng Vàng" | Kéo nhiều zombie nhất bằng tiếng | "Nói Nhỏ Thôi" | Ít gây ồn nhất |
| "Người Gác Cửa" | Vào vùng cứu hộ sau cùng, đã thoát | "Chưa Xong Đâu" | Hạ nhiều nhất khi đang gục |
| "Bác Sĩ Hẻm" | Cứu nhiều nhất | "Bách Phát Bách Trúng" | Tỉ lệ trúng đầu cao nhất, từ 30 phát |
| "Quét Sạch Hẻm" | Hạ nhiều nhất | "Tháo Mũ Ra Nào" | Đẩy rơi nhiều mũ nhất |
| "Không Chớp Mắt" | Canh Ma-nơ-canh lâu nhất | "Tắt Nhạc Đi" | Bắn vỡ loa |
## 6. Dữ liệu cần có và kiểm
- **Cần từ Sim và gói mạng:** ba lá đang mời, số lượt còn, lượt đổi, phiếu và giờ đóng phiếu; thẻ từng người và thẻ đội; thời gian hồi C01, C07; loại zombie đặc biệt, còn mũ, còn loa, nứt vỏ; danh sách người đang canh; sự kiện rơi mũ, vỡ loa, chặn đòn, mở tủ; số liệu cho 10 danh hiệu.
- **Lệch với GD:** sảnh ghi "1 trong 2 thẻ nghề", lát 1 chưa có nghề nên cho 1 trong 3 lá cá nhân. Danh hiệu GD xếp lát 7, đưa lên lát 1 theo yêu cầu. Một người mở tủ thì cả đội nhận lượt: GD không ghi rõ, designer xác nhận.
- **QA, cả 1920×1080 và 1280×720:** 10 thẻ ở hai khổ, ảnh xám vẫn phân biệt ba độ hiếm; bảng chọn giữa bầy zombie, tâm không bị che; bấm 1/2/3 khi giữ Tab không đổi súng; phiếu hòa; quên chọn 30 s; gục khi đang mở bảng; C01 sẵn sàng, đang kéo, đang hồi; 5 và 7 ô thẻ cùng chỉ báo mạng; mắt đủ bốn trạng thái; kết quả với tên 16 ký tự.
## 7. Lý do quay lại (bản 5.1)
Luật và số theo `07-ly-do-quay-lai.md` (**07**), 07 thắng khi lệch. Mọi số trong câu đọc từ cấu hình.
**Co màn:** 720p dùng `gz-compact`. Bề ngang quy đổi dưới 1700 (4:3 là 1440) gắn thêm lớp `gz-narrow`: lề 120 thành 48, và cột "Hẹp" dưới đây. **Hình:** tiêu đề màn là biển men xanh; vật chọn được là bìa cứng `T_Route_Board`, chữ mực `#2A211B`; hành trình là `T_Run_Map`. Tiêu điểm vẫn là viền warn. Esc luôn lùi một tầng.
### 7.1 Menu: hai tầng rõ ràng
Cột trái chỉ để **vào chơi**, một nút chính duy nhất. Chuyến Hôm Nay là tờ bìa dán bên phải, không phải một nút nữa trong cột.
| Hàng | Trái, x 120 | Ghi chú |
|---|---|---|
| Chính, cao 72 | "Chơi tiếp · {mức} · Chặng {n}/{m}" nếu có chuyến dở (đổi 27/12), không thì "Chuyến đi · {m} chặng, 20–30 phút" | Giữ như hiện có, y 496 |
| Phụ, cao 60 | "Chuyến đi…" (khi có chuyến dở), "Trận nhanh · Bến xe, 8 phút", "Chơi cùng bạn" | Giữ như hiện có |
| Nửa hàng, 312 + 312 | "Bộ thẻ" và "Cài đặt" | "Bộ thẻ" có chấm warn và số khi có lá mới chưa xem |
| Nửa hàng cuối | "Ghi công" và "Thoát" | Không thêm hàng nào so với hiện nay; hàng cuối thấp nhất ở y 896 |

**Tờ bìa** neo phải 120, y 296, 510×383, cả tờ là một nút. Chữ: "Chuyến Hôm Nay" Barlow 44, "{Thứ}, {ngày}/{tháng}", rồi một dòng trạng thái: "Chưa đi · còn {h} giờ {p} phút", "Đang đi dở", hoặc "Đã đi · {điểm} điểm"; sát đáy: "Mỗi ngày một chuyến, ai cũng như nhau." (đổi 27/12). Chuyến Hôm Nay dở dang nằm ở tờ bìa, không hiện thành "Chơi tiếp" ở cột trái (hai bản lưu riêng). Tab: súng → cột trái từ trên xuống → tờ bìa. Từ cột trái bấm Phải là sang tờ bìa, Trái là về.
### 7.2 Chọn mức khó
Hiện sau khi bấm "Chuyến đi", trước màn chọn nghề (5.5). Biển "ĐÊM NAY ĐI KIỂU NÀO?" tại 120, 72. Ba bìa 440×330 cách 20, căn giữa, y 300; bìa giữa lật ngang. "Quay lại" tại 120, 920. Tiêu điểm ban đầu ở Dạo Đêm tới khi thắng chuyến đầu, mức nào cũng tính; sau đó ở `lastDifficulty`, nên người quen chỉ cần Enter (đổi 27/12). Trái/Phải chọn, `1` `2` `3` hoặc bấm chuột để đi luôn. "Chơi lại" giữ mức cũ, bỏ qua màn này.
| Mức | Một dòng trên bìa |
|---|---|
| "Dạo Đêm" | "Bầy thưa hơn 20%, đòn lớn báo trước lâu hơn, phòng an toàn cho đầy đạn." Dòng dưới, đậm: "Hợp cho lần đầu." (đổi 27/12) |
| "Đêm Thường" | "Đúng nhịp của trò chơi. Phòng an toàn cho đạn tới 85%." (đổi 27/12) |
| "Thức Trắng" | "Bầy đông hơn 10%, nhiều zombie đặc biệt hơn, phòng an toàn chỉ cho đạn tới 50%." (đổi 27/12) |
| "Thức Trắng", đang khóa | Bìa mờ 55%, ổ khóa 40 px, thay dòng trên bằng "Thắng một chuyến Đêm Thường để mở." Vẫn nhận tiêu điểm để đọc; Enter không vào, dòng này đổi sang đậm |

Trận nhanh và Chuyến Hôm Nay không qua màn này.
**Phòng chờ:** khi "Chơi gì" là "Chuyến đi": nhãn "Mức khó" tại 1290, 672; `.gz-segment` ba ô 510×56, y 716; dòng giải thích `.t-small` y 780, tối đa hai dòng. Chỉ chủ phòng đổi được, theo tiến độ của chủ phòng. Khách thấy "Mức khó: {mức}" và dòng giải thích, không nhận tiêu điểm. Đổi mức thì báo "Chủ phòng chọn {mức}"; người đã sẵn sàng vẫn giữ sẵn sàng. Dưới sáu hàng, tại 120, 816: "Dùng bộ thẻ của chủ phòng" `.t-small`, mọi máy đều thấy. Vào giữa lượt: màn tải thêm dòng "Mức khó: {mức} · Dùng bộ thẻ của chủ phòng" (đổi 27/12).
### 7.3 Chuyến Hôm Nay
| Khối | Rộng | Hẹp | Nội dung |
|---|---|---|---|
| Biển | 120, 72 | 48, 72 | "CHUYẾN HÔM NAY" |
| Bìa | 120, 176, 640×480 | 48, 176, 560×420 | Thứ và ngày Barlow 48; "Một mình cùng 5 BOT · Đêm Thường · đủ {15} thẻ" (số đếm từ cấu hình, bản 5.5 là 24); khi chưa đi, thêm "Mỗi ngày một chuyến, ai cũng như nhau." (đổi 27/12); dòng trạng thái; "Chuyến mới sau {h} giờ {p} phút" |
| Nút chính | 120, 680, 640×72 | 48, 620, 560×72 | Theo bảng trạng thái. Tiêu điểm ban đầu |
| Nút phụ | 120, 784, 640×60 | 48, 724, 560×60 | Chỉ hiện khi chuyến dở là của hôm trước: "Bỏ, sang hôm nay" |
| Bảng điểm | 840, 176, 960×640 | 640, 176, 752×640 | "Bảng điểm trên máy này": xếp theo ngày, mới nhất trên cùng; thấy 10 hàng cao 56, cuộn tới 30. Cột "Ngày", "Điểm", "Đã qua", "Kết quả" ("Tới bến" / "Thua" / "Bỏ dở"), "Thời gian", "Gục". Hẹp: bỏ cột Thời gian. Dưới bảng, y 832, `.t-small`: "Qua một chặng +1.000 · mỗi người lên xe +200 · mỗi zombie đặc biệt hạ đúng cách +50 · mỗi giây sớm hơn 30 phút +2 · mỗi lần gục −50"; không ghi được điểm thì dòng lỗi thay chỗ nó (đổi 27/12) |
| "Quay lại" | 120, 920 | 48, 920 | |

| Trạng thái | Dòng trên bìa | Nút chính |
|---|---|---|
| Chưa đi | "Bạn có một lượt tính điểm. Bấm đi là dùng lượt này, kể cả khi thoát giữa chừng." | "Đi chuyến hôm nay" |
| Đang dở | "Bạn đang ở chặng {n}/4." Dở từ hôm trước: "Chuyến ngày {ngày} đang dở, chặng {n}/4." | "Chơi tiếp". Dở từ hôm trước thì hiện nút phụ "Bỏ, sang hôm nay"; bấm thì hỏi lại: "Bỏ chuyến ngày {ngày}?" / "Điểm chốt ở {điểm} điểm, không đi tiếp được nữa. Lượt của hôm nay vẫn còn.", nút "Ở lại" (tiêu điểm) và "Bỏ, sang hôm nay" (đổi 27/12). Đồng ý thì chốt chuyến cũ ở điểm hiện có, chưa dùng lượt hôm nay |
| Đã đi | "Điểm của bạn: {điểm} · Qua {n}/4 chặng" (đổi 27/12). Dưới: "Tập bao nhiêu lần cũng được, không vào bảng." | "Tập lại chuyến này" |
| Bản lưu chuyến dở bị hỏng | "Không mở lại được chuyến dở. Đã chốt ở {điểm} điểm." | "Tập lại chuyến này" |
| Bảng trống | Giữa bảng: "Chưa có điểm nào. Chuyến đầu tiên sẽ nằm ở đây." | – |
| Không ghi được điểm | Dòng danger-text dưới bảng: "Không lưu được điểm vào máy. Điểm chỉ còn tới khi tắt trò chơi." | – |

Hàng hôm nay viền trái 4 px text và "(hôm nay)". Điểm cao nhất có ngôi sao giấy và "Cao nhất"; bằng nhau thì lấy ngày sớm hơn. Hàng đang dở ghi "Đang đi" ở cột Kết quả. Qua 0 giờ (giờ Việt Nam) khi đang ở màn này: bìa đổi ngày tại chỗ; chuyến đã bắt đầu vẫn tính cho ngày cũ. Màn kết quả của chuyến này có dòng năm thành phần tại chỗ `_cardNames`: "Chặng +{a} · Lên xe +{b} · Hạ đúng cách +{c} · Giây dư +{d} · Gục −{e} = {điểm} điểm", thành phần bằng 0 vẫn hiện. Lượt tập thêm "(Tập)" ở cuối và chữ "TẬP" trên biển. Không có chuỗi ngày, không câu nào trách người chơi vì nghỉ.
### 7.4 Bộ thẻ
Biển "BỘ THẺ" tại 120, 72, bên phải là "Đã mở {n}/15" (bản 5.5: /24). Lưới 6 cột: "Thẻ cá nhân" 12 lá, hai hàng y 216 và 408; "Thẻ đội" 3 lá, một hàng y 644. Ô 168×180 cách 14 (hẹp: 140×180 cách 10): hình 4:3 rộng bằng ô trên nền giấy theo độ hiếm, tên hai dòng `.t-small`. **Từ 5.5** lưới 8 cột: 16 lá cá nhân hai hàng, 8 lá đội một hàng, cùng các mốc y; ô 124×180 cách 12 (hẹp: 102×180 cách 10). Bên phải x 1290 (hẹp: 968): lá đang chọn khổ đứng 360×540, y 176; dưới nó là khối thử thách. Mũi tên đi trong lưới, chuột rê chỉ tô sáng, bấm thì chọn. Tab: lưới → "Quay lại".
| Ô | Lưới | Khối dưới lá lớn |
|---|---|---|
| Đã mở | Đủ mực | "Đã mở." |
| Mới mở, chưa xem | Tem "MỚI" ở góc, mất khi được chọn | "Vừa mở. Có từ chuyến sau." |
| Khóa | Giấy mặt sau xám `#8C8578`, hình mờ 25%, ổ khóa 32 px, thanh tiến độ 6 px ở đáy hình | "{câu thử thách}", thanh 360×12, "{x}/{y}". Lá lớn vẫn đọc được tác dụng và giá, để biết mình đang theo đuổi gì |

| Lá khóa | Câu thử thách | Tiến độ |
|---|---|---|
| C03 Ném Vung | "Bấm F đẩy rơi {5} cái mũ của zombie Nón Bảo Hiểm." (đổi 27/12) | `helmetsKnocked` |
| C02 Bắt Nhịp | "Bắn vỡ {3} cục loa của zombie Kẹo Kéo." (đổi 27/12) | `speakersBroken` |
| C14 Năm Viên Cuối | "Hạ {120} zombie bằng phát trúng đầu." | `headshots` |
| C05 Bịt Nòng | "Hạ {150} zombie ở gần hơn 8 m." | `closeKills` |
| C09 Đỡ Hộ (5.5) | "Cứu đồng đội gục dậy {10} lần." | `revives` |
| C10 Máu Nóng (5.5) | "Hạ {40} zombie khi bạn còn dưới {30} máu." | `hurtKills` |
| C11 Chưa Xong Đâu (5.5) | "Hạ {10} zombie trong lúc bạn đang gục." | `downedKills` |
| C16 Đèn Soi (5.5) | "Canh zombie Ma-nơ-canh tổng cộng {60} giây." | `watchSeconds` |
| Đ3 Mở Vội (5.5) | "Cùng đội mở {8} cánh cổng hoặc cầu dao gọi bầy." | `gatesOpened` |
| Đ4 Kẻng Báo (5.5) | "Hạ {12} zombie đặc biệt." | `specialsKilled` |
| Đ6 Loa Mồi (5.5) | "Bắn vỡ {5} cục loa của zombie Kẹo Kéo." | `speakersBroken` |
| Đ7 Mối Quen (5.5) | "Nhặt {30} túi cứu thương, hộp đạn hoặc súng." | `itemsFound` |
| Đ8 Xả Kho (5.5) | "Còn đứng vững khi đội giữ xong {6} điểm giữ." | `standsHeld` |

Dưới thanh: "Cộng dồn qua mọi lượt, kể cả trận nhanh và chơi cùng bạn. BOT không tính." Số vượt mốc thì hiện đúng mốc. `profile.json` hỏng: "Không đọc được hồ sơ cũ. Đã giữ lại bản hỏng và tạo hồ sơ mới." hiện một lần ở menu, chỗ dòng lỗi tải.

**Báo mở khóa** chỉ ở màn kết quả, không có gì hiện giữa trận. Dải 1200×64 tại y 984 dưới hàng nút, hiện sau bảng 0,6 s: hình thu các lá, "Mở khóa: {tên} · {tên}", bên phải "Dùng được từ chuyến sau" và "Xem". Trên ba món: "và {n} món nữa". Mức Thức Trắng mở khóa dùng chung dải. Là điểm dừng Tab cuối; Enter mở Bộ thẻ đúng lá đó, Esc quay lại kết quả. Đang có phụ đề ở đáy thì chờ phụ đề hết. Không ghi được: "Mở khóa rồi nhưng không lưu được vào máy."
### 7.5 Ảnh chuyến đi
Nút "Ảnh chuyến đi" thêm vào hàng nút màn kết quả, trước "Về menu" (bốn nút 280, cách 24). Màn: ảnh xem trước 1440×810 căn giữa, y 72 (hẹp: 1344×756); hàng nút y 920: "Lưu ảnh" (chính, tiêu điểm ban đầu), "Mở thư mục", "Quay lại". Bản 5.1 bỏ nút "Chép mã chuyến" vì chưa có chỗ nhập mã; mã vẫn in trên ảnh và ở màn kết quả (đổi 27/12).
**Ảnh luôn 1920×1080 PNG**, vẽ bằng panel riêng ra texture, không chụp màn hình, nên cửa sổ nhỏ hay 4:3 vẫn ra cùng một ảnh. Tọa độ trong ảnh:
| Khối | x, y, cỡ | Nội dung |
|---|---|---|
| Biển | 64, 40 | "ĐÃ THOÁT!" hoặc "NGÃ Ở {NƠI}"; góc phải: `productName`, ngày |
| Bản đồ | 64, 150, 1140×570 | `T_Run_Map`, nét đường đã đi, gạch chéo chỗ đã qua; thua thì dấu "đang ở đây" tại chặng cuối. Chuyến không khớp bản đồ: danh sách "{Chặng}: {nơi}" trên bìa |
| Bìa | 1240, 150, 616×570 | "Tới bến lúc" + giờ trong game Barlow 88 (thua: "Dừng lúc"); mức khó; thời gian thật; điểm nếu là Chuyến Hôm Nay (lượt tập: "Tập"); thẻ đội; "Mã chuyến {mã}" |
| Sáu người | y 752, ô 288×264 cách 12, từ x 64 | Chân dung 120, tên hoặc tên + "BOT", danh hiệu, mọi lá thẻ: ô 44, nhiều hơn 5 lá thì nhỏ lại cho vừa 264 px, 7 lá là ô 34 (đổi 27/12); người chết hoặc bị bỏ lại: chân dung xám và chữ kết cục |

| Trạng thái | Câu |
|---|---|
| Đang lưu | Nút khóa, "Đang lưu…" |
| Đã lưu | Nút thành "Đã lưu", dưới là "Đã lưu vào {đường dẫn}". Bấm lại không tạo bản thứ hai |
| Lỗi quyền hoặc đầy đĩa | "Không lưu được ảnh. Kiểm tra dung lượng và quyền ghi của thư mục trò chơi." Nút trở lại "Lưu ảnh" |
| Đã chép mã | Không còn, bỏ cùng nút "Chép mã chuyến" (đổi 27/12) |

Lưu ở thư mục `Anh` cạnh exe (Editor: `.tmp/pictures`), tên `Chuyen-{năm-tháng-ngày}-{mã}.png`. "Mở thư mục" chỉ bật khi thư mục đã có. Dưới ảnh xem trước: "Ảnh chỉ lưu trên máy này, không gửi đi đâu." Tên bạn chơi có trong ảnh.
**Dữ liệu:** tem "MỚI" đọc `cardsSeen` (07 mục 4); giờ trong game lúc kết thúc theo công thức cuối 07 mục 2. Chỉ tập được chuyến của ngày hôm nay.
**QA:** cả bốn màn ở 1080p, 720p, 1440×1080; Thức Trắng khóa và mở; chủ phòng 11 lá, khách đủ mọi lá; đổi ngày lúc 0 giờ; dở từ hôm trước; bảng 0, 1, 30 dòng; Bộ thẻ 11/15 và 15/15 (bản 5.5: 11/24 và 24/24); mở 1 và 5 món cùng lúc; ảnh khi thắng, thua ở chặng 1, lượt tập, tên 16 ký tự; thư mục chỉ đọc.

### 7.6 Súng và mã tấu nằm dưới đất

Khẩu súng mảnh trên nền tối rất dễ bị đi lướt qua, nên có dấu báo riêng: hình khẩu súng (hoặc lưỡi mã tấu) 30 px, màu chữ chính, viền mực, đứng cao hơn khẩu súng một chút. Hiện khi người chơi ở trong 10 m và nhìn thấy được nó (tường che thì không), mờ dần trong 2 m cuối. Mất khi đang ngắm, khi có đồng đội chỉ vào nó (dấu chỉ thay chỗ), và khi đứng cách từ 2 m trở vào vì lời nhắc `[E]` nói thay.

## 8. Bản 5.5: nghề, câu nhanh, chú thích, khoảnh khắc
Phím viết ở đây là phím mặc định. Mã: `Client/UI/Cards/JobScreen.cs`, `Client/UI/Hud/{QuickWheel,SoundCaptions,SoundCaptionPanel}.cs`; chữ: `UiText.Jobs.cs`, `UiText.Social.cs`, `UiText.Parking.cs`.
### 8.1 Màn chọn nghề
Hiện sau màn kiểu đêm và khi bấm "Đổi nghề hoặc thẻ" ở phòng chờ. Ba cột: ai có mặt, mình sẽ là ai, mang theo lá nào. Nền là ảnh menu phủ tối 90 %.
| Khối | Chỗ (1920×1080) | Nội dung |
|---|---|---|
| Biển số | 120, 72 | "CHỌN NGHỀ" |
| Sáu nghề | 120, 208, mỗi hàng 400×84, hàng sau cách 92 | Chân dung, tên nghề, tên nhân vật. Hàng đang chọn nền sáng, có dấu tích. Có người giữ rồi: chân dung tối đi, "{tên} đã chọn" |
| Nhân vật | 544, 208, 452×546 | Ảnh nửa người cao 540, đổi người thì bước vào trong 140 ms. Bảng dưới chân: "Bạn sẽ là" / "LINH Tiểu thương". Có người giữ rồi: ảnh tối đi, "{tên} đã chọn" |
| Hai lá của nghề | 1020, 208, lá sau cách 414 | Trên hai lá, y 152: "Chọn thẻ đầu tiên để lên đường"; trong phòng "Chọn thẻ đầu tiên của bạn". Lá thứ hai còn khóa: ổ khóa và "Thắng một chuyến làm {nghề} để mở" che phần hình, tác dụng của lá vẫn đọc được. Vừa mở: tem "MỚI MỞ" |
| Phím | y 768, giữa từng lá | `1`, `2`; tay cầm: `A` dưới lá đang chọn. Chỉ hiện dưới lá lấy được |
| Ghi chú | 1020, 820 | "Thẻ nghề theo bạn cả chuyến. Chết cũng không mất." Nghề có người giữ: "Nghề này có người rồi. Chọn nghề khác nhé." |
| "Quay lại" | 120, 920 | Esc hoặc B |

- Chuyến Hôm Nay cũng qua đây, nhưng nghề đã định sẵn nên không có danh sách: biển số ghi "CHUYẾN HÔM NAY", nhân vật dời về x 120 với chữ "Hôm nay ai cũng là", hai lá dời về x 596 và đều mở.
- Lên/Xuống chuyển nghề, Trái/Phải sang lá, `1` `2` hoặc bấm chuột vào lá là đi luôn. Enter ở hàng nghề thì sang lá, Enter ở lá thì lấy lá đó. Để sẵn nghề và lá của lần trước.
- Bấm lá còn khóa hoặc nghề có người giữ: không đi đâu, câu giải thích nổi lên kèm tiếng từ chối.
- Trong phòng, lấy lá xong thì về phòng chờ; hàng của người đó ghi "{nghề} · {lá}".
### 8.2 Vòng câu nhanh
- Giữ `Q` (tay cầm: giữ chữ thập xuống). Tám biển tráng men quanh tâm ngắm: Đi thôi, Đợi đã, Theo tôi, Cẩn thận, Cần băng gạc, Cảm ơn, Xin lỗi, Im nào.
- Giữa vòng: "Đưa chuột để chọn" (tay cầm: "Đẩy cần phải để chọn"); đã chọn thì "Thả Q để nói"; đang nghỉ 2 giây thì "Chờ một chút".
- Mở vòng vẫn đi, chạy, bắn, nạp đạn được; chỉ góc nhìn đứng yên. Thả ở giữa thì không nói gì.
- Tự đóng khi bấm Esc, gục, chết, mở bảng thẻ hoặc tạm dừng. Phải nhấn lại từ đầu mới mở nữa.
### 8.3 Chú thích tiếng động
Bật ở Cài đặt, mặc định tắt. Nhiều nhất ba dòng ở mép phải, mỗi dòng một mũi tên quay theo hướng tiếng, ví dụ "Câu Điện nạp điện", "Ông Gác thổi còi". Tiếng báo đòn thì chữ vàng, đậm. Chỉ có tiếng của zombie đặc biệt, trùm và tiếng hú gọi bầy, nên không phải "phụ đề đầy đủ" theo nghĩa của Steam.
### 8.4 Khoảnh khắc
Màn kết quả và ảnh chuyến đi có nhiều nhất ba dòng: phút, việc, ai làm. Luật chọn ở `04-game-design.md` mục 7. Không có khoảnh khắc nào thì bỏ cả khối.
### 8.5 Đường và nơi mới
- Bìa Kẹt Xe: "Xe bỏ lại chắn đường, lối đi hẹp và nhiều góc khuất" / "Thêm 2 hộp đạn trên xe".
- Tên nơi mới: "Bãi Giữ Xe". Bản đồ trong bảng Tab và màn tải có hình của nơi này.
- Xe cứu hộ thật thay cho tiếng xe: cổng mở 7 giây trước, xe đỗ ở cổng. Vùng cứu hộ vẫn vẽ dấu trên sân như cũ.
