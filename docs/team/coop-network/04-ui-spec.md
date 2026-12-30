# Đặc tả giao diện: chơi cùng bạn và micro

Ngày: 2026-12-26. Bổ sung cho `docs/team/first-playable/04-ui-spec.md` (**UI-M1**): token, lớp chữ, thành phần, cách co giãn, `MenuStack` lấy nguyên từ đó. `03-architecture.md` cùng thư mục (**03**) thắng khi lệch. Tọa độ ở 1920×1080, gốc trên trái; 1280×720 tự co và dùng `gz-compact`. Chữ trong ngoặc kép là câu cuối cùng, đưa hết vào `UiText*.cs`, mỗi câu hai thứ tiếng (UI-M1 mục 6.3). Số có dấu † là giá trị khởi điểm, chỉnh sau khi thử.

**Luật chung**
- Tên người, tên phòng đến từ máy khác: `enableRichText = false`, bỏ ký tự điều khiển, cắt ở 16 (tên người) và 32 ký tự (tên phòng), tràn thì "…". Kiểm cả ở phía nhận.
- Đang gõ trong ô chữ: W A S D, V, Space là chữ, không chuyển tiêu điểm hay kích hoạt gì. Trái/Phải di chuyển con trỏ; Tab và Lên/Xuống mới rời ô.
- Tab đi theo thứ tự ghi ở mỗi màn, quay vòng; Shift+Tab ngược lại. Danh sách phòng là **một** điểm dừng Tab, bên trong dùng Lên/Xuống.
- Esc lùi đúng một tầng. Hộp thoại mở thì khóa tiêu điểm trong hộp.
- Chạy tự động (`-gz-*`) không mở micro, không hiện màn nào ở đây.

## 1. Micro
`V` trong mục này là phím mặc định: từ 5.3 người chơi đổi được, chữ thật nằm ở `UiText.Keys.cs` và theo phím đang gán hoặc nút tay cầm. Tay cầm: giữ chữ thập phải khi đang chơi; ở menu và phòng chờ thì giữ Y, vì chữ thập ở đó để chuyển ô. Ô "Giữ phím V" khi đó ghi "Giữ nút nói".

### 1.1 Nhóm "Micro" trong Cài đặt
Thêm nhóm cuối bảng, tiêu đề "Micro" `.t-label`. Bảng nay dài hơn màn hình: phần hàng thành `ScrollView`, hai nút cuối bảng cố định; hàng nhận tiêu điểm phải tự cuộn vào tầm nhìn.
| Hàng (theo thứ tự Tab) | Điều khiển | Mặc định | Hiện khi |
|---|---|---|---|
| "Zombie nghe micro", chú thích "Nói to thì zombie ở xa cũng nghe thấy." | `.gz-segment` 3 ô: "Tắt", "Giữ phím V", "Luôn mở" | Tắt | Luôn |
| "Thiết bị" | Nút ‹ tên › 480 px, Trái/Phải để đổi; mục đầu "Mặc định của Windows"; tên dài thì "…" | Mặc định | Không phải Tắt |
| "Ngưỡng", chú thích "Kéo vạch cao hơn tiếng ồn trong phòng." | `.gz-slider` 0–100, bước 5; thanh mức trực tiếp nằm ngay trên rãnh, cùng thang | 30† | Không phải Tắt |
| "Âm thanh chỉ dùng để đo độ to ngay trên máy bạn, không ghi lại, không gửi đi." | Chữ `.t-body`, không nhận tiêu điểm | – | **Luôn**, kể cả khi Tắt |
| "Khi chơi cùng bạn, chỉ mức to nhỏ được gửi tới chủ phòng. Đồng đội không nghe được giọng bạn trong game." | Chữ `.t-small` | – | Luôn |

**Thoại với đồng đội (27/12).** Dưới "Zombie nghe micro" có công tắc riêng "Đồng đội nghe được tiếng mình", mặc định tắt, chỉ hiện khi micro không phải Tắt; tắt micro thì công tắc tự tắt theo. Bật thì hai câu cuối bảng đổi thành `MicPrivacyTeam` và `MicPrivacyTeamLine`. Hàng "Âm lượng đồng đội nói" đứng cạnh các thanh âm lượng. Nút micro cạnh tên ở phòng chờ và trong menu Esc tắt tiếng một người trên máy mình. Trong trận: H14 thêm nhãn "Đội nghe" hoặc "Bộ đàm"; ai đang nói thì có biểu tượng cạnh tên ở bảng đội.

- **Thanh mức:** 360×12, cập nhật 20 lần/giây, lên ngay, xuống trong 200 ms. Dưới ngưỡng màu `--c-line`, vượt ngưỡng màu text. Bên phải là chữ mức: "Im lặng", "Thì thầm", "Nói", "Hét". Trong màn này thanh chạy cả khi chưa giữ V.
- Chọn Tắt: đóng thiết bị thu **ngay**. Mở game với Tắt thì không được mở micro lần nào.
- "Đặt lại mặc định" đưa micro về Tắt.

| Trạng thái | Chỗ thanh mức hiện | Hành vi |
|---|---|---|
| Đang mở thiết bị | "Đang mở micro…" | Tối đa 3 s |
| Không có thiết bị nào | "Không tìm thấy micro. Cắm micro rồi bấm Thử lại." + nút "Thử lại" | Giữ lựa chọn; game coi như im lặng |
| Mở được nhưng tín hiệu bằng 0 tuyệt đối trong 3 s | "Micro không có tín hiệu. Kiểm tra nút tắt tiếng, hoặc mở Cài đặt Windows > Quyền riêng tư > Micro và cho phép ứng dụng." + "Thử lại" | Đây cũng là dấu hiệu khi Windows chặn quyền |
| Mở lỗi | "Không mở được micro. Có thể ứng dụng khác đang dùng." + "Thử lại" | như trên |
| Rút thiết bị đang chọn | "Micro đã bị rút. Đang dùng thiết bị mặc định." | Tự chuyển; không còn cái nào thì như hàng 2 |

### 1.2 Biểu tượng trong trận (H14)
Khối `.gz-panel` 264×48, neo dưới trái tại 48, 868 (ngay trên H1). Biểu tượng `mic` vẽ mới trong `GzIcon`: thân bo tròn 8×14, giá đỡ chữ U, chân; bên phải tối đa ba cung sóng.
| Trạng thái | Hiển thị |
|---|---|
| Tắt; mình đã chết hoặc đang xem đồng đội; màn kết quả | Ẩn hẳn, không phát tiếng ồn |
| Giữ phím V, chưa giữ | Phím `V` + `mic` màu text-2, không cung |
| Đang thu, dưới ngưỡng | `mic` màu text, không cung |
| Thì thầm | Một cung, "Thì thầm" |
| Nói | Hai cung, "Nói" |
| Hét | Ba cung màu warn, "Hét" |
| Zombie nghe thấy | Khối đổi thành `horde` màu danger + "Zombie nghe thấy!" màu text, viền trái 4 px danger, giữ 2 s; lặp lại thì chỉ kéo dài, không nháy |
| Micro hỏng, bị rút, không tín hiệu | `mic` gạch chéo + "Không có micro" 4 s, rồi chỉ còn biểu tượng gạch chéo |

- Mức giữ tối thiểu 300 ms để chữ không nhảy. Đang giữ V thì phím `V` ở kiểu đang giữ. Mất tiêu điểm cửa sổ hoặc mở menu: coi như nhả V; "Luôn mở" cũng ngừng thu khi cửa sổ mất tiêu điểm.
- Ranh giới ba mức do ghế gameplay đặt trong cấu hình; đề xuất tính từ ngưỡng: thì thầm +0 dB, nói +12 dB†, hét +24 dB†. Thanh ở Cài đặt và H14 phải dùng **chung một hàm** chia mức.
- "Zombie nghe thấy" chỉ hiện khi chủ phòng xác nhận có zombie phản ứng với tiếng ồn `Voice` của mình. Chưa có dữ liệu này thì **không hiện**, không suy từ khoảng cách.

### 1.3 Gợi ý lần đầu
Lần đầu vào trận với micro bật (một lần cho mỗi máy, khóa `micHintShown`), sau 3 s, dùng H10, hiện 8 s, xếp trước các gợi ý khác:
| Chế độ | Câu |
|---|---|
| Giữ phím V | "Giữ V để nói. Càng to, zombie ở càng xa càng nghe thấy." |
| Luôn mở | "Micro đang mở. Bạn nói to là zombie nghe thấy." |

Đang gục hoặc có H6 cảnh báo thì chờ. Tắt sớm khi "Zombie nghe thấy!" hiện lần đầu. Micro hỏng thì không hiện và chưa tính là đã xem. Thêm `V` "Nói cho zombie nghe (khi bật micro)" vào bảng phím.

## 2. Chơi cùng bạn
Nền ảnh phố như menu. Biển số "CHƠI CÙNG BẠN" tại 120, 72.
```
[CHƠI CÙNG BẠN]
Tên của bạn                        Phòng trong mạng nội bộ   Bấm đúp vào phòng để vào   (đổi 27/12)
[ Người chơi            ]          ┌──────────────────────────────────┐
[ Tạo phòng ]  (chính)             │ Phòng của Lan   3/6   Đang chờ   │
câu về tường lửa                   │ Phòng của Hùng  2/6   Đang đánh  │
Vào bằng địa chỉ                   │                                  │
[ 192.168.1.20      ] [ Vào ]      │                                  │
câu cho người khác mạng            └──────────────────────────────────┘
[ Quay lại ]                       dòng trạng thái
```
| Tab | Phần tử | x, y, cỡ | Ghi chú |
|---|---|---|---|
| 1 | Danh sách phòng | 840, 232, 960×600, cuộn | Hàng cao 84: tên phòng Bold, "{n}/6", trạng thái. Tiêu đề "Phòng trong mạng nội bộ" ở y 184. Bấm đúp hoặc Enter để vào |
| 2 | "Tên của bạn" | 120, 216, 640×60 | Tối đa 16 ký tự, mặc định "Người chơi"; để trống thì về mặc định khi rời ô; lưu `playerName` |
| 3 | "Tạo phòng" | 120, 300, 640×72, nút chính | **Tiêu điểm ban đầu.** Tên phòng "Phòng của {tên}" |
| – | Câu tường lửa | 120, 388, rộng 640 | "Lần đầu tạo phòng, Windows có thể hỏi quyền tường lửa. Hãy chọn Cho phép ở mạng riêng để bạn bè vào được." |
| 4 | "Vào bằng địa chỉ" | 120, 556, 440×60 | Chữ mờ "Ví dụ 192.168.1.20"; nhận kèm ":cổng"; bỏ khoảng trắng hai đầu; nhớ `lastAddress`. Enter = "Vào" |
| 5 | "Vào" | 576, 556, 184×60 | Khóa khi ô trống |
| – | Câu khác mạng | 120, 632, rộng 640 | "Khác mạng: hai máy cần chung một mạng ảo (VPN), hoặc chủ phòng mở cổng UDP {cổng} trên bộ định tuyến rồi gửi địa chỉ Internet cho bạn." |
| 6 | "Quay lại" | 120, 920, 280×60 | Esc cũng về menu |

**Danh sách** tự làm mới mỗi 2 s†, bỏ phòng im lặng quá 6 s†. Giữ thứ tự xuất hiện và phòng đang chọn, không nhảy hàng dưới con trỏ. Phòng "Đang đánh" vẫn vào được. Phòng đủ người hoặc khác phiên bản: chữ `--c-line`, ghi "Hết chỗ" hoặc "Khác phiên bản" thay trạng thái, không vào được. "{n}" chỉ đếm người thật.

| Trạng thái | Hiển thị | Lối ra |
|---|---|---|
| Đang tìm | Góc phải tiêu đề "Đang tìm…"; khung trống. Có phòng thì chỗ đó đổi thành "Bấm đúp vào phòng để vào" (đổi 27/12) | Sau 4 s chuyển hàng dưới |
| Chưa thấy phòng | Giữa khung: "Chưa thấy phòng nào." / "Hai máy phải chung Wi-Fi hoặc mạng dây. Bạn ở mạng khác thì nhập địa chỉ ở bên trái." Vẫn tự tìm tiếp | Phòng xuất hiện thì hiện ngay |
| Không dùng được mạng | "Máy chưa nối mạng. Kiểm tra Wi-Fi hoặc dây mạng." | Tự thử lại |
| Đang vào | Lớp phủ, "Đang vào {tên phòng hoặc địa chỉ}…" + nút "Hủy" (tiêu điểm; Esc như Hủy); quá 10 s† là không kết nối được | Hủy: về màn này |
| Đang tạo phòng | "Đang tạo phòng…" | Lỗi: "Không tạo được phòng. Có thể một phòng khác đang mở trên máy này." |

Vào hỏng thì hiện hộp, tiêu điểm ở nút đầu, giữ nguyên địa chỉ đã gõ. Esc = "Đóng".
| Lý do | Tiêu đề | Câu | Nút |
|---|---|---|---|
| Hết chỗ | "Hết chỗ" | "Phòng không còn nhân vật trống." | Đóng |
| Khác phiên bản | "Khác phiên bản" | "Bạn và chủ phòng đang dùng hai bản game khác nhau. Hãy cập nhật cho giống nhau." | Đóng |
| Khác cấu hình | "Khác cấu hình" | "Dữ liệu trận trên hai máy không giống nhau. Cả hai hãy dùng cùng một bản cài đặt gốc." | Đóng |
| Trận đã xong | "Trận đã kết thúc" | "Chờ chủ phòng về phòng chờ rồi vào lại." | Thử lại, Đóng |
| Không kết nối được | "Không kết nối được" | "Kiểm tra lại địa chỉ. Chủ phòng cần mở phòng và cho phép game qua tường lửa." | Thử lại, Đóng |
| Địa chỉ sai dạng | (không mở hộp) | Dưới ô, thay câu khác mạng: "Địa chỉ chưa đúng. Ví dụ: 192.168.1.20" kèm "!" màu warn | – |

## 3. Phòng chờ
Biển số tên phòng tại 120, 72. Bảng 6 chỗ bên trái, cột phải là việc của mình.
```
[PHÒNG CỦA LAN]
1  Lan (bạn)   Chủ phòng   Súng trường   –            Địa chỉ để gửi bạn
2  Hùng                    Shotgun       ✓ Sẵn sàng   192.168.1.20  [ Chép ]
3  Mai                     Súng trường   Chưa xong    Súng chính
4  Bảy         BOT         Súng trường                [Súng trường][Shotgun]
5  Linh        BOT         Shotgun                    [ Zombie nghe micro: Tắt ]
6  Vinh        BOT         Shotgun
[ Rời phòng ]                                         [ Bắt đầu ] / [ Sẵn sàng ]
```
| Tab | Phần tử | x, y, cỡ | Ghi chú |
|---|---|---|---|
| – | Sáu hàng | 120, 176, 1120×88 mỗi hàng | Không nhận tiêu điểm. Hàng của mình viền trái 4 px text và "(bạn)". Người dùng tên của họ, bot dùng tên nhân vật + nhãn "BOT" |
| 1 | "Bắt đầu" (chủ) hoặc "Sẵn sàng" / "Bỏ sẵn sàng" (khách) | 1290, 908, 510×72, nút chính | **Tiêu điểm ban đầu** |
| 2 | Súng chính | 1290, 352, 510×112 | `.gz-segment` như menu; đổi lúc nào cũng được, kể cả khi đã sẵn sàng; lưu `primaryWeapon` |
| 3 | "Zombie nghe micro: {chế độ}" | 1290, 496, 510×60 | Mở Cài đặt, cuộn tới nhóm Micro; Esc quay lại đây |
| 4 | "Chép địa chỉ" | 1290, 224, 510×60 | Dòng địa chỉ ở trên nút, y 180. Bấm xong đổi thành "Đã chép" 2 s. Khách cũng thấy và chép được |
| 5 | "Rời phòng" | 120, 920, 280×60 | |

- Dưới "Chép địa chỉ": "Dùng được khi bạn bè ở cùng mạng." Nhiều card mạng: hiện địa chỉ của card đang có cổng ra mạng; không tự hỏi dịch vụ ngoài để lấy địa chỉ Internet.
- Chủ phòng không có trạng thái sẵn sàng. Trên nút Bắt đầu: "Chỗ trống sẽ do BOT chơi." Còn người chưa sẵn sàng: nút vẫn bấm được, mở hộp "Còn {n} người chưa sẵn sàng. Bắt đầu luôn?" với "Chờ thêm" (tiêu điểm) và "Bắt đầu".
- Khách đã sẵn sàng thấy "Đang chờ chủ phòng bắt đầu…" trên nút.
- Người vào, rời: hàng đổi ngay, dòng báo ở y 860: "{tên} đã vào phòng", "{tên} đã rời phòng", 4 s. Trùng tên thì chủ phòng thêm " 2", " 3" (vẫn trong 16 ký tự).
- **Esc** = "Rời phòng". Khách: rời ngay. Chủ phòng khi có khách: hộp "Đóng phòng?" / "Mọi người sẽ bị đưa ra ngoài." với "Ở lại" (tiêu điểm) và "Đóng phòng" (phá bỏ). Không có khách: đóng ngay.
- Chủ phòng đóng hoặc mất mạng: khách về màn mục 2 với hộp "Chủ phòng đã đóng phòng".
- Bắt đầu: mọi máy vào màn tải. Tải xong mà chưa có gói đầu tiên: "Đang chờ chủ phòng…". Trận không chờ máy tải chậm; bot giữ nhân vật tới khi người đó vào.

**Vào giữa trận:** không qua phòng chờ. Màn tải ghi "Đang vào trận…" và "Bạn sẽ thay một BOT, dùng máu, súng và đạn của nó." Vào tới nơi, H6 hiện "Bạn điều khiển {tên bot}" 3 s; súng chính đã chọn ở menu không áp dụng.

**Kết quả trận mạng:** bảng như UI-M1, tên người thật thay tên nhân vật, bot có nhãn "BOT". Chủ phòng: "Về phòng chờ" (chính), "Đóng phòng". Khách: "Đang chờ chủ phòng…" và "Rời phòng"; chủ phòng về phòng chờ thì khách được đưa theo.

## 4. Trong trận khi chơi mạng
| Phần | Đặc tả |
|---|---|
| Tên | Mọi câu có tên nhân vật (bảng đội, mốc, thông báo, lời nhắc) lấy từ danh sách người chơi: người thật dùng tên của họ, bot dùng tên nhân vật. `UiText.Name(id)` không còn là bảng cố định |
| Bảng đội H3 | Bot: nhãn "BOT" `.t-small` viền line sau tên. Tên tối đa 120 px khi có chữ trạng thái, 200 px khi không; quá thì "…". Người thật không có nhãn |
| Đường truyền | Khối 44×44 tại mép phải 1872, y 852 (trên H2), hình ba vạch cao dần. **Tốt: ẩn.** "Mạng yếu": hai vạch, warn. "Mạng rất yếu": một vạch, danger. Chữ nằm bên trái hình. Chủ phòng không có |
| Ngưỡng | Yếu: trễ ≥ 150 ms† hoặc mất gói ≥ 5%†. Rất yếu: ≥ 300 ms† hoặc ≥ 15%†. Đổi mức khi giữ 2 s, để không nhấp nháy |
| Đang nối lại | Không nhận gói nào 1,5 s: khối giữa tại y 188, thay H6, "Đang nối lại… {s}", đếm về 0 ở giây thứ 10 tính từ gói cuối. Có gói lại: ẩn ngay. Hình trận đứng yên nên phải hiện khối này, không để màn hình "treo" không lời |
| Mất kết nối | Hộp "Mất kết nối" / "BOT đang giữ nhân vật của bạn." với "Vào lại" (tiêu điểm) và "Về menu" |
| Chủ phòng rời | Hộp "Chủ phòng đã rời" / "Trận kết thúc, không có kết quả." với "Về menu". Báo rời chủ động thì hiện ngay, không đếm 10 giây |
| Thông báo H7 | "{tên} đã vào, thay {bot}" · "{tên} đã rời, BOT thay" · "{tên} mất kết nối, BOT đang giữ" · "{tên} đã nối lại". Sự kiện của chính mình không hiện |
| Xem đồng đội | Như UI-M1; tên người đang theo dõi có nhãn "BOT" nếu là bot |

**Menu Esc khi chơi mạng:** trận **không dừng**, kể cả ở máy chủ phòng. Khi chủ phòng chơi một mình (chưa ai vào) cũng vậy, để người khác vào được.
- Biển số ghi "MENU" thay "TẠM DỪNG"; dưới là dòng warn "Trận vẫn đang chạy. Nhân vật của bạn đang đứng yên."
- Lớp phủ 0,55 thay 0,72; vẫn hiện H1, H2, H5, H6, cung bị đánh và viền đỏ. H3 ẩn vì trùng chỗ cột nút.
- Tab: "Tiếp tục" (tiêu điểm), "Cài đặt", "Rời trận". Esc hoặc "Tiếp tục" trở lại trận.
- "Rời trận" ở khách: "Rời trận này?" / "BOT sẽ thay bạn. Bạn vào lại được khi trận còn chạy." với "Ở lại" (tiêu điểm), "Rời trận". Ở chủ phòng: "Kết thúc trận?" / "Trận sẽ dừng cho tất cả mọi người." với "Ở lại", "Kết thúc trận".
- Trong lúc mở menu, máy khách vẫn gửi lệnh rỗng đều đặn; ngừng gửi 3 s là bot sẽ cầm nhân vật. Mất tiêu điểm cửa sổ: nhả mọi phím và mở menu này, không dừng trận. Rút tay cầm (5.3): không mở menu, chỉ hiện một dòng báo, nhân vật đứng yên.

## 5. Menu chính
Giữ "Chơi" là nút chính duy nhất và là tiêu điểm ban đầu. Thứ tự và y: "Chơi" 496 (cao 72) · **"Chơi cùng bạn" 592** · "Cài đặt" 668 · "Ghi công" 744 · "Thoát" 820; dòng lỗi tải dời xuống 904. "Chơi cùng bạn" là nút thường, cùng cỡ các nút dưới, không nhãn "mới". Tab: Súng chính → Chơi → Chơi cùng bạn → Cài đặt → Ghi công → Thoát. Esc không làm gì.

## 6. Khóa cài đặt mới và việc cần dữ liệu
| Khóa `settings.json` | Giá trị | Mặc định |
|---|---|---|
| `playerName`, `lastAddress` | chữ | `"Người chơi"`, `""` |
| `micMode` | `"off"`, `"hold"`, `"open"` | `"off"` |
| `micDevice` | tên thiết bị, rỗng là mặc định | `""` |
| `micThreshold` | nguyên 0–100 | 30† |
| `micHintShown` | bật/tắt | tắt |

| Cần từ ghế mạng hoặc gameplay | Khi chưa có |
|---|---|
| Danh sách người chơi (tên, là người hay bot, súng, sẵn sàng, chủ phòng) và gói phòng chờ; 03 mục 2 chưa có tên trong Hello | Phòng chờ chưa chạy được |
| Tin "chủ phòng rời" riêng; 03 chỉ có Bye từ khách | Khách phải đợi đủ 10 giây |
| Xác nhận zombie nghe `Voice` của người chơi nào | Ẩn "Zombie nghe thấy!" |
| Trễ đi về và tỉ lệ mất gói ở máy khách | Chỉ hiện "Đang nối lại…" |

**QA chụp ở cả hai cỡ:** nhóm Micro ở ba chế độ và bốn lỗi; H14 đủ trạng thái, cả ảnh xám; màn mục 2 khi trống, có 1 và 10 phòng, từng hộp lỗi; phòng chờ 1 và 6 người, tên 16 chữ "W"; rút mạng 5 s và 12 s; chủ phòng rời; menu Esc khi đang bị đánh; đi hết bằng bàn phím, rồi bằng tay cầm (trừ ô tên và ô địa chỉ).

## 7. Thêm ở các bản sau, tới 5.5
| Màn | Thêm gì |
|---|---|
| Chơi cùng bạn | Dưới danh sách phòng, tại 840, 852: "Chủ phòng và người vào phòng thấy được địa chỉ IP của nhau." Chưa nói kết nối chưa mã hóa (việc A5 trong `docs/team/first-playable/09-phat-hanh-steam.md`) |
| Phòng chờ | Nút "Đổi nghề hoặc thẻ" cạnh "Rời phòng", tại 424, 920. Mỗi hàng ghi nghề và lá đã chọn; hai người không giữ cùng một nghề |
| Phòng chờ | Ghi chú dưới bảng ghế xếp một cột từ 120, 716: "Nút micro: tắt tiếng một người, chỉ trên máy bạn."; "Dùng bộ thẻ của chủ phòng" khi chơi Chuyến đi; "Báo trước lâu hơn: chủ phòng đang bật." khi chủ phòng bật. Dòng nào không áp dụng thì bỏ, không để lỗ |
| Phòng chờ | Chỗ đã đổi so với bảng mục 3: bảng ghế rộng 1130; "Chép địa chỉ" tại 1290, 214; "Súng chính" tại 1290, 364. Chủ phòng có thêm "Chơi gì" (Chuyến đi, Trận nhanh) tại 1290, 544 và "Mức khó" tại 1290, 716. Nút "Zombie nghe micro" đã bỏ, micro chỉnh trong Cài đặt |
| Phòng chờ, menu Esc | Chủ phòng có nút "Mời ra" cạnh tên từng người, có hỏi lại. Người bị mời ra thấy "Chủ phòng đã mời bạn ra" và chỉ vào lại được sau khi phòng chơi xong |
| Trong trận | Từ hai người trở lên, ai không chạm phím 20 giây thì BOT chơi thay: hỏi "Bạn còn đó không?" trước, rồi "BOT đang chơi thay bạn"; bấm phím bất kỳ là chơi tiếp |
| Phòng chờ, menu Esc | Nút micro cạnh tên để tắt tiếng từng người trên máy mình |

## 8. Mã phòng và đổi chủ phòng (0.7)
Thắng các mục trên khi lệch. Câu chữ ở `UiText.Online.cs`; luật mạng ở 03 mục 8.

**Màn Chơi cùng bạn** (tọa độ trong màn; cột trái x 120 rộng 640, cột phải x 840 rộng 960):
| Tab | Phần tử | y | Ghi chú |
|---|---|---|---|
| 1 | "Tên của bạn" | 216 | Như cũ |
| 2 | "Tạo phòng" | 300 | Vẫn là nút chính và **tiêu điểm ban đầu** |
| 3 | Công tắc "Bạn ở khác mạng vào bằng mã" | 392 | Mặc định bật, nhớ ở `roomsOnline`. Ngay dưới (y 460) là câu nói rõ máy sẽ liên lạc với ai; tắt thì câu đổi thành "Chỉ người cùng mạng vào được. Game không liên lạc gì với Internet." |
| 4–6 | "Vào bằng mã phòng": ô mã 440, "Dán" 160, "Vào" 184 | 216 | Chỗ dễ thấy nhất bên phải. Tối đa 12 ký tự; Enter = "Vào". "Dán" tìm mã trong bất cứ đoạn chữ nào vừa chép, để tay cầm cũng vào được. Dòng dưới (y 288) đổi thành câu sửa lỗi kèm "!" ngay khi gõ một ký tự không thể có trong mã |
| 7 | Danh sách phòng trong mạng nội bộ | 400, cao 344 | Như cũ |
| 8–9 | "Vào bằng địa chỉ" | 816 | Lùi xuống cuối, ghi "Dành cho mạng ảo (VPN), hoặc khi danh sách không hiện phòng." |

**Đang tìm phòng** (`WaitScreen`): "Đang tìm phòng K7XM-4QPT…", rồi "Thấy phòng rồi. Đang nối hai máy…", nút "Hủy". Hỏng thì hiện hộp có "Thử lại" và "Đóng":
| Tiêu đề | Câu |
|---|---|
| "Không thấy phòng này" | "Kiểm tra lại mã. Chủ phòng phải đang mở phòng và cho bạn ở khác mạng vào." |
| "Chưa ra được Internet" | "Kiểm tra mạng rồi thử lại. Nếu ngồi cùng mạng với chủ phòng, bạn chọn phòng trong danh sách." |
| "Không nối được hai máy" | "Phòng vẫn mở, nhưng bộ định tuyến hai bên chặn nhau. Hãy để người khác tạo phòng, đổi sang mạng di động, hoặc dùng chung một mạng ảo (VPN)." |
| "Phòng này cần mã" | Vào bằng địa chỉ từ ngoài mạng nội bộ khi phòng có mã |

**Phòng chờ** (`InvitePart`, cột phải x 1290): "Mã phòng" y 56, mã `.t-title` giãn chữ 6 px y 100, "Chép mã" y 170, trạng thái cửa y 240 ("Đang mở phòng…", "Gửi mã này cho bạn bè. Ở đâu cũng vào được.", hoặc "Chưa ra được Internet. Người cùng mạng vẫn vào được bằng {địa chỉ}."). Khách cũng thấy và chép được mã. Phòng không có mã thì hiện địa chỉ như trước.

**Rời phòng khi còn người khác:** không còn "Đóng phòng?". Chủ phòng thấy "Rời phòng?" / "{tên} sẽ làm chủ phòng, mọi người ở lại."; trong trận thêm "Cả đội chơi lại từ đầu chặng." (trận nhanh: "từ đầu trận"). Không còn ai thì nút vẫn là "Đóng phòng", "Kết thúc trận".

**Mất chủ phòng:**
| Ai | Thấy gì |
|---|---|
| Mọi khách | Lớp phủ "{tên} đã rời phòng" hoặc "Mất kết nối với {tên}", dưới là "Đang chờ {người kế nhiệm} mở lại phòng…", nút "Rời phòng" |
| Tới lượt mình | "Đang tìm những người còn lại. Nếu không thấy ai, bạn sẽ làm chủ phòng." |
| Tìm được chủ mới | "Đang vào lại phòng…", rồi màn tải ghi "{tên} là chủ phòng mới. Cả đội chơi lại từ đầu chặng." |
| Chủ mới, đang trong trận | Màn tải ghi "{tên} đã rời phòng. Bạn là chủ phòng mới. Cả đội chơi lại từ đầu chặng." |
| Chủ mới, ở phòng chờ hoặc bảng kết quả | Hộp "Bạn là chủ phòng mới" |
| Đang đọc bảng kết quả | Bảng giữ nguyên; dòng "Đang chờ chủ phòng {tên}…" tự đổi theo |
| Chủ cũ, có mạng lại | Hộp "Phòng đã có chủ mới" với "Sang phòng đó" và "Ở lại đây" |

**QA chụp thêm ở hai cỡ, hai thứ tiếng:** màn Chơi cùng bạn khi công tắc bật, tắt, và khi gõ mã sai; ba hộp lỗi; phòng chờ có mã ở cả ba trạng thái cửa; lớp phủ chờ chủ mới với tên 16 chữ "W"; màn tải có câu đổi chủ; hộp "Phòng đã có chủ mới".
