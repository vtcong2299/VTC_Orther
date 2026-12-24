---
name: ui-preview
description: Xem trước hiệu ứng/animation UI trên trình duyệt trước khi code Unity - chụp UI thật trong scene/prefab, dựng một file HTML chạy offline với 4 phương án (A/B/C/D) để người dùng chọn, mỗi phương án kèm công thức DOTween / VTC UI. BẮT BUỘC dùng khi prompt có "ui-preview", "ui_preview", "dùng preview", "preview trước", "cho xem trước rồi làm". Cũng dùng trước khi làm animation UI chưa chốt kiểu cho panel, popup, nút, số tiền tăng, nhận thưởng, mở khoá, chuyển màn - "làm hiệu ứng cho X", "gợi ý animation", "cho vài option hiệu ứng", "panel này mở kiểu gì cho đẹp", "brainstorm effect".
---

# UI Preview

Kết quả của skill là **một file HTML và lựa chọn của người dùng**. Chưa viết code Unity trước khi người dùng chọn.

## Bắt buộc

1. **Một file, chạy khi tắt mạng.** Không CDN, `import`, font hay ảnh ngoài.
2. **Chỉ animate `transform` / `opacity` / `filter`.** Không `width`, `height`, `top`, `left`, `margin`,
   `background-position`.
3. **Phương án nào cũng làm được trong Unity** bằng DOTween, In/Out animation của VTC UI (`UIElement`) hoặc `UIAnim` của
   VTC_Orther. Cần particle mà project chưa có `Coffee.UIExtensions.UIParticle` thì ghi `⚠ cần UIParticle` trên thẻ và hỏi
   lại. Blur thật, méo theo pixel, shader riêng: bỏ, hoặc ghi `⚠ cần shader`.
4. **4 phương án khác hẳn nhau**, không hai cái nào chung động tác chính. Bốn kiểu scale khác ease là hỏng.
5. **Dùng ảnh chụp UI thật** bằng `UiCapture`. Chỉ dùng khối giả `H.panel/H.button/...` khi UI chưa dựng trong Unity, hoặc
   không có VTC_Orther / Unity MCP, và phải nói rõ với người dùng.
6. **Nhịp 0.15s đến 0.6s.** Phản hồi bấm tối đa 0.3s. Chuỗi nhận thưởng tối đa khoảng 1.2s và bỏ qua được. Ghi số giây lên thẻ.

## Các bước

### 1. Chốt khoảnh khắc

Cần biết **phần tử nào** và **lúc nào** (mở / đóng / bấm / nhận / mở khoá / đứng yên / chuyển màn). Suy ra từ yêu cầu; thật
sự mơ hồ mới hỏi **một** câu gộp cả hai. Không hỏi người dùng thích phong cách nào.

### 2. Tìm UI và animation đang có (tối đa 3 lệnh)

- Phần tử: Unity MCP `rql-query`, vd `find("Canvas") | descendants | select $path, activeSelf` hoặc
  `assets("t:Prefab ShopPanel") | select $path`. Không grep YAML.
- Animation: `grep -n "DOScale\|DOFade\|DOAnchorPos\|Sequence\|SetEase\|UIAnim" <PanelScript>.cs`. Panel dùng VTC UI
  (`UIPanel`/`UIElement`) thì đọc In/Out animation trên Inspector bằng `rql-query`.

Mục đích là dùng lại animation đang có và biết transform nào đã bị điều khiển.

### 3. Chụp UI thật

1. Chép `assets/template.html` vào scratchpad (hoặc thư mục tạm, không để trong `Assets/`), đặt tên
   `fx-<chủ-đề>-<khoảnh-khắc>.html`.
2. Gọi Unity MCP `script-execute` (body mode):

   ```csharp
   return Vtcong.UiPreview.UiCapture.Run("<target>", "<đường dẫn tuyệt đối tới file html>", splitChildren: true);
   ```

   - `target`: đường dẫn Hierarchy trong scene đang mở (`Canvas/ShopPanel/Board`) hoặc `Assets/.../ShopPanel.prefab::Board`.
     Chọn đúng phần tử sẽ chuyển động, không chọn cả Canvas.
   - `splitChildren: true` khi muốn từng con hiện lần lượt. `imageScale` mặc định 0.5, cần nét hơn thì 1.
3. **Mở ảnh `<tên>-full.png` bằng Read** để nhìn UI thật trước khi nghĩ phương án.

`UiCapture` làm trên bản sao, không sửa scene hay prefab gốc; panel đang ẩn vẫn chụp được. Lớp có sẵn trong `render`:

| Lớp | Nội dung |
|---|---|
| `bg` | Mọi thứ của Canvas trừ target, full màn hình |
| `target` | Target và con của nó, cắt sát |
| `self` | Chỉ Graphic của target (khi `splitChildren`) |
| `<TênCon>` | Từng con trực tiếp (khi `splitChildren`), ký tự lạ đổi thành `_` |

Lưu ý khi chụp:
- Canvas khác, UI world space, particle và model 3D không vào ảnh: hiệu ứng dựa vào chúng thì ghi chú trên thẻ.
- Chữ trống nghĩa là project thiếu TMP Essentials: báo người dùng, không vẽ chữ giả.
- File đã chụp không chụp lại được: chép template mới, chụp, rồi dán lại mảng `EFFECTS` cũ.

### 4. Chọn 4 phương án

Đọc [reference/fx-vocabulary.md](reference/fx-vocabulary.md), chọn một trục, mỗi phương án ở một nấc. Ghi trước tên, một dòng
mô tả và công thức Unity cho từng phương án (cách đổi web sang Unity: [reference/web-to-unity.md](reference/web-to-unity.md)).

### 5. Viết hiệu ứng

Chỉ thay `SUBJECT` và mảng `EFFECTS`, giữ nguyên khung. Dòng `const SHOT = {...}` rất dài: không đọc cả file, sửa bằng script
hoặc thay đúng đoạn `const EFFECTS = [` ... `];`.

```js
{
  key: 'A',
  name: 'Slide Up',
  desc: 'Bảng trượt từ dưới lên, nền mờ dần.',
  unity: 'board.DOAnchorPosY(0, .36f).From(-600).SetEase(Ease.OutCubic) + cg.DOFade(1, .15f)',
  cycle: 1800,   // ms giữa hai lần phát lại, >= tổng thời gian + 700
  render(stage,H){
    const bg=H.layer(stage,'bg'), board=H.layer(stage,'target');
    H.anim(bg,[{opacity:0},{opacity:1}],{duration:150});
    H.anim(board,[{transform:`translateY(${H.u(stage,600)}px)`,opacity:0},{transform:'translateY(0)',opacity:1}],
           {duration:360,easing:H.EASE.outCubic});
  }
}
```

- `H.layer(stage, tên)` đặt lớp đúng chỗ với pivot thật. Lớp không gọi thì không hiện, nên gọi `bg` trước. Lớp ảnh không
  cần `translate(-50%,-50%)` như khối giả `.m`.
- Khoảng cách theo đơn vị Unity, đổi bằng `H.u(stage, v)`.
- Luôn dùng `H.anim` và `H.EASE.*`. Nối tiếp bằng `delay`, **không `setTimeout`** (không ăn thanh tốc độ).
- Ô `unity` ưu tiên: In/Out của `UIElement`; `UIAnim` cho hiệu ứng lặp của nút/icon; còn lại DOTween `Sequence`.
- Hiệu ứng cần tiếng thì ghi trên thẻ (`sfx: va khi chạm`).

### 6. Mở cho người dùng xem

`Invoke-Item "<đường dẫn đầy đủ>"` (Windows) hoặc `open "<đường dẫn>"` (macOS). Không publish Artifact trừ khi người dùng cần
link. Trong chat liệt kê 4 phương án, mỗi cái một dòng tiếng Việt, không dán code, kết thúc bằng câu hỏi chọn A / B / C / D
(được trộn, vd "A nhưng chậm hơn").

### 7. Sửa tiếp hoặc làm thật

- **Muốn chỉnh**: sửa chính file đó rồi mở lại, không tạo file thứ hai.
- **Đã chọn**: làm trong Unity theo `game-coding` (và `prefab-naming` nếu tạo prefab), giữ đúng thời gian và ease trong ô
  `unity`, giữ file HTML làm bản mô tả.
  - `UIElement` đã bật In/Out animation thì thay hẳn thiết lập đó hoặc nối vào `OnInAnimationsFinish`, không chồng thêm
    tween lên cùng RectTransform.
  - Tween lặp phải bị kill khi panel ẩn.
