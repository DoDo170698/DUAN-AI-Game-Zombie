# 5.5 PHẦN D: LỜI CHO CÂU NHANH
Cập nhật 13:53, 27/12. **Câu chữ xong (96 câu), tên đã chốt. Tiếng: đã đọc lượt đầu, chưa nghe lại, chưa mix.**

## 1. Tên để ghế `social` nối
`Bark` thêm **ngay sau `PorterDead` (54)**, đúng thứ tự tám khóa của lead, nên `(Bark)((int)Bark.QuickGo + ý)`, ý đếm từ 0:

| Khóa | Bark | Số | Khóa | Bark | Số |
|---|---|---|---|---|---|
| `quick_go` | `QuickGo` | 55 | `quick_medkit` | `QuickMedkit` | 59 |
| `quick_wait` | `QuickWait` | 56 | `quick_thanks` | `QuickThanks` | 60 |
| `quick_follow` | `QuickFollow` | 57 | `quick_sorry` | `QuickSorry` | 61 |
| `quick_careful` | `QuickCareful` | 58 | `quick_quiet` | `QuickQuiet` | 62 |

- Vẫn dưới `Announce` (64) nên `Barks.IsOfTheTeam` đúng, không số cũ nào đổi. Mười bark 45 đến 54 của 5.4 phải vào trước (`54-barks.md`). Sau tám bark này chỉ còn số 63 là trống trước `Announce`.
- `id`: `VO_S1_QuickGo_01`, `VO_S1_QuickGo_02`… Mỗi người, mỗi ý **2 câu**: 01 là câu trơn, 02 có tính người nói. Lấy bằng `BarkScript.Lines((Speaker)id, bark)`.
- Mọi câu `maxSeconds` 1,4; cách nói "nói, nhỏ" (mức to −20 LUFS như câu nói thường, không có câu nào hét hay gọi).

## 2. Khi ghép
1. **Enum, luật và `lines.json` phải vào cùng một lần.** Thiếu enum thì `VoiceBankTests` báo 96 câu sai tên; có enum mà thiếu câu thì báo bark không có người nói; thiếu luật thì `BarkTests.EveryOccasionHasOneRule` hỏng. Tám hàng cho `BarkConfig.Defaults()`:
```csharp
            // What a player says himself. The wheel has its own pause; these rows only keep the table whole.
            Rule(Bark.QuickGo, 2, 0f, 1f), Rule(Bark.QuickWait, 2, 0f, 1f), Rule(Bark.QuickFollow, 2, 0f, 1f), Rule(Bark.QuickCareful, 2, 0f, 1f),
            Rule(Bark.QuickMedkit, 2, 0f, 1f), Rule(Bark.QuickThanks, 2, 0f, 1f), Rule(Bark.QuickSorry, 2, 0f, 1f), Rule(Bark.QuickQuiet, 2, 0f, 1f),
```
2. Tệp: `lines.json` và `english.txt` ở `.tmp/ws/spec-voice/v55/tools/audio/voice/` (496 câu = 400 của 5.4 + 96) thay bản của 5.4; clip và `.meta` ở `.tmp/ws/spec-voice/v55/Assets/GameZombie/Audio/Voice/<người>/`.
3. **Đừng cho câu nhanh đi qua `BarkDirector.Ask`.** Làn nói của đội chỉ cho một câu một lúc: hai người cùng bấm thì một người mất tiếng, và câu của người chơi sẽ chặn câu báo nguy. Nên phát thẳng từ thân nhân vật theo sự kiện của máy chủ.
4. Chọn câu 01 hay 02 theo thứ mà máy nào cũng biết, ví dụ `(e.Tick / 60 + e.ActorId) % số câu`, để cả phòng nghe cùng một câu.
5. Người đang gục hoặc đã chết thì vòng câu nhanh nên khóa: không câu nào trong 96 câu được viết cho lúc nằm.

## 3. Đã kiểm
- `python -X utf8 -I .tmp/ws/spec-voice/v55/check_lines.py`: 496 câu, 0 lỗi (đủ khóa, đủ tiếng Anh, độ dài chữ, từ cấm, không câu nào trùng).
- Tiếng: chưa.
