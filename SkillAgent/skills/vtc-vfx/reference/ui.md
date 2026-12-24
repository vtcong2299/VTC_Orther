# VFX trong UI

Dùng cho particle và shader nằm trong Canvas: nhận thưởng, coin bay, glow độ hiếm, vệt sáng quét, mở khoá. Chưa chốt kiểu thì làm
`ui-preview` trước.

## Chọn cách hiển thị

Xem `Packages/manifest.json` và Render Mode của Canvas trước khi hứa có particle:

| Cách | Khi nào | Làm |
|---|---|---|
| UIParticle (`com.coffee.ui-particle`) | đã cài, hoặc user đồng ý cài | ParticleSystem là con của `UIParticle`; `UIParticleAttractor` hút hạt về đích |
| Xen giữa Canvas | Canvas là Screen Space - Camera | tách Canvas có `overrideSorting`, đặt sorting của particle vào giữa |
| Chỉ tween | Canvas Overlay, hiệu ứng đơn giản | Image lấy từ pool, chạy bằng DOTween; đủ cho coin bay, lấp lánh, tia sáng |

Không đổi Render Mode của Canvas chỉ để vừa hiệu ứng khi chưa hỏi user.

## Material và mask

- Trong Canvas dùng shader UI có stencil và clip rect. `VTC/VFX/Uber` là shader world, không dùng cho Graphic.
- Quét sáng, dissolve, viền trên Image: dùng `com.coffee.ui-effect` nếu đã cài; thêm package thì hỏi trước.
- Scroll view dùng `RectMask2D`; `Mask` chỉ khi hình không phải chữ nhật.
- Mỗi kiểu một material dùng chung, không gọi `.material` từ code.

## Thời gian và kích thước

- Phải chạy khi `Time.timeScale = 0`: `main.useUnscaledTime`, `.SetUpdate(true)`, Animator `Unscaled Time`.
- Kích thước theo đơn vị canvas ở độ phân giải chuẩn. Gốc hiệu ứng là con của phần tử nó trang trí, không neo vào góc màn hình.

## Số liệu

| Khoảnh khắc | Dựng | Thời gian |
|---|---|---|
| Bấm nút | thu 0.92-0.95 rồi bật lại, thêm 4-6 tia nếu cần | dưới 0.2s, không chặn input |
| Coin bay | 8-15 icon từ pool, lệch 0.02-0.05s, bay cong về ô tiền, mỗi lần chạm ô nảy 1.15 | 0.6-1.2s |
| Mở thưởng | chớp, lật hoặc phóng, tia theo màu độ hiếm, icon đứng yên | 0.6-1.2s, bỏ qua được |
| Mở khoá | khoá rung, vỡ, xám sang màu | 0.5-0.8s |
| Lên cấp | chớp cả panel alpha tối đa 0.5, tia, số nảy, confetti | bỏ qua được |

Độ hiếm khi đứng yên: thường không có gì; hiếm quét sáng mỗi 3s; sử thi thêm nhịp phồng nhẹ; huyền thoại thêm hạt và tia xoay.
Lệch nhịp giữa các thẻ để cả lưới không chớp cùng lúc.

## Hiệu năng

- Hiệu ứng chạy liên tục nằm trong Canvas con riêng, để panel tĩnh không rebuild.
- Glow vừa cỡ phần tử, không phủ thêm lớp lớn lên nền mờ cả màn.
- Thẻ ngoài vùng nhìn của scroll view thì tắt hiệu ứng.

Tự kiểm: chạy ở `timeScale = 0`, tỉ lệ màn hình hẹp nhất và rộng nhất, trong scroll view khi cuộn nửa chừng.
