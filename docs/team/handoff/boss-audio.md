BOSS AUDIO SẴN SÀNG GỘP
# Tiếng trùm, trong `.tmp/ws/run` (bản trước khi sửa: `.tmp/audio-work/before-boss-wire/`)
Tệp mới (kèm .meta GUID cố định): `Scripts/Client/Audio/{BossAudio,BossFight}.cs`, `Tests/EditMode/BossAudioTests.cs`, `Tests/EditMode/Support/Night.cs` (tách từ `SpecialAudioTests`), 22 clip ở `Audio/{Specials,World,UI,Music}`.
Tệp sửa: `Client/Audio/{AudioLibrary,MatchAudio,MusicDirector,SpecialAudio,ZombieAudio,CombatAudio,SurvivorAudio,WorldAudio}.cs`, `Editor/AudioBuilder.cs`, `Config/CFG_Audio.asset`, `Tests/EditMode/SpecialAudioTests.cs`.
`CFG_Audio.asset` sửa tay: 120 tiếng, 213 clip, GUID khớp .meta, đã có `Land` = 1. `AudioBuilder.Build` sinh lại cùng nội dung; phải chép clip kèm .meta. Sổ: đủ dòng.

## Cách chạy
- `BossFight` (thuần, không cần Unity): bắt đầu, số loa vỡ, kết thúc; chỉ đi tới. Đọc cả sự kiện lẫn `IBossView`, nên người vào giữa trận nghe đúng số lớp.
- Nhạc: ba lớp `PlayScheduled` cùng mốc ở ô nhịp kế của nhạc trận (trễ tối đa khoảng 2,7 s sau `BossArrived`). `Param` 1, 2, 3 tắt L3, L2, L1 trong 0,35 s. Nhạc trận về 0 trong 1 s, im tới `Boarding`. Trùm chết hoặc `MatchEnded`: tắt dần rồi `Stop`.
- Lặp qua mạng: `EventEcho` bỏ sự kiện từ `BossArrived` trở đi nếu trùng loại, tick, Actor, Target. Loại cũ không bị lọc.
- Khựng: tiếng 8 s dừng khi vỡ loa, trùm chết, hoặc `Act` rời `Shorted`. Bước trùm mỗi 2 m đi thật. Vòng tắt đọc từ `Powered` sang `Cooling`/`Ready`.
- Ông Gác: tiếng dép và chìa khóa chỉ khi đi thật; `GuardWhistleEnded` `Param` 1 hoặc chết giữa hơi thì tiếng ngắt còi.
- Dấu: của mình luôn kêu; của đồng đội chỉ khi `Param2` = 1, nhỏ một nửa.

## Tôi thêm ngoài yêu cầu (bỏ được)
- Nhạc trùm xuống 40% khi khựng; báo sóng hạ `Music` 5 dB, và hạ `Guns` nếu trùm trong 10 m.
- `BossChorus` dùng `HordeHowl` thay `StingerHorde` như ghi chú trước: stinger khác nhịp nhạc trùm. Nếu T cũng phát `HordeWarning` cho điệp khúc thì sẽ kêu hai lần: báo tôi.
- `WorldAudio`: trận có trùm thì không còi bộ đàm, và xe vào bến khi trùm chết. Trước đó `PhaseTimeLeft` = 0 sẽ làm xe tới ngay lúc gọi bộ đàm.
- Bấm giữ công tắc vòng có tiếng gạt.

## T và G cần giữ
- `BossSpeakerBroken.Param` = số loa đã vỡ tính cả loa này (1..3); `BossState.Stage` tăng sau khi vỡ.
- Sau khi trùm chết, `Act` là `Dying` hoặc `None`, không quay lại `Roaming`. `ZombieKilled` của trùm phát khi thân còn trong `ISpecialView` hoặc cùng tick.
- `Position` của sự kiện trùm là chân trùm; của `LidRang` là điểm rơi.

## So phổ còi Ông Gác (đã hạ còi từ 1,8 xuống 1,3 kHz vì bản đầu chỉ cách tiếng rít 4,5 dB)
| Tiếng | Cao độ mạnh nhất | Dài | Rung | Cách còi Ông Gác |
|---|---|---|---|---|
| Còi Ông Gác | 1.307 Hz | 1,5 s một hơi | sâu 12 dB, 15-24 Hz | |
| Còi người chơi (3 bản) | 2.367-2.479 Hz | 0,56-0,64 s, nhiều hơi | 30-37 Hz | 8,5-8,7 dB |
| Rít Kẹo Kéo | 1.623 Hz, trượt xuống | 1,1 s | không | 7,4 dB |

## KETQUA
- `csc-ws.sh` Editor, TestsEdit, TestsPlay: 0 lỗi (TestsEdit biên dịch lại sau lần đổi clip cuối). `check.py`: 22 tệp, 0 lỗi.
- `BossFightTests` 4/4 chạy ngoài Unity.
- CHƯA chạy: `BossAudioTests` (11), `SpecialAudioTests` (11, vừa tách `Night`), PlayMode: đều cần Unity. Chưa có người nghe, chưa chạy với `BossSystem` thật.
