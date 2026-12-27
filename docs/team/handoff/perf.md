- 05:25:44 giữ cả ba suất, bắt đầu đo .tmp/perf/b5
  - horde-close-1.json hợp lệ | tb 151.9 fps, 1% thấp 82.4 | bỏ nhiễu ngoài 151.9 82.4 | GPU ms 5.3 CPU khác 30.6 % RAM trống 6905.1 | lệnh vẽ - | khung chậm: game 0 ngoài 0 ? 1 | CPU trước 38 %
  - horde-close-2.json hợp lệ | tb 156.4 fps, 1% thấp 79.2 | bỏ nhiễu ngoài 156.5 81.4 | GPU ms 5.3 CPU khác 21.8 % RAM trống 7397.5 | lệnh vẽ - | khung chậm: game 0 ngoài 1 ? 4 | CPU trước 13 %
  - horde-close-3.json hợp lệ | tb 155.2 fps, 1% thấp 82.1 | bỏ nhiễu ngoài 155.4 86.6 | GPU ms 5.4 CPU khác 23.1 % RAM trống 7235.9 | lệnh vẽ - | khung chậm: game 0 ngoài 2 ? 2 | CPU trước 12 %
  - market-wide-1.json hợp lệ | tb 125.6 fps, 1% thấp 63.8 | bỏ nhiễu ngoài 125.8 67.6 | GPU ms 5.0 CPU khác 22.9 % RAM trống 7246.1 | lệnh vẽ - | khung chậm: game 0 ngoài 5 ? 1 | CPU trước 14 %
  - market-wide-2.json hợp lệ | tb 120.6 fps, 1% thấp 59.1 | bỏ nhiễu ngoài 120.9 63.4 | GPU ms 5.0 CPU khác 27.5 % RAM trống 7222.8 | lệnh vẽ - | khung chậm: game 0 ngoài 10 ? 9 | CPU trước 14 %
  - market-wide-3.json hợp lệ | tb 129.6 fps, 1% thấp 65.1 | bỏ nhiễu ngoài 129.8 67.0 | GPU ms 5.0 CPU khác 20.7 % RAM trống 7353.5 | lệnh vẽ - | khung chậm: game 0 ngoài 6 ? 5 | CPU trước 12 %
  - holdout-1.json không hợp lệ: corpses | tb 174.0 fps, 1% thấp 92.0 | bỏ nhiễu ngoài 174.0 92.0 | GPU ms 4.1 CPU khác 15.7 % RAM trống 7341.2 | lệnh vẽ - | khung chậm: game 0 ngoài 0 ? 2 | CPU trước 14 %
  - holdout-2.json không hợp lệ: corpses | tb 172.5 fps, 1% thấp 88.0 | bỏ nhiễu ngoài 172.6 89.0 | GPU ms 4.1 CPU khác 17.1 % RAM trống 7484.3 | lệnh vẽ - | khung chậm: game 0 ngoài 1 ? 3 | CPU trước 11 %
  - holdout-3.json không hợp lệ: corpses | tb 177.0 fps, 1% thấp 91.7 | bỏ nhiễu ngoài 177.0 92.3 | GPU ms 4.1 CPU khác 15.1 % RAM trống 7493.9 | lệnh vẽ - | khung chậm: game 0 ngoài 1 ? 2 | CPU trước 14 %
  - holdout-4.json không hợp lệ: corpses | tb 177.4 fps, 1% thấp 96.7 | bỏ nhiễu ngoài 177.4 96.7 | GPU ms 4.2 CPU khác 13.0 % RAM trống 7324.7 | lệnh vẽ - | khung chậm: game 0 ngoài 0 ? 0 | CPU trước 12 %
  - .tmp/perf/b5/holdout-5.json không có báo cáo [Errno 2] No such file or directory: '.tmp/perf/b5/holdout-5.json'
  - holdout-6.json không hợp lệ: corpses | tb 57.1 fps, 1% thấp 16.0 | bỏ nhiễu ngoài 83.7 17.6 | GPU ms 4.3 CPU khác 30.9 % RAM trống 6652.1 | lệnh vẽ - | khung chậm: game 0 ngoài 792 ? 232 | CPU trước 12 %
view          result      valid/runs  avg fps   low 1%
market-wide   đạt         3/3         120.6     59.1
    market-wide-1.json: counted, 125.6 / 63.8 fps, slow frames: game 0, unknown 1, external 5, other CPU 22.9 %
    market-wide-2.json: counted, 120.6 / 59.1 fps, slow frames: game 0, unknown 9, external 10, other CPU 27.5 %
    market-wide-3.json: counted, 129.6 / 65.1 fps, slow frames: game 0, unknown 5, external 6, other CPU 20.7 %
horde-close   đạt         3/3         151.9     79.2
    horde-close-1.json: counted, 151.9 / 82.4 fps, slow frames: game 0, unknown 1, external 0, other CPU 30.6 %
    horde-close-2.json: counted, 156.4 / 79.2 fps, slow frames: game 0, unknown 4, external 1, other CPU 21.8 %
    horde-close-3.json: counted, 155.2 / 82.1 fps, slow frames: game 0, unknown 2, external 2, other CPU 23.1 %
holdout       chưa đo     0/5         -         -
    holdout-1.json: not counted (corpses), 174.0 / 92.0 fps, slow frames: game 0, unknown 2, external 0, other CPU 15.7 %
    holdout-2.json: not counted (corpses), 172.5 / 88.0 fps, slow frames: game 0, unknown 3, external 1, other CPU 17.1 %
    holdout-3.json: not counted (corpses), 177.0 / 91.7 fps, slow frames: game 0, unknown 2, external 1, other CPU 15.1 %
    holdout-4.json: not counted (corpses), 177.4 / 96.7 fps, slow frames: game 0, unknown 0, external 0, other CPU 13.0 %
    holdout-6.json: not counted (corpses), 57.1 / 16.0 fps, slow frames: game 0, unknown 232, external 792, other CPU 30.9 %
- 05:47:09 ĐO XONG .tmp/perf/b5
