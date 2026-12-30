# Kiến trúc mạng co-op (M2): nền không phụ thuộc thư viện

Mã ở `Assets/GameZombie/Scripts/Net` (`GameZombie.Net`), test ở `Tests/EditMode/Net`. Có phòng chờ và giao diện (M2b). Đã chạy trong Unity và trong exe, kể cả sáu tiến trình trên một máy; chưa thử hai máy tính khác nhau. Từ 0.7: mã hóa, mã phòng để chơi khác mạng và đổi chủ phòng, xem mục 8 (mã ở `Scripts/Net/Online`). Bổ sung cho `docs/team/first-playable/03-architecture.md` mục 8.

## 1. Quyết định
| # | Quyết định | Lý do |
|---|---|---|
| N1 | `NetHost` và `NetClient` chỉ nhận và trả mảng byte. Thư viện mạng chỉ cần gửi gói không tin cậy, không cần đúng thứ tự | NGO, Unity Transport, Steam Sockets đều làm được. Đã chọn UDP tự viết (N12, N13) |
| N2 | `GameZombie.Net` chỉ tham chiếu `GameZombie.Sim`, và chỉ dùng phần công khai | Giữ ranh giới AC-06. **Không bật được `noEngineReferences`:** API của Sim dùng `Vector3` của Unity. Thay bằng test kiến trúc |
| N3 | Chủ phòng gửi ảnh chụp 20 lần/giây, mỗi gói là chênh lệch so với gói mới nhất máy khách đã xác nhận | Mất gói không cần gửi lại trạng thái |
| N4 | Mỗi gói tối đa 1.200 byte. Zombie thiếu chỗ thì chờ gói sau, ưu tiên gần và đã chờ lâu; zombie chết luôn đi trước | Không bị chia gói trên đường truyền. Trần cứng 23,4 KB/s |
| N5 | Sự kiện quan trọng gửi trong hai gói liền nhau, mất cả hai thì gửi lại, phát đúng thứ tự. Phát bắn, vết đạn, trúng zombie, zombie phát hiện: gửi một lần, mất thì bỏ | Hiệu ứng muộn 0,5 giây tệ hơn là thiếu, và không được chặn sự kiện quan trọng |
| N6 | Đồng hồ đếm (nạp đạn, đổi súng, gục, pha trận) gửi bằng nhịp kết thúc | Đang chạy thì không tốn byte |
| N7 | `RemoteMatchView` chạy theo nhịp 60 Hz như trận thật, chậm hơn trạng thái mới nhất khoảng 0,1 giây, tự giãn khi đường truyền rung | Phần hiển thị giữ nguyên cách dùng `PrevPosition`, `Position`, `InterpolationAlpha` |
| N8 | Mỗi gói input mang 8 lệnh gần nhất, 30 gói/giây | Mất 3 gói liền vẫn đủ lệnh |

| N9 | `MatchRunner.Follow(IMatchSource)`: cùng một `MatchRunner` chạy trận hoặc theo dõi trận từ mạng. Không tạo `RemoteMatchRunner` | Các lớp hiển thị giữ tham chiếu `MatchRunner` trong prefab, và Unity không lưu được tham chiếu kiểu interface. Cách này không phải sửa lớp hiển thị hay prefab nào |
| N10 | Máy khách chạy lại chính `SurvivorMovement`, `WeaponSystem`, `ShoveSystem` của Sim cho nhân vật của mình (`SelfPrediction`) | Một luật, không có bản sao thứ hai. Sát thương vẫn do chủ phòng quyết |
| N11 | Bù trễ khi bắn: chủ phòng lùi zombie về nhịp người chơi đang nhìn, tối đa 250 ms (`HordeHistory`) | Máy khách chỉ gửi số nhịp; số sai hay quá cũ bị kẹp về giới hạn |
| N12 | `ITransport` tự viết trên UDP (`UdpTransport`) cho cùng máy, mạng LAN và từ 0.7 cả Internet (mục 8); Steam Networking Sockets vẫn thay vào được | Chạy đo được ngoài Unity, không thêm gói. Unity Transport vẫn cắm được vào cùng interface nhưng chưa đem lại gì thêm |
| N13 | Không dùng Netcode for GameObjects | Phần NGO cho sẵn (đồng bộ vật thể, RPC, cấp chỗ) đã có ở N1–N11 dưới dạng gói lô; dùng NGO thì zombie phải đi đường riêng, và có hai hệ thống trạng thái |

**Khi hết input của người chơi:** giữ lệnh cuối 0,25 giây, rồi đứng yên và nhả cò, sau 3 giây thì bot cầm. Có input lại thì người cầm lại; im lặng 10 giây thì mất kết nối. Lý do: mất vài gói không nên thành khựng hay đổi não; chạy và bắn tiếp quá 0,25 giây thì dễ gây hại; quá 3 giây mà đứng yên thì nhân vật chết oan. Rời đi chủ động thì bot cầm ngay.

## 2. Gói
Byte đầu là loại, 4 byte cuối là tổng kiểm (chống hỏng, không chống giả mạo). Gói sai bị bỏ, không ném lỗi.

| Loại | Chiều | Nội dung |
|---|---|---|
| Hello | khách → chủ | dấu nhận dạng, phiên bản giao thức, băm cấu hình và màn, vé (0 nếu mới), số phiên, số trận |
| Accept | chủ → khách | vé, seed, số nhân vật, nhịp hiện tại, số phiên, số đường |
| Reject | chủ → khách | sai phiên bản, sai cấu hình, hết chỗ, trận đã xong |
| Snapshot | chủ → khách | số gói, khoảng cách tới gói gốc, nhịp; số lệnh cuối đã dùng của người nhận; trận, 6 người, cổng, vật phẩm; sự kiện; zombie |
| Input | khách → chủ | gói đã nhận (số mới nhất và 32 gói trước), nhịp đang nhìn, số lệnh, các lệnh |
| Enter, Room, Query, RoomInfo, Bye, Voice | | xem mục 6 |
| Will | chủ → khách | xem mục 8.4 |

| Dữ liệu | Độ mịn |
|---|---|
| Vị trí | 1 cm; x, z trong ±655 m, y trong ±40 m |
| Zombie | hướng 8 bit (1,4°), tốc độ 0,1 m/s, trạng thái, nhịp bắt đầu trạng thái, mục tiêu, thế hệ, loại |
| Người | hướng nhìn 16 bit, máu, súng, đạn, hành động, thống kê |

**Cấp chỗ:** vé cũ thì trả lại nhân vật cũ nếu còn trống; không thì lấy bot khỏe nhất. Nhân vật của chủ phòng không bao giờ cấp. Người mới nhận nguyên thân của bot (máu, súng, đạn). Bot chỉ rời khi lệnh đầu tiên tới.

## 3. Số đo
Chạy bằng `dotnet`, ngoài Unity: mô phỏng và bot thật, điểm sinh, đường đi, cổng, vật phẩm của `Level_M1`, 5 máy khách. **Không có tường của màn** (sàn phẳng), nên phải đo lại trong `Level_M1` thật. Chưa tính tiêu đề UDP/IP, khoảng 0,5 KB/s mỗi chiều xuống.

| Trường hợp | Xuống mỗi máy khách | Giây cao nhất | Gói lớn nhất |
|---|---|---|---|
| Trận thường, 2 seed, tới lúc thắng (khoảng 6 phút, nhiều nhất 55 zombie) | 1,7–1,8 KB/s | 6,5 KB/s | 717 B |
| Luôn 150 zombie, 120 giây | 7,4 KB/s | 11,0 KB/s | 1.188 B |
| 150 zombie, mất 10% gói, trễ một chiều 150–200 ms | 11,6 KB/s | 19,5 KB/s | 1.194 B |
| 150 zombie, mất 20% gói, trễ một chiều 150–200 ms | 11,7 KB/s | 21,8 KB/s | 1.194 B |

- Mục tiêu 64 KB/s: đạt. Chiều lên khi di chuyển và xoay liên tục: 2,0 KB/s.
- Vào giữa trận với 150 zombie, trễ đi về 150 ms: thấy đủ bầy sau 0,38 giây.
- Vị trí zombie so với chủ phòng ở cùng nhịp, mất 20% gói: lệch trung bình 1 cm, tệ nhất 114 cm (lúc mất nhiều gói liền).
- Tạo một gói đầy đủ khoảng 0,03 ms.

## 4. Chỗ `IMatchView` không lấy được từ mạng
| Chỗ | Giá trị ở máy khách | Ảnh hưởng |
|---|---|---|
| `ZombieState.Health` | 1 nếu sống, 0 nếu không | Hiển thị không dùng |
| `ZombieState.LastKnownPosition` | vị trí của zombie | Hiển thị không dùng |
| `Config`, `Level` | đọc từ tệp của máy khách | Băm khi bắt tay bảo đảm giống chủ phòng |
| `ZombieSpawned`, `ZombieRemoved`, `SpawnDeferred` | không gửi | Phần hiển thị không nghe |

`View` là null cho tới khi có gói đầu tiên; một số lớp vẽ đã kiểm null, `FirstPersonCamera.Follow` thì chưa; chỉ mở cảnh trận khi `View` đã có.

## 5. Bảo vệ
Mọi gói từ mạng là dữ liệu không tin cậy: kiểm độ dài (gói của máy khách tối đa 256 byte), tổng kiểm, khoảng giá trị; sai thì bỏ. Máy khách chỉ gửi được Enter, Hello, Input, Bye; người lạ thêm Query.

| Rủi ro | Cách chặn |
|---|---|
| Giả địa chỉ gửi, dồn kết nối chờ | Địa chỉ lạ phải gửi trả một số 8 byte (HMAC của địa chỉ, đổi mỗi 10 giây) mới thành máy khách. Trước đó chủ phòng **không nhớ gì** |
| Dùng chủ phòng để khuếch đại | Trả lời người lạ không bao giờ dài hơn gói nhận được; câu hỏi tìm phòng dài 96 byte, câu trả lời tối đa khoảng 57 byte |
| Dồn gói | 100 gói/giây cho một địa chỉ đã quen (input 60, Enter 20); 20 gói/giây cho một IP lạ; 200 câu trả lời/giây cho tất cả người lạ |
| Chiếm hết chỗ | 8 đường cho một IP, 32 tất cả; đường không vào phòng bị bỏ sau 5 giây; bị từ chối thì bỏ ngay |
| Tên bẩn | `PlayerName.Clean` ở cả hai đầu: tối đa 16 ký tự, bỏ ký tự điều khiển, đổi chiều chữ, vô hình, thẻ `<…>`; nhãn có `enableRichText = false` |
| Đoán vé | 64 bit ngẫu nhiên; mỗi người chỉ nhận vé của mình, người khác chỉ thấy một dấu băm từ vé (mục 8.4) |
| Vào phòng có mã mà không có mã | Người ở ngoài mạng nội bộ phải có mã (`SealedLine.IsWelcome`), kể cả khi biết địa chỉ |

Từ 0.7 mọi đường truyền đều **mã hóa** (mục 8.3). Còn để trần: câu hỏi và câu trả lời tìm phòng trong mạng nội bộ (tên chủ phòng, số người), vì lúc đó chưa có đường truyền. Chủ phòng có nút "Mời ra" cạnh tên từng người; ai bị mời ra chỉ vào lại được khi phòng chơi xong.

## 6. Phòng và cờ (M2b)
`RoomHost` và `RoomClient` giữ một đường truyền từ phòng chờ qua mọi trận. Máy khách gửi Enter lặp lại (tên, súng, sẵn sàng, vé; 0,5 giây một lần ở phòng chờ, 1 giây trong trận); chủ phòng trả lời bằng cả phòng. Không gói nào phải tới đúng lượt.

| Loại | Chiều | Nội dung |
|---|---|---|
| Enter | khách → chủ | phiên bản, băm luật chơi, vé, tên, súng, sẵn sàng, dấu giờ (đo trễ đi về); từ 5.5 thêm ghế muốn ngồi (nghề) và lá nghề muốn lấy |
| Room | chủ → khách | pha (phòng chờ/trận), số thứ tự trận, sáu chỗ (bot, người, mất kết nối; tên; súng; sẵn sàng), chỗ và vé của người nhận. Từ 5.5 mỗi chỗ có người thì kèm mã người 16 bit: vào lại bằng vé cũ vẫn giữ mã, nên tắt tiếng đi theo người chứ không theo tên; và lá nghề của từng ghế, một bit "Báo trước lâu hơn" cho cả phòng |
| Bye | hai chiều | rời phòng, đóng phòng (gửi 3 lần) |
| Query, RoomInfo | người lạ ↔ chủ | tìm phòng, trên **cùng cổng** với trận (27015), nên chỉ cần mở một cổng. Từ 0.7 kèm số đời chủ phòng |
| Voice | khách → chủ → khách | 40 ms tiếng nói (IMA ADPCM 16 kHz, 335 byte, 25 gói mỗi giây), chỉ khi người nói bật "Đồng đội nghe được tiếng mình". Chủ phòng kiểm ghế, độ dài, thứ tự, nhịp (30 gói mỗi giây, dồn tối đa 15) rồi chỉ chuyển cho người nghe được. Người ngoài tầm không nhận gói nào |

- Chỗ ngồi chính là số nhân vật. Chủ phòng vào chỗ 0, từ 5.5 đổi được khi chọn nghề: `RoomState.HostSeat` là thuộc tính, không còn là hằng số. Hello mang số trận và số phiên: máy khách tải lại màn thì chủ phòng gửi lại từ đầu; máy còn ở trận cũ không lọt vào trận mới.
- Im 3 giây: chỗ thành "mất kết nối", bot cầm. 10 giây: thôi nối. Vé đưa về đúng chỗ, kể cả từ địa chỉ mới. Hết chỗ bot thì người mới lấy chỗ của người mất kết nối lâu.
- Băm luật chơi kiểm khi vào phòng; băm cả màn kiểm khi vào trận.
- `MatchSetup.Primaries`: súng từng người. Bỏ trống thì như cũ.
- `SurvivorCommand.Voice` (0–255) đi trong gói Input: im lặng tốn 1 bit mỗi gói.
- **Thoại giữa người chơi.** Người sống nghe nhau đúng tầm zombie nghe (thì thầm 8 m, nói 16 m, hét 28 m, trần 32 m, lề gửi 4 m), tiếng 3D từ đầu nhân vật. Người chết nói và nghe qua bộ đàm (2D), zombie không nghe. Phòng chờ, lúc tải và màn kết quả: cả phòng nghe nhau. Phòng chỉ có một người thì không tạo gói. Người nghe có bộ đệm 60–200 ms. Đường của ai mất quá 25 % trạng thái trận thì tạm ngừng nhận tiếng. Mỗi người nói gửi 8,2 KB/s.

| Cờ | Ý nghĩa |
|---|---|
| `-gz-host [cổng]` | mở phòng, vào phòng chờ; chỉ máy này thấy |
| `-gz-lan` | nghe cả mạng nội bộ (Windows có thể hỏi tường lửa) |
| `-gz-online [mã]` | cho người khác mạng vào bằng mã; bỏ trống thì tự tạo mã. Không có cờ này thì mọi lần chạy bằng cờ `-gz-*` đều **không** liên lạc Internet |
| `-gz-join <ip[:cổng] hoặc mã>`, `-gz-name <tên>` | vào phòng; tên cho lần chạy này |
| `-gz-players <n>` | chủ phòng tự bắt đầu khi đủ n người |
| `-gz-port <số>` | cổng của phòng và của danh sách phòng |
| `-gz-net-sim <ms một chiều,% mất>` | làm xấu chiều gửi của máy này |
| `-gz-voice-wav <tệp.wav, synth hoặc synth:-40>` | thay micro bằng tệp WAV 16 bit hoặc tiếng nói tổng hợp (số là dB); luôn mở, cả phòng nghe được |
| `-gz-voice-log <tệp.csv>` | mỗi gói nói và mỗi gói phát một dòng số đo; không có âm thanh, không có tên |
| `-gz-net-bench` | không người ngồi: chủ phòng giữ 150 zombie và chỉ có bot, máy khách tự đi và bắn. Dùng với `-gz-duration`, `-gz-report <tệp.json>`; ghi thêm `<tệp>.positions.csv` |

So vị trí: `python -I tools/net-compare.py host.positions.csv client*.positions.csv`.

## 7. Đo 1 chủ phòng và 5 máy khách
Mỗi bên một tiến trình `dotnet`, UDP thật trên một máy (i5-11400F), 150 zombie, 60 giây. Không có Unity, tường và NavMesh, nên CPU chỉ là phần Sim và mạng. CPU đo bằng chu kỳ (`QueryProcessCycleTime`).

| Trễ một chiều, mất gói | CPU chủ phòng (% một nhân) | Mạng mỗi nhịp, trung bình / p99 | Lên tổng của chủ phòng | Xuống mỗi máy | Zombie lệch so với chủ phòng ở cùng nhịp, trung bình / tệ nhất |
|---|---|---|---|---|---|
| 0 ms, 0% | 1,6 | 0,14 / 0,49 ms | 35,7 KB/s | 7,0 KB/s | 0,1 / 9 cm |
| 50 ms, 2% | 2,0 | 0,17 / 1,01 ms | 43,3 KB/s | 8,4 KB/s | 0,2 / 11 cm |
| 75 ms, 5% | 3,1 | 0,29 / 1,43 ms | 46,7 KB/s | 8,9 KB/s | 0,2 / 24 cm |
| 100 ms, 10% | 3,1 | 0,24 / 0,90 ms | 53,7 KB/s | 9,7 KB/s | 0,2 / 41 cm |

- Độ lệch trên không gồm độ trễ: hình của máy khách luôn cũ hơn chủ phòng bằng trễ một chiều cộng khoảng 0,05–0,12 giây.
- Bắn trúng mục tiêu chạy ngang: cùng máy 1,00; trễ đi về 100 ms có bù 0,99–1,00; không bù 0,80–0,83.
- Nhân vật của mình so với chủ phòng: không có đồng đội gần thì không phải sửa lần nào; có đồng đội chen lấn, trung bình 2,4 cm (50 ms) tới 9,9 cm (150 ms, mất 20%), được làm mượt.

**Hai tiến trình, trận thường (4–9 zombie), người vào và rời giữa trận:** xuống 1,5–3,0 KB/s, lên 1,3–1,5 KB/s; trễ từ lệnh tới kết quả của chủ phòng 70–112 ms khi đường truyền 0 ms, 196–222 ms khi trễ một chiều 50 ms và mất 2%. Rời đi thì bot nhận ngay; tiến trình bị giết thì bot nhận sau khoảng 3 giây.

## 8. Khác mạng, mã hóa, đổi chủ phòng (0.7)
Không có máy chủ của riêng game. `NetProtocol.Version` = 15.

### 8.1 Tìm nhau bằng mã phòng
| Bước | Chủ phòng (`OnlineHost`) | Người vào (`OnlineGuest`) |
|---|---|---|
| 1 | Tạo mã 8 ký tự ngay trên máy mình, mở cổng UDP IPv4 và IPv6 | Nhập mã, mở một cổng bất kỳ |
| 2 | Tính khóa từ mã, nghe hộp thư trên ntfy | Như bên trái; hỏi STUN địa chỉ công khai của mình (tối đa 1,6 giây) |
| 3 | Có người gõ cửa: hỏi lại STUN nếu câu trả lời cũ quá 15 giây, gửi thư trả lời kèm mọi địa chỉ | Gửi thư gõ cửa kèm mọi địa chỉ (mạng nội bộ, IPv4, IPv6), 4 giây một lần, tối đa 10 giây |
| 4 | Gửi gói `Opens` tới từng địa chỉ của khách, 0,15 giây một lần | Gửi gói `Asks` tới từng địa chỉ của chủ phòng, 0,12 giây một lần, tối đa 7 giây |
| 5 | Nghe được `Asks` thì đáp `Hears` | Nhận `Hears`: đường đó đi về được, bắt đầu nối (8.3) |

- **Mã:** 25 ký hiệu `23456789BCFGHJKMNPQRSTVXZ`, khoảng 37 bit. Ngoài 0, O, 1, I, L còn bỏ nguyên âm và D, W, vì bộ gõ Telex và VNI đổi "DD", "W" hay nguyên âm kèm số thành chữ khác, và để không ghép thành từ bậy. Hiện dạng `K7XM-4QPT`; nhập nhận chữ thường, dấu cách, dấu gạch, và cả đoạn tin nhắn có mã bên trong khi bấm "Dán".
- **Khóa:** PBKDF2-SHA256 300.000 vòng, ngoài luồng chính (khoảng 0,5 giây), rồi HKDF tách thành tên hộp thư, khóa thư, khóa gói mở đường, khóa đường truyền. Không có muối riêng cho từng phòng vì lúc đó hai bên chưa nói được gì với nhau. Mã sống cùng phòng; ai dò ra sau khi phòng đóng cũng không đọc lại được lưu lượng đã ghi, vì mỗi đường truyền còn có khóa X25519 dùng một lần.
- **Thư** (`Letter`): ChaCha20-Poly1305, luôn dài 294 ký tự, không có tên người hay tên game. ntfy thấy địa chỉ IP của máy gửi, tên hộp thư (32 số hex) và giờ; không thấy nội dung. Có tiêu đề `Cache: no`, `Firebase: no`.
- **Tần suất:** ntfy.sh cho 60 yêu cầu một lúc và 250 thư mỗi ngày cho một IP. Mỗi người vào thường tốn 2 thư, thư lạc thì tối đa 6; phòng đang mở không gửi gì thêm. `NtfyMailbox` tự chặn ở 12 thư một lúc và 3 thư mỗi phút sau đó; gặp HTTP 429 thì nghỉ 60 giây.
- **Máy chủ** nằm ở một chỗ, `OnlineServices`: ba địa chỉ STUN (Cloudflare, Google) hỏi cùng lúc, một trả lời là đủ; danh sách ntfy hiện có `https://ntfy.sh`, thêm máy khác vào là hai bên dùng tất cả. Máy ntfy công cộng của người khác chỉ thêm khi chủ của nó đồng ý.
- **Riêng tư:** chỉ có hai việc chạm tới Internet: tạo phòng khi công tắc "Bạn ở khác mạng vào bằng mã" đang bật (`roomsOnline`, mặc định bật, có câu giải thích ngay dưới), và nhập mã. Chơi một mình, tìm phòng trong mạng nội bộ, vào bằng địa chỉ: không. Trong phòng, chủ phòng và từng khách thấy địa chỉ IP của nhau; khách không thấy IP của khách khác, trừ khi một người trong số họ lên làm chủ phòng.

### 8.2 Kết quả của việc tìm
| `SearchTrouble` | Khi nào | Người chơi thấy |
|---|---|---|
| `NoService` | 7–12 giây không ra được ntfy hoặc không biết địa chỉ nào của mình | "Chưa ra được Internet" |
| `NoRoom` | 10 giây không ai trả lời | "Không thấy phòng này" |
| `NoWay` | Chủ phòng đã trả lời, 7 giây không đường nào thông | "Không nối được hai máy", kèm ba cách khác |

Nối được: hai bộ định tuyến gia đình thường gặp (NAT hình nón, lọc kiểu nào cũng được); một bên NAT đối xứng và bên kia chỉ lọc theo địa chỉ; hai máy cùng nhà; hoặc cả hai có IPv6. Không nối được khi thiếu IPv6: hai NAT đối xứng, hoặc NAT đối xứng gặp NAT lọc theo cổng. Tường lửa chặn UDP thì cũng không.

Để dò lỗi, log có một dòng khi tìm hỏng (`No room by this code …`) và mỗi khi cửa vào bằng mã của chủ phòng đổi trạng thái (`The door for friends elsewhere is …`): ntfy và STUN có trả lời không, có IPv6 không, NAT có đối xứng không. Dòng này không chứa IP hay mã phòng.

### 8.3 Mã hóa (`SealedLine`)
Lớp bọc `ITransport`, nằm trên mọi đường truyền kể cả cùng máy. Viết bằng C# thuần (`X25519`, `ChaChaPoly`, `Sha256`), vì Mono của Unity không có sẵn ở mọi máy; kiểm bằng véc-tơ của RFC 7748, 8439, 5869 và 7914.

| Gói | Nội dung | Byte |
|---|---|---|
| Chào, khách → chủ | dấu, phiên bản, có mã hay không, khóa công khai, dấu xác thực | 51 |
| Đáp, chủ → khách | dấu, khóa công khai, dấu xác thực | 49 |
| Dữ liệu | dấu, số đếm 32 bit, nội dung đã mã hóa, dấu xác thực | nội dung + 21 |

- Khóa = HKDF(X25519, muối là khóa của mã phòng, hai khóa công khai). Mỗi chiều một khóa, số đếm không dùng lại, cửa sổ chống phát lại 64 gói.
- **Có mã:** hai bên chứng minh cho nhau là cùng biết mã; kẻ đứng giữa không chen vào được.
- **Không có mã** (danh sách phòng, địa chỉ): vẫn bí mật với người chỉ nghe lén, nhưng **không xác thực**: kẻ sửa được gói ngay trong mạng nội bộ có thể đóng vai chủ phòng. Chấp nhận, vì ở đó chưa có gì chung để chứng minh.
- Khách im 2 giây thì chào lại, nên đổi địa chỉ hay chủ phòng quên đường đều tự lành.
- Đo bằng Mono của Unity trên máy phát triển: mã hóa 1.200 byte khoảng 30 µs, một lần trao khóa khoảng 3 ms, không cấp phát bộ nhớ theo gói. Tốn thêm 0,4 KB/s xuống và 0,6 KB/s lên mỗi máy khách.
- Bản 0.6 vào phòng 0.7 thì được báo khác phiên bản. Chiều ngược lại chỉ thấy "Không kết nối được", vì bản 0.6 không hiểu lời chào; danh sách phòng vẫn ghi "Khác phiên bản".

### 8.4 Đổi chủ phòng
Chủ phòng để sẵn ở mọi máy khách một **di chúc** (`RoomWill`), vì máy hỏng thì không nói được gì nữa. Gói `Enter` của khách mang số di chúc đang có; khác bản mới thì chủ phòng gửi lại, nhanh nhất 0,8 giây một lần, chia phần 1.000 byte.

| Trong di chúc | Để làm gì |
|---|---|
| Số phòng, đời chủ thứ mấy (`Reign`), mã phòng | Mở lại đúng phòng đó; đời cao hơn thắng |
| Từng người: mã người, dấu băm của vé, có thể kế nhiệm không, địa chỉ nếu ở cùng mạng nội bộ | Ai về đúng nhân vật của người đó. Không ai nhận địa chỉ Internet của khách khác |
| Seed; bản lưu chuyến đi ở đầu chặng (`RunSaveStore.Pack`, cùng định dạng với bản lưu chơi một mình, dài nhất đo được 4,3 KB, trần 7.000 byte) | Chơi lại từ đầu chặng |
| Dấu vé của những người đã bị mời ra | Họ không vào lại được chỉ vì đổi chủ |

**Thứ tự kế nhiệm:** người có bộ định tuyến dễ vào trước, rồi tới người ở phòng lâu nhất. BOT và người đang mất kết nối không kế nhiệm.

**`Succession`** chạy trên từng máy khách, không ai phải hỏi ai:
1. Chủ phòng chào rời đi: người đầu hàng mở lại phòng ngay. Mất tín hiệu: sau 10 giây im lặng, chờ thêm 5 giây cho đường truyền tự lành.
2. Mọi người cùng tìm chủ mới (`RoomSearch`): trong mạng nội bộ theo số phòng (cổng 27015–27018 và địa chỉ các máy cùng nhà), và bằng mã phòng qua Internet nếu đã vào bằng mã hoặc công tắc đang bật.
3. Cứ 12 giây không thấy ai thì tới lượt người kế tiếp mở phòng. Máy không nối được với ai thì hiểu là chính nó mất mạng, không tự lập phòng; sau 40 giây thì thôi.
4. Người mới giữ mã, số phòng, chỗ ngồi. Chuyến đi chơi lại từ đầu chặng, trận nhanh từ đầu trận, cùng seed. Trận bắt đầu lại chờ người cũ tối đa 25 giây; ai chưa về thì BOT giữ nhân vật và họ vào lại được sau.
5. Chủ cũ quay lại: cửa phòng của máy đó thấy đời cao hơn thì đóng, màn hình báo "Phòng đã có chủ mới" và mời sang đó. Chỉ hỏi khi không còn ai ở phòng cũ.

| Trường hợp | Điều xảy ra |
|---|---|
| Đang đọc bảng kết quả | Bảng còn nguyên; người kế nhiệm có nút của chủ phòng |
| Phòng không có mã, khách ở ngoài mạng nội bộ | Không ai mở lại được, câu báo như trước |
| Bản lưu trong di chúc không dùng được | Cả đội về phòng chờ của chủ mới |
| Mất chủ phòng đúng lúc vừa qua chặng (khoảng 1 giây) | Chơi lại chặng vừa qua |
| Hai người cùng mở phòng | Đời cao hơn thắng; người kia được báo như chủ cũ |

### 8.5 Chỗ cho trạm trung chuyển
`SealedLine` chỉ cần một `ITransport` gửi được gói. Trạm trung chuyển (Steam, hay máy chủ riêng) là một `ITransport` khác, đưa vào ở `RoomSession.Lead` và `RoomSession.Enter` khi `OnlineGuest` báo `NoWay`. Vì mã hóa nằm ở trên, trạm không đọc được gì.

### 8.6 Đã kiểm
| Cách | Kết quả |
|---|---|
| Test EditMode chạy bằng Mono của Unity, ngoài Unity | Véc-tơ mật mã, STUN, mã, thư, đường truyền mã hóa, đổi chủ phòng; `NatLab` giả lập bộ định tuyến hình nón, lọc theo địa chỉ, theo cổng, đối xứng, hairpin và IPv6 |
| Hai tiến trình .NET, STUN và ntfy thật, trên một máy | Từ lúc nhập mã tới lúc ở trong phòng: 5,3 giây qua mạng nội bộ, 4,0 giây khi giấu địa chỉ nội bộ và 3,8 giây khi chỉ có IPv6 (đi qua IPv6 công khai). Chỉ có IPv4 công khai thì báo `NoWay` đúng như thiết kế, vì bộ định tuyến ở đây không có hairpin |
| Ba tiến trình .NET, STUN và ntfy thật, chủ phòng bị giết ngang | 10 giây sau hai khách biết mất chủ phòng, 6,4 giây nữa người đầu hàng mở lại phòng với cùng mã, người kia chỉ dùng mã mà tìm ra và về đúng ghế: khoảng 21 giây từ lúc chủ phòng chết |
| `NtfyMailbox` chạy bằng Mono của Unity, máy chủ giả trên máy này (HTTP, không TLS) | Tin bị chia hai mảnh vẫn tới sau khoảng 75 ms; đường bị cắt thì tự nối lại sau 2 giây; HTTP 429 và máy chủ không có thì báo hỏng; gửi dồn 40 tin chỉ đi 12; rời phòng là cúp máy ngay |
| Bài QA cho exe | `qa.py host2` (đổi chủ, không Internet), `qa.py code2` (mã phòng và đổi chủ, có Internet) |

Chưa thử: hai đường Internet khác nhau; NAT đối xứng thật; HTTPS từ trong exe của game (`code2` sẽ thử).

## 9. Việc còn lại
1. Thử hai máy tính thật qua Wi-Fi và qua VPN. Trong Unity và trong exe đã chạy, đo sáu tiến trình trên một máy: 8,4 KB/s xuống mỗi máy khách.
2. Trễ đi về trên khoảng 100 ms vượt trần 250 ms (hình 100 ms, hàng đợi lệnh 50 ms), phần dư không được bù. Cú xô chưa bù trễ.
3. Độ giật và tản đạn tính riêng ở mỗi bên, nên vết đạn trên hình có thể lệch nhẹ so với phát bắn thật.
4. Vào giữa trận: nhạc đợt lớn đúng lại từ đợt sau.
5. Trạm trung chuyển cho hai bộ định tuyến chặn nhau (mục 8.5). Mời bạn bè qua Steam: Steam Networking Sockets qua `ITransport`, cần App ID (`docs/team/first-playable/09-phat-hanh-steam.md` mục 5.4).
6. Thử mã phòng với hai đường Internet thật khác nhau, có cả mạng di động.
