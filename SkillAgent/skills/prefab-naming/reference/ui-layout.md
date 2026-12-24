# Layout UI và dựng UI từ ảnh

Mục lục: anchor, pivot, thứ tự lớp, chỗ đặt panel, dựng từ ảnh mockup, tự kiểm.

## Anchor: neo vào chỗ phần tử đang bám

Anchor mặc định ở giữa giữ khoảng cách tới tâm canvas, nên đổi tỉ lệ màn hình là phần tử sát mép bị trôi.

| Phần tử nằm ở | Anchor |
|---|---|
| Góc trên: nút đóng, badge | top / right hoặc top / left |
| Nhóm tiêu đề: icon + chữ | top / left, cả nhóm cùng anchor |
| Mép trên hoặc mép dưới, canh giữa | top / center, bottom / center |
| Cột nút bên hông | middle / left hoặc middle / right |
| Bảng, vòng quay, nội dung popup | middle / center |
| Nền mờ, vùng chạm, thanh kéo hết chiều | stretch theo chiều đó |

- Chỉ áp dụng cho con của rect co giãn theo màn hình (gốc panel, nhóm stretch). Con của khung kích thước cố định giữ anchor
  giữa, không sửa.
- Phần tử bám vào bảng thì là con của bảng và neo vào góc của bảng, không đặt ở gốc panel rồi canh bằng mắt.
- Màn hình tai thỏ: dùng `SafeAreaFitter` của VTC_Orther nếu project đã có.
- **Đổi anchor không được làm phần tử dịch chuyển.** Trong Editor chọn preset không giữ Alt. Bằng script:

```csharp
// đổi anchor, giữ nguyên vị trí và kích thước
static void SetAnchor(RectTransform rt, Vector2 newMin, Vector2 newMax)
{
    var size = ((RectTransform)rt.parent).rect.size;
    var min = rt.anchorMin * size + rt.offsetMin;
    var max = rt.anchorMax * size + rt.offsetMax;
    rt.anchorMin = newMin;
    rt.anchorMax = newMax;
    rt.offsetMin = min - newMin * size;
    rt.offsetMax = max - newMax * size;
}
```

- `PrefabUtility.LoadPrefabContents` không có Canvas nên `rect.size` của gốc panel là 0: làm trong prefab stage, hoặc tự tính
  kích thước từ độ phân giải chuẩn.
- Panel là prefab lồng trong prefab UI hoặc scene: instance có thể giữ `anchoredPosition` riêng. Sửa anchor trên prefab xong
  phải kiểm tra lại instance trong Play mode.

## Pivot

Rect kích thước cố định để pivot `(0.5, 0.5)`. Chỉ dời pivot về mép khi phần tử lớn lên từ mép đó: chữ tự giãn, thanh fill, scale
bung ra từ góc.

## Thứ tự lớp

- Mỗi panel có `Canvas` riêng, bật `overrideSorting` và đặt `sortingOrder`; không dựa vào thứ tự anh em trong Hierarchy.
- Giữ dải số của project. Chưa có thì dùng: HUD 50, popup 200, toast 210, hiệu ứng nhận thưởng 290, chuyển màn và mất mạng 300,
  tutorial 500. Lớp nền mờ thấp hơn panel của nó 1.

## Chỗ đặt panel trong Editor

- Các panel không đè lên nhau trong Editor: mỗi panel một ô riêng quanh tâm, bước đều và lớn hơn canvas.
- Khi đó prefab phải tự về giữa lúc chạy: bật `useCustomStartAnchoredPosition`, `customStartAnchoredPosition = (0, 0, 0)` trên
  `UIElement`.
- HUD luôn hiện thì đặt ở `(0, 0)` và không tính là popup đang mở, để không khoá các nút chờ popup đóng.

## Dựng UI từ ảnh mockup

1. **Đọc ảnh thành danh sách**: vùng nào, phần nào lặp lại (mỗi loại một prefab item), phần nào bỏ qua (khung máy, banner quảng
   cáo). Hỏi user một lần duy nhất cho các điểm ảnh không nói rõ.
2. **Tìm đúng sprite theo tỉ lệ rộng/cao**, không theo màu: liệt kê `tên, rộng x cao, tỉ lệ, border` bằng một lần
   `script-execute`. Tìm trong folder của màn hình đó trước, rồi folder dùng chung. Sprite đúng thì đặt `Simple` ở kích thước gốc
   là khớp; phải kéo méo hoặc nhuộm màu mới vừa nghĩa là lấy nhầm sprite.
3. **Mockup cùng độ phân giải chuẩn thì 1 pixel = 1 đơn vị canvas.** Gốc giữa: `x = px - rộng/2`, `y = cao/2 - py`.
4. Viết script, biên dịch, dựng prefab theo mục "Agent tự tạo prefab".
5. **Canh bằng ảnh chồng**: Play mode, Game View đúng tỉ lệ chuẩn, phủ mockup alpha 0.5 lên trên cùng (`RawImage`, tắt
   `raycastTarget`), chụp màn hình. Viền đôi là lệch vị trí, viền dày một bên là sai kích thước. Sửa tới khi hết, rồi bỏ lớp phủ.

## Tự kiểm

1. Phần tử sát mép có anchor ở mép đó; con của khung cố định không bị sửa.
2. Chụp ở tỉ lệ hẹp nhất và rộng nhất game hỗ trợ, không phần tử nào trôi hay bị cắt.
3. Phần tử lặp lại là instance của prefab riêng.
