STREET SẴN SÀNG GỘP
# Tiếng chân theo mặt nền, nền phố từng khu (đã ở `.tmp/ws/run`, 02:24 ngày 2026-12-27)
Bản trước khi sửa: `.tmp/audio-work/before-street/scripts.tar`. Chạy lại phần sửa mã: `python -I -X utf8 .tmp/audio-work/street/wire.py <.../GameZombie>` (chỉ chạy trên cây chưa sửa; `new/` là bốn tệp mới).

## Tệp
- Mới (kèm .meta GUID cố định): `Client/Audio/LevelSound.cs`, `Editor/LevelSoundBuilder.cs`, `Editor/AssemblyInfo.cs` (cho test thấy phần dựng cảnh), `Tests/EditMode/StreetSoundTests.cs`.
- Sửa: `Client/Audio/{AudioLibrary,MatchAudio,AmbienceZones,SurvivorAudio,ZombieAudio,CombatAudio}.cs`, `Client/Vfx/SurfaceTag.cs` (`Of` thành internal), `Editor/{AudioBuilder,StageBuilder,LevelBuilder}.cs`.
- 55 clip, 76,7 MB wav (`tools/audio/street.py`); `AMB_Alley/Market/Station_Night_Loop` ghi đè bản cũ, giữ GUID cũ. Sổ đã ghi.

## BẮT BUỘC sau khi gộp
1. `AudioBuilder.Build`: `CFG_Audio.asset` chưa có 15 tiếng mới. Thiếu bước này `AudioLibrary.Get` ném lỗi khi vào trận.
2. Dựng lại các cảnh chặng và `Level_M1` (`StageBuilder`, `LevelBuilder`): chúng gắn `LevelSound`. Thiếu thì chỉ mất: mọi nơi nghe như hẻm, bước chân bê tông.
Không động tệp nào trong băm ánh sáng (`EnvBake.SharedSources` và `Pieces/*`), nên không phải nướng lại.

## Cách chạy
- Khu, gạch men: đọc `LevelPlan` từng mảnh (P01 hẻm, P02 chợ, P03 bến, P04 xóm trọ, P05 phố quán; trong nhà là `InteriorDark` và gạch). Vũng nước: đọc từ lưới `Puddles *`. Tôn/sắt: chỉ khi chân cao hơn 25 cm trên vật có `SurfaceKind.Metal`; mặt đất các cảnh hiện không có chỗ nào lát sắt.
- Ngách cụt và khe cửa không thuộc khu nào: giữ nền đang nghe.
- Tiếng lẻ mỗi 12–30 s, theo khu, có hướng, không lặp liền; im khi cao trào và khi giữ chỗ. Cục nóng, đèn ống, quạt trong phòng trọ kêu đúng chỗ đặt (tối đa 4 cái gần nhất).
- C04: bước chân còn 40 %. C05: súng còn 45 %. Chỉ là âm lượng, luật không đổi.

## Đã kiểm / chưa
- `StreetSoundTests` 5/5 ngoài Unity (có đi hết khu của 6 cảnh). Biên dịch Editor + TestsEdit 0 lỗi. Đỉnh thật ≤ −8,6 dBTP, đầu/cuối tệp ≤ 0,0002, điểm nối vòng lặp 0 lỗi; chân −24, zombie −26, nền −27 dBFS như thang cũ.
- CHƯA: chạy trong Unity, đo bản trộn thật, người nghe. Tiếng tổng hợp cần nghe trước nhất: chó, tắc kè, xe máy xa. Loa hỏng có thể lẫn với Kẹo Kéo: nếu lẫn, bỏ dòng `BrokenSpeaker` trong `AmbienceZones.Rare`.

## Sáu câu sửa lời (03:10)
- Đã đổi `say` + `text` trong `tools/audio/voice/lines.json`, đọc lại, chép vào `.tmp/ws/run/Assets/GameZombie/Audio/Voice`. GUID giữ nguyên.
- Hai câu tôi phải rút ngắn thêm vì trần 1,6 giây / 6 tiếng khi đang đánh: VO_S1_SeeGuard_01 "Suỵt! Ông gác kìa. Đi nhẹ." (bỏ "thôi"); VO_S6_SeeMannequin_01 "Trời, ma-nơ-canh! Nhìn nó!" (thay "Đừng rời mắt!").
- Máy nghe: BossLure 100 %, HordeComing_02 100 %, BossShoot 100 %, SeeMannequin 83 %, QuietNow_01 (S4) 80 %, SeeGuard 67 % (chỉ sai "Suỵt" thành "xuy", "kìa" thành "kia"). Chưa có người nghe.
- Đọc lại thêm 1 câu: VO_S5_QuietNow_01 dùng lần đọc 2 (83 %).
- `Bark` ngoài Unity: 39 đạt, 0 hỏng, 4 cần Unity. `VoiceBank`: 6 đạt, 0 hỏng, 7 cần Unity (nạp `lines.json` bằng JsonUtility), gồm cả các phép kiểm danh sách câu. Chạy 7 phép đó khi gộp.
- Bản thử dùng DLL biên dịch lúc 02:24. Biên dịch lại cây `run` lúc 03:11: Editor + TestsEdit 0 lỗi.

GIỌNG CHỐT
