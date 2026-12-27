# Tiểu liên và mã tấu: hình trên tay và trên thân

Người làm: ghế góc nhìn thứ nhất (fpv). Mã ở `.tmp/ws/guns-gfx`, nền để so là `.tmp/ws/guns-gfx-base` (chép từ `.tmp/ws/rain` lúc 02:54).
**Chưa mở trong Unity.** Chưa đụng tệp nào của dự án chính.

## Gộp (sau bản 5, SAU mã luật súng ở `.tmp/ws/rain`, vì cần `WeaponId.Smg/Machete` và `IsMelee`)

Đường dẫn tính từ `Assets/GameZombie/`. Kiểm lúc 03:52: chín tệp dưới đây ở bản chính trùng hẳn với nền của tôi, chép đè là xong.

- Chép đè: `Scripts/Client/Views/{ViewModelRig,WeaponViewModel}.cs`, `Scripts/Client/Views/Survivors/{SurvivorAnimator,SurvivorBody}.cs`,
  `Scripts/Editor/Art/{ViewModelPreview,SurvivorPreview}.cs`, `Tests/EditMode/{ViewModelAimTests,ViewModelTests,TeammateBodyTests}.cs`.
- Chép đè `Scripts/Editor/Art/WeaponArtBuilder.cs`: bản của tôi đã có sẵn `HasModel` và `BuildLyingGun` của ghế luật; ngoài hai hàm đó bản chính không khác nền.
- Tệp mới, kèm `.meta`: `Scripts/Client/Views/BladeSwing.cs`, `Tests/EditMode/BladeSwingTests.cs`.
- Mô hình, sau lượt vẽ cuối của ghế c: chép `.fbx` và ba `.png` (không chép `.json`) từ `.tmp/asset-work/weapons2/Weapon_{Smg,Machete}/` vào
  `Art/Weapons/Weapon_{Smg,Machete}/`. Dòng sổ giấy phép ở `weapons2.md`. Không cần đổi `WeaponAssetImport`, giữ `GetVersion()` = 2.
- Chưa có mô hình thì vẫn dựng được bằng khối hộp; `foundGuns` khi đó tự tắt.

## Hình

- **Tiểu liên:** cầm hông, ngắm, thay băng, chạy như ba súng cũ. Trên thân: báng và đường ngắm trùng súng trường trong 1 cm.
- **Mã tấu:** một tay phải, mũi chếch lên bên phải. Nhát đầu phải sang trái, tay dừng ở thế thủ bên trái tới 0,66 s; nhát tiếp chém ngược lại.
  Không chém nữa thì về chỗ sau 1,0 s. Trúng zombie thì lưỡi khựng 0,03 s, hạ zombie thì khựng như súng. Không giật, không vỏ đạn, không lửa nòng.
- Trên thân: cả cánh tay chém, ngực xoay theo 28 độ, tay trái vẫn đánh theo bước chân.

## Số đo ngoài Unity (công cụ ở `.tmp/fpv/swing`)

| | Tiểu liên | Mã tấu |
|---|---|---|
| Diện tích khi cầm hông | 10,4 % | 5,5 % |
| Che ô giữa 30 x 30 % khi cầm hông, khi chạy | 0 % / 0 % | 0 % / 0 % |
| Gần mắt nhất (mặt cắt gần 0,086 m) | 0,17 m lúc thay băng | 0,246 m lúc chém |

- Tiểu liên, một phát khi ngắm: mục tiêu bị che 0 s (giới hạn của test 0,15 s).
- Mã tấu chỉ đúng mục tiêu ở 0,065 s. Che ô giữa: nhát đầu 24 % rồi 13 % trong hai khung hình, nhát sau 17 % rồi 18 %; đường thu về dưới 9 %.
- Cổ tay trên thân gập nhiều nhất 92 độ, tay luôn với tới cán.

Ảnh, tô màu phẳng: `.tmp/fpv/swing/{strip7,home24,still,smg,body2}.png` (hai nhát; thu về; chạy, đẩy, rút; tiểu liên; dáng thân bằng que).

## Đã kiểm

- Biên dịch cả bản sao lúc 03:48: Editor, TestsEdit, TestsPlay 0 lỗi.
- `BladeSwingTests` chạy ngoài Unity lúc 03:56: 9/9 đạt; bốn lỗi cố ý cài vào đều bị bắt.

## CHƯA kiểm, cần một lượt Unity sau khi gộp

1. `tools\unity-batch.cmd content -quit -executeMethod GameZombie.Editor.ProjectBuilder.BuildAll`
2. `tools\unity-batch.cmd guns -runTests -testPlatform EditMode -testFilter "BladeSwingTests;ViewModelTests;ViewModelAimTests;TeammateBodyTests" -testResults "%CD%\.tmp\test-results\guns.xml" -perfTestResults "%CD%\.tmp\test-results\perf-guns.json"`
3. `GameZombie.Editor.ViewModelPreview.Run` cho ảnh trong `.tmp/shots/fpv`; `GameZombie.Editor.SurvivorPreview.Run` cho ảnh trong `.tmp/shots/G6b/preview`.

Chưa ai nhìn: ngón tay trên thân cầm hai vũ khí (`BodyRight`, `BodyLeft`, `BodyIndexCurl` là số tính ra), texture thật, ánh sáng thật, nhịp chém khi chơi.
Sai chỗ nào thì sửa số trong `WeaponArtBuilder.Describe` hoặc `SurvivorAnimator.Carries`, không cần đổi mã.

## Cho ghế luật

- Cầm mã tấu mà giữ nút ngắm thì `AdsProgress` vẫn tăng, nên máy ảnh thu góc nhìn về 48 độ dù không có gì để ngắm.
  Đề nghị trong `WeaponSystem.AdvanceTimers` (dòng 69): `s.Aiming && !weapon.IsMelee ? 1f : 0f`. Tôi không sửa vì thuộc `Scripts/Sim`.

## Còn để ngỏ

- Vệt mờ theo lưỡi khi chém: chưa làm. Đề nghị xem nhịp chém trong game trước; mô hình đã có sẵn `Socket_TrailA/B`.

GUNS-GFX SẴN SÀNG GỘP
