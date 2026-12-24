# Web sang Unity

Thời gian: ms của CSS chia 1000 = giây của DOTween. Giữ y nhau để preview chính là bản mô tả.

| Preview | Unity |
|---|---|
| `transform: scale()` | `rect.DOScale(v, d)`, hoặc Scale trong In/Out animation của `UIElement` |
| `translate()` (px) | `rect.DOAnchorPos(v, d)` / Move của `UIElement`. px khớp 1:1 ở độ phân giải chuẩn của `CanvasScaler` |
| `rotate()` | `rect.DOLocalRotate(new Vector3(0,0,z), d)` / Rotate của `UIElement` |
| `opacity` | `canvasGroup.DOFade(v, d)` / Fade của `UIElement`: một CanvasGroup, không fade từng Image |
| hiệu ứng lặp của nút/icon | `UIAnim` (Pulse, Breathing, Heartbeat, Float, Shake, Wobble, Tada...) |
| nút/icon dạt ra mép khi panel ẩn | `EdgeSlide` |
| chuỗi `delay:` | `DOTween.Sequence()` + `Insert/Append/AppendInterval` |
| hạt bắn ra | ⚠ cần UIParticle nếu chưa cài; thay bằng sprite bay bằng DOTween (lấy từ `VtcFastPool`) |
| `filter: brightness()` | `image.DOColor()` hoặc một Image trắng chớp lên |
| `filter: blur()` | ⚠ không có cách rẻ, tránh |

Easing (`H.EASE` đã có sẵn):

| DOTween | cubic-bezier |
|---|---|
| `OutQuad` | `0.5, 1, 0.89, 1` |
| `OutCubic` | `0.33, 1, 0.68, 1` |
| `OutQuart` | `0.25, 1, 0.5, 1` |
| `OutExpo` | `0.16, 1, 0.3, 1` |
| `InOutCubic` | `0.65, 0, 0.35, 1` |
| `OutBack` (overshoot 1.7) | `0.34, 1.56, 0.64, 1` |
| `InBack` | `0.36, 0, 0.66, -0.56` |
| `OutElastic` / `OutBounce` | không viết được bằng bezier: dùng keyframe `H.EASE.elasticOut` / `bounceOut` |
