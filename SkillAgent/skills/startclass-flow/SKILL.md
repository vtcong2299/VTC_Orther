---
name: startclass-flow
description: Quy tắc khởi tạo và luồng chạy cho mọi class trong game Unity của studio - GameController giữ Start duy nhất, StartClass() gọi đúng 1 lần cho object có sẵn, SetInfo(data) cho object spawn lúc runtime (VtcFastPool), hạn chế Awake, tham chiếu gán bằng OnValidate. Dùng mỗi khi viết hoặc sửa class MonoBehaviour, manager, panel, item, object spawn từ pool, hoặc khi user hỏi "khởi tạo ở đâu", "Start/Awake", "thứ tự chạy", "luồng game", "null reference lúc mở game".
---

# StartClass flow

Unity không đảm bảo thứ tự `Awake`/`Start` giữa các script, nên thứ tự khởi tạo do một chuỗi gọi rõ ràng quyết định.

## 1. Hai loại object, hai hàm

| Loại | Hàm chính | Số lần gọi | Ai gọi |
|---|---|---|---|
| Có sẵn trong scene hoặc prefab cha (manager, panel, widget cố định) | `StartClass()` | Đúng 1 lần | Class cha quản lý nó |
| Spawn lúc runtime (`VtcFastPool.GetPool`, `Instantiate`) | `SetInfo(...)` | Nhiều lần | Chỗ spawn ra nó |

- `StartClass()` chuẩn bị bản thân trước, rồi gọi `StartClass()` của các con. Không gọi lại để làm mới dữ liệu.
- `SetInfo(...)` nhận data và hiển thị. Phải đúng khi gọi lại trên cùng object: không cộng dồn listener, không giả định
  state cũ trống.
- Object spawn không có `StartClass`, không cần `Awake`: state reset trong `SetInfo`.
- Object có sẵn vẫn được có thêm `SetInfo` nếu cần đổi data nhiều lần.

```csharp
var item = VtcFastPool.GetPool<ForgeSlotItem>(_itemPrefab.gameObject, _content);
item.SetInfo(slotData, OnSlotClicked);
```

## 2. Cây quản lý

```
GameController.Start()                    <- Start duy nhất của cây
 |- <Core>Manager.StartClass()             data, gameplay, ads, sound...
 '- UIManager.StartClass()
      '- Panel<Ten>.StartClass()           UIManager gọi mọi panel
           '- widget có sẵn .StartClass()  panel gọi phần tử cố định của nó
```

- **Bắt buộc**: class core, `UIManager` và mọi panel không có `Start()`.
- Thứ tự trong `GameController.Start()` theo phụ thuộc: data/profile, gameplay, UI cuối.
- Con là field `[SerializeField] private`, không dùng `Find` hay `Instance` của con để gọi `StartClass`.
- Class ngoài cây (effect tự chạy, object độc lập) được dùng `Start()`; có cha quản lý thì nên để cha gọi `StartClass()`.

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
```

## 3. Hạn chế Awake

Không viết `Awake` mới, trừ khi không còn cách khác (vd singleton gán `Instance`). Khi đó chỉ chạm chính object đó: không
đọc/ghi class khác, không gọi `Instance` của manager khác, `Raise` event, đọc save hay gọi `StartClass`, vì object khác có
thể chưa `Awake`.

## 4. Tham chiếu: SerializeField + OnValidate

```csharp
[SerializeField] private TMP_Text _txtGold;
[SerializeField] private Image _icon;

#if UNITY_EDITOR
// tự gán tham chiếu còn thiếu
void OnValidate()
{
    if (!_txtGold) _txtGold = transform.Find("TxtGold").GetComponent<TMP_Text>();
    if (!_icon) TryGetComponent(out _icon);
}
#endif
```

- Chỉ gán khi đang null, không ghi đè thứ đã gán tay. Kéo thả tay là phương án dự phòng.
- Chỉ tìm trong chính object và con của nó. Object khác trong scene thì kéo thả, hoặc cha truyền qua `StartClass`/`SetInfo`.
- Nút bấm không cần field: `onClick` gán trên prefab (xem `game-coding`).

## 5. Kết hợp với CustomBehaviour

Class cần Update/FixedUpdate/LateUpdate kế thừa `CustomBehaviour`:

- Không khai báo `Start`, `OnEnable`, `OnDisable`: package đã dùng, Editor báo lỗi CS0108.
- Khởi tạo vẫn qua `StartClass()` do cha gọi, hoặc `SetInfo()` nếu là object spawn. Class ngoài cây quản lý dùng
  `OnBehaviourStart`.
- Đăng ký/huỷ event theo cặp dùng `OnBehaviourEnable` / `OnBehaviourDisable`.

## 6. Tự kiểm trước khi báo xong

1. Trong class core, UIManager, panel: `void Start(` chỉ có ở `GameController`.
2. Mỗi `StartClass()` mới có đúng một chỗ gọi, nằm trong `StartClass()` của cha hoặc `GameController.Start`.
3. Object lấy từ pool được gọi `SetInfo` ngay, không có `StartClass`.
4. `SetInfo` gọi 2 lần không nhân đôi listener hay phần tử.
5. Không có `Awake` mới (trừ singleton gán `Instance`).
6. Mọi `[SerializeField]` tham chiếu nội bộ có dòng gán trong `OnValidate`.
