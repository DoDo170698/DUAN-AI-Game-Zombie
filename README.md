# Game-Zombie (tên tạm)

Game bắn zombie co-op góc nhìn thứ nhất, bối cảnh Việt Nam, cho PC Windows. Đội luôn có 6 người sống sót: 1–6 người chơi thật, chỗ trống do bot điều khiển. Mỗi chuyến đi 4 chặng, khoảng 20–30 phút, đường đi và thẻ bài mỗi lần một khác. Zombie nghe được tiếng động và giọng nói qua micro.

Bản hiện tại: **0.5.5**.

## Lấy mã nguồn

Ảnh, âm thanh, mô hình và ánh sáng nướng sẵn nằm trong Git LFS, khoảng 3,5 GB. Cài [Git LFS](https://git-lfs.com) trước khi tải về:

```
git lfs install
git clone https://github.com/DoDo170698/DUAN-AI-Game-Zombie.git
```

## Dựng và chơi

- Cần Unity `6000.6.6f1`. Đường dẫn tới Unity đặt trong `tools\_env.cmd`.
- Dựng ra exe: đóng Unity, chạy `tools\full-build.cmd`. Exe nằm ở `Builds\Windows`, thư mục này không có trong git.
- Chơi bản đã dựng: `tools\play.cmd`.
- Mở dự án trong Unity: `tools\open-unity.cmd`.
- Máy tối thiểu: GTX 1660 SUPER, 16 GB RAM, DirectX 12.

## Thư mục

| Thư mục | Nội dung |
|---|---|
| `Assets/GameZombie/Scripts` | Mã nguồn: `Sim` (mô phỏng), `Host`, `Net`, `Client`, `Editor` |
| `Assets/GameZombie/Art`, `Audio`, `UI` | Hình ảnh, âm thanh, giao diện |
| `Assets/GameZombie/Tests` | Bài kiểm chạy trong Unity |
| `docs` | Hướng dẫn chơi và tài liệu thiết kế |
| `tools` | Công cụ dựng game, dựng asset, quay phim, tự kiểm |

Hướng dẫn chơi: [tiếng Việt](docs/HUONG-DAN-CHOI.md) · [English](docs/HOW-TO-PLAY.md)

## Giấy phép

Nguồn và giấy phép của từng asset ghi trong [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md). Kho này nên để riêng tư: một số giấy phép còn chờ xác nhận, và asset đặt trong `Assets/GameZombie/Restricted` không được phân phối lại.
