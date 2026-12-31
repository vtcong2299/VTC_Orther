# VTC Orther

Các component và công cụ Editor lẻ dùng chung, package `com.vtcong.orther`.

## Cài đặt

**Window > Package Manager > + > Add package from git URL**, dán:

```
https://github.com/vtcong2299/VTC_Orther.git
```

Cập nhật: trong Package Manager chọn **VTC Orther > Update**, hoặc xoá dòng `com.vtcong.orther` trong
`Packages/packages-lock.json` rồi quay lại Unity.

Project từng import bản `.unitypackage` cũ (thư mục `Assets/VTC_Orther`) phải **xoá thư mục đó trước** khi cài lần đầu bằng
git: hai bản trùng GUID và trùng class. Project có bản Joystick cũ trong `Assets/_GameBase/Scripts/Input` cũng nên xoá
bản đó, vì `Joystick`, `DynamicJoystick`, `TouchField` trong package giữ nguyên GUID, prefab cũ vẫn trỏ đúng.

Phần còn lại trong package cài từ git là chỉ đọc: sửa code thì sửa ở repo rồi Update.

## Core, UI, Joystick, ScrollView, Touch: sửa được trong từng project

Năm phần này không chạy từ package mà được chép vào `Assets/VTC_Orther` của project, nên sửa code, prefab thoải mái.

- **Project cài mới**: bấm **VTC > Orther Parts > Import Core**, **Import UI**, **Import Joystick**, **Import ScrollView** hoặc **Import Touch**, cần phần nào chép phần đó.
- **Project đang ở 1.26.x**: update là tự chép đủ Core, UI, Joystick, reference giữ nguyên (ScrollView, Touch là phần mới, muốn dùng thì bấm Import). Đợi biên dịch xong rồi commit
  `Assets/VTC_Orther` vào git của game.
- **Project ở bản cũ hơn 1.26.0**: update lên 1.26.1 trước, bằng cách thêm `#6a7289a` vào cuối URL trong `Packages/manifest.json`, đợi biên
  dịch xong rồi bỏ đoạn đó để lên bản mới nhất.
- **Console báo thiếu class và menu không chạy**: vào **Package Manager > VTC Orther > Samples** bấm Import từng phần. Trong lúc
  còn Missing Script thì không lưu prefab, scene.
- Chỉ import một lần. Bản mới của package không ghi đè phần đã chép; muốn lấy bản mới thì so với `Samples~` trong package rồi
  chép tay, giữ nguyên file `.meta`.

## Cần có sẵn trong project

Phần nào thiếu package phụ thuộc thì tự bỏ qua, không lỗi biên dịch.

| Thư mục | Assembly | Cần |
|---|---|---|
| `UI` | `vtcong.orther.ui` | VTC UI (`com.vtcong.ui`) hoặc Naba UI (`com.nabagame.ui`), cả hai đã kèm DOTween, và Odin Inspector |
| `Core` | `vtcong.orther.core` | uGUI + TextMeshPro. URP không bắt buộc |
| `Core/CameraForward` | `vtcong.orther.cameraforward` | VTC Custom Behaviour (`com.vtcong.custombehaviour`) |
| `Joystick` | `vtcong.orther.joystick` (+ `.editor`) | uGUI. Chạy được cả với Input Manager cũ lẫn project chỉ bật Input System |
| `ScrollView` | `vtcong.orther.scrollview` (+ `.editor`, `.demo`) | uGUI. Scene demo chạy được với cả Input Manager cũ lẫn Input System. Xem mục [ScrollView](#scrollview) |
| `Touch` | `vtcong.orther.touch` (+ `.demo`) | uGUI. Chạy được với cả Input Manager cũ lẫn Input System. Xem mục [Touch](#touch) |
| `NavMesh` | `vtcong.orther.navmesh` | Không cần gì thêm (NavMeshAgent có sẵn trong Unity) |
| `Editor` | `vtcong.orther.editor` | Không cần gì thêm. Nút Scene trên thanh công cụ chính cần Unity 6.3 trở lên |
| `Editor/NavMeshPainter` | `vtcong.orther.navmesh.editor` | AI Navigation (`com.unity.ai.navigation`). Project không có package này thì phần này tự bỏ qua, không lỗi biên dịch |
| `Editor/ColliderSetup` | `vtcong.orther.collidersetup.editor` | Odin Inspector. Project không có Odin thì phần này tự bỏ qua, không lỗi biên dịch |
| `Editor/UiPreview` | `vtcong.orther.uipreview.editor` | uGUI. Chỉ có `UiCapture`, dùng cho skill `ui-preview` (chụp UI thật thành lớp ảnh) |
| `Vibration` | `vtcong.orther.vibration` | Nice Vibrations (Asset Store, import vào `Assets`). Có Nice Vibrations thì `VTC_NICEVIBRATIONS` tự bật; không có thì phần này tự bỏ qua, không lỗi biên dịch |
| `SdfTerrain` | `vtcong.orther.sdfterrain` (+ `.editor`) | Không cần gì thêm. Shader mẫu cần URP; project khác URP thì gán material riêng |
| `SkillAgent` | (không có code) | Không cần gì thêm |

Mọi công cụ Editor nằm trong menu **VTC**.

## UI

| Component | Việc |
|---|---|
| `UIAnim` | Anim lặp hoặc phát một lần cho nút/icon (Scale, Pulse, Bounce, Shake, Float, Spin, Move, FadeIn, Tada, Flip, Blink...) |
| `EdgeSlide` | Dạt nút/icon ra 4 biên khi panel ẩn, dạt về khi panel hiện. Đóng panel bằng `HidePanel()` để anim dạt chạy đủ |
| `ReplaceTMPFont` | Nút Odin đổi mọi TMP_Text trong scene đang dùng `oldFont` sang `newFont` |
| `HighlightPanel`, `HighlightItem`, `RaycastHole`, `BackGroundsMask`, `MaskFixForHighlight` | Làm nổi một phần tử UI và chặn click phần còn lại |

Giá trị số của `UIAnimType` được lưu trong prefab: chỉ thêm kiểu mới ở cuối, không đánh lại số.

### Làm nổi một phần tử UI (HighlightPanel)

Kéo `Assets/VTC_Orther/UI/Prefabs/HighlightPanel.prefab` vào dưới Canvas (panel có sorting order 500, mở đầu ở trạng thái ẩn), rồi gọi:

```csharp
highlightPanel.SetTarget(btnPlayRect);    // mở và cho lỗ chạy tới nút; gọi tiếp với nút khác để chuyển bước
highlightPanel.SnapToTarget(btnPlayRect); // đặt lỗ vào nút ngay, không chạy
highlightPanel.ClosePanel();
highlightPanel.Focused += ShowHand;       // lỗ đã tới nơi
highlightPanel.TargetLost += SkipStep;    // target bị huỷ hoặc bị tắt
```

- Người chơi bấm được nút trong lỗ, phần còn lại bị chặn. Vùng bấm là hình chữ nhật của lỗ, kể cả khi sprite lỗ bo tròn.
- `padding` là tổng hai phía: 10 nghĩa là mỗi bên nới 5.
- Đổi hình lỗ bằng sprite trên `Hole`, đổi viền trên `ImgFrame`, đổi độ tối bằng màu của `Overlay`.
- `Hole` phải nằm trên `Overlay` trong Hierarchy. Phần tử nằm trong `Mask` mà gắn `HighlightItem` thì `Mask` đó cần thêm
  `MaskFixForHighlight`.
- Không đặt `Unmask` của UnmaskForUGUI chung chỗ: cả hai dùng stencil bit 7.

## Core

| Component | Việc |
|---|---|
| `CameraForward` (`Vtcong.Extensions`) | Xoay object luôn hướng về camera đang hiển thị; tuỳ chọn khoá trục Y, lật 180 độ |
| `SafeAreaFitter` (`Vtcong.Extensions`) | Co panel vào vùng an toàn, tự cập nhật khi xoay màn hình |
| `QuickOutline` | Viền quanh mesh; material nằm trong `QuickOutline/Resources/Materials` |
| `Scroll_Texture` | Cuộn texture tại chỗ cho RawImage, Image, Renderer, TMP |
| `SpriteFill` (`Vtcong.Extensions`) | Fill `SpriteRenderer` theo chiều ngang hoặc vòng tròn, không cần Canvas; material có sẵn trong `SpriteFill` |
| `ArrowToTarget`, `ScrollingArrow` | Mũi tên chỉ đường cho tutorial; prefab `ArrowRenderer` dùng sẵn |
| `BigNumberExtension` | `ToReadableString` (K, M, B...), `ToShortString` |
| `BotPoint` (`Common`) | Gizmo điểm đặt bot trong Scene view |
| `SC_FPSCounter` | Hiện FPS trên màn hình |

### Né tai thỏ và xoay màn hình (SafeAreaFitter)

Tạo một object con phủ kín panel, gắn **VTC > Safe Area Fitter**, đặt nút và chữ vào trong. Nền để ngoài object này thì
vẫn tràn hết màn hình.

```
Canvas
 '- PanelInGame        phủ kín màn hình
      |- ImgBackground
      '- SafeArea      <- SafeAreaFitter
           '- nút, chữ...
```

- `Portrait Edges`, `Landscape Edges`: các cạnh cần né khi màn dọc và màn ngang. Bỏ `Bottom` nếu muốn UI chạm đáy.
- `Balance Landscape`: màn ngang hai lề trái phải bằng nhau, UI không nhảy khi lật máy 180 độ. Không ảnh hưởng lề dưới của
  thanh home, lề đó do `Bottom` trong `Landscape Edges` quyết định.
- iPhone có tai thỏ luôn báo hai lề trái phải bằng nhau khi màn ngang. Muốn chỉ né bên có tai thỏ thì bật menu
  **VTC > Safe Area: Only Notch Side** (mặc định tắt). Menu áp dụng cho cả project bằng define `VTC_SAFEAREA_NOTCH_SIDE`
  (Android, iOS, Standalone) nên Unity sẽ biên dịch lại. Object bật `Balance Landscape` vẫn giữ hai lề bằng nhau.
- Object cha phải phủ kín màn hình. Component ghi đè anchor và offset của object nó gắn vào, nên không gắn chung với
  tween vị trí, Layout Group hay Content Size Fitter.
- Gắn sai chỗ (cha không phủ kín Canvas, chung với Layout Group hay Content Size Fitter) thì Console báo cảnh báo khi Play trong
  Editor.
- Chỉ chạy lúc Play. Xem thử bằng **Window > General > Device Simulator**, bấm nút xoay máy.

### Fill sprite trong 3D (SpriteFill)

Dùng cho thanh máu, vòng chờ, vòng xem quảng cáo đặt trong map. Gắn material `SpriteFillHorizontal` hoặc `SpriteFillRadial` vào
`SpriteRenderer`, thêm component **VTC > Sprite Fill**, rồi chỉnh `Fill Amount` hoặc gọi:

```csharp
_spriteFill.FillAmount = 0.5f; // 0 là ẩn hẳn, 1 là đầy
```

- `Right To Left` (ngang), `Start Angle` và `Counter Clockwise` (vòng tròn) chỉnh trên material. Cần kiểu khác thì nhân bản material.
- `ZTest = Always` để luôn vẽ đè lên model.
- `SpriteRenderer` để `Draw Mode = Simple`. Sprite Atlas tắt `Allow Rotation`. Vòng tròn quay quanh tâm phần hình của sprite.
- Project đã import Core từ trước: chép tay `Samples~/Core/SpriteFill` (kèm `.meta`) vào `Assets/VTC_Orther/Core`.

## Rung (Vibration)

Cần Nice Vibrations trong project. Package không chứa code của Nice Vibrations, chỉ gọi sang.

1. Bấm **VTC > Vibration Data**. Chưa có asset thì menu tạo `Assets/Resources/VibrationData.asset` với 3 kiểu `mild`,
   `strong`, `move`. Asset đang nằm chỗ khác thì menu chuyển vào `Assets/Resources`. Xong menu chọn asset đó trong Project.
2. Chỉnh từng kiểu trong `units`. Android dùng `intensity`, `sharpness`, `duration` (`fallbackHaptic` cho máy không
   hỗ trợ), iOS dùng `iosHaptic`.
3. Gọi rung ở bất kỳ đâu, không cần giữ tham chiếu:

```csharp
using Vtcong.Vibration;

VibrationData.Play(VibraType.mild);
VibrationData.IsOn = false;   // tắt theo setting của người chơi, mặc định true
```

Thêm kiểu rung mới: thêm giá trị vào enum `VibraType` trong package rồi thêm một dòng trong `units`.

## Joystick

| Component / prefab | Việc |
|---|---|
| `Joystick`, `DynamicJoystick` | Joystick ảo trên Canvas. Đọc `Direction` (hoặc `Horizontal`, `Vertical`) mỗi frame; `CanInput = false` để khoá. `DynamicJoystick` hiện nền tại chỗ chạm, thả tay thì ẩn |
| `TouchField` (`Common`) | Vùng vuốt xoay camera: đọc `TouchDist` (độ dời theo pixel mỗi frame); gán `IsBlocked` để chặn khi đang mở popup |
| Prefab `Joystick Pack/Prefabs/Dynamic Joystick` | Kéo vào Canvas là dùng được |
| Prefab `TouchCamera` | Canvas phủ màn hình có sẵn `TouchField` |

Canvas phải có `GraphicRaycaster` và scene phải có `EventSystem`. Class giữ nguyên tên và GUID như bản trong
`_GameBase`, nên prefab và code game cũ không phải sửa.

Mở popup lúc người chơi đang giữ joystick thì gọi `joystick.Release()`: input về 0 ngay (`DynamicJoystick` ẩn luôn vòng
joystick), kéo tiếp không có tác dụng cho tới khi nhấc tay và chạm lại.

## ScrollView

`LoopScroll` là danh sách cuộn chỉ dựng những item đang nằm trong khung nhìn, cuộn tới đâu dùng lại item tới đó. Danh sách
1000 phần tử cũng chỉ có vài chục object. Chỉ cần uGUI. Namespace `Vtcong.Scroll`.

Bảng tra hàm, cách xử lý lỗi thường gặp: `README.md` trong `Assets/VTC_Orther/ScrollView` sau khi import.

### Bắt đầu

1. Bấm **VTC > Orther Parts > Import ScrollView**, đợi Unity biên dịch xong. Code nằm ở `Assets/VTC_Orther/ScrollView`.
2. Chuột phải trong Hierarchy, chọn **VTC > Scroll View** rồi **List Vertical**, **List Horizontal**, **Grid** hoặc
   **Staggered** (cũng có trong menu **VTC > Scroll View**). Menu tạo `ScrollRect`, scrollbar, component **Loop Scroll**, một
   item mẫu `ItemSample` đang tắt, kèm Canvas và EventSystem nếu scene chưa có.
3. Làm item của mình: sửa item mẫu hoặc tạo prefab UI mới, gắn script item ở object gốc, rồi kéo vào tab **Items** trong
   Inspector của `LoopScroll` (thay cho item mẫu).
4. Gọi `Bind` từ code (ví dụ bên dưới). Inspector báo chỗ setup sai và có nút sửa cho phần lớn lỗi.

### Cấu trúc prefab item

```
ItemRow            <- gốc: RectTransform + script item. Vị trí của gốc do LoopScroll đặt
 '- Fx             <- hiệu ứng theo vị trí trong khung nhìn
      '- Content   <- hiệu ứng mở, chèn, xóa, nhấn
           '- ảnh, chữ, nút...
```

Đặt hình ảnh bên trong `Content`, không để `Image` hay `Text` ở gốc. Prefab thiếu cả `Fx` lẫn `Content` vẫn cuộn bình thường
nhưng chỉ chạy được hiệu ứng mờ dần; Inspector có nút **Bọc Fx > Content** để tự sắp lại.

### Chọn animation

Mở tab **Animation** trong Inspector của `LoopScroll`, tích **Enabled** (mặc định tắt), bấm một kiểu trong **Styles** (Gọn,
Nảy, Lướt ngang, Chiều sâu, Cửa hàng, Túi đồ, Bảng xếp hạng, Trò chuyện...) rồi chỉnh chi tiết bên dưới. Muốn nhiều danh
sách dùng chung thì bấm **Save as preset** và gán asset vào ô **Anim Preset**. Các nút **▶ Open**, **▶ Scroll**, **▶ Insert**,
**▶ Remove**, **▶ Press** để xem thử. Gọi `_scroll.PlayIntro()` để chạy lại hiệu ứng mở, ví dụ mỗi lần mở panel.

### Code mẫu

Ví dụ 1 là phần khung (mỗi class để trong một file riêng cùng tên). Các ví dụ sau là hàm thêm vào `PanelList`.

**1. Hiện danh sách**

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vtcong.Scroll;

// dữ liệu một dòng
public class RowData
{
    public string Name;
}

// gắn ở gốc prefab item
public class RowItem : MonoBehaviour
{
    [SerializeField] private Text _txtName;
    [SerializeField] private GameObject _selected;

    private Action _onClick;

    // đổ dữ liệu; item được dùng lại nên phải gán đủ mọi thứ đang hiển thị
    public void SetInfo(RowData data) => _txtName.text = data.Name;

    // bật khung chọn và nhớ việc cần làm khi bấm
    public void SetSelected(bool isSelected, Action onClick)
    {
        _selected.SetActive(isSelected);
        _onClick = onClick;
    }

    // gán vào onClick của Button trên prefab
    public void OnClickItem() => _onClick?.Invoke();
}

// panel chứa danh sách
public class PanelList : MonoBehaviour
{
    [SerializeField] private LoopScroll _scroll;

    private ScrollData<RowData> _rows;

    // gọi một lần khi khởi tạo panel
    public void StartClass() => _rows = _scroll.Bind<RowItem, RowData>(CreateRows(0, 50), (item, data, index) => item.SetInfo(data));

    // dữ liệu giả
    private static List<RowData> CreateRows(int first, int count)
    {
        var rows = new List<RowData>();
        for (int i = first; i < first + count; ++i) rows.Add(new RowData { Name = $"Dòng {i + 1}" });
        return rows;
    }
}
```

**2. Chọn item** (`onShow` nhận thêm `isSelected`; `Select` chỉ vẽ lại item cũ và item mới)

```csharp
    // hiện danh sách chọn được
    public void ShowSelectable()
    {
        _rows = _scroll.Bind<RowItem, RowData>(CreateRows(0, 50), (item, data, index, isSelected) =>
        {
            item.SetInfo(data);
            item.SetSelected(isSelected, () => _rows.Select(_rows.IndexOf(data)));
        });
    }
```

**3. Thêm, xóa** (sửa qua `ScrollData`, danh sách tự cập nhật, không cần `Bind` lại)

```csharp
    // thêm lên đầu
    public void OnClickAdd() => _rows.InsertAt(0, new RowData { Name = "Mới" });

    // xóa item đang chọn
    public void OnClickRemove()
    {
        if (_rows.SelectedIndex >= 0) _rows.RemoveAt(_rows.SelectedIndex);
    }

    // nhiều lần sửa gom thành một lượt vẽ
    public void ReplaceFirst()
    {
        using (_rows.Batch())
        {
            if (_rows.Count > 0) _rows.RemoveAt(0);
            _rows.Add(new RowData { Name = "Cuối" });
        }
    }
```

**4. Chat: chèn tin cũ lên đầu** (`keepView: true` giữ tin đang đọc đứng yên)

```csharp
    // mở ở tin mới nhất, kéo gần tới đầu thì lấy tin cũ
    public void ShowChat()
    {
        _rows = _scroll.Bind<RowItem, RowData>(CreateRows(0, 20), (item, data, index) => item.SetInfo(data));
        _rows.SetLoadMore(OnLoadOld, atStart: true);
        _rows.ScrollToEnd();
    }

    // tải từ server thì gọi hai dòng này khi có kết quả
    private void OnLoadOld()
    {
        _rows.InsertRange(0, CreateRows(_rows.Count, 20), keepView: true);
        _rows.LoadMoreDone(_rows.Count < 100);
    }
```

**5. Tải thêm ở cuối**

```csharp
    // còn 3 item là hết thì gọi OnLoadMore
    public void EnableLoadMore() => _rows.SetLoadMore(OnLoadMore, remain: 3);

    // bắt buộc gọi LoadMoreDone khi xong, false là hết dữ liệu; tải lỗi thì truyền true để thử lại
    private void OnLoadMore()
    {
        _rows.AddRange(CreateRows(_rows.Count, 20));
        _rows.LoadMoreDone(_rows.Count < 100);
    }
```

**6. Lật trang** (mỗi lần vuốt đi một item; cũng bật được bằng **Snap** và **Paging** trong tab **Scroll**)

```csharp
    private int _page;

    // mỗi item là một trang, gọi một lần
    public void ShowPages()
    {
        _scroll.UsePaging();
        _scroll.OnSnapChanged += OnPageChanged;
        _rows = _scroll.Bind<RowItem, RowData>(CreateRows(0, 5), (item, data, index) => item.SetInfo(data));
    }

    // trang đang xem
    private void OnPageChanged(int page) => _page = page;

    // sang trang sau
    public void OnClickNext() => _scroll.SnapTo(Mathf.Min(_page + 1, _scroll.ItemCount - 1));
```

Nhiều loại item thì kéo mọi prefab vào tab **Items** và truyền thêm `getPrefab`, ví dụ
`_scroll.Bind<RowItem, RowData>(rows, onShow, (data, index) => index == 0 ? headerPrefab : rowPrefab)`. Cuộn vòng vô tận
dùng `BindLoop` (chỉ layout `List`).

### Giới hạn

- `Staggered` không có snap và lật trang.
- Trong `onShow`, `getPrefab` và `OnItemShown` không được sửa dữ liệu, vẽ lại, cuộn hay `Bind`: lệnh bị chặn và Console báo
  lỗi. Gọi từ nút bấm, sự kiện hoặc sau khi `Bind` xong.
- `List` và `Staggered` tự đặt trục cuộn của `ScrollRect` theo **Direction**. `Grid` giữ nguyên ô **Horizontal** và
  **Vertical** của `ScrollRect`, bật cả hai thì cuộn được hai chiều, nên phải tự chọn đúng trục.
- `Content` không được gắn `LayoutGroup` hay `ContentSizeFitter`.

### Scene demo

Mở `Assets/VTC_Orther/ScrollView/Demo/Scenes/Scn_LoopScrollDemo.unity` rồi bấm Play để xem các ví dụ (xếp hạng, túi đồ, chat,
shop, album, lật trang, con lăn, thử kiểu animation). Code ví dụ ở `Demo/Scripts`; không cần thì xoá cả thư mục `Demo`.

## Touch

Đọc cảm ứng và chuột, báo tap, double tap, giữ, vuốt, pinch, xoay. Có component gắn là chạy: kéo vật, phóng to, xoay, camera kéo
và zoom map. Tính năng tham khảo Lean Touch, code viết riêng cho VTC. Namespace `Vtcong.TouchInput`.

Bấm **VTC > Orther Parts > Import Touch**, code nằm ở `Assets/VTC_Orther/Touch`. Không cần setup gì thêm: `TouchManager` tự tạo khi
chạy. Muốn giới hạn số ngón, chỉnh thời gian tap, quãng vuốt... thì tạo một object riêng trong scene và gắn **Touch Manager**.

### Dùng không cần code

| Component | Việc |
|---|---|
| `TouchEvents` | Nối tap, double tap, giữ, vuốt (lọc được theo hướng), chạm, nhấc vào `UnityEvent` trong Inspector |
| `TouchSelector` | Tìm vật dưới ngón tay, mỗi scene một cái. `Keep Selected` bật thì nhấc tay vẫn còn chọn |
| `TouchSelectable` | Đánh dấu vật chọn được. Vật cần `Collider` hoặc `Collider2D` |
| `TouchDrag` | Kéo vật theo ngón: song song màn hình, mặt phẳng XY (2D) hoặc mặt đất XZ |
| `TouchPinchScale`, `TouchTwistRotate` | Phóng to, xoay vật bằng hai ngón |
| `TouchCamera` | Gắn vào camera: kéo map một ngón, zoom hai ngón hoặc lăn chuột, có quán tính và giới hạn vị trí |

`TouchDrag`, `TouchPinchScale`, `TouchTwistRotate`, `TouchEvents` đặt cùng object với `TouchSelectable` thì chỉ chạy cho vật đang
được chạm hoặc được chọn (scene phải có `TouchSelector`). Không có `TouchSelectable` thì chạm đâu cũng chạy.

### Dùng trong code

```csharp
using Vtcong.TouchInput;

// nghe event chạm
private void OnEnable()
{
    TouchManager.OnFingerTap += OnTap;
    TouchManager.OnFingerSwipe += OnSwipe;
}

// ngừng nghe
private void OnDisable()
{
    TouchManager.OnFingerTap -= OnTap;
    TouchManager.OnFingerSwipe -= OnSwipe;
}

// double tap ngoài UI
private void OnTap(TouchFinger finger)
{
    if (finger.StartedOverUI) return;
    if (finger.TapCount == 2) Dash();
}

// vuốt lên thì nhảy
private void OnSwipe(TouchFinger finger)
{
    if (finger.Swipe == SwipeDirection.Up) Jump();
}
```

| Cần | Dùng |
|---|---|
| Các event khác | `OnFingerDown`, `OnFingerUpdate`, `OnFingerUp`, `OnFingerHold`, `OnGesture` |
| Các ngón đang chạm | `TouchManager.Fingers` |
| Pinch, góc xoay, độ dời chung | `TouchGesture.GetPinch`, `GetTwist`, `GetDelta` |
| Khoá khi mở popup | `TouchManager.InputEnabled = false`. Ngón đang giữ bị ngắt, bật lại thì phải nhấc tay rồi chạm mới |
| Độ dời như nhau trên mọi máy | `finger.ScaledDelta` (quy về 200 DPI) |
| Giới hạn số ngón cho cả game | Ô `Max Fingers` của `TouchManager`, 0 là không giới hạn. Ngón chạm sau bị bỏ qua tới khi nhấc lên. Đặt 1 thì mất pinch, xoay |

### Thử bằng chuột

Chuột trái là một ngón. Giữ **Ctrl** rồi kéo để giả lập pinch và xoay (ngón thứ hai đối xứng qua tâm màn hình), giữ **Alt** để kéo
hai ngón song song. Xem ví dụ ở `Assets/VTC_Orther/Touch/Demo/Scenes/Scn_TouchDemo.unity`; không cần thì xoá thư mục `Demo`.

### Lưu ý

- `Image` phủ màn hình có bật **Raycast Target** (kể cả trong suốt, như prefab `TouchCamera` của Joystick) làm mọi lần chạm bị tính là
  chạm lên UI. Prefab đó khác với component `TouchCamera` ở đây.
- Chỉ kéo được vật có collider trong scene. Kéo phần tử UI thì dùng `IDragHandler` của uGUI.
- `TouchDrag` đổi thẳng `transform.position`, không đi qua `Rigidbody`.
- Nhiều vật 2D chồng nhau thì chọn vật gần camera hơn theo trục Z, không xét Sorting Order.

## NavMesh

| Component | Việc |
|---|---|
| `NavMeshLinkParabola` (`Vtcong.Navigation`) | Gắn cạnh `NavMeshAgent` của AI: tới link (vẽ bằng NavMesh Link Painter) thì nhảy theo cung parabol sang đầu kia thay vì trượt thẳng |

- `jumpHeight` (mặc định 2) là độ cao đỉnh cung, `jumpDuration` (mặc định 0.8 giây) là thời gian một lần nhảy.
- Gán `animator` + `jumpBool` (mặc định `Jump`) để bật bool lúc nhảy, tắt lúc chạm đất; để trống nếu không dùng.
- `onJump(bool)` gọi `true` khi bắt đầu nhảy, `false` khi chạm đất, dùng cho âm thanh, hiệu ứng hay animator riêng.
- Component tự tắt `autoTraverseOffMeshLink` của agent: mọi link agent đi qua đều thành cú nhảy.

## Editor

Menu **VTC > Auto Reload Domain** (có dấu tích khi bật):

- **Bật** (mặc định): như Unity bình thường, sửa code xong quay lại Unity là tự import, biên dịch và
  reload domain.
- **Tắt**: Unity bỏ qua thay đổi file cho tới khi bấm **Ctrl+R** (Assets > Refresh), lúc đó mới import,
  biên dịch và reload domain một lần. Dùng khi sửa code nhiều lần liên tục và không muốn chờ reload
  mỗi lần quay lại Unity.

Khi tắt, ảnh và asset khác thêm từ ngoài Unity cũng chỉ được import khi bấm Ctrl+R, và vào Play mode
khi chưa bấm Ctrl+R sẽ chạy code cũ. Lựa chọn được nhớ riêng cho từng project trên máy. Bật lại thì Unity
refresh ngay để nhận các thay đổi đang chờ.

Dấu tích chỉ hiện khi Unity thật sự tự refresh. Nếu **Preferences > Asset Pipeline > Auto Refresh** đang Disabled (Setup của
Unity MCP đặt như vậy) thì menu không có dấu tích; bấm vào sẽ bật lại tuỳ chọn đó, áp dụng cho mọi project trên máy.

### Cài package VTC

Không chắc package nào dùng để làm gì thì mở **VTC > Add Package > Xem công dụng và cài...**: cửa sổ ghi công dụng, lưu ý của
từng package, có ô tìm và nút cài.

Menu **VTC > Add Package**:

- Từng package riêng, đánh số theo thứ tự nên cài. Package có phụ thuộc (Custom Behaviour, UI) tự cài
  package nó cần.
- **Multi-Leg Locomotion**: locomotion procedural cho sinh vật nhiều chân, tự cài Singleton và Custom
  Behaviour.
- **Google Sheet Importer**: `com.vtcong.sheetimporter`, đọc Google Sheet thành class C# và ScriptableObject
  (bản làm lại tool của Naba, không cần Odin). Mở bằng **VTC > Sheet Importer**.
- **UI Particle (ParticleEffectForUGUI)**: `com.coffee.ui-particle`, hiển thị ParticleSystem trong Canvas.
- **Uni Window Controller**: `com.kirurobo.uniwinc`, cửa sổ trong suốt, kéo thả, luôn nằm trên (Windows, macOS).
- **Soft Mask (SoftMaskForUGUI)**: `com.coffee.softmask-for-ugui`, mask UI có viền mềm thay cho Mask mặc định.
- **NavMeshPlus (NavMesh 2D)**: `com.h8man.2d.navmeshplus`, bake NavMesh cho game 2D (tilemap, sprite, collider 2D).
- **Asset Usage Detector**: `com.yasirkula.assetusagedetector`, tìm asset hoặc object đang được dùng ở đâu trong project và scene.
- **Asset Browser**: `com.vtcong.assetbrowser`, tải texture, HDRI, model CC0 từ Poly Haven và ambientCG, tự tạo Material URP.
  Mở bằng **VTC > Asset Browser**.
- **Push Notification (local)**: `com.vtcong.pushnoti`, thông báo hẹn giờ trên máy cho Android và iOS, không cần server hay Firebase.
  Mở bằng **VTC > Push Notification**.
- **SuperTiled2Unity**: `com.seanba.super-tiled2unity`, import map `.tmx` của Tiled.
- **Spine Runtime 4.3**: `spine-csharp`, `spine-unity` và shader URP. Chỉ đọc file xuất từ Spine Editor 4.3, và người dùng
  runtime phải có license Spine.
- **TexturePacker Importer**: mở trang Asset Store (miễn phí), thêm vào tài khoản rồi cài trong Package Manager > My Assets.

Package đã cài hiện dấu tích và không bấm được. Cài qua git URL không gắn tag nên bộ tự cập nhật nhận
được bản mới. VTC UI cần DOTween có sẵn trong project.

### App làm asset bên ngoài

Menu **VTC > External Tools** mở trang tải chính thức của Aseprite, Tiled, Sprite Fusion, Material Maker, Affinity, TexturePacker
và Spine. Các app này chạy ngoài Unity, menu không tự cài.

### Kiểm tra cập nhật package VTC

Menu **VTC > Add Package > Check Package Update** liệt kê mọi package `com.vtcong.*` đang cài, so version trong project với `package.json` mới
nhất trên GitHub (nhánh mặc định của repo):

| Trạng thái | Nghĩa |
|---|---|
| **Mới nhất** | Cùng version, cùng commit |
| **Có bản mới** | GitHub có version cao hơn |
| **Có commit mới** | Cùng version nhưng repo có commit mới hơn commit đang cài (chỉ với package cài từ git) |
| **Ghim tag** | URL trong `manifest.json` có `#tag`, sửa tag bằng tay |
| **Lỗi** | Repo riêng tư, sai tên hoặc mất mạng; rê chuột vào để xem lỗi |

- Package cài từ git: **Cập nhật** (hoặc **Cập nhật tất cả**) để Package Manager lấy commit mới nhất.
- Package nhúng trong `Packages/` là repo git (máy làm package): **Pull** chạy `git pull --ff-only`.
- **Gỡ**: xoá package khỏi `manifest.json`, có hỏi lại và báo package VTC nào đang cần nó. Package nhúng trong `Packages/` thì nút bị
  khoá. Gỡ VTC Core không gỡ 9 package nó đã cài.
- **Tự kiểm tra khi mở Unity** (bật sẵn, nhớ theo máy): mỗi ngày kiểm tra một lần lúc mở Unity, có bản mới thì
  Console hiện cảnh báo màu cyan kèm danh sách.
- GitHub lưu đệm file khoảng 5 phút, nên bản vừa push có thể chưa hiện ngay. Cần cài `git` (Package Manager cũng
  cần nó để cài package git).

### Game Info

Menu **VTC > Game Info** gom các mục hay sửa trong Player Settings, đổi ô nào là lưu ngay:

- **Thông tin game**: tên game, công ty, package id Android, bundle id iOS, icon. Đổi id đang dùng thì tool hỏi lại, vì game đã lên
  store mà đổi id sẽ thành app khác.
- **Phiên bản**: Version và Version Code. Nút **Tăng** cộng 1 cho cả hai, ví dụ `0.12 (12)` thành `0.13 (13)`.
  Nút **Đặt về 0.1 (1)** dùng cho game mới.
- **Màn hình**: Default Orientation (chọn Auto Rotation thì hiện 4 hướng được xoay), Render Outside Safe Area, Show Splash Screen.
- **Google Services**: kéo thả một file `.json` hoặc `.plist` vào khung, tên file là gì cũng được (`google-services (1).json`).
  Tool nhận loại theo nội dung, cho xem Firebase project và id, bấm **Thay file** mới ghi đè. File trong project giữ nguyên tên và
  `.meta` nên không mất reference. Bản cũ nằm trong `Library/VtcGoogleServicesBackup/`. Project chưa có file thì tạo ở `Assets/`.

### Time Scale trên thanh công cụ

Từ Unity 6.3, bên trái cụm nút Play có ô chỉnh `Time.timeScale`: nút `−`, `+` và ô giá trị ở giữa, bấm vào để chọn mức có sẵn hoặc
nhập số (0 đến 100). Chỉ bấm được khi đang Play, tự về 1 khi bấm Play và khi tắt Play. Game tự đổi `timeScale` thì số cũng đổi theo.
Không thấy thì bấm chuột phải vào thanh công cụ, bật **VTC > Time Scale**.

### Build Target Version

Menu **VTC > Build Target Version** mở bảng chọn phiên bản hệ điều hành cho bản build:

- **Android**: Minimum API (mặc định 26) và Target API (mặc định 36). **iOS**: Minimum iOS (mặc định 15.0).
- Đổi ô nào là lưu và gán vào Player Settings ngay. Lần đầu muốn dùng đúng giá trị mặc định thì bấm **Lưu và áp dụng**.
  Project chưa lưu lần nào thì tool không đổi gì.
- Lựa chọn nằm trong `ProjectSettings/VtcPlatformVersion.asset`, commit file này để cả team dùng chung.
- Trước mỗi lần build Android/iOS, tool đặt lại Player Settings theo bảng nếu có ai đó sửa khác đi.
- Build iOS có CocoaPods: pod nào khai báo iOS thấp hơn mức đã chọn thì được nâng lên, pod cần iOS cao hơn giữ nguyên.
  Project đang có script `IOSPodsDeploymentTargetFix` riêng thì xoá script đó đi.

### Tạo KeyStore

Menu **VTC > Create KeyStore** thay cho các bước Player Settings > Publishing Settings > Keystore Manager:

- KeyStore và Alias lấy theo Product Name, bỏ dấu cách và ký tự đặc biệt (`Pull a Sword` thành `PullASword`).
  Password mặc định `123456`. Cả ba sửa được trước khi bấm **Create**.
- File `<KeyStore>.keystore` được tạo ở thư mục gốc project (cạnh `Assets`), hạn 50 năm, rồi được gán vào
  Publishing Settings (bật Custom Keystore, điền Alias và Password).
- Project đã có KeyStore thì menu **Create KeyStore** có dấu tích, cửa sổ ghi tên file và alias đang dùng.
  Bấm **Create** lúc đó sẽ hỏi:
  - **Ghi đè**: tạo lại file đó, file cũ được đổi tên thành `.keystore.bak-<ngày giờ>` chứ không bị xoá.
  - **Tạo mới**: tạo file khác tên (`PullASword_2.keystore`...), file cũ giữ nguyên.
  - **Thoát**: không làm gì.

  Game đã lên Google Play phải ký bằng đúng KeyStore cũ, ghi đè hay tạo mới đều làm app không cập nhật được.
- Unity không lưu Password keystore. Mỗi lần mở Editor, nếu project dùng Custom Keystore mà ô Password
  trống, tool tự điền Password đã dùng lúc tạo trên máy này (chưa có thì `123456`).

Cần Android Build Support kèm OpenJDK trong Unity Hub (tool dùng `keytool` của Unity). Nhớ commit file
`.keystore` hoặc cất ở chỗ an toàn: mất file là không cập nhật được app trên Google Play.

### Tự bật/tắt Split Application Binary khi build AAB/APK

Mỗi lần build Android với **Build App Bundle (Google Play)**, tool tự tích **Split Application Binary**
(Player Settings > Android > Publishing Settings) trước khi build, để dữ liệu game nằm trong asset pack
install-time và module base của AAB không vượt giới hạn dung lượng của Google Play.

Build APK thì tool tự bỏ tích ô này, vì nếu tích, Unity sẽ tách dữ liệu ra file `.obb` và cài riêng file APK sẽ
thiếu dữ liệu. Export Project khi không tích **Build App Bundle** cũng bị bỏ tích. Sau khi build, ô giữ trạng thái của
lần build gần nhất.

### Chuyển scene

Menu **VTC > Scene Loader** (phím tắt `Alt+S`) mở cửa sổ liệt kê mọi scene trong project, có ô tìm kiếm.
Scene trong Build Settings nằm riêng ở trên cùng, các scene còn lại chia theo folder, bấm tên folder để thu gọn hoặc mở ra.
Bấm tên scene để mở (nút `+` bên cạnh mở thêm dạng Additive); scene đang có thay đổi chưa lưu thì Unity hỏi
lưu trước. Không mở scene được khi đang Play.

Từ Unity 6.3, thanh công cụ chính có thêm nút **Scenes** (scene đang mở) và menu scene gần đây.

### Vẽ NavMesh Link

Menu **VTC > NavMesh Link Painter** mở cửa sổ vẽ `NavMeshLink` trực tiếp trong Scene view:

- Bấm **Start Painting**, rồi **giữ Shift + click chuột trái** lần lượt từng điểm; mỗi hai điểm liền nhau
  thành một link. Thả Shift là dừng vẽ.
- `Esc` kết thúc chuỗi đang vẽ, `Backspace` xoá link vừa vẽ, cuộn chuột hoặc `[` `]` đổi độ rộng link.
- Bật **Auto Snap** để đầu link bám vào NavMesh hoặc link có sẵn. Bật **Auto Parent** để gom link dưới
  **Parent Transform**; để trống thì tạo object `NavMesh Links`.
- **Check Invalid NavMesh Links** liệt kê link lỗi kèm lý do: `Off NavMesh` (một đầu không nằm trên NavMesh),
  `Zero length` (hai đầu trùng nhau), `Duplicate of ...` (trùng với link khác). Chỉ báo, không tự sửa.
- **Show All Links** (mục Visuals, mặc định tắt) vẽ mọi link kèm mũi tên chỉ chiều trong Scene view khi
  cửa sổ đang mở.
- Link mới đặt tên `Link_0001`, `Link_0002`... theo số lớn nhất đang có, không trùng sau khi xoá bớt.

Cần package AI Navigation.

### Gắn collider cho map

Menu **VTC > Collider Setup** đoán hình dạng từng mesh rồi gắn collider rẻ nhất phù hợp: hộp thành
`BoxCollider`, trụ/cầu thành `CapsuleCollider`, chỉ vật quá đặc thù mới giữ `MeshCollider` (tắt
**Cho phép Mesh Collider** thì những vật đó về Box).

- **Chạy trên**: các obj đang chọn hoặc cả scene đang mở. **Preview** chỉ báo kết quả, **Apply** mới gắn,
  **Clear Collider** xoá mọi collider trong phạm vi. Sửa trên scene undo được bằng Ctrl+Z.
- **Preview** còn vẽ khung collider dự kiến trong Scene view (Box xanh lá, Capsule xanh dương, Convex vàng,
  Mesh cam); khung tự mất khi Apply hoặc đóng cửa sổ. Tắt bằng **Preview vẽ khung trong Scene**.
- **Bộ lọc phạm vi**: bỏ qua vật nhỏ hơn X (cạnh lớn nhất đã nhân scale), bỏ qua theo layer, hoặc theo tên chứa
  (`Grass, FX, Decal`). Object có `LODGroup` chỉ gắn cho LOD0, các mức LOD sau tự bỏ qua.
- **Trụ không vừa Capsule thành**: trụ thấp, bệ tròn, bàn tròn mặc định giữ `MeshCollider` như cũ; chọn `Box`
  hoặc `ConvexMesh` (MeshCollider convex, rẻ hơn) nếu muốn.
- **Mesh hở thành Box** (mặc định bật): mesh thiếu mặt (không kín) làm sai thể tích, nên cho thẳng thành Box.
- Mesh tắt Read/Write vẫn được đoán đủ hình như mesh thường; kết quả đoán được nhớ theo mesh nên map nhiều
  prop lặp lại chạy nhanh.
- **Ép thủ công**: chọn obj rồi bấm Box / Capsule / Mesh để bỏ qua phần đoán.
- **Prefab**: gom obj trùng mesh + material thành một prefab trong folder chỉ định, collider nằm trong prefab.
  Obj đã là prefab instance thì collider ghi thẳng vào prefab gốc. Sửa prefab asset không undo được.
- **Wall bao quanh obj**: tạo tường (hộp hoặc vòng tròn) bao quanh obj đang chọn, có sàn/trần, trigger, layer tuỳ chọn.

Cần Odin Inspector. Project không có Odin thì phần này tự bỏ qua, không lỗi biên dịch.

### Vẽ map: địa hình, nặn đất, texture, object

Menu **VTC > SDF Terrain Painter** (`Ctrl+Shift+T`) mở cửa sổ **Map Painter** có 4 tab. Ở mọi tab: chọn thứ cần vẽ, bấm
**BẮT ĐẦU VẼ** ở đáy cửa sổ rồi vẽ trong Scene view; bấm **DỪNG VẼ** hoặc `Esc` để tắt. Dòng dưới nút nhắc việc cần làm.
Cỡ cọ, độ đậm, vùng rải, độ dày, to nhỏ chọn bằng nút nhanh; số chính xác nằm trong mục **Tinh chỉnh**.

- **Địa hình**: chọn **Cỡ vùng** (Nhỏ 32 m, Vừa 64 m, Lớn 96 m, Rất lớn 128 m) và **Chiều cao** trục Y (Thấp 24 m, Vừa 48 m,
  Cao 80 m, Rất cao 128 m), hoặc số chính xác X / Y / Z, rồi bấm **Tạo vùng SDF mới**. Vùng gắn Unity Terrain luôn cao hơn độ
  chênh của đất bên dưới 20 m; đáy vùng nằm dưới chỗ thấp nhất 10 m, phần cao thêm nằm phía trên để đắp núi cao. Đang chọn một vùng SDF trong Hierarchy thì nút cỡ đổi cỡ chính vùng đó (lỗ trên Unity Terrain đục lại theo).
  Mỗi hình khối có ảnh 3D thu nhỏ. Chọn hình rồi click lên đất, hoặc kéo thả vào Scene view. Lúc đang vẽ: lăn chuột đổi to
  nhỏ (mỗi nấc 10%), `Ctrl` + lăn xoay 15°, khung xem trước trong Scene đổi theo. Ngoài các hình tròn mềm còn có nhóm góc
  cạnh: Sống núi, Chóp nhọn, Bậc thang, Núi bàn, Cụm đá góc, Dốc thẳng, Vách đá, Rãnh vuông, Hố vuông, Hẻm núi.
  Kéo một vùng SDF sang chỗ khác: mesh chỉ dựng lại khi thả chuột, không dựng lại liên tục lúc kéo.
- **Nặn đất**: nặn thẳng Unity Terrain như công cụ có sẵn của Unity. Chọn **Kiểu nặn**: **Nâng**, **Hạ**, **Làm mịn** (bớt gồ
  ghề), **San phẳng** (về độ cao chỗ bắt đầu bấm). Giữ chuột trái kéo để nặn; `Shift` đổi Nâng thành Hạ và ngược lại. **Cỡ cọ**
  S 4 m, M 8 m, L 16 m, XL 32 m; **Mỗi lần quét** nâng/hạ 5, 15 hoặc 40 cm. **Tinh chỉnh** có số chính xác và độ mềm mép.
  **Hình cọ** giống cọ của Unity Terrain: Tròn, Vuông, Chóp nhọn, Sao, Đá, Vòng, Sọc, Đốm; **Xoay ngẫu nhiên mỗi chấm** cho
  các hình có hoa văn trông tự nhiên hơn.
  Mỗi nét kéo là một bước `Ctrl+Z`. Thả chuột thì collider và vùng SDF nằm trên terrain cập nhật theo độ cao mới.
- **Texture**: kéo ảnh, Terrain Layer hoặc cả folder vào bảng. Ảnh được đổi thành Terrain Layer trong
  `Assets/SdfTerrain/Layers`. Ảnh đang để Wrap Mode Clamp hoặc tắt mipmap (hay gặp khi ảnh nhập dạng Sprite) được tự chuyển
  sang Repeat và bật mipmap, giữ nguyên Texture Type; không có bước này thì mặt đất chỉ ra màu trơn loang. Chọn 1 texture, giữ chuột trái kéo để sơn lên Unity Terrain; vùng SDF bên trên tự lấy màu theo.
  Chọn **Cỡ cọ** (S 2 m, M 5 m, L 10 m, XL 16 m) và **Độ đậm**; **Tinh chỉnh** có thêm độ mềm mép và độ lặp của texture.
  Thẻ texture đang chọn có **Độ bóng** (Mờ, Hơi bóng, Bóng, Ướt hoặc thanh Smoothness, Metallic); đổi ở đây là đổi
  Smoothness Source của Terrain Layer sang Constant. **Phủ kín cả map** đặt nền cho mọi terrain. Scene chưa có
  Unity Terrain thì tab có nút tạo terrain 128 x 128. Vùng SDF hiện đủ 8 texture đầu tiên của terrain, đọc thẳng từng điểm
  ảnh của bản sơn nên mép sơn trên SDF sắc như trên terrain. Texture thứ 9 trở đi chỉ hiện trên Unity Terrain.
- **Object**: kéo prefab, model hoặc folder vào bảng. **Từng cái** (click để đặt) hoặc **Rải** (giữ chuột kéo: cỏ, hoa, đá) theo
  **Vùng rải** và **Độ dày**. Mỗi object chọn **To nhỏ** (Nhỏ, Vừa, To, Khổng lồ); **Tinh chỉnh** có **Phóng to**,
  **Khoảng cách tối thiểu** giữa 2 object cùng loại, tỉ lệ ngẫu nhiên, xoay ngẫu nhiên, nghiêng theo dốc, lún xuống đất. Model nhỏ hơn 25 cm được tự phóng lên khoảng 1 m khi thêm vào bảng.
  `Ctrl` + click chọn nhiều object để rải lẫn. `Shift` + kéo xoá object thuộc loại đang chọn. Object nằm trong
  `<cha>/<tên prefab>`: **Đặt vào (object cha)** chọn object cha trong scene (nút **Đang chọn** lấy object đang chọn trong
  Hierarchy); để trống thì cha là nhóm `MapObjects` ở gốc scene.
- Phím `[` `]` đổi cỡ cọ. Mỗi nét vẽ là 1 lần `Ctrl+Z`.
- Bảng texture, object và thông số cọ lưu trong `Assets/SdfTerrain/MapPalette.asset`, commit file này để cả team dùng chung.

**Địa hình** vẽ terrain có hang, hầm, ụ đất mà Unity Terrain không làm được. Terrain là tổng các shape đắp (xanh) và khoét
(đỏ), mesh dựng lại ngay khi đặt hoặc sửa shape.

- **Đặt shape**: kéo từ bảng vào Scene view; hoặc bật **CHẾ ĐỘ VẼ**, chọn shape rồi click lên mặt đất (`Esc` để tắt). Chưa có
  SDF Terrain thì tool tự tạo; shape nằm ngoài mép thì tự nới vùng.
- **Kích thước X Y Z** của shape đang chọn chỉnh trong bảng trước khi đặt; đặt rồi thì sửa trong Inspector của `SdfShape`
  (đắp / khoét, hình, độ mềm, bo góc).
- **Vẽ lên Unity Terrain**: gán **Unity Terrain nền**. Nền lấy theo độ cao và 4 lớp sơn đầu của terrain, vùng SDF được đục
  lỗ trên terrain. **Phủ SDF toàn bộ** thay cả terrain. Trước khi xoá object `SdfTerrain`, bấm **Gỡ khỏi Unity Terrain**
  trong Inspector để lấp lại lỗ.
- **Lưu**: mesh ghi vào `Bake Folder` (mặc định `Assets/SdfTerrain`) khi lưu scene hoặc bấm **Bake**. Tên file là
  `<Scene>_<tên object>`, nên các SDF Terrain trong cùng scene phải đặt tên khác nhau.
- **Preset riêng**: bấm **Mở folder preset của project**, đặt prefab có `SdfShape` vào `Assets/SdfTerrain/Presets/Add`, `Cut`
  hoặc `Combo`. Preset có sẵn nằm trong package, chỉ đọc.
- Material mẫu được chép ra `Assets/SdfTerrain/SdfTerrain.mat` ở lần tạo đầu tiên để đổi texture.
- Shape gắn tag `EditorOnly` nên không vào build; build chỉ có mesh và `MeshCollider` của từng chunk.

Project Ant Evolution đang có bản cũ trong `Assets/_Ant_Evolution` phải xoá bản đó trước khi cập nhật package: hai bản trùng
GUID. Scene và prefab cũ vẫn trỏ đúng; code gọi thẳng `AntEvolution.SdfTerrain` hay `SdfShape` thì đổi sang `Vtcong.Sdf`.

### Skill cho Claude Code

Thư mục `SkillAgent` chứa 8 skill dùng chung cho game của studio:

| Skill | Nội dung |
|---|---|
| `startclass-flow` | GameController giữ Start duy nhất; `StartClass()` cho object có sẵn; `SetInfo()` cho object spawn từ pool; hạn chế Awake; reference gán trong OnValidate |
| `game-coding` | Hiệu năng, an toàn, serialization, rendering/UI, build; dùng FastSaveData, EventManager, VtcFastPool, UniTask, CustomBehaviour |
| `prefab-naming` | Folder, tên class/prefab/SO/scene/sprite, cách agent tự tạo prefab |
| `ui-preview` | Chụp UI thật trong scene/prefab, dựng 1 file HTML chạy offline với 4 phương án hiệu ứng A/B/C/D trên chính ảnh đó để chọn, kèm công thức DOTween / VTC UI. Gọi bằng `/ui-preview` hoặc ghi "dùng ui-preview" trong prompt |
| `3d-preview` | Dựng 1 trang HTML 3D offline với 4 mẫu A/B/C/D trên model và góc camera thật của game để chọn trước khi làm model, material, VFX, chuyển động 3D trong Unity. Gọi bằng `/3d-preview`. Cần Node 22+ và Chrome hoặc Edge |
| `pixel-art` | Vẽ nhân vật, trang bị, icon, tile pixel bằng lưới JSON rồi nhập qua **VTC > Pixel Art** |
| `vtc-vfx` | Material uber, mesh, texture pixel, pixelfx cho VFX; kho ảnh ref; duyệt preview rồi mới tạo thật |
| `agent` | Gõ lệnh ở cuối hoặc đầu tin nhắn: `<việc> /agent` để tự chọn số subagent, `<việc> /agent <số>` (ví dụ `/agent 4`) để định sẵn số lượng. Không gõ lệnh thì session chính tự làm |

Cài hoặc update pack xong, skill tự được chép vào `<project>/.claude/skills/`, ghi đè bản cũ (bản bị thay nằm trong
`Library/SkillAgentBackup/`), mục `## graphify` trong `CLAUDE.md` nếu có cũng được cập nhật, và
`CLAUDE.template.md` thành `<project>/CLAUDE.md` nếu project chưa có. Muốn cài lại bản trong pack bất cứ lúc nào:
**VTC > Skill Agent > Install Skills (overwrite)**. Sau đó điền tên game, folder, namespace vào `CLAUDE.md`
và mở session Claude Code mới để skill được nạp. Chi tiết trong `SkillAgent/README.md`.

**VTC > Skill Agent > Setup Graphify (bản đồ code)** cài [graphify](https://pypi.org/project/graphifyy/) cho
project: một bản đồ code mà Claude Code tra (`graphify query`, `explain`, `affected`) khi chưa biết code nằm ở class nào,
tốn ít token hơn. Cần cài sẵn CLI một lần mỗi máy: `uv tool install graphifyy`. Menu chạy ngầm, kết quả từng bước
in ra Console:

| Bước | Việc làm |
|---|---|
| `.graphifyignore` | Tạo nếu chưa có: chỉ lấy `Assets/` và `Packages/` (kể cả package nằm trong `.gitignore`), bỏ file không phải code và plugin bên thứ ba. File đã có thì được thêm luật phạm vi vào đầu và plugin còn thiếu vào cuối |
| `CLAUDE.md` + hook | Thêm mục `## graphify` (luật tra theo điều kiện) vào `CLAUDE.md`, gỡ hook nhắc query trước khi grep |
| Hook tự update | Thêm hook `PostToolUse` chạy `graphify update .` sau mỗi lần agent sửa file |
| Gitignore global | Thêm `graphify-out/` vào gitignore global của máy (`core.excludesFile`, mặc định `~/.config/git/ignore`), mọi project tự bỏ qua. Project đã lỡ commit thì in cảnh báo kèm lệnh gỡ |
| Dựng graph | `graphify extract . --code-only --force --allow-dedup-shrink`, chỉ phân tích AST, không gọi LLM |
| Git hook | Graph tự cập nhật sau commit, pull, đổi nhánh (bỏ qua nếu project chưa có git) |

Chạy lại menu bất cứ lúc nào để dựng lại graph; các bước đã làm không bị nhân đôi. Git hook nằm trong
`.git/hooks` nên mỗi máy clone về phải chạy menu một lần.

### Thanh tiến độ agent

**VTC > Skill Agent > Agent Progress (thanh tiến độ agent)** bật/tắt thanh tiến độ của từng subagent Claude Code, hiện ngay trên ô
chat của plugin [Swttch](https://github.com/Swttch) trong Rider. Mặc định tắt, bật riêng từng project, cần Node.js 18+. Bật xong thì
mở lại tab chat và mở phiên Claude mới.

| Phần | Việc làm |
|---|---|
| `.claude/settings.local.json` | Thêm hook `SessionStart` và `SubagentStart`, giữ nguyên hook khác. Hook nhắc agent viết `[3/7]` kèm lượt gọi tool |
| `~/.vtc/agent-progress` | Bản chạy dùng chung của máy: server chỉ nghe trên `127.0.0.1:47831`, đọc log subagent có sẵn, tự tắt khi không dùng |
| `index.html` của Swttch | Thêm một dòng nạp thanh bar, bản gốc lưu ở `index.html.vtc-bak`. Swttch cập nhật thì hook tự thêm lại khi mở phiên |

Agent không báo số bước thì nhân vật chạy qua lại, không hiện % giả. Tắt menu thì gỡ hook, và gỡ dòng trong Swttch khi không còn
project nào bật. Ảnh nhân vật đặt ở `~/.vtc/agent-progress/sprites` (`forms.json` và các file `.webp`), không có thì bar chỉ dùng màu.

### Dựng model 3D bằng Sculta

[Sculta](https://github.com/wrong-nebula/sculta) dựng prop hình học (khối, ống, ốc vít, cổng, bệ...) từ script
`Sculta-Pipe` và xuất `.glb`. Cần Node.js 18+. Sculta chạy ngoài Unity qua `npx`, không nằm trong build game
(Sculta dùng giấy phép GPL-3.0).

Menu **VTC > Sculta**:

| Mục | Việc làm |
|---|---|
| Setup (MCP + glTFast) | Thêm server `sculta` vào `.mcp.json` của project (giữ các server khác) và cài `com.unity.cloud.gltfast` để Unity import `.glb`. Mở lại session Claude Code để agent dùng được Sculta |
| New Script | Tạo file `NewPart.sculta` mẫu trong folder đang chọn |
| Build Selected .sculta | Dựng các file `.sculta` đang chọn thành `.glb` cùng tên, cùng folder. Lỗi của Sculta hiện trong Console |

Cú pháp: chạy `npx -y sculta-3d spec`.

### Hiệu ứng pixel art (PixelFX)

[pixelfx](https://github.com/patch-gg/pixelfx) (MIT) có 244 hiệu ứng pixel art vẽ bằng code: lửa, nổ, phép, đòn đánh,
UI, pickup, chuyển cảnh... Hợp với game 2D pixel art. Chỉ cài khi project cần, cần Node.js 18+ và git.

**VTC > Add Package > PixelFX (2D pixel art)**: clone pixelfx vào `PixelFX~/` ở gốc project (Unity bỏ qua, đã thêm
vào `.gitignore`), chép skill `pixelfx` vào `.claude/skills/`, cài `com.unity.2d.sprite`. Sau đó có menu **VTC > PixelFX**:

| Mục | Việc làm |
|---|---|
| Export Effect | Cửa sổ chọn hiệu ứng (có ô tìm). Chọn là tự render và phát preview ngay trong cửa sổ (nền tối/sáng/ô cờ, zoom 1-8x, phát lại); sửa palette rồi Enter để xem lại màu mới. Ưng thì xuất vào `Assets/PixelFX/<nhóm>/` (PNG đã cắt sprite theo frame, filter Point, không nén, pivot theo hiệu ứng) theo 1 trong 2 kiểu: **Export Animation** ra `AnimationClip` cho `SpriteRenderer` đúng fps, loop; **Export ParticleSystem** ra prefab `<tên>_Particle` (1 hạt chạy hết sprite bằng Texture Sheet Animation, material URP Particles Alpha hoặc Additive; có Unity MCP thì dùng material `VTC/VFX/Uber` chế độ pixel) để chỉnh tiếp số hạt, kích thước, màu, xoay trong Unity |
| Update pixelfx | `git pull` bản mới nhất và chép lại skill |
| Open Gallery (web) | Mở trang xem trước toàn bộ hiệu ứng |

### Rig nhân vật 2D (2D Rig)

**VTC > 2D Rig**: từ các PNG đã cắt part ra prefab có xương và animation, dùng 2D Animation của Unity nên không cần Spine. Cần
`com.unity.2d.sprite` và `com.unity.2d.animation` từ 10.1.2 (Unity 6; Unity 2022.3 dùng bản 9.x nên tool tự ẩn).

1. Kéo từ cửa sổ Project (hoặc Explorer) vào cửa sổ tool: folder part, nhiều PNG chọn cùng lúc, một ảnh chứa nhiều part đặt tách
   nhau, hoặc file Spine. Ảnh đã slice bằng Sprite Editor thì cắt theo từng sprite, chưa slice thì tự tách theo vùng trong suốt.
   Tên file nên có `head`, `body`, `arm_l`, `forearm_l`, `leg_r`, `thigh_r`, `foot_l`... hoặc `dau`, `than`,
   `tay_trai`, `chan_phai`. L là bên gần người xem. Cách tool xếp vị trí:
   - Các PNG cùng một khung ảnh (xuất layer từ Photoshop, Krita): giữ nguyên vị trí. Nên dùng kiểu này.
   - Part rời kèm **Ảnh mẫu** (kéo vào ô đó) đã ghép, cùng tỉ lệ: tự dò vị trí. Part bị che nhiều sẽ được báo để tự kéo.
   - Part rời không có ảnh mẫu: ghép tạm theo dáng người, rồi kéo chỉnh hoặc nhờ AI.
   - File Spine: kéo `.json` hoặc cả folder, `.atlas` (hoặc `.atlas.txt`) và ảnh để cùng thư mục, cùng tên. Lấy part, vị trí ghép, thứ tự
     vẽ, khớp ở tư thế gốc và animation gốc (xem dưới). Không đọc `.skel`. Mới thử với Spine 3.0.
2. **AI nhận diện part + đặt khớp** (không bắt buộc): gọi Claude Code CLI đã đăng nhập, gửi ảnh nhân vật lên Claude và tốn quota.
3. Tab **Khớp**: kéo chấm tròn vào đúng khớp, chọn hướng nhìn. Tab **Anim**: xem thử, chỉnh biên độ và tốc độ.
   - **Anim gốc từ**: chuyển động trong file Spine được áp lên 15 xương của tool. File Spine của chính nhân vật thì tự lấy; nhân vật
     khác thì kéo một file Spine `.json` vào ô này để mượn chuyển động. Anim được ghép theo tên (`move` → `Run`, `damage` → `Hit`...),
     anim lạ thành clip mới; đổi lại ở mục **Chuyển động**, hoặc chọn **Tool tự sinh**. Không lấy: tóc, đuôi, biểu cảm, co giãn, biến
     dạng lưới, IK; vũ khí luôn dính vào tay.
4. **Xuất prefab + anim** ra `Assets/Rig2D/<tên>/`. Animator có `Speed` (trên 0.1 đi, trên 0.6 chạy) và trigger `Attack`, `Hit`, `Die`,
   `Jump`, thêm một trigger cùng tên cho mỗi clip mới. Xuất lại thì hỏi trước khi ghi đè animation, không đụng transition đã sửa trong controller.

Mọi chỉnh sửa tự lưu vào `<tên>_Rig.asset`. Danh sách **Nhân vật** ở đầu cửa sổ liệt kê mọi nhân vật đã làm, bấm để mở lại; mở cửa sổ
thì hiện nhân vật làm gần nhất. Đổi tên trong tool sẽ đổi cả thư mục và các file đã xuất. Giữ thư mục part gốc vì rig đọc lại ảnh từ đó. Chỉ
hỗ trợ nhân vật dạng người; animation sinh ra hợp nhất với góc nhìn ngang.

### Vẽ pixel art (Pixel Art)

Vẽ nhân vật có animation, trang bị theo slot (paper doll), icon, prop, tile, background từ mô tả hoặc ảnh tham khảo,
rồi đưa vào project thành sprite đã cắt sẵn. Cần Odin Inspector, `com.unity.2d.sprite` và `com.unity.2d.animation`: cài 2 package sau cùng
Aseprite Importer bằng **VTC > Add Package > Pixel Art (2D Animation + Aseprite)**. Thiếu một trong ba thì phần này không
biên dịch.

**Cài đặt theo project** (tab **Cài đặt** của cửa sổ, mở thẳng bằng **VTC > Pixel Art > Settings**; lưu ở `ProjectSettings/VtcPixelArt.asset` và commit
cùng project): thư mục xuất, Pixels Per Unit, phong cách vẽ, palette (bật `lockPalette` để ép mọi pixel về palette),
danh sách loại asset, danh sách slot trang bị (slot đầu là thân gốc), danh sách animation, backend. Palette mặc định 48 màu, tối đa 62.

| Cột | Ý nghĩa |
|---|---|
| Loại asset: **Phóng** (`scale`) | Lưới phải gõ nhỏ hơn khung bấy nhiêu lần, tool phóng nguyên lần khi tô. Khung 128x128 phóng 4 là lưới 32x32: số ký tự phải gõ giảm 16 lần, texture và PPU giữ nguyên, hình trông như pixel art 32x32 |
| Loại asset: **pivot** | 0..1 từ góc dưới-trái, luôn làm tròn về góc ô lưới. Y = 0 thì pivot được đo trên hình: hàng có hình thấp nhất và tâm bề ngang bàn chân của frame gốc |
| Animation: **Vẽ** | Animation sẽ vẽ ở lần bấm **Vẽ** tới. Animation tắt vẫn giữ nguyên frame đã nhập |
| Animation: **Giữ** (`holds`) | Số nhịp 1/fps mỗi frame đứng lại, vd `3,2,3,2`. Trống là mỗi frame 1 nhịp. Clip và preview chạy đúng nhịp này |
| Animation: **Dáng** (`notes`) | Kịch bản dáng từng frame, gửi kèm prompt |

Animation đầu tiên trong danh sách là dáng gốc: frame 0 của nó là frame duy nhất được vẽ đủ, mọi frame khác dựng từ nó.
Mặc định: Idle 4 frame 300/200/300/200 ms, Walk 6 frame 125 ms, Attack 4 frame 42/125/83/83 ms.

**Backend** (chọn ở tab Cài đặt hoặc ô Backend của tab Vẽ, cùng một giá trị):

| Backend | Cách chạy | Cần có |
|---|---|---|
| ClaudeCode | Chạy `claude -p` trong thư mục tạm ngoài project, không nạp MCP, hook, skill, CLAUDE.md. Claude gõ lưới pixel JSON theo palette: một frame gốc gõ đủ, các frame còn lại chỉ là chép frame có sẵn, dời khối và vá vùng nhỏ, nên nét không lệch giữa các frame. Đo với `sonnet` + effort `low`: nhân vật 128x128 phóng 4 đủ Idle + Walk + Attack (14 frame) khoảng 80 giây, riêng Idle khoảng 20 giây. `opus` + `medium` mất khoảng 9 phút cho cùng nhân vật mà hình không đẹp hơn rõ. Tốn token của tài khoản Claude Code | Claude Code đã cài và đăng nhập |
| Http | Gửi POST tới API sinh ảnh bất kỳ (mặc định mẫu OpenAI Images). Body là template có biến `{prompt}` `{width}` `{height}` `{sheet_width}` `{sheet_height}` `{ref_base64}` `{ref_data_url}`. Ảnh trả về (base64, data URL hoặc URL ở trường `httpImageField`) được co về lưới các animation đang bật **Vẽ**, xoá nền, ép palette | API Key, nhập ở tab Cài đặt > Backend, lưu riêng trên máy (EditorPrefs) |

**VTC > Pixel Art > Generator**: chọn loại, tên, slot và biến thể (với loại có animation), viết mô tả, kéo ảnh ref vào
(hoặc chọn file ngoài project), bấm **Vẽ**.

- Hàng nút **Animation** bật/tắt nhanh animation sẽ vẽ. Vẽ từng animation một cũng được: sheet luôn đủ mọi animation,
  phần không vẽ lại được giữ nguyên.
- Dòng **Ước tính** cho biết số ký tự phải gõ và thời gian. Trên 25.000 ký tự hoặc quá timeout thì nút **Vẽ** bị khoá,
  kèm nút **Phóng x2 / x4** để giảm lưới. Model chậm thì có nút **Dùng sonnet + low**.
- **Đo pixel ảnh ref** tìm tỉ lệ phóng của ảnh pixel art, kích thước gốc và khung vật thể, rồi cho áp nhanh vào khung
  của loại đang chọn hoặc PPU.
- Preview phát theo nhịp **Giữ**. **Dừng** để kéo thanh frame, **Bóng mờ** vẽ mờ frame trước để soát chỗ giật. Hai vạch
  xanh là mặt đất và pivot. Khi vẽ trang bị, thân gốc hiện mờ bên dưới.
- Ô **Soát lỗi** liệt kê chỗ cần sửa: sai số hàng, chân hở đất, bàn chân trụ đổi pixel, đỉnh đầu nhảy, hai frame giống
  hệt nhau, hình chạm mép khung, hàng trống giữa hình. Các dòng này cũng ra Console khi nhập.
- **Nhập vào project** để lưu; nút ghi rõ nhân vật, slot và biến thể mà kết quả được vẽ cho, đổi các ô nhập sau khi vẽ
  không làm đổi nơi lưu. **Mở JSON/PNG...** nạp lưới JSON tự viết hoặc PNG vẽ tay vào cùng đường nhập. PNG được co về lưới
  các animation đang bật **Vẽ** (từ trên xuống; không bật cái nào thì là animation đầu tiên), riêng PNG đúng cỡ sheet do
  tool xuất thì đọc đủ mọi animation.

Kết quả của loại tĩnh là `<outputFolder>/<Loại>/<Tên>.png` (1 sprite). Loại có animation nằm trong
`<outputFolder>/<Loại>/<Nhân vật>/`:

- `<Slot>/<Biến thể>.png` và `.spriteLib`: Sprite Library Asset, Category là animation, Label là số frame. Mọi sprite của
  mọi slot dùng chung pivot đo trên thân.
- `<Nhân vật>.prefab`: mỗi slot là một object con có `SpriteRenderer` + `SpriteLibrary` + `SpriteResolver`,
  `sortingOrder` theo thứ tự slot, gốc có `SortingGroup` và `Animator` dùng `<Nhân vật>.controller`. State đặt theo tên
  animation, mặc định là animation đầu tiên: `animator.Play("Walk")`.
- `<Nhân vật>_<Anim>.anim`: đổi label của mọi slot cùng lúc theo nhịp **Giữ**. Thêm slot hay biến thể mới thì clip tự cập nhật.

Vẽ thân gốc trước. Trang bị chỉ cần vẽ frame gốc: frame không vẽ được tool tự dời theo chuyển động của thân, và tự dời
lại mỗi khi thân được nhập lại. Chỉ vẽ thêm frame mà trang bị đổi hình (vũ khí lúc tấn công). Trang bị khác khung hoặc PPU
với thân thì bị từ chối nhập. Đổi đồ lúc chạy: `slot.GetComponent<SpriteLibrary>().spriteLibraryAsset = bienTheKhac;`.
Tháo đồ: `slot.gameObject.SetActive(false);`.

**Lưới JSON** (file tự viết, nạp bằng **Mở JSON/PNG...** hoặc `PixelArtImporter.ImportGridFile(...)`):

```json
{"scale":4,"anims":[{"name":"Idle","frames":[
 {"rows":["<32 ký tự>","...đủ 32 chuỗi..."]},
 {"from":"Idle:0","move":[{"x":0,"y":0,"w":32,"h":23,"dx":0,"dy":1}],"put":[{"x":12,"y":10,"rows":["1ff1","...."]}]}
]}]}
```

| Trường | Ý nghĩa |
|---|---|
| `scale` | Số pixel thật cho một ô lưới (cột **Phóng**). Toạ độ tính theo ô: `x` từ trái, `y` từ trên |
| `rows` | Frame gõ đủ. `.` là trong suốt; `0`-`9`, `a`-`z`, `A`-`Z` là chỉ số trong palette |
| `from` | Chép một frame trước khi sửa: `"Idle:0"`, hoặc `"1"` cho frame 1 của chính animation đó. Tìm trong file rồi tới frame đã nhập |
| `move` | Cắt khối chữ nhật (`x`, `y`, `w`, `h`) rồi dán lệch `dx` cột, `dy` hàng (dương là sang phải, xuống). Bỏ `w`, `h` là lấy tới mép |
| `put` | Thay vùng bắt đầu tại (`x`, `y`) bằng `rows` nhỏ; `.` xoá ô cũ |

Thứ tự trong một frame: `rows` hoặc `from`, rồi `move`, rồi `put`. File chỉ có `rows` của bản trước vẫn nhập được.
File chỉ chứa một animation thì chỉ animation đó được thay.

Skill `pixel-art` (chép tự động vào `.claude/skills/`) hướng dẫn agent trong session Claude Code vẽ theo đúng cài đặt
của project, rồi nhập bằng `PixelArtImporter.ImportGridFile(...)`.

### Làm VFX bằng agent (tool `vtc-vfx`)

Chỉ biên dịch khi có Unity MCP (`com.vtcong.mcp`). Thêm tool MCP `vtc-vfx` (tắt sẵn, bật bằng `tool-set-enabled-state`)
để agent có thêm vật liệu dựng cho `vfx-apply`. Mọi asset sinh ra được tham chiếu bằng đường dẫn trong spec:

| Action | Làm gì |
|---|---|
| `uber` | Material shader `VTC/VFX/Uber` (unlit, chạy cả Universal và 2D Renderer) từ recipe JSON: gradient map, mask, noise distort, dissolve có viền, fresnel, soft particle, chế độ pixel, blend add/alpha/premul/mul. Ra `Assets/VFX/_Materials/Uber/` |
| `streams` | Gán vertex stream (Custom1.xy) cho emitter dùng uber và đặt curve dissolve / lệch U theo vòng đời particle |
| `mesh` | Mesh VFX sinh bằng code: cung chém, vòng sóng, đĩa, nón, trụ, vòm, cầu (taper, twist, fade mép bằng vertex alpha). Ra `Assets/VFX/_Meshes/` |
| `pixel` | Bản pixel art của texture VFX (thu nhỏ theo frame, lượng tử alpha, dither, palette), filter Point |
| `pixelfx` | Nhập hiệu ứng pixelfx thành prefab ParticleSystem với material uber pixel (cần thêm `com.unity.2d.sprite` và PixelFX) |
| `list` | Liệt kê material uber, mesh hoặc tìm hiệu ứng pixelfx |

Skill `vtc-vfx` (chép tự động vào `.claude/skills/`) ghi đủ key recipe và giới hạn.

**Kho ảnh ref VFX**: bấm **VTC > VFX Ref Images (tải / cập nhật)** để tải khoảng 4000 ảnh tham khảo từ
[VTC_Ref_VFXImage](https://github.com/vtcong2299/VTC_Ref_VFXImage) về `~/.vtc/VTC_Ref_VFXImage` (cần `git`). Mỗi máy tải
một lần, mọi project dùng chung; bấm lại để cập nhật. Skill `vtc-vfx` tra kho này khi VFX chưa giống ref.

### Unity MCP

Sau khi cài Unity MCP (**VTC > Add Package > Unity MCP (AI)**), menu của nó nằm ở **VTC > Unity MCP**.
