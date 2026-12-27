# 5.4 ÂM THANH: Câu Điện (Cable), Gánh (Porter), thẻ Đ4 "Kẻng Báo", Đ6 "Loa Mồi"

Ghi 13:27, 27/12, thay bản 12:36. Clip: XONG (31 tệp mới, 16 tiếng). Mã hai con: ĐÃ NỐI trong `.tmp/ws/spec`. Hai tiếng thẻ: `cards-b` đã xong mã với tiếng tạm; đổi sang tiếng thật bằng MỘT lệnh sau khi gộp (mục 1).
CHƯA AI NGHE. Chưa chạy trong Unity hay trong trận nào.

## 1. Hai tiếng thẻ
Tên `AudioCue`, thêm ở CUỐI enum (gộp với `spec` thì đứng sau `BasketBreak`): `AlarmGong, LureMusic`. Hai dòng cho `AudioBuilder` (cạnh nhóm World):
```csharp
yield return R(AudioCue.AlarmGong, "World/SFX_Alarm_Gong", world, free, 22f, 220f, 1f, 6, 0.01f);
yield return R(AudioCue.LureMusic, "World/SFX_Lure_Music", world, free, 12f, 90f, 0.8f, 14, 0f);
```
Clip + `.meta` ở `.tmp/audio/special/54/Assets/GameZombie/Audio/World/`: chép CÙNG LÚC với hai dòng trên, thiếu một bên thì `AudioBuilder.Build` báo lỗi.

**Người gộp chạy một lệnh, sau khi đã gộp `spec` với `cards-b`:** `python -X utf8 -I .tmp/audio-work/cards-wire54.py <gốc GameZombie của bản gộp>`. Nó sửa `AudioLibrary`, `AudioBuilder`, `WorldAudio`, `AudioPool.Betrays`, dòng cuối của phép thử thứ tự enum, và chép `CardSoundTests.cs` + `.meta`; dừng mà không ghi gì nếu chỗ cần sửa đã đổi. Ghế thẻ không phải làm gì thêm. Tôi KHÔNG sửa cây `cards-b`.
- **Kẻng** (2 bản, 5 s): ba tiếng rời rồi dồn nhanh dần, im trước tiếng hú của đợt (3 s cuối). Thay `LidRing` gõ ba lần trong `WorldAudio.Bell`. Phát một lần cho MỖI hướng, đặt đúng `e.Position` (bản tạm chỉ phát ở `Param == 0`, có 2-3 hướng thì người nghe tưởng chỉ có một); nhiều hướng thì cách nhau 0,35 s, hướng sau nhỏ hơn (0,6). Đừng kéo về cách tai 6 m: gần hơn 22 m là nó kêu hết cỡ suốt 5 giây.
- **Loa** (12,0 s + đuôi 0,6 s): có sẵn tiếng bật công tắc ở đầu và tiếng yếu dần rồi tắt ở cuối, nên bỏ `KeoKeoScreech` lúc `HornStarted`. Phát theo trạng thái `Horn == Playing` chứ không theo sự kiện: người vào giữa chừng nghe đúng đoạn còn lại, trận cố thủ hết sớm thì nhạc tắt theo. Đổi `hornSeconds` khác 12 thì phải dựng lại clip.
- D4 "nghe con đặc biệt xa hơn": script thêm `CableHum` và `PorterStep` vào `AudioPool.Betrays`, có phép thử giữ.

## 2. Cho người gộp
1. Chép cả `.tmp/audio/special/54/Assets/GameZombie/Audio/` (31 `.wav` + 31 `.meta`, 5,1 MB, GUID không trùng `Assets/` hiện có) và `tools/audio/special.py` (đã sẵn trong dự án chính).
2. Mã đã nằm trong `spec`, 8 tệp: `Client/Audio/{AudioLibrary,SpecialAudio,CombatAudio,SurvivorAudio,ZombieAudio,MatchAudio}.cs`, `Editor/AudioBuilder.cs`, `Tests/EditMode/SpecialAudioTests.cs`. Dựng lại từ bản 5.3: `python -X utf8 -I .tmp/audio-work/wire54.py <gốc GameZombie>` (dừng nếu chỗ cần sửa đã đổi; đã đối chiếu ra đúng từng byte như `spec`).
3. BẮT BUỘC chạy `AudioBuilder.Build` sau khi gộp: `CFG_Audio` cũ chưa có tiếng mới, thiếu là báo "No sound for ...".
4. Sau khi gộp mã, chạy `cards-wire54.py` (mục 1). Hai tiếng thẻ phải đứng SAU `BasketBreak` trong enum.
5. Đã gộp thử `spec` và `cards-b` (13:26, bản nháp `.tmp/ws/audio54`, chỉ có mã): tệp âm thanh không xung đột. Hai chỗ xung đột không thuộc âm thanh: `Net/EventStream.cs` (hai cách tính `TypeCount`, lấy cách của `cards-b`) và `Sim/Core/GameplayEvent.cs` (thiếu dấu phẩy sau `SurvivorThrown`).
6. `SpecialAudio.PorterStride` = 1,3 m mỗi tiếng kẽo kẹt (0,5 s ở 2,6 m/s). Có hoạt ảnh đi của Gánh thì chỉnh cho trùng nhịp chân.

## 3. Bảng tiếng
"/nền" = mức tính từ tệp ở khoảng cách phải nghe ra, so với nền -39 dB; chưa tính tường che, chưa nghe tai. "Cùng lúc" = số giọng tối đa của tiếng đó. Bể 44 giọng; nhóm ZombieVoice tối đa 8, Impacts 6.

| `AudioCue` | Clip (số bản) | Bus / nhóm | min/max m | Âm lượng | Ưu tiên | Cùng lúc | Nghe ra ở | /nền dB | Khi nào phát |
|---|---|---|---|---|---|---|---|---|---|
| CableHum | Cable_Hum_Loop, 9 s (1) | Zombies / Free | 9/55 | 0,8 | 48 | 2 (hai con gần nhất) | 28 m | +4,8 | còn sống và chưa `Dying` |
| CableCharge | Cable_Charge, 1,2 s (1) | Zombies / Free | 14/75 | 1 | 4 | 1 mỗi con | 25 m | +17,2 | `SpecialWindup`, Param2 = 0 |
| CableFizzle | Cable_Fizzle (1) | Zombies / ZombieVoice | 8/45 | 0,8 | 50 | 1 mỗi con | 12 m | +11,6 | bị đẩy lúc nạp (tiếng nạp tắt ngay trong khung hình đó), hoặc nạp xong mà không trúng ai: báo là đẩy đúng, chạy kịp |
| CableShock | Cable_Shock (2) | Zombies / ZombieVoice | 12/80 | 1 | 12 | 1 mỗi con | 30 m | +16,1 | `ShockArc` Param = 0 |
| CableJump | Cable_Jump (3) | Zombies / ZombieVoice | 8/60 | 0,9 | 25 | 5; lần phóng cuối 6 | 20 m | +12,3 | `ShockArc` Param > 0, cách nhau 50 ms, đặt ở người nhận |
| CableShocked | Cable_Shocked (2) | Voices / Free, 2D | - | 0,8 | 15 | 1 | chính mình | +19,1 | `ShockArc` trúng người chơi |
| CableDying | Cable_Dying, 0,6 s (1) | Zombies / Free | 12/60 | 1 | 5 | 1 mỗi con | 15 m | +19,7 | `SpecialWindup`, Param2 = 1; tắt tiếng rè và tiếng nạp |
| CableBurst | Cable_Burst (2) | Zombies / ZombieVoice | 14/90 | 1 | 10 | 1 mỗi con | 30 m | +18,9 | `ShockBurst` |
| PorterStep | Porter_Step, kẽo kẹt (4) | Zombies / ZombieVoice | 9/50 | 1 | 46 | 1-2 | 25 m | +11,2 | mỗi 1,3 m đi thật, tới khi `Broken` |
| PorterWindup | Porter_Windup, 0,66 s (1) | Zombies / Free | 10/50 | 1 | 5 | 1 | 12 m | +20,0 | `SpecialWindup`; tắt nếu vỡ nốt thúng cuối |
| PorterSweep | Porter_Sweep (2) | Zombies / ZombieVoice | 10/50 | 1 | 15 | 1 | 12 m | +19,9 | `PorterSweep` |
| PorterHit | Porter_Hit (2) | Impacts | 6/45 | 1 | 30 | tới 6 | 15 m | +13,5 | `SurvivorThrown`; 0,35 s sau là tiếng `Land` ở chỗ rơi thật |
| BasketHit | Basket_Hit (3) | Impacts | 6/60 | 1 | 60 | 2 mỗi người bắn mỗi khung hình | 25 m | +7,0 | `SpecialPartHit` của Gánh |
| BasketBreak | Basket_Break (3) | Impacts | 8/65 | 1 | 35 | 2 | 30 m | +9,0 | `SpecialPartBroken`, từng thúng |
| AlarmGong | Alarm_Gong, 5 s (2) | World / Free | 22/220 | 1 | 6 | 1 mỗi hướng (tới 3) | 60 m | +11,9 | ghế thẻ nối |
| LureMusic | Lure_Music, 12,6 s (1) | World / Free | 12/90 | 0,8 | 14 | 1 | 35 m | +9,4 | ghế thẻ nối |

- Tiếng người bị giật, bị hất: không làm mới, `SurvivorDamaged` đã phát tiếng đau. Hạnh và Linh vẫn chỉ có tiếng thở.
- Câu Điện nạp đòn không kèm tiếng gầm `ZombieAttack`, để tiếng nạp không bị che. Gánh mất cả hai thúng thì đi tiếng chân zombie thường.
- Ai trong 12 m quanh Câu Điện đang nạp (5 m với Gánh) được hạ tiếng súng của mình như khi bị nhắm.
- Máy khách nghe tiếng báo đòn ngay khi gói tới, trước hình khoảng 0,1 s. Tiếng giật lúc chết đã nhớ con nào đang chết, nên tiếng rè không bật lại trong lúc hình còn trễ.
- Nhạc loa Đ6: 138 nhịp/phút, Rê thứ, kèn giả trên tiếng "đonk" lệch phách, tự viết. Đã bỏ một nét đầu vì nghe trên giấy giống một câu quen; chưa đối chiếu với kho bài hát nào.

## 4. Số đo
- Tiếng rè, làm lại so với bản 12:36: bản cũ gần như một nốt 100 Hz đều, dễ chìm và lẫn với tiếng đèn ống. Nay là 10 cơn rè không đều. Ở 28 m, bốn dải nổi nhất hơn nền ngõ 15,2 dB (cũ 6,0), nền mưa 8,2, nền bầy 10,8. Khác đèn ống 8,0 dB về phổ (cũ 3,3).
- Bước Ma-nơ-canh ở 8 / 15 / 25 m, mức nổi trên phần còn lại (dB):

| Phần còn lại | 8 m | 15 m | 25 m |
|---|---|---|---|
| chỉ nền | 28,4 | 24,9 | 20,5 |
| hai Câu Điện cách tai 4 và 6 m | 27,1 | 23,6 | 19,2 |
| như trên, đúng đỉnh cơn rè | 25,4 | 21,8 | 17,4 |
| loa Đ6 cách 6 m | 9,9 | 6,3 | 1,9 |
| Kẹo Kéo cách 14 m (đã có trong game) | 9,5 | 5,9 | 1,5 |

  Tiếng rè lấy mất nhiều nhất khoảng 3 dB. Loa Đ6 đặt sát người thì che bước ở 25 m, ngang mức Kẹo Kéo hiện nay, trong 12 giây.
- Tiếng nạp ở 10 m, giữa 24 zombie cách 6 m: nổi +9,9 / +14,1 / +16,5 / +18,8 / +22,9 dB ở 0 / 0,2 / 0,4 / 0,6 / 0,9 s. Cùng lúc chính mình xả súng trường: +13,3 tới +21,5 dB (đã tính hạ súng 4 dB).
- Phổ gần nhau dưới 3 dB, chỉ khác nhịp nên cần tai người: Dying / BasketBreak 2,6; Fizzle / PorterWindup 2,9; Shock / Jump 2,7; Burst / BasketBreak 2,7; Burst / PorterHit 2,8.

## 5. Đã kiểm
- `check.py .tmp/audio/special/clips` (chạy lại 13:05): 53 tệp, 0 lỗi (đỉnh, độ to, đầu cuối, vòng lặp). Hai đầu mọi clip mới không quá -90 dBFS nên không lụp bụp; tiếng rè là vòng lặp, mối nối liền.
- Biên dịch `spec` (13:15): 7 assembly, 0 lỗi. `SpecialAudioTests` chạy ngoài Unity với `AudioSource` giả (`bash .tmp/audio-work/harness54/run.sh spec`): 24 đạt, 0 hỏng, 14 phép mới. Phá thử ba chỗ (nhớ con đang chết, xét `PhaseLeft`, giãn 50 ms) thì phép tương ứng hỏng đúng. Kiểm logic gọi tiếng, không kiểm tiếng thật.
- Biên dịch bản nháp `spec` + `cards-b` + hai tiếng thẻ (13:26): 7 assembly, 0 lỗi; phép thử 31 đạt, 0 hỏng, trong đó 6 ca của `CardSoundTests` (`bash .tmp/audio-work/harness54c/run.sh audio54`).
- Đã đọc đối chiếu với `CableAbility` và `PorterAbility` thật của ghế T (13:14): thứ tự sự kiện khớp. Từ đó mới thêm tiếng xì khi nạp mà không trúng ai.
- KHÔNG chạy: Unity, `EverySpecialSoundHasItsClips` (cần Unity và `CFG_Audio` mới), `AudioBuilder.Build`, trận thật, mô phỏng thật có nối tiếng.

## 6. Chưa ai nghe
Nghe thử: `.tmp/audio/special/special-preview.wav` (dựng lại 13:07; mỗi tiếng ở xa rồi 6 m, trên nền ngõ và bầy). Câu Điện 1:37 - 2:33, Gánh 2:33 - 3:16, mình bị giật 3:16, Kẻng 3:20 (60 m) và 3:31 (6 m), Loa 3:43 (35 m) và 3:57 (6 m).
Nghe trước nhất: tiếng nạp có đủ báo "tản ra" không (1:54); tiếng rè nghe lâu có mệt không (1:37); kẽo kẹt có ra đòn gánh tre không (2:33); bị giật có quá to không (3:16); kẻng có ra kẻng xóm không, 5 giây có dài không (3:20); nhạc loa có giống bài nào có thật không (3:57).

## Sơ suất
13:14: một lệnh so tệp của tôi ghi nhầm vào `/tmp`, đè `C:\Users\<tài-khoản>\AppData\Local\Temp\d.txt` thành 0 byte. Tệp có từ 22/12, không phải của tôi, không rõ nội dung cũ, và tôi không có bản sao để trả lại. Tôi để nguyên, không xóa. Cạnh nó có `a`, `b`, `q.txt`... cùng kiểu, tạo trong mấy ngày đó, nên có lẽ là tệp nháp của một phiên trước; chưa xác nhận.

## 7. Dòng sổ giấy phép dự thảo (bảng "Tự làm", CHƯA ghi vào `THIRD_PARTY_ASSETS.md`)
| Assets/GameZombie/Audio/Specials/SFX_Basket_Break_01.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Basket_Break_02.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Basket_Break_03.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Basket_Hit_01.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Basket_Hit_02.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Basket_Hit_03.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Burst_01.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Burst_02.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Charge.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Dying.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Fizzle.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Hum_Loop.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Jump_01.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Jump_02.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Jump_03.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Shock_01.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Shock_02.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Shocked_01.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Cable_Shocked_02.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Porter_Hit_01.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Porter_Hit_02.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Porter_Step_01.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Porter_Step_02.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Porter_Step_03.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Porter_Step_04.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Porter_Sweep_01.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Porter_Sweep_02.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/Specials/SFX_Porter_Windup.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/World/SFX_Alarm_Gong_01.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/World/SFX_Alarm_Gong_02.wav | tools/audio/special.py | 2026-12-27 | Không có mẫu thu; script do Claude viết |
| Assets/GameZombie/Audio/World/SFX_Lure_Music.wav | tools/audio/special.py | 2026-12-27 | Nhạc và âm tổng hợp; giai điệu và script do Claude viết, không mẫu thu |
