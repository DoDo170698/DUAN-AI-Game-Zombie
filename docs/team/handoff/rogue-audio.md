ROGUE AUDIO SẴN SÀNG GỘP
# Âm thanh roguelite, ghế (e), trong `.tmp/ws/rogue-gfx` (gốc `.tmp/ws/base-rogue-gfx`)
Tệp mới (kèm .meta GUID cố định): `Scripts/Client/Audio/{SpecialAudio,CardAudio}.cs`, `Tests/EditMode/SpecialAudioTests.cs`, `Audio/Specials/`, 22 clip ở `Audio/{Specials,Survivors,World,UI}`.
Tệp sửa: `Client/Audio/{AudioLibrary,AudioPool,ZombieAudio,CombatAudio,SurvivorAudio,WorldAudio,MatchAudio}.cs`, `Editor/AudioBuilder.cs`, `Config/CFG_Audio.asset` (103 tiếng, 191 clip, dựng bằng Unity).
Sổ: 22 dòng "Tự làm" đã vào `THIRD_PARTY_ASSETS.md` bản chính; `check-ledger` ĐẠT. Trước khi gộp clip, bộ kiểm trong Unity chỉ cảnh báo các dòng này.
- 14 `AudioCue` ở cuối enum, đúng tên và thứ tự hợp đồng. Giới hạn nguồn phát giữ nguyên; ưu tiên khiến tiếng bầy thường bị cướp trước.
- Thở mũ: hai con gần nhất, đổi con khi gần hơn 3 m. Nhạc Kẹo Kéo: tắt khi loa nổ (rít, 1 s sau loa tắt dần, `Music` −4 dB 1 s) hoặc khi chết.
- Bước Ma-nơ-canh tính theo quãng đường thật 2,6 m; bị đẩy hoặc bị nhìn trước 0,4 s thì tiếng báo đòn ngắt. Nhắm vào mình thì cũng hạ `Guns` như đòn thường.
- Con đặc biệt: không rên, không gầm phát hiện, không kêu đau, không vào `Crowd`. Chỉ Nón Bảo Hiểm có bước chân thường. Đạn vào đầu còn mũ chỉ kêu "cốp", không báo trúng đầu.
- Chia thẻ nghe theo `Offer.Number` (đổi lá không có sự kiện), không theo `CardTurnGranted`: lá của mình và của đội ra cùng lúc chỉ kêu một lần.
- Ngoài bảng đã duyệt: đạn trúng loa kêu kim loại (`ImpactMetal`), trúng vỏ Ma-nơ-canh kêu `ImpactConcrete`; Ma-nơ-canh chết kêu tiếng nứt.
## KETQUA
- `SpecialAudioTests` 11/11. EditMode toàn bộ 536/544; 8 hỏng không thuộc âm thanh: sổ của mô hình đặc biệt (1), `CardOfferTests.RT03` (1), `LevelRogueTests` scene chưa dựng lại (5), `NetTests` gói `SurvivorStats` (1). 191/191 wav có dòng sổ.
- PlayMode: `InterfaceFlowTests` 0/11, lỗi ở `ZombieRenderer.Allocate:136` và `CombatVfx.CreateFlash:459`, không có âm thanh trong vết lỗi. Nghĩa là `AFullHordeStaysInsideTheVoiceLimits` CHƯA đạt lần nào với mã này; `PresentationIsolationTests` không khởi động được (mất kết nối Package Manager). Hai bộ này phải chạy lại sau khi gộp.
- `CFG_Audio.asset`: chép sang là dùng được, 191/191 GUID clip khớp `.meta`; phải chép clip kèm `.meta`. Không cần bước riêng: `ProjectBuilder.BuildAll` (trong `tools\full-build.cmd`) gọi `AudioBuilder.Build` và sinh lại. Dựng riêng: `tools\unity-batch.cmd audio -quit -executeMethod GameZombie.Editor.AudioBuilder.Build`.
Chưa kiểm: chưa có người nghe; chưa chạy với `Sim/Specials` thật trong một trận; chưa đo bản trộn.
