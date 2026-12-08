---
name: startclass-flow
description: Quy tắc khởi tạo và luồng chạy cho mọi class trong game Unity của studio - GameController giữ Start duy nhất của cây quản lý, StartClass() gọi đúng 1 lần cho object có sẵn, SetInfo(data) cho object spawn lúc runtime (VtcFastPool), hạn chế Awake, tham chiếu gán bằng OnValidate. Dùng mỗi khi viết hoặc sửa class MonoBehaviour, manager, panel, item, object spawn từ pool, hoặc khi user hỏi "khởi tạo ở đâu", "gọi StartClass", "SetInfo", "Start/Awake", "thứ tự chạy", "luồng game", "null reference lúc mở game". Ghi đè quy tắc Initialize()/StartClass/SetInfo trong unity-coding, unity-ui-panel và unity-core.
---

# StartClass flow

Mục tiêu: thứ tự khởi tạo do code quyết định, đọc từ trên xuống là biết cái gì chạy trước. Unity
không đảm bảo thứ tự `Awake`/`Start` giữa các script, nên mọi phụ thuộc giữa các class phải đi qua
một chuỗi gọi rõ ràng.

## 1. Hai loại object, hai hàm

| Loại | Hàm chính | Số lần gọi | Ai gọi |
|---|---|---|---|
| Có sẵn trong scene hoặc trong prefab cha (manager, panel, widget cố định) | `StartClass()` | Đúng 1 lần | Class cha quản lý nó |
| Spawn lúc runtime (`VtcFastPool.GetPool`, `Instantiate`) | `SetInfo(...)` | Bao nhiêu lần cũng được | Chỗ spawn ra nó |

- `StartClass()` là khởi tạo một lần: tự chuẩn bị bản thân rồi gọi `StartClass()` của các class con.
  Không gọi lại `StartClass()` để làm mới dữ liệu.
- `SetInfo(...)` là hàm set chính: nhận data, hiển thị theo data. Phải chạy đúng khi gọi lần 2, lần 3
  trên cùng object (object pool được dùng lại), nên không cộng dồn listener, không giả định state cũ trống.
- Object spawn **không** có `StartClass` và không cần `Awake`: ref gán trong `OnValidate`, state reset
  trong `SetInfo`. Nút bấm gán `onClick` trên prefab (xem `game-coding` mục 4).
- Object có sẵn vẫn được có thêm `SetInfo` nếu cần đổi data nhiều lần.

```csharp
var item = VtcFastPool.GetPool<ForgeSlotItem>(_itemPrefab.gameObject, _content);
item.SetInfo(slotData, OnSlotClicked);
```

## 2. Cây quản lý

```
GameController.Start()                  <- Start duy nhất của cây quản lý
 |- <Core>Manager.StartClass()           class core: data, gameplay, ads, sound...
 '- UIManager.StartClass()
      '- Panel<Ten>.StartClass()         UIManager quản lý StartClass của mọi panel
           '- widget có sẵn .StartClass() panel gọi tiếp cho phần tử cố định của nó
```

- **Bắt buộc**: class core, `UIManager` và mọi panel không có `Start()`. GameController gọi core và
  UIManager; UIManager gọi các panel.
- Thứ tự trong `GameController.Start()` = thứ tự phụ thuộc: data/profile trước, gameplay sau, UI cuối.
- Trong `StartClass()`: làm phần của bản thân trước, gọi con sau.
- Class ngoài cây quản lý (effect tự chạy, object độc lập) được dùng `Start()`, nhưng nếu có cha quản
  lý thì nên để cha gọi `StartClass()` để luồng dễ theo dõi.
- Tham chiếu tới class con là field `[SerializeField] private`, không dùng `Find` hay `Instance` của
  con để gọi StartClass.

```csharp
public class GameController : MonoBehaviour
{
    [SerializeField] private ForgeManager _forgeManager;
    [SerializeField] private UIManager _uiManager;

    void Start()
    {
        _forgeManager.StartClass();
        _uiManager.StartClass();
    }
}

public class UIManager : MonoBehaviour
{
    [SerializeField] private PanelInGame _panelInGame;
    [SerializeField] private PanelForge _panelForge;

    public void StartClass()
    {
        _panelInGame.StartClass();
        _panelForge.StartClass();
    }
}
```

## 3. Hạn chế Awake

Không viết `Awake` mới. Ref gán trong `OnValidate`, khởi tạo trong `StartClass()`, object spawn reset
state trong `SetInfo`, class `CustomBehaviour` dùng `OnBehaviourStart`. Chỉ dùng `Awake` khi không còn
cách nào khác (vd singleton gán `Instance`), và khi đó chỉ chạm chính object đó.

Không được trong `Awake`: đọc/ghi class khác, gọi `Instance` của manager khác, `Raise` event, đọc
save, gọi `StartClass` của ai. Lý do: lúc `Awake` chạy, object khác có thể chưa `Awake`.

## 4. Tham chiếu: SerializeField + OnValidate

Mọi tham chiếu là `[SerializeField] private`, tự gán bằng code trong `OnValidate` khi đang null. Kéo
thả tay chỉ là phương án dự phòng. Như vậy thêm prefab mới không bị quên gán, và runtime không tốn
`GetComponent`/`Find`.

```csharp
[SerializeField] private Button _btnClose;
[SerializeField] private TMP_Text _txtGold;
[SerializeField] private Image _icon;

#if UNITY_EDITOR
void OnValidate()
{
    if (!_btnClose) _btnClose = transform.Find("BtnClose").GetComponent<Button>();
    if (!_txtGold) _txtGold = GetComponentInChildren<TMP_Text>(true);
    if (!_icon) TryGetComponent(out _icon);
}
#endif
```

- Chỉ gán khi đang null (`if (!field)`), không ghi đè thứ đã gán tay.
- `OnValidate` chỉ tìm trong chính object và con của nó, không tìm khắp scene.
- Tham chiếu sang object khác trong scene (manager, panel) thì kéo thả, hoặc cha truyền vào qua
  `StartClass`/`SetInfo`.

## 5. Kết hợp với CustomBehaviour

Class cần Update/FixedUpdate/LateUpdate kế thừa `CustomBehaviour` (xem skill `game-coding`). Package
đã dùng sẵn `OnEnable`/`Start`/`OnDisable` để đăng ký, nên class con:

- Không khai báo `Start`, `OnEnable`, `OnDisable` (Editor báo lỗi CS0108 và validator log lỗi).
- Khởi tạo vẫn qua `StartClass()` do cha gọi, hoặc `SetInfo()` nếu là object spawn.
- Đăng ký/huỷ event theo cặp dùng `OnBehaviourEnable` / `OnBehaviourDisable`.

## 6. Tự kiểm trước khi báo xong

1. Tìm `void Start(` trong class core, UIManager, panel: chỉ được thấy trong `GameController`.
2. Mỗi `StartClass()` mới có đúng một chỗ gọi, nằm trong `StartClass()` của cha (hoặc `GameController.Start`).
3. Mỗi object lấy từ pool đều được gọi `SetInfo` ngay sau khi lấy, và không có `StartClass`.
4. `SetInfo` gọi 2 lần liên tiếp không nhân đôi listener, không sinh thêm phần tử thừa.
5. Không có `Awake` mới (trừ singleton gán `Instance`); nếu có thì không chạm class nào khác.
6. Mọi `[SerializeField]` tham chiếu nội bộ đều có dòng gán trong `OnValidate`.
