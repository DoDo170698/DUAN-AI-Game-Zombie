# Góc nhìn thứ nhất: tay, súng, ngắm, lửa nòng (ghế fpv)

Mã nằm sẵn trong dự án chính, biên dịch 6/6 assembly 0 lỗi (18:29). Lượt Unity cuối của tôi là 17:22–17:33
(`BuildAllAndRun`: mã 0, 0 `error CS`). Sau lượt đó tôi sửa tiếp hai điểm lead yêu cầu và **không mở lại Unity**,
nên phần sửa sau chỉ kiểm bằng công cụ đo ngoài Unity (cùng lưới, cùng số).

## Việc bắt buộc khi dựng bản 3

**Chạy `BuildAll` (`tools\full-build.cmd` đã gồm) sau khi gộp môi trường.** Tư thế tay, 8 lưới chớp và tham chiếu trong
cảnh đều do builder ghi. Nếu chỉ build player, hoặc bấm Play với cảnh cũ, mỗi phát bắn khi ngắm sẽ báo lỗi chỉ số mảng ở
`CombatVfx.ShowFlash`, vì cảnh cũ chỉ có 6 lưới chớp.

## Ảnh

- Ghép trước/sau: `.tmp/shots/fpv/before-after.png` (viền xanh: chụp trong Unity; viền cam: dựng ngoài Unity).
- Sáu tư thế, đều trong `.tmp/shots/fpv/`:

| | Hông | Ngắm |
|---|---|---|
| Súng trường | `level-Rifle-hip.png` | `level-Rifle-aim.png` |
| Shotgun | `level-Shotgun-hip.png` | `level-Shotgun-aim.png` |
| Súng ngắn | `level-Pistol-hip.png` (Unity, trước lần chỉnh tay cuối, lệch ít) | `offline-Pistol-aim.png` (ngoài Unity, số cuối) |

- Chớp nòng mới: `offline-<Súng>-hip-fire.png`, `offline-<Súng>-aim-fire.png`. Các ảnh `level-*-fire.png` và
  `level-Pistol-aim.png`, `level-Pistol-run.png` đã cũ.

## Số đo ở 1920×1080, trước → sau

Vị trí tính bằng % từ mép trên. "Trước" đo ngoài Unity với số cũ. "Sau" của súng trường và shotgun đo trong Unity;
của súng ngắn đo ngoài Unity.

| Súng | Tư thế | Diện tích % | Ô giữa 30×30 % | Điểm cao nhất của súng | Đỉnh tay trái |
|---|---|---|---|---|---|
| Súng trường | hông | 16,5 → 12,8 | 17,8 → 0 | 52,6 → 56,9 | 55,8 → 63,6 |
| | ngắm | 19,2 → 15,7 | 26,2 → 10,9 | 49,7 → 50,0 | 51,8 → 64,4 |
| | hông bắn | 18,8 → 13,1 | 22,7 → 0 | 50,6 → 54,8 | 54,0 → 61,9 |
| | ngắm bắn | 20,9 → 15,5 | 29,7 → 10,5 | 48,2 → 50,5 | 50,5 → 65,5 |
| | nạp | 14,8 → 14,6 | 30,6 → 36,2 | 34,8 → 36,1 | ngoài khung |
| Shotgun | hông | 12,8 → 7,9 | 7,1 → 0,06 | 56,3 → 57,6 | 59,2 → 64,5 |
| | ngắm | 26,2 → 11,4 | 45,2 → 10,9 | 48,6 → 50,0 | 48,6 → 62,6 |
| | hông bắn | 16,1 → 8,4 | 18,1 → 0 | 51,0 → 50,9 | 54,4 → 58,8 |
| | ngắm bắn | 32,8 → 9,3 | 56,7 → 5,9 | 45,3 → 54,9 | 45,3 → 67,6 |
| | nạp | 19,8 → 16,4 | 25,2 → 26,7 | 40,9 → 38,4 | 60,6 → 64,9 |
| Súng ngắn | hông | 10,1 → 5,8 | 3,8 → 0,01 | 58,4 → 64,7 | 64,1 → 81,3 |
| | ngắm | 18,1 → 12,0 | 27,6 → 12,8 | 48,3 → 50,0 | 53,3 → 62,3 |
| | hông bắn | 10,6 → 6,3 | 4,7 → 0,3 | 56,2 → 62,5 | 63,2 → 80,3 |
| | ngắm bắn | 18,0 → 12,1 | 29,9 → 12,8 | 47,3 → 49,7 | 52,7 → 62,3 |
| | nạp | 7,5 → 8,1 | 13,9 → 16,0 | 48,0 → 44,4 | ngoài khung |

- Đầu ruồi khi ngắm: lệch tâm 0 px và nhìn thấy được ở cả ba súng. Không có tay trong vòng 3° quanh tâm (súng ngắn
  trước đây 6,7 %).
- Giật khi ngắm che mục tiêu: súng trường 0,117 → 0 s, shotgun 0,683 → 0 s, súng ngắn 0,083 → 0 s.
- "Gai nhọn" QA thấy ở shotgun không phải da bị xé: tay lọt vào mặt cắt gần của camera (0,071 m, mặt cắt ở 0,086 m).
  Giờ cách mắt 0,18 m. Da xa xương nhiều nhất 0,076 m (ngưỡng 0,12 m).
- Súng ngắn khi ngắm: đẩy xa thêm 0,12 m, hạ khuỷu. Bề ngang tay khoảng 60 → 38,6 %; đỉnh tay thấp hơn đầu ruồi 9,3 %.

Chớp nòng (ngoài Unity):

| | Bề ngang khi cầm hông | Bề ngang khi ngắm | Che vòng 3° quanh tâm khi ngắm |
|---|---|---|---|
| Súng trường | khoảng 2 → 6,7 % | 14,5 % | 0 % |
| Shotgun | khoảng 3,4 → 11,3 % | 16,8 % | tối đa 0,5 % |
| Súng ngắn | dưới 1 → 5,3 % | 12,2 % | 0 % |

- Khi ngắm, chớp là hai luồng phụt sang hai bên dưới đường ngắm, vì chớp hình sao bị thân súng che hết. Mỗi phát đổi
  hình, đổi góc và lật gương.
- Sống 2 khung hình ở 60 fps. Dưới 25 fps trước đây chớp tắt trước khi kịp vẽ; giờ luôn hiện một khung hình.
- Đèn nòng của người chơi gồm hai đèn không bóng: một cho súng và tay, một chùm rộng cho tường và đất. Theo công thức
  suy giảm của URP, tường và đất ở 5–6 m sáng hơn đèn cũ khoảng 5 lần. Trúng vật ở gần thì cả hai tự dịu.
- "Giảm chớp sáng" giữ nguyên nghĩa: nhỏ hơn, mờ hơn, không bật đèn.
- Zombie trúng đạn: bỏ nháy trắng, còn ánh đỏ sẫm nhẹ 60 ms.

## Tệp đã đổi (trong `Assets/GameZombie/` nếu không ghi khác)

- `Scripts/Client/Views/ViewModelRig.cs`, `Scripts/Client/Views/WeaponViewModel.cs`, `Scripts/Client/Vfx/CombatVfx.cs`,
  `Scripts/Client/Config/GameFeelConfig.cs`, `Config/CFG_GameFeel.asset` (chớp 0,04 s; ánh trúng đạn 0,06 s)
- `Scripts/Editor/Art/`: `WeaponArtBuilder.cs`, `HandPoser.cs`, `VfxArtBuilder.cs`, `ViewModelPreview.cs`,
  `ViewModelMeasure.cs` (mới)
- `Tests/EditMode/ViewModelAimTests.cs` (mới, Unity sẽ tự tạo `.meta`), `Tests/EditMode/ViewModelTests.cs`
- `Art/Shaders/Zombie/GZ_ZombieLit.shader` dòng 134 (lead gộp 3 chiều)
- `Art/Weapons/Weapon_{Rifle,Shotgun,Pistol}/MS_Weapon_*.fbx` (khe ngắm và đầu ruồi), `Art/Vfx/T_Vfx_Flash_BC.png`
- `tools/blender/_sights.py` (mới), `tools/blender/weapon_build.py`, `tools/vfx_textures.py`
- `docs/team/first-playable/04-game-design.md` (hai dòng số khớp config)

## Còn hở

1. **EditMode chưa chạy trong Unity.** `ViewModelAimTests` có 16 ca (ngắm, chớp, hông, giật, da khi nạp, ánh trúng đạn),
   mới biên dịch được; các ngưỡng đã kiểm ngoài Unity và đều đạt.
2. **Cần nhìn trong bản 3:** chớp cả hai tư thế, độ sáng đèn nòng lên tường và đất, súng ngắn khi ngắm và khi chạy nhanh.
   Nếu đèn quá mạnh hay yếu, sửa `LampStrength` và `BeamStrength`; nếu chớp quá to hay nhỏ, sửa `share` trong `OwnFlash`
   (đều ở `CombatVfx.cs`, không phải dựng lại nội dung).
3. Chớp khi cầm hông của súng trường và shotgun vượt mức 6 % ban đầu, vì yêu cầu mới là tăng 2,5 và 3,5 lần.
4. `docs/team/first-playable/07-rendering-plan.md` dòng 51 và 183 ghi tối đa 2 đèn nòng. Giờ là 2 cho đồng đội cộng 2 cho
   người chơi. Tôi chưa sửa tài liệu; đề xuất cập nhật thành 4.
5. Vài chấm trắng 1 px dọc mép thân súng ngắn khi đèn nòng bật (`level-Pistol-hip-fire.png`), chưa tìm nguyên nhân.
6. Chưa đo fps và số lệnh vẽ. Đọc mã thì không có cấp phát mỗi khung hình; chưa kiểm bằng Profiler.

## Hai vũ khí nhặt được: giá trị tay cầm đã thử (27/12)

Đầu vào: `.tmp/handoff/weapons2.md`. Tôi thử ngoài Unity, **chưa nối gì vào game**. Các trường không ghi ở đây thì giữ số của
`weapons2.md`.

```csharp
// Smg
SightDistance = 0.42f, AimLeftShift = new Vector3(0f, -0.012f, 0f), LeftToElbow = new Vector3(-0.3f, -0.78f, -0.55f),
IndexCurl = new Vector3(30f, 42f, 24f),
RightThumb = new[] { new Vector3(-0.36f, 0.1f, 0.93f), new Vector3(0.05f, -0.2f, 1f), new Vector3(0.3f, -0.4f, 0.87f) },
Left = new Hold(new Vector3(-0.004f, 0.038f, 0.225f), new Vector3(0.22f, 0.975f, 0f), new Vector3(0.56f, -0.3f, 0.77f)),
KickScale = 0.6f, KickPitch = 1.6f,
// Machete
IndexCurl = new Vector3(36f, 48f, 50f),
RightThumb = new[] { new Vector3(-0.55f, -0.35f, 0.75f), new Vector3(-0.45f, -0.85f, 0.25f), new Vector3(-0.1f, -0.98f, -0.1f) },
Right = new Hold(new Vector3(0.015f, 0.024f, -0.008f), Vector3.left, new Vector3(0f, -0.94f, 0.34f)),
```

- Smg khi ngắm: đầu ruồi đúng tâm, tay ngoài vòng 3°, đỉnh tay trái 62,4 %, bề ngang tay 38 %. Cầm hông: diện tích 10,4 %, ô giữa
  trống. `IndexCurl` của Smg mới tính (đầu ngón ở trước mặt cò), chưa nhìn ảnh.
- Machete cầm hông: diện tích khoảng 5,5 %, ô giữa trống; mũi dao cao tới 17 % từ mép trên.
- Chưa thử: `ReloadShift`, `SteadyDegrees`, `BodyIndexCurl`, tay trên thân nhìn từ ngoài, động tác chém.

**Cập nhật 27/12 03:57:** các mục 2, 3, 4 dưới đây và động tác chém đã có mã trong `.tmp/ws/guns-gfx`, xem `guns-gfx.md`. Ngón tay trên thân có số nhưng vẫn chưa ai nhìn.

Chỗ sẽ vỡ khi thêm `Smg = 3`, `Machete = 4` vào `WeaponId`:

1. `CombatVfx.ShowFlash`: bảng chớp đánh số theo `(int)weapon`, chỉ có 3 súng. Smg cầm hông sẽ hiện nhầm chớp ngắm, Machete vượt mảng
   và báo lỗi. Cho Smg dùng chung hình của súng ngắn; Machete không gọi chớp và vỏ đạn.
2. `SurvivorAnimator.Carries` có 3 phần tử; `PrefabBuilder.ViewModels` có 3 đường dẫn.
3. `WeaponArtBuilder.Hands` cần nhánh một tay. Thiếu băng đạn thì `Hand_L_Magazine` bị tạo ở gốc cảnh.
4. `ViewModelAimTests` lấy mọi `WeaponId` nên sẽ tự kiểm cả Machete và trượt; phải giới hạn ở súng.
5. `CombatAudio`, `FirstPersonCamera.FireShake`, `UiText.Weapon` coi mọi mã lạ là shotgun.

FPV SẴN SÀNG
