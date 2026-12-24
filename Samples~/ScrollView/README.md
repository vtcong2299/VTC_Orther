# VTC ScrollView (LoopScroll)

Danh sách cuộn cho uGUI, chỉ dựng các item nằm trong và sát khung nhìn rồi dùng lại khi cuộn. Danh sách 10.000 dòng vẫn chỉ
cần hơn chục object.

- 3 kiểu xếp: `List`, `Grid`, `Staggered` (cột so le).
- Chọn item, thêm/xóa, tải thêm, snap, lật trang, cuộn vòng, 18 kiểu animation làm sẵn.
- Chỉ cần uGUI, Unity 2022.3 trở lên. Không cần DOTween. Namespace `Vtcong.Scroll`.

Trong code chỉ cần nhớ 2 class: `LoopScroll` (component) và `ScrollData<T>` (dữ liệu, nhận về từ `Bind`).

## Setup trong 4 bước

1. **Import**: menu **VTC > Orther Parts > Import ScrollView**, code nằm ở `Assets/VTC_Orther/ScrollView`.
2. **Tạo danh sách**: chuột phải trong Hierarchy, **VTC > Scroll View**, chọn **List Vertical**, **List Horizontal**, **Grid** hoặc
   **Staggered**. Canvas và EventSystem thiếu thì được tạo luôn, kèm item mẫu `ItemSample`.
3. **Làm item**: sửa `ItemSample` hoặc tạo prefab riêng, gắn script item ở **object gốc**, kéo vào tab **Items**.
4. **Gọi `Bind`** (code bên dưới).

Đèn trạng thái trong Inspector màu xanh là setup đúng. Có lỗi thì tab liên quan hiện câu báo, phần lớn có nút sửa.
**VTC > Scroll View > Validate Scene** kiểm tra mọi danh sách trong scene.

Code của bạn nằm trong `.asmdef` riêng thì thêm reference `vtcong.orther.scrollview` vào đó.

## Code tối thiểu

`RowItem.cs`, gắn ở gốc prefab item:

```csharp
using UnityEngine;
using UnityEngine.UI;

public class RowItem : MonoBehaviour
{
    [SerializeField] private Text _txtName;

    // item được dùng lại khi cuộn nên phải gán đủ mọi thứ đang hiển thị
    public void SetInfo(string rowName) => _txtName.text = rowName;
}
```

`PanelList.cs`, gắn ở panel:

```csharp
using System.Collections.Generic;
using UnityEngine;
using Vtcong.Scroll;

public class PanelList : MonoBehaviour
{
    [SerializeField] private LoopScroll _scroll;

    private ScrollData<string> _rows;

    // gọi một lần khi khởi tạo panel
    public void StartClass()
    {
        var names = new List<string> { "An", "Bình", "Chi" };
        _rows = _scroll.Bind<RowItem, string>(names, (item, data, index) => item.SetInfo(data));
    }

    // sửa qua ScrollData, danh sách tự cập nhật
    public void OnClickAdd() => _rows.Add("Dũng");
}
```

`Bind` chép dữ liệu ra danh sách riêng. Sửa `names` sau đó không có tác dụng, phải sửa qua `_rows`.

## Tra nhanh

| Muốn | Gọi |
|---|---|
| Thay toàn bộ dữ liệu | `_rows.SetData(list)`; giữ chỗ đang cuộn: `SetData(list, resetPos: false)` |
| Thêm | `Add`, `AddRange`, `InsertAt(index, data)`, `InsertRange(index, list, keepView)` |
| Xóa | `RemoveAt`, `Remove(data)`, `RemoveRange`, `RemoveAll(điều kiện)`, `Clear` |
| Gom nhiều lần sửa thành một lượt vẽ | `using (_rows.Batch()) { ... }` |
| Nội dung một item vừa đổi | `RefreshItem(data)`, `RefreshAt(index)`; vẽ lại tất cả: `Refresh()` |
| Chọn item | `Select(index)`, `-1` là bỏ chọn; dùng bản `Bind` có `(item, data, index, isSelected)` |
| Cuộn tới | `ScrollTo(index, ScrollAlign.Center, 0.4f)`, `ScrollToEnd()` |
| Tải thêm | `SetLoadMore(onLoadMore, remain: 3)`, tải xong gọi `LoadMoreDone(hasMore)` |
| Chat, tải tin cũ ở đầu | `SetLoadMore(onLoadMore, atStart: true)` và `InsertRange(0, list, keepView: true)` |
| Cuộn vòng vô tận | `BindLoop` thay cho `Bind`, chỉ dùng với `List` |
| Lật trang (`Grid` là lật từng hàng) | Bật **Paging** trong tab **Scroll** hoặc gọi `_scroll.UsePaging()`; sang trang: `_scroll.SnapTo(index)` |
| Biết đang ở trang nào | `_scroll.OnSnapChanged += index => ...` |
| Đổi số cột lúc đang chạy (`Grid`, `Staggered`) | `_scroll.LineCount = 4` |
| Chạy lại hiệu ứng mở | `_scroll.PlayIntro()` |

**Nhiều loại item**: kéo mọi prefab vào tab **Items**, rồi truyền thêm `getPrefab` làm tham số cuối của `Bind`, ví dụ
`(data, index) => data.IsMe ? _mePrefab : _otherPrefab`.

**Tải thêm từ server**: tải lỗi cũng phải gọi `LoadMoreDone(true)`, nếu không danh sách sẽ chờ mãi và không tải lại. Dùng
coroutine thì gọi cả trong `OnDisable`, vì tắt panel làm coroutine dừng giữa chừng. Xem `Demo/Scripts/Rank/PanelRank.cs`.

## Prefab item

```
ItemRow            <- gốc: RectTransform + script item, vị trí do LoopScroll đặt
 '- Fx             <- hiệu ứng theo vị trí trong khung nhìn
      '- Content   <- hiệu ứng mở, chèn, xóa, nhấn
           '- ảnh, chữ, nút...
```

- Chỉ cần `Fx > Content` khi dùng animation. Thiếu cả hai thì vẫn cuộn bình thường nhưng animation chỉ còn mờ dần. Bấm
  **Bọc Fx > Content** trong tab **Animation** để tự sắp lại.
- `List` và `Staggered`: gốc phải có chiều dài lớn hơn 0 và không stretch theo chiều cuộn.
- `Grid`: gốc bị stretch thì phải điền **Cell Size**, để trống thì Console báo lỗi và tạm dùng ô 100 px.
- Item cao thấp khác nhau: đổi chiều cao của gốc trong `SetInfo`, hoặc gắn `ContentSizeFitter` ở gốc prefab.

## Animation

Tab **Animation**, tích **Enabled** (mặc định tắt), chọn một kiểu trong **Styles**, bấm các nút **▶** để xem thử. Dùng chung
cho nhiều danh sách: **Save as preset** rồi gán vào ô **Anim Preset**.

## Giới hạn

- Không sửa dữ liệu, cuộn hay `Bind` bên trong `onShow`, `getPrefab`, `OnItemShown`: lệnh bị chặn và Console báo lỗi.
- Không tự `Destroy` object của item. Muốn bỏ item thì gọi `RemoveAt`, nếu không item sẽ được dựng lại.
- `Content` không được có `LayoutGroup` hay `ContentSizeFitter`.
- `SetLoadMore` không tự gọi khi danh sách đang trống: tự tải trang đầu rồi `Bind`.
- `Staggered` không có snap, lật trang. `ScrollTo` tới item xa phải gọi `onShow` cho mọi item chưa đo đứng trước nó, nên tránh
  nhảy xa khi có hàng nghìn item.
- Danh sách ngang đặt trong danh sách dọc: kéo dọc trên vùng danh sách ngang không làm danh sách ngoài cuộn.
- `Grid` không tự đặt trục cuộn, phải bật đúng **Horizontal** hoặc **Vertical** trong tab **Scroll**.

## Gặp lỗi

| Hiện tượng | Cách xử lý |
|---|---|
| Không thấy item nào | Kiểm tra đã gọi `Bind` chưa, rồi xem Console: setup sai thì câu lỗi nói rõ thiếu gì |
| "thiếu script ... ở object gốc" | Gắn script item vào gốc prefab, không gắn ở object con |
| Item hiện dữ liệu của dòng khác | `SetInfo` chưa gán đủ, ví dụ có chỗ bật icon mà không có chỗ tắt |
| Bấm nút trong item ra sai dòng | Đừng nhớ `index`, nó đổi khi thêm/xóa. Nhớ `data` rồi gọi `IndexOf(data)` |
| "ScrollData này không còn điều khiển view" | Đang giữ `ScrollData` của lần `Bind` cũ, dùng bản mới nhất |

## Demo

Mở `Demo/Scenes/Scn_LoopScrollDemo.unity` rồi bấm Play: xếp hạng, túi đồ, chat, shop, album, lật trang, con lăn, thử animation.
Không cần thì xóa cả thư mục `Demo`.

Người mới nên xem `Demo/Scenes/Scn_SwordDemo.unity` trước: chỉ có 1 panel và 1 item, hiện danh sách kiếm rồi bán, nhận thêm
lúc đang cuộn.
