# Phim và ảnh cửa hàng

Muốn chơi thì tải ở [trang Releases](https://github.com/DoDo170698/DUAN-AI-Game-Zombie/releases/latest): có đủ bản Windows và macOS. [Cách cài từng bước](../README.md#tải-và-cài).

Thư mục này giữ:

| Tệp | Nội dung |
|---|---|
| `phim-gioi-thieu-vi.mp4` | Phim giới thiệu tiếng Việt, 72 giây, 1080p60 |
| `trailer-en.mp4` | Phim giới thiệu tiếng Anh |
| `anh-cua-hang/` | 11 ảnh cho trang cửa hàng, mỗi ảnh có PNG và JPG |

Tệp ở đây nằm trong Git LFS và lệnh clone thường không tải về. Bấm vào tệp trên trang GitHub để tải từng tệp, hoặc lấy hết bằng:

```
git lfs pull --include "Release/**" --exclude ""
```

Tệp nén của game cũng được dựng vào thư mục này nhưng chỉ đưa lên trang Releases, không đưa vào git. Cách tạo: [docs/PHAT-TRIEN.md](../docs/PHAT-TRIEN.md#dựng-ra-bản-chơi).
