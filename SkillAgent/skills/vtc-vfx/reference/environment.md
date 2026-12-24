# VFX môi trường

Dùng cho hiệu ứng lặp mãi, đặt nhiều chỗ trong màn: bụi, lá rơi, đom đóm, mưa, tuyết, thác, lửa đuốc, sương, tia nắng. Chi phí
tính cho cả màn, không tính từng cái.

## Lặp không lộ mối nối

- `loop`, phát bằng `rateOverTime` (không burst), lifetime không dài hơn duration, `prewarm` bật.
- Các bản đứng cạnh nhau lệch nhịp: seed hoặc start delay ngẫu nhiên.
- Bật muộn thì `Simulate(t, true, true)` rồi `Play()` để hiện ra giữa chu kỳ.

## Ngoài màn hình và ở xa

- Unity tự bỏ qua system ngoài màn hình khi `ps.proceduralSimulationSupported`. World space, noise, collision, trails,
  sub-emitter làm mất tính năng này: khi đó đặt `main.cullingMode = Pause`.
- Nhiều bản trong màn: một `CullingGroup` chia dải khoảng cách (đầy đủ, bản nhẹ, tắt), không để từng hiệu ứng tự tính trong update.

## Cách dựng

| Phần tử | Dựng |
|---|---|
| Cỏ, cờ, bướm, cánh hoa gần đường đi | mesh với vertex animation, không dùng particle |
| Nước | mesh cuộn UV, hai texture lệch tốc độ; bọt chỉ ở chỗ va chạm |
| Thác | mesh dải cong, sương ở chân, ít hạt bắn nhưng to |
| Lửa đuốc | 6-12 ngọn lửa, 1 glow, 10-30 tàn lửa, 2-4 khói; không dùng module `lights` |
| Mưa, tuyết | emitter đi theo camera nhưng mô phỏng World space; mưa Stretch, tuyết chậm hơn và có noise |
| Chớp | 2-3 nhịp đèn trong 0.2-0.4s, tia 0.05-0.1s, tối đa 3 lần/giây |
| Sương, tia nắng | ít tấm quad, mờ dần khi gần camera và khi nhìn nghiêng; mobile tránh soft particle |

Gió, giờ trong ngày, cường độ thời tiết lấy từ một nguồn chung (`Shader.SetGlobal*` hoặc một manager), không đặt riêng trong từng
hiệu ứng.

Tự kiểm: xem tại `t` và `t + duration` không giật; quay camera đi rồi quay lại không thấy phát lại từ đầu; đo ở góc nhìn đông
hiệu ứng nhất.
