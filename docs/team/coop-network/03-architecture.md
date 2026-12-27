# Kiến trúc mạng co-op (M2): nền không phụ thuộc thư viện

Mã ở `Assets/GameZombie/Scripts/Net` (`GameZombie.Net`), test ở `Tests/EditMode/Net`. Có phòng chờ và giao diện (M2b). Đã chạy trong Unity và trong exe, kể cả sáu tiến trình trên một máy; chưa thử hai máy tính khác nhau. Bổ sung cho `docs/team/first-playable/03-architecture.md` mục 8.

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
| N12 | `ITransport` tự viết trên UDP (`UdpTransport`) cho cùng máy và mạng LAN; Steam Networking Sockets thay vào khi ra internet | Chạy đo được ngoài Unity, không thêm gói. Unity Transport vẫn cắm được vào cùng interface nhưng chưa đem lại gì thêm |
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
| Đoán vé | 64 bit ngẫu nhiên; mỗi người chỉ nhận vé của mình |

UDP này **không mã hóa**: người đứng giữa đường truyền đọc và sửa được gói. Dùng trong mạng nội bộ và VPN; mở cổng ra Internet thì người chơi tự chịu rủi ro đó. Chủ phòng có nút "Mời ra" cạnh tên từng người; ai bị mời ra chỉ vào lại được khi phòng chơi xong.

## 6. Phòng và cờ (M2b)
`RoomHost` và `RoomClient` giữ một đường truyền từ phòng chờ qua mọi trận. Máy khách gửi Enter lặp lại (tên, súng, sẵn sàng, vé; 0,5 giây một lần ở phòng chờ, 1 giây trong trận); chủ phòng trả lời bằng cả phòng. Không gói nào phải tới đúng lượt.

| Loại | Chiều | Nội dung |
|---|---|---|
| Enter | khách → chủ | phiên bản, băm luật chơi, vé, tên, súng, sẵn sàng, dấu giờ (đo trễ đi về); từ 5.5 thêm ghế muốn ngồi (nghề) và lá nghề muốn lấy |
| Room | chủ → khách | pha (phòng chờ/trận), số thứ tự trận, sáu chỗ (bot, người, mất kết nối; tên; súng; sẵn sàng), chỗ và vé của người nhận. Từ 5.5 mỗi chỗ có người thì kèm mã người 16 bit: vào lại bằng vé cũ vẫn giữ mã, nên tắt tiếng đi theo người chứ không theo tên; và lá nghề của từng ghế, một bit "Báo trước lâu hơn" cho cả phòng |
| Bye | hai chiều | rời phòng, đóng phòng (gửi 3 lần) |
| Query, RoomInfo | người lạ ↔ chủ | tìm phòng, trên **cùng cổng** với trận (27015), nên chỉ cần mở một cổng |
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
| `-gz-join <ip[:cổng]>`, `-gz-name <tên>` | vào phòng; tên cho lần chạy này |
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

## 8. Việc còn lại
1. Thử hai máy tính thật qua Wi-Fi và qua VPN. Trong Unity và trong exe đã chạy, đo sáu tiến trình trên một máy: 8,4 KB/s xuống mỗi máy khách.
2. Trễ đi về trên khoảng 100 ms vượt trần 250 ms (hình 100 ms, hàng đợi lệnh 50 ms), phần dư không được bù. Cú xô chưa bù trễ.
3. Độ giật và tản đạn tính riêng ở mỗi bên, nên vết đạn trên hình có thể lệch nhẹ so với phát bắn thật.
4. Vào giữa trận: nhạc đợt lớn đúng lại từ đợt sau.
5. Đổi chủ phòng: chưa làm, chủ phòng thoát thì trận kết thúc. Mời người ra và chọn nhân vật (qua nghề) đã có ở 5.5.
6. Mời bạn bè, xuyên NAT, mã hóa: Steam Networking Sockets qua `ITransport`, cần App ID (`docs/team/first-playable/09-phat-hanh-steam.md` mục 5.4).
