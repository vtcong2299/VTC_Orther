---
name: ui-preview
description: Xem trước hiệu ứng/animation UI trên trình duyệt trước khi code Unity - chụp UI thật trong scene/prefab thành các lớp ảnh, dựng MỘT file HTML chạy offline từ chính ảnh đó, đặt 4 phương án (A/B/C/D) cạnh nhau để người dùng xem chạy thật rồi chọn, mỗi phương án kèm công thức DOTween / VTC UI (UIElement in/out animation, UIAnim) để làm lại đúng y như vậy trong Unity. Dùng khi user hỏi hiệu ứng cho panel, popup, nút, số tiền tăng, nhận thưởng, mở khoá, chuyển màn - "làm hiệu ứng cho X", "preview UI", "xem trước animation", "gợi ý animation", "cho vài option hiệu ứng", "panel này mở kiểu gì cho đẹp", "brainstorm effect", và BẮT BUỘC dùng khi prompt có "ui-preview", "ui_preview", "dùng preview", "preview trước", "cho xem trước rồi làm". Cũng dùng trước khi làm một animation UI chưa chốt kiểu. Đi kèm game-coding và prefab-naming khi bắt tay làm trong Unity.
---

# UI Preview

Chốt *kiểu* của hiệu ứng trên trình duyệt (sửa mất vài giây), **rồi** mới làm trong Unity một lần.

Kết quả của skill = **một file HTML + lựa chọn của người dùng**. Chưa viết code Unity. Code Unity chỉ làm sau khi
người dùng chọn, theo `game-coding`.

## Bắt buộc

1. **Một file, không mạng.** Không CDN, không `import`, không font, không ảnh ngoài. Mở bằng double-click khi tắt
   Wi-Fi vẫn chạy. Một CDN chết là hỏng cả file.
2. **Chỉ animate `transform` / `opacity` / `filter`.** Không `width`, `height`, `top`, `left`, `margin`,
   `background-position`: vừa giật trên preview vừa không có cách làm rẻ trong Unity.
3. **Phương án nào cũng phải làm được trong Unity** bằng DOTween, animation In/Out của VTC UI (`UIElement`) hoặc
   `UIAnim` của VTC_Orther. Cần particle trên UI thì kiểm tra project có package UI particle chưa
   (`Coffee.UIExtensions.UIParticle`); chưa có thì ghi `⚠ cần UIParticle` trên thẻ và hỏi lại trước khi hứa.
   Blur thật, méo theo pixel, shader riêng: bỏ, hoặc ghi `⚠ cần shader`.
4. **4 phương án khác hẳn nhau.** Không hai phương án nào dùng chung động tác chính (xem
   `reference/fx-vocabulary.md` > *Divergence axes*). Bốn kiểu "scale vào với ease khác nhau" là hỏng.
5. **Dùng ảnh chụp UI thật, không vẽ đại khái.** UI đã có trong scene hoặc prefab thì bắt buộc chụp bằng `UiCapture`
   (bước 3) và dựng preview từ các lớp ảnh đó, đúng vị trí, đúng kích thước, đúng hướng màn hình. Chỉ dùng khối giả
   `H.panel/H.button/...` khi UI chưa được dựng trong Unity, và phải nói rõ với người dùng là đang dùng khối giả.
6. **Nhịp UI 0.15s đến 0.6s.** Phản hồi khi bấm không quá 0.3s. Chuỗi ăn mừng/nhận thưởng tối đa khoảng 1.2s và phải
   bỏ qua được. Ghi số giây lên thẻ.

## Các bước

### 1. Chốt khoảnh khắc

Cần hai thứ: **phần tử nào**, và **lúc nào** (mở / đóng / bấm / thắng / thua / nhận / mở khoá / đứng yên / chuyển màn).
Suy ra từ yêu cầu nếu được. Chỉ khi thật sự mơ hồ mới hỏi **một** câu gộp cả hai. Không hỏi "bạn thích phong cách nào":
làm ra 4 phong cách chính là việc của skill.

### 2. Tìm UI thật và bộ animation đang có (tối đa 3 lệnh)

- Tìm phần tử: qua Unity MCP `rql-query`, ví dụ `find("Canvas") | descendants | select $path, activeSelf`, hoặc
  `assets("t:Prefab ShopPanel") | select $path`. Không grep YAML, không đọc cả prefab.
- Animation đang có: `grep -n "DOScale\|DOFade\|DOAnchorPos\|Sequence\|SetEase\|UIAnim" <PanelScript>.cs`. Panel dùng
  VTC UI (`UIPanel`/`UIElement`) thì In/Out animation (Move, Rotate, Scale, Fade) nằm trên Inspector của `UIElement`,
  đọc bằng `rql-query`.

Mục đích: dùng lại bộ animation đang có, và biết transform nào đã bị điều khiển, để phương án được chọn lắp vào mà không
đá nhau với `UIElement`.

### 3. Chụp UI thật vào file preview

1. Chép `assets/template.html` vào thư mục scratchpad (không có thì thư mục tạm của hệ thống, không để trong `Assets/`),
   đặt tên `fx-<chủ-đề>-<khoảnh-khắc>.html`.
2. Gọi `script-execute` (body mode, một dòng):

   ```csharp
   return Vtcong.UiPreview.UiCapture.Run("<target>", "<đường dẫn tuyệt đối tới file html>", splitChildren: true);
   ```

   - `target`: đường dẫn trong Hierarchy của scene đang mở (`Canvas/ShopPanel/Board`), hoặc prefab kèm đường dẫn con
     (`Assets/.../ShopPanel.prefab::Board`). Chọn đúng phần tử sẽ chuyển động (thường là bảng/khung), không chọn cả Canvas.
   - `splitChildren: true` tách thêm từng con trực tiếp của target thành lớp riêng, cần khi muốn hiện lần lượt.
   - `imageScale` (mặc định 0.5) giữ file nhẹ; cần nét hơn thì 1.
3. Kết quả trả về: độ phân giải chuẩn, đường dẫn `<tên>-full.png`, và danh sách lớp kèm vị trí. **Mở ảnh `-full.png`
   bằng Read để nhìn UI thật** trước khi nghĩ phương án: màu, khối nào nổi bật, chỗ nào trống.

Script làm trên bản sao trong preview scene: scene và prefab gốc không bị sửa. Panel đang ẩn (CanvasGroup alpha 0, Canvas
tắt) vẫn được bật lên để chụp. Script nằm trong VTC_Orther (`Editor/UiPreview`); project không có VTC_Orther hoặc không
có Unity MCP thì báo người dùng và chuyển sang khối giả.

Các lớp có sẵn để dùng trong `render`:

| Lớp | Nội dung |
|---|---|
| `bg` | Mọi thứ của Canvas trừ target (nền mờ, HUD phía sau), full màn hình |
| `target` | Cả target và con của nó, cắt sát |
| `self` | Chỉ Graphic của chính target, không có con (khi `splitChildren`) |
| `<TênCon>` | Từng con trực tiếp của target (khi `splitChildren`), tên đã đổi ký tự lạ thành `_` |

### 4. Chọn 4 phương án theo một trục

Chọn một trục trong `reference/fx-vocabulary.md` (ví dụ *tiết chế > hoành tráng*, hoặc *cơ khí / mềm mại / vật lý /
cách điệu*), mỗi phương án nằm ở một nấc. Trước khi viết HTML, ghi cho mỗi phương án: tên, một dòng mô tả, và công thức
Unity. Không viết được công thức Unity thì phương án đó không có thật.

### 5. Viết hiệu ứng

Trong file đã chụp, chỉ thay `SUBJECT` và mảng `EFFECTS`. Không đụng vào dòng `const SHOT = {...}` (dữ liệu ảnh, rất dài:
sửa bằng script hoặc thay đúng đoạn `const EFFECTS = [` ... `];`, không đọc cả file). Khung (lưới, phát lại, tốc độ, lặp,
sáng/tối) đã xong: không viết lại, không đổi giao diện.

Mỗi phần tử:

```js
{
  key: 'A',
  name: 'Pop & Settle',
  desc: 'Bảng phóng 0→1.06→1, nền mờ dần phía dưới.',
  unity: 'board.DOScale(1f, .32f).SetEase(Ease.OutBack, 1.7f) + cg.DOFade(1, .12f)',
  cycle: 1800,                 // ms giữa hai lần tự phát lại
  render(stage, H) { ... }     // dựng DOM + chạy animation
}
```

Ví dụ với ảnh thật:

```js
render(stage,H){
  const bg=H.layer(stage,'bg'), board=H.layer(stage,'target');
  H.anim(bg,[{opacity:0},{opacity:1}],{duration:150});
  H.anim(board,[{transform:`translateY(${H.u(stage,600)}px)`,opacity:0},{transform:'translateY(0)',opacity:1}],
         {duration:360,easing:H.EASE.outCubic});
}
```

Quy tắc trong `render`:
- `H.layer(stage, tên)` trả về `<img>` đặt đúng chỗ, `transform-origin` là pivot thật trong Unity. Lớp nào không gọi thì
  không hiện, nên luôn gọi `bg` trước (trừ khi hiệu ứng là làm nền hiện dần).
- Khoảng cách viết theo đơn vị Unity rồi đổi bằng `H.u(stage, v)`: `DOAnchorPosY(600)` là `translateY(${H.u(stage,600)}px)`.
  Lớp ảnh không cần `translate(-50%,-50%)` như khối giả `.m`.
- Dùng `H.anim(el, frames, opts)` để ăn theo thanh tốc độ. Nối tiếp bằng `delay`, **không dùng `setTimeout`**.
- Dùng `H.EASE.*` để đường cong preview và DOTween là một.
- Chỉ khi chưa có UI thật: dựng bằng `H.panel/H.button/H.pill/H.card`.
- Ô `unity` ghi theo thứ tự ưu tiên: thiết lập Inspector In/Out của `UIElement` nếu đủ; `UIAnim` (kiểu nào, thông số)
  nếu là hiệu ứng lặp của nút/icon; còn lại DOTween `Sequence`.

### 6. Mở cho người dùng xem

Windows: `Invoke-Item "<đường dẫn đầy đủ>"` (PowerShell) hoặc `start "" "<đường dẫn>"`. macOS: `open "<đường dẫn>"`.

Rồi trong chat liệt kê 4 phương án trong **một khối ngắn**: chữ cái, tên, mỗi cái một dòng (tiếng Việt). Không dán
code, không giải thích khung. Kết thúc bằng câu hỏi chọn A / B / C / D (người dùng có thể trả lời kiểu "A nhưng chậm
hơn", cứ đón nhận việc trộn).

### 7. Sửa tiếp hoặc làm thật

- **Muốn chỉnh** > sửa chính file đó rồi mở lại. Không tạo file thứ hai: người dùng đang so với cái vừa xem.
- **Đã chọn** > chuyển sang `game-coding` (và `prefab-naming` nếu tạo prefab), làm đúng phương án đó từ ô `unity`.
  Giữ nguyên file HTML làm bản mô tả.

## Web > Unity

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

Easing (DOTween ↔ CSS, `H.EASE` đã có sẵn):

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

Thời gian: ms của CSS chia 1000 = giây của DOTween. Giữ y nhau để preview chính là bản mô tả.

## Bẫy

- **`getAnimations()` cần một frame.** Khung đã chờ một rAF trước khi đặt tốc độ. Animation tạo muộn hơn sẽ không ăn
  thanh tốc độ, nên mới cấm `setTimeout`.
- **Lặp tự động che mất đoạn vào.** `cycle` phải ≥ tổng thời gian + 700ms đứng yên, không thì người dùng không thấy
  trạng thái cuối.
- **Không publish ra Artifact mặc định.** File local mở ngay và sửa tại chỗ. Chỉ publish khi người dùng cần link chia sẻ.
- **Thiếu âm thanh.** Phương án nào ăn tiền nhờ tiếng va/vút thì ghi trên thẻ (`sfx: va khi chạm`) thay vì làm animation
  quá tay để bù.
- **`UIElement` có thể đang giữ transform** của panel. Nếu bước 2 thấy In/Out animation đã bật, phương án được chọn phải
  thay hẳn thiết lập đó hoặc nối vào `OnInAnimationsFinish`, không chồng thêm một `DOScale` lên cùng RectTransform.
- **Hiệu ứng lặp phải dừng khi ẩn.** Vòng lặp DOTween tự viết phải bị kill khi panel ẩn, không thì nó sống sau khi popup
  đóng.
- **Ảnh chụp chỉ có Canvas chứa target.** Canvas khác, UI world space, particle và model 3D sau UI không vào ảnh. Hiệu ứng
  dựa vào chúng thì ghi chú trên thẻ.
- **Chữ trống trong ảnh** nghĩa là TextMeshPro thiếu font asset (project chưa import TMP Essentials), không phải lỗi chụp:
  báo người dùng thay vì vẽ chữ giả đè lên.
- **Chụp lại phải chép lại template.** `UiCapture` chỉ thay được dòng `const SHOT = null;`; file đã chụp rồi sẽ báo lỗi.
  Chép template mới, chụp, rồi dán lại mảng `EFFECTS` cũ.

## File

- `assets/template.html`: khung preview, có sẵn 4 hiệu ứng mẫu chạy được. Thay `EFFECTS`, giữ phần còn lại.
- `Vtcong.UiPreview.UiCapture` (VTC_Orther `Editor/UiPreview/UiCapture.cs`): chụp UI thật thành các lớp và nhúng vào HTML.
- `reference/fx-vocabulary.md`: các trục khác biệt, menu hiệu ứng theo từng loại phần tử, bảng nhịp/easing.
