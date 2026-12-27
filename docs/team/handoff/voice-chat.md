# VOICE-CHAT SẴN SÀNG GỘP

27/12, 11:10. Người trong phòng nói chuyện được với nhau, nghe theo khoảng cách và hướng. **Chưa chạy lần nào trong Unity hay trong exe**: tiếng 3D, micro thật, hình các màn và test PlayMode đều chưa kiểm.

## Gộp
- Cây `.tmp/ws/voice-chat`, gốc `.tmp/ws/voice-chat-base`.
  `python -X utf8 -I tools/ws-merge.py voice-chat --base .tmp/ws/voice-chat-base --target . --dry-run`
- Gộp thử lúc 11:00 vào dự án chính và vào `.tmp/ws/next`: 41 tệp mới (20 `.cs`, 21 `.meta`), 32 tệp sửa, 0 xung đột, 0 trùng GUID. Bản `rogue-gfx` cũng không đụng tệp nào của tôi.
- Không đổi `Scripts/Sim`, `Scripts/Host`, USS, cảnh, prefab, cấu hình, phím. Không thêm thư viện. Chỉ cần dựng lại player.
- `NetProtocol.Version` 9 → 10: hai máy phải cùng bản dựng. Nhánh khác cũng nâng số này thì lấy số lớn hơn cả hai.

| Tệp mới | Việc |
|---|---|
| `Scripts/Net/Voice/VoiceCodec, VoicePacket, VoiceSender, VoiceStream` | `IVoiceCodec` và IMA ADPCM; gói; cắt tiếng thành gói; bộ đệm chống giật của người nghe |
| `Scripts/Net/Voice/VoiceRelay, RoomHost.Voice` | chủ phòng: ai được nói, ai nghe được ai |
| `Scripts/Net/Voice/SyntheticVoice`, `Scripts/Client/Voice/TestMicrophone, VoiceLog` | tiếng nói giả, micro từ tệp WAV, bảng đo |
| `Scripts/Client/Voice/TeamVoices, SpeechSource, RoomVoices` | tiếng từng người, tắt tiếng, cân độ to; nguồn 3D |
| `Scripts/Client/UI/VoiceSigns, UiText.Voices` | nút micro cạnh tên, dấu "Đồng đội đang nghe bạn", chữ |
| `Tests/…/VoiceToTeamTests, Net/{VoiceLab, VoiceChatTests, RoomTests.Voice, RunNetTests.Voice}, PlayMode/CoopFlowTests.Voice` | test |

Tệp sửa nhiều nhất: `Client/Voice/PlayerVoice.cs`, `Client/Net/RoomFlow.cs`, `Client/UI/GameShell.cs`, `Client/UI/Hud/{VoicePanel,TeamPanel}.cs`, `Client/UI/Screens/{MicrophoneSettings,LobbyScreen,PlayerList}.cs`, `Client/Audio/{MatchAudio,BarkVoices}.cs`, `Net/{RoomHost,RoomClient,NetProtocol,Snapshots}.cs`.

## Luật
| Lúc | Ai nghe | Nghe thế nào |
|---|---|---|
| Đang sống trong trận, kể cả phòng an toàn | Người sống trong tầm tiếng nói (thì thầm 8 m, nói 16 m, hét 28 m, thẻ C02 ×1,5, trần 32 m) | 3D, từ đầu nhân vật. Đồng đội nghe đúng lúc zombie nghe; mở menu thì im |
| Người nói hoặc người nghe đã chết | Người nghe đó, xa bao nhiêu cũng nghe | Bộ đàm: 2D, nhỏ hơn 7 dB, lọc dải. Zombie không nghe |
| Phòng chờ, đang tải, kết quả | Cả phòng | 2D |
| Chơi một mình, hoặc phòng chưa có ai khác | Không ai | Không tạo gói nào |

- Hai khóa mới trong `settings.json`: `voiceToTeam` (mặc định tắt; tắt micro thì nó tự tắt theo), `voiceVolume` (100).
- Tắt công tắc, tắt micro, chuyển sang cửa sổ khác, rời phòng: ngừng gửi ngay trong khung đó.
- Chủ phòng không gửi cho người ngoài tầm (+4 m lề). Đường của ai đang mất quá 25 % trạng thái trận thì tạm không nhận tiếng.
- Tắt tiếng từng người: theo tên, chỉ trên máy mình, tới khi rời phòng.
- Khi nghe đồng đội nói: nhạc nhỏ đi 3,5 dB, mưa lùi lại. Nhân vật im lời thoại có sẵn khi người điều khiển đang nói.

**Khác quyết định của lead, có lý do:** (1) tầm gửi theo độ to của câu nói chứ không cố định 32 m, để người ngoài tầm không nhận được tiếng thì thầm; (2) bộ đệm 60–200 ms thay vì 80–120, vì đường êm chỉ cần 60; (3) phòng chỉ có mình thì không gửi.

## Gói tiếng nói (loại 11, 335 byte, 25 gói/giây)
| Byte | Nội dung |
|---|---|
| 0 | loại |
| 1 | ghế (bit 0–2), thân đang ở (3–5), cách nghe (6–7: gần, bộ đàm, phòng) |
| 2 | lượt mở micro (0–2), codec (3–5), hai bit cuối bằng 0 |
| 3–4, 5–6 | số thứ tự; giờ bắt đầu, đơn vị 20 ms, đếm cả lúc im |
| 7 | độ to, cùng thang với `SurvivorCommand.Voice` |
| 8–330 | 40 ms ADPCM: bộ đoán 2 byte, bước 1 byte, 640 mẫu × 4 bit. Mỗi gói tự giải được |
| 331–334 | tổng kiểm |

Khách chỉ điền ghế của mình. Chủ phòng kiểm ghế, độ dài, thứ tự, nhịp (30 gói/giây, dồn tối đa 15), rồi tự ghi thân và cách nghe.

## Tham số dòng lệnh
- `-gz-voice-wav <tệp.wav | synth | synth:-40>`: thay micro bằng tệp WAV 16 bit hoặc tiếng nói tổng hợp (số là dB). Luôn mở, cả phòng nghe được, bất kể cài đặt, tiêu điểm cửa sổ và menu. Không dùng chung với `-gz-voice`.
- `-gz-voice-log <tệp.csv>`: mỗi gói nói và mỗi gói phát một dòng. Không có âm thanh, không có tên. Cột: `utc,what,seat,number,manner,loudness,metres,reach,rms,delay,received,lost,late`.

## Đã chạy (ngoài Unity)
- `csc.sh voice-chat`: 7/7 assembly, 0 lỗi (Editor còn 2 cảnh báo cũ).
- `real.sh voice-chat`: `passed 482, failed 11, need the engine 698`. Gốc: `passed 423, failed 11, need the engine 685`; hỏng đúng 11 ca đó.
- `.tmp/voice-chat/run.sh work`: `passed 826, failed 1`. Gốc: `passed 786, failed 1`, cùng một ca (`GateAndRescueTests.RunnerStepsMatchRaises…`).
- Đo cấp phát và giờ chạy: `.tmp/voice-chat/alloc.sh "VC05"`, sau `csc.sh`.

| Tiêu chí | Kết quả |
|---|---|
| VC-01 | SNR 27,0 dB qua đường truyền giả; lời thoại thật của game 22,6–27,0 dB. Mất 5 %, rung 50 ms: bước nhảy lớn nhất 0,018, ngưỡng 0,025 |
| VC-02 | Hai máy giả qua UDP thật: giữa 99–113 ms, 95 % dưới 140 ms. Thêm 50 ms trễ và 5 % mất gói mỗi đầu: giữa 162–164 ms |
| VC-03, 04, 07, 08 | Đạt, đều có test mang tên tiêu chí |
| VC-05 | Không cấp phát. Luồng chính 0,035–0,049 ms mỗi khung khi mình và năm người cùng nói; chủ phòng chuyển tiếp thêm 0,077 ms. Đo bằng .NET 8, Mono của Unity có thể chậm hơn vài lần |
| VC-06 | Mỗi người nói gửi 8,2 KB/s. Chủ phòng, ba trong sáu người nói và đứng gần nhau: tiếng 106 KB/s, tổng 124 KB/s; cả sáu cùng nói: tiếng 205 KB/s. Tính cả tiêu đề UDP/IP thì tiếng nhiều hơn khoảng 8 % |

## Cần chạy trong Unity
- EditMode, lọc `VoiceToTeamTests`, `VoiceChatTests`, `RoomTests`, `RunNetTests`, `InterfaceTests`, `MicrophoneTests`.
- PlayMode, `CoopFlowTests` và `InterfaceFlowTests`. Quan trọng nhất là `CoopFlowTests.AGuestIsHeardFromEverywhereInTheLobbyAndFromHerPlaceInTheMatch`: dùng hệ âm thanh thật, so độ to ở 2 m với 13 m. Ca này hỏng nghĩa là cách lấy hướng và độ xa từ Unity (`SpeechSource`) không chạy như tôi nghĩ; khi đó tự tính độ to từng loa trong `OnAudioFilterRead` thay cho hàng số 1, phần còn lại giữ nguyên.
- Ảnh cần nhìn trong `.tmp/test-results/pictures/`: `coop-lobby-voice`, `coop-match-voice`, `coop-menu-voice`, `voice-team`, `voice-on-air`.
- `-gz-uitour`: `S-02-mic-team`, `H-05-team-speaks`, `H-14-voice-team`, `-team-hears`, `-radio`, `-on-radio`.
- `EverySettingHasARowThatChangesIt` và tour ở bản gốc đã lệch một hàng từ khi có `motionBlur`; bản này sửa luôn.

## Cần chạy bằng exe
Không cần micro. Kịch bản mới chỉ thử với exe giả.
```
bash .tmp/turn.sh <ghế> bash .tmp/voice-chat/exe.sh bench 2 2 60          # hai máy, cả hai nói, tự đo
bash .tmp/turn.sh <ghế> bash .tmp/voice-chat/exe.sh bench 2 2 60 50,5     # đường truyền xấu
RAM_MB=9000 bash .tmp/turn.sh <ghế> bash .tmp/voice-chat/exe.sh bench 6 3 90   # sáu máy, ba người nói
bash .tmp/turn.sh <ghế> bash .tmp/voice-chat/exe.sh play 2 1              # nghe bằng tai: ngồi ở cửa sổ đầu, máy kia nói
```
Thêm `MIX=1` phía trước thì mỗi máy lưu tiếng loa của mình thành WAV. Kết quả ở `.tmp/voice-chat/exe-out/<giờ>`. Hai máy tính khác nhau: thêm `-gz-lan` ở máy chủ phòng và gõ các cờ bằng tay; độ trễ chỉ đo đúng khi hai đồng hồ hệ thống bằng nhau.

Đạt khi: từ miệng tới tai giữa dưới 200 ms; đường êm mất dưới 1 %; độ to giảm theo khoảng cách (nói thường, từ 2 m ra 8 m giảm khoảng 8–10 dB, quá 16 m thì im).

Nghe bằng tai: xoay người thì tiếng đổi bên; đầu và cuối câu không nổ; người chết nghe như bộ đàm; nhạc lùi lại rồi trở về; nhân vật không nói đè lên người; đang gục vẫn hiểu đồng đội nói gì.
Với micro thật: bật công tắc, giữ V nói một câu; thả V giữa câu; đổi thiết bị phát của Windows khi đang nghe; loa ngoài có bị vọng không.

## Chưa làm, giới hạn
- Chưa mã hóa, chưa khử vọng, chưa lọc ồn (chỉ có cổng ồn). Giao diện khuyên đeo tai nghe.
- Chế độ "Luôn mở": bắt đầu nói giữa lúc chính mình đang bắn liên tục thì ngừng bắn mới nghe được; giữ phím V thì không bị.
- Tắt tiếng không được lưu sang lần chơi sau, và người đổi tên thì nghe lại được. Chưa có âm lượng riêng cho từng người.
- `-gz-voice-wav` chỉ đọc WAV PCM 16 bit.

## Câu cần đổi trong tài liệu (tôi chưa sửa tệp nào)
Chỉ đổi khi bản có thoại đã qua QA.

**`docs/team/first-playable/09-phat-hanh-steam.md`**
- Dòng 73, thêm vào cuối: "If you let them, your teammates hear you too, louder when they are near." Dòng 120: "Muốn thì cho đồng đội nghe luôn: gần nghe rõ, xa nghe nhỏ."
- Dòng 103: "Voice chat is optional and off by default. Turn on the microphone, then a separate switch that lets your team hear you. In a room, your voice goes through the host's PC to the players who can hear you. It is not encrypted, and the game does not record it. With the switch off, only a loudness level goes to the host. When you play alone, no sound leaves your PC."
- Dòng 150: "Thoại với đồng đội là tùy chọn, mặc định tắt. Bật micro, rồi bật thêm công tắc riêng cho đồng đội nghe được bạn. Khi ở trong phòng, tiếng bạn đi qua máy chủ phòng tới những người nghe được bạn, chưa mã hóa; game không ghi âm. Không bật công tắc thì chỉ mức to nhỏ tới chủ phòng. Chơi một mình thì không có tiếng nào rời máy."
- Dòng 220 (khảo sát nội dung): "Có chơi mạng, thấy tên do người khác gõ. Có thoại trực tiếp giữa người trong phòng, mặc định tắt, tắt tiếng được từng người, không lọc lời nói. Không chat chữ". Nên xem lại phần phân loại tuổi vì người chơi nay nói chuyện được với nhau.
- Dòng 239: "micro đo độ to và, khi người chơi cho phép, chuyển tiếng tới người trong phòng; không nhận lời nói".
- Dòng 251, cột cuối: "Chỉ khi bật thêm «Đồng đội nghe được tiếng mình» và trong phòng có người khác: tới chủ phòng, rồi tới người nghe được, chưa mã hóa. Không bật thì chỉ một mức to nhỏ tới chủ phòng".
- Dòng 257: "Màn Micro tự đổi câu theo công tắc: `MicPrivacy`, `MicPrivacyCoop` khi tắt; `MicPrivacyTeam`, `MicPrivacyTeamLine` khi bật."
- Dòng 263, thay câu "When you turn it on…": "When you turn it on, the game measures loudness in memory and never saves sound. A separate switch, also off by default, lets your team hear you: while other people are in your room, your voice goes through the host's PC to the players who can hear you." Câu "The game sends…": "The game sends your name, your controls, a loudness level if the microphone is on, and your voice if you turned that switch on."
- Dòng 264, tương ứng: "Khi bạn bật, game đo độ to trong bộ nhớ và không lưu âm thanh. Một công tắc riêng, cũng mặc định tắt, cho đồng đội nghe được bạn: khi trong phòng có người khác, tiếng bạn đi qua máy chủ phòng tới những người nghe được bạn." và "Game gửi tên, thao tác điều khiển, mức to nhỏ nếu bật micro, và tiếng nói nếu bạn bật công tắc đó."

**`.tmp/next51/HUONG-DAN-CHOI.md`**
- Dòng 46: "| V (giữ) | Nói, khi đã bật micro trong Cài đặt |".
- Mục Micro (dòng 167–169):
> Mặc định **tắt**. Bật ở **Cài đặt**, mục **Zombie nghe micro**: **Giữ phím V** hoặc **Luôn mở**, rồi kéo **Ngưỡng** cao hơn tiếng ồn trong phòng. Thì thầm thì zombie trong khoảng 8 m nghe thấy, nói thường 16 m, hét 28 m.
>
> **Nói với đồng đội:** bật thêm **Đồng đội nghe được tiếng mình** (mặc định tắt). Trong trận, đồng đội nghe được bạn ở đúng khoảng cách zombie nghe được; mở menu thì ngừng. Ở phòng chờ thì cả phòng nghe thấy nhau. Người đã chết nói qua bộ đàm, zombie không nghe. Nút micro cạnh tên, ở phòng chờ và trong menu **Esc**, tắt tiếng một người trên máy bạn; **Âm lượng đồng đội nói** chỉnh chung cho mọi người.
>
> Tiếng bạn đi qua máy chủ phòng tới những người nghe được bạn, chưa mã hóa; game không ghi âm. Không bật công tắc này, hoặc chơi một mình, thì không có tiếng nào rời máy. Nên đeo tai nghe để tiếng game và tiếng đồng đội không lọt vào micro.

**`docs/team/coop-network/03-architecture.md`**: bảng loại gói thêm `Voice`, bảng cờ thêm hai cờ trên. **`04-ui-spec.md`** mục 1: thêm công tắc, thanh âm lượng, nhãn "Đội nghe" và "Bộ đàm" ở H14, biểu tượng người đang nói ở H5.
