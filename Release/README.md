# Bản phát hành 0.5.5

| Tệp | Nội dung |
|---|---|
| `GameZombie-0.5.5-Windows.zip` | Game cho Windows 64-bit. Giải nén rồi chạy `GameZombie.exe` |
| `phim-gioi-thieu-vi.mp4` | Phim giới thiệu tiếng Việt, 72 giây, 1080p60 |
| `trailer-en.mp4` | Phim giới thiệu tiếng Anh |
| `anh-cua-hang/` | 11 ảnh cho trang cửa hàng, mỗi ảnh có PNG và JPG |

Tệp ở đây nằm trong Git LFS và lệnh clone thường không tải về. Bấm vào tệp trên trang GitHub để tải từng tệp, hoặc lấy hết bằng:

```
git lfs pull --include "Release/**" --exclude ""
```

Tạo tệp nén cho bản mới: `python -X utf8 -I tools/pack-release.py`.
