# VFX combat

Dùng cho chiêu, đòn đánh, đạn, vùng sát thương, buff. Thứ tự ưu tiên: đúng vùng sát thương, dễ đọc, rồi mới tới đẹp.

## Đọc code trước khi dựng

Tìm trong code chiêu: hình và kích thước vùng sát thương (`OverlapSphere`, `OverlapBox`, collider, `radius`, `range`, `angle`),
frame gây sát thương (AnimationEvent), thời gian niệm và thời gian hiệu lực, số bản cùng lúc trên màn.

## Hình vẽ = vùng sát thương

- Viền chính của hiệu ứng bằng 0.95 đến 1.1 kích thước vùng sát thương. Glow, tia lửa, khói được vượt ra.
- Dựng ở kích thước đơn vị (bán kính 1), mọi system `scalingMode = Hierarchy`, lúc spawn scale root theo đúng giá trị config mà
  code gây sát thương đọc. Không chỉnh scale prefab bằng tay cho vừa mắt.
- Góc hình nón không scale được: tạo mesh `arc` đúng góc, `inner` 0.
- Kiểm chứng: vẽ gizmo từ cùng config, chụp từ trên xuống ở bán kính nhỏ nhất và lớn nhất.

## Thời điểm

- Một sự kiện điều khiển một khoảnh khắc: AnimationEvent của frame đánh vừa gây sát thương, vừa spawn hiệu ứng trúng, vừa rung.
  Không canh bằng `Invoke` hay delay riêng.
- Hiệu ứng trúng đạt đỉnh trong 0.05 đến 0.1s sau frame đánh.
- Hiệu ứng kết thúc theo gameplay: buff lặp và tắt khi hết buff, vùng báo dài đúng bằng thời gian niệm, hình đạn là con của viên
  đạn. Sau đó phần đuôi dưới 0.5s.
- Khựng khi trúng: dừng Animator 2-3 frame (nhẹ), 4-6 (vừa), 8-10 (nặng), không đổi `Time.timeScale`.
- Hiệu ứng gameplay phải dừng khi pause thì xem mục Pause của `game-coding`.

## Dễ đọc

- Độ sáng theo mức quan trọng: đòn thường mờ và nhỏ, chiêu cuối mới sáng.
- Phân biệt địch và ta bằng cả màu lẫn hình (địch viền sắc, ta mềm), màu lấy từ một chỗ chung.
- Hiệu ứng trang trí không che vùng báo nguy hiểm của địch.
- Đạn: đầu sáng, đuôi mờ dần, ảnh tĩnh cũng thấy hướng bay.
- Thử với số bản tối đa cùng lúc. Thành đốm trắng thì giảm lõi additive, thêm lớp thân tối.
- Nháy tối đa 3 lần/giây. Nháy cả màn chỉ 1-2 frame, alpha tối đa 0.5.

## Cách dựng

| Phần tử | Dựng |
|---|---|
| Vệt chém | mesh `arc` spawn đúng frame vung, góc = góc vung, bán kính = tầm vũ khí, trượt U + dissolve 0.15-0.3s; không dùng TrailRenderer |
| Vùng báo dưới đất | mesh phẳng cao hơn đất 2-5cm, **tắt soft particle**; lớp viền đủ cỡ ngay từ đầu + lớp nền lan ra đầy đúng lúc gây sát thương |
| Đạn | lõi glow Local + trail + bụi `rateOverDistance` World; chớp nòng 0.1-0.2s; hiệu ứng trúng xoay theo pháp tuyến |
| Sóng xung kích | mesh `ring` nở ra ease-out, không dùng vòng khói |
| Tia | trụ hoặc quad kéo từ nòng tới điểm trúng, cập nhật độ dài mỗi frame |
| Nổ | chớp, cầu lửa, vòng sóng, khói, mảnh văng, vết cháy; thân = bán kính sát thương ở đỉnh |

Hiệu năng: lấy từ pool và tạo sẵn lúc load; giới hạn số bản mỗi loại (vd 8), vượt thì thu bản cũ nhất.
