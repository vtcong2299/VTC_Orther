---
name: game-coding
description: Chuẩn viết C# cho game Unity của studio - hệ thống có sẵn phải dùng (FastSaveData, EventManager, VtcFastPool, UniTask, CustomBehaviour), check pause theo GameState, hiệu năng mỗi frame, an toàn với object Unity, serialization, UI, build, kiểu viết gọn và comment 1 dòng trên mỗi hàm. Dùng mỗi khi viết, sửa, refactor hoặc review bất kỳ file C# nào trong project Unity, kể cả sửa nhỏ. Đi kèm startclass-flow (khởi tạo) và prefab-naming (tạo prefab).
---

# Game coding

Luôn áp dụng: viết ít code nhất đủ chạy, không thêm interface, event hay config cho tương lai. Tìm hàm, hệ thống có sẵn trước
khi viết mới. Chỉ sửa phần liên quan tới việc được giao, không xoá comment có sẵn. Dữ liệu thiếu thì `LogWarning` rồi chạy tiếp; key hoặc
enum lạ thì `LogError` kèm tên, không âm thầm dùng giá trị mặc định.

## 1. Dùng hệ thống có sẵn, không tự viết thêm

| Việc | Dùng | Không dùng |
|---|---|---|
| Lưu dữ liệu | `FastSaveData.SetInt("coin", 1000)`, `GetInt`, `SetClass`, `GetClass<T>`; key là hằng số trong một file key chung | `PlayerPrefs`, tự ghi file |
| Sự kiện | `EventManager.Instance.AddListener<GoldEvent>(OnGold)` / `RemoveListener` / `Raise(evt)`; event kế thừa `GameEvent`, cache instance event | Event tĩnh tự viết, `SendMessage` |
| Pool | `VtcFastPool` (`using Vtcong.Pool;`) | `Instantiate`/`Destroy` lặp lại, pool tự viết, `FastPoolManager` của NabaGame |
| Update mỗi frame | `CustomBehaviour` + `IUpdateBehaviour.OnBehaviourUpdate(float dt)` (`IFixedUpdateBehaviour`, `ILateUpdateBehaviour`) | `void Update()` riêng, `TickManager`, `InvokeRepeating` |
| Async / chờ | `await UniTask.Delay(500, cancellationToken: destroyCancellationToken);` | `async void`, `Task.Delay` trần, `Invoke("TenHam")` |

Prefab gameplay theo loại (Enemy, Sword, Effect...) nằm tập trung trong `GameManager.Instance.objectPool`. Class gameplay
chỉ gọi `pool.InstantiateXxx(type, ...)` / `pool.DestroyXxx(go)`, không gọi `VtcFastPool` trực tiếp và không giữ list
prefab riêng. Khi viết code spawn/pool hoặc thêm loại prefab: đọc [reference/pool.md](reference/pool.md).

## 2. Pause theo GameState

`GameController.Instance.ChangeGameState(GameState.Paused)` chỉ đổi `state` và dừng tween có id `TweenId.GameState`,
**không** đổi `Time.timeScale`. Mọi thứ khác vẫn chạy trừ khi code tự kiểm tra.

```csharp
// giảm hồi chiêu và bắn khi hết
public void OnBehaviourUpdate(float dt)
{
    if (GameController.Instance.state != GameState.Playing) return;
    _cooldown -= dt;
    if (_cooldown > 0f) return;

    Fire();
}
```

- **Phải check ở dòng đầu**: update của class gameplay (di chuyển, AI, spawn, đếm giờ), hàm nhận input gameplay,
  `OnTriggerEnter`/`OnCollisionEnter` gây hiệu ứng gameplay, mỗi vòng lặp async/coroutine gameplay (hoặc
  `await UniTask.WaitUntil(() => GameController.Instance.state == GameState.Playing, cancellationToken: destroyCancellationToken);`).
- Dùng `!= GameState.Playing`, không dùng `== GameState.Paused`, để state thêm sau (GameOver, Win...) cũng tự dừng.
- **Không check**: UI, panel pause/setting, nút Resume, callback quảng cáo/IAP, save, SDK, tween UI.
- **Tween gameplay** gắn `.SetId(TweenId.GameState)`; tween UI thì không. Xem id trong `ChangeGameState` của project
  trước: game cũ chưa có `TweenId` dùng `.SetId("Playing")`.
- **Đếm giờ gameplay** cộng `dt` như trên, không dùng `UniTask.Delay`, `WaitForSeconds`, `Invoke` vì chúng chạy cả khi pause.
- Animator, ParticleSystem, Rigidbody, AudioSource chưa dừng khi pause. Tính năng cần dừng chúng thì báo user, không tự
  thêm cơ chế pause riêng.

## 3. Inspector và dữ liệu

- `[SerializeField] private`, không `public` chỉ để hiện Inspector. Field runtime không lưu: `[NonSerialized]`.
- Component của chính nó hoặc prefab con gán trong `OnValidate`, không `GetComponent` lúc chạy.
- `Button.onClick` gắn trên prefab, không khai báo field `Button` rồi `AddListener`. Hàm xử lý để `public`
  (`public void OnClickClose()`); tạo mới hoặc đổi tên hàm thì báo user gán lại `onClick`.
- Đổi tên field đã serialize: thêm `[FormerlySerializedAs("tenCu")]`, nếu không giá trị trong prefab mất.
- ScriptableObject là config chỉ đọc, cần đổi lúc chạy thì copy ra biến runtime. Số cân bằng game nằm trong SO hoặc
  prefab, không hardcode.

## 4. An toàn

- Object Unity (`GameObject`, `Component`, `ScriptableObject`, `Material`...) kiểm tra bằng `if (obj)`, không dùng
  `?.`, `??`, `??=`, `is null` vì chúng không biết object đã `Destroy`. Class C# thường và delegate vẫn dùng `?.`.
- `TryGetComponent` chỉ dùng cho object chỉ biết lúc chạy (va chạm, raycast). Item pool cần tra ngược từ thư viện thì kế
  thừa class item của thư viện (`IndexItem : LoopGridViewItem`) để ép kiểu, không dùng `Awake`.
- Đăng ký/huỷ event đúng cặp: `OnEnable` ↔ `OnDisable` (`CustomBehaviour`: `OnBehaviourEnable` ↔ `OnBehaviourDisable`),
  hoặc `StartClass` ↔ `OnDestroy` cho object sống suốt game.
- Async luôn truyền `destroyCancellationToken`. Handler bắt buộc `async void` thì bọc try/catch.
- Coroutine do chính object bị điều khiển chạy: `b.PlayScroll()`, không `StartCoroutine(b.Scroll())` từ A.
- UI phải chạy khi `Time.timeScale = 0` (quảng cáo, popup): `unscaledDeltaTime`, `WaitForSecondsRealtime`,
  `.SetUpdate(true)`, Animator `Unscaled Time`.
- Input đọc trong Update, lực vật lý áp trong FixedUpdate.
- Chờ SDK (quảng cáo, IAP): có cờ đang bận và timeout, để SDK không trả lời thì nút vẫn bấm lại được. Không trao được thưởng
  thì `LogError`.
- Thời gian thực (hồi chiêu khi tắt game, reset theo ngày) đọc qua một class chung, không rải `DateTime.UtcNow` khắp nơi.
- Bắt lúc app vào nền trên object có thể bị tắt: `Application.focusChanged`, không `OnApplicationPause`.
- `switch` theo enum nội bộ: nhánh `default` ném `ArgumentOutOfRangeException`.
- Tween giữ trong field, `Kill()` trước khi chạy lại, `.SetLink(gameObject)`.

## 5. Hiệu năng

Trong code chạy mỗi frame hoặc vòng lặp lớn:

- Không tạo rác: không LINQ, nối string, `enum.ToString()` (dùng `string[]` tra cứu), `foreach` trên `IEnumerable<T>`,
  lambda bắt biến ngoài, `new WaitForSeconds` trong vòng lặp (cache `static readonly`).
- Text: `_txt.SetText("{0}", gold)` và chỉ gán khi giá trị đổi.
- Không `Find`, `FindAnyObjectByType`, `Camera.main` lặp lại; tìm 1 lần rồi giữ.
- `CompareTag`, `SetPositionAndRotation`, `RaycastNonAlloc`/`OverlapSphereNonAlloc`, `GetComponents(list)`. Đọc
  `transform.position` 1 lần ra biến, sửa rồi gán lại.
- Animator/shader dùng id cache `static readonly int` (`Animator.StringToHash`, `Shader.PropertyToID`).
- Xoá `Start`/`Update` rỗng.

Rendering và UI:

- Đổi cho cả nhóm: `sharedMaterial`, `sharedMesh`, `fontSharedMaterial`. Cần riêng: lấy `.material` 1 lần, cache, `Destroy`
  trong `OnDestroy`. Đổi màu bằng `SpriteRenderer.color` / `Graphic.color`.
- Tách Canvas tĩnh và Canvas động. Tắt `raycastTarget` trên Image/Text không bấm được.
- Popup bật/tắt thường xuyên dùng `Canvas.enabled`, không `SetActive`; panel ẩn thì dừng tween/Animator của nó.
- Danh sách dài: ScrollRect + pool item, không lồng LayoutGroup trên nội dung thay đổi liên tục.

## 6. Build

- API Editor chỉ nằm trong `#if UNITY_EDITOR` hoặc folder `Editor`, kể cả dòng `using UnityEditor;`.
- Không `Shader.Find`, không `Resources.Load` cho asset gameplay; kéo thả reference.
- Class tạo bằng JSON/reflection: thêm `[Preserve]` để IL2CPP không strip.

## 7. Kiểu viết

- Điều kiện ngắn trên một dòng: `if (isNoAds) return;`. Hàm một câu lệnh viết dạng `=>`.
- Mỗi câu lệnh một dòng, kể cả trong lambda: lambda từ 2 câu lệnh trở lên viết thân `{ }` nhiều dòng.
- Tham số viết liền một dòng, chỉ xuống dòng khi quá dài hoặc để tách nhóm khác nghĩa.
- Dòng trống chỉ để tách khối logic.
- **Mỗi hàm trong class chức năng có 1 dòng comment ngay phía trên** (trên cả attribute), nói hàm làm gì: `// mô tả`,
  tiếng Việt, chữ thường, tối đa khoảng 10 từ, không lặp tên hàm. Đổi chức năng hàm thì sửa comment cùng lúc.
  - Class chức năng: mọi class của game, gồm panel, VFX, manager tính năng (`MapManager`...), tool Editor.
  - Áp dụng cả constructor, hàm Unity, override, hàm `=>`. Bỏ qua property, field, local function, lambda, interface.
  - Không áp dụng cho `GameController`, `UIManager`, `GameManager` và code template trong `_GameBase`.

```csharp
// hiển thị ô theo data
public void SetInfo(SlotData data, Action<SlotData> onClick)
{
    if (data == null) return;
    _data = data;
    _onClick = onClick;

    _icon.sprite = data.Icon;
    _txtLevel.SetText("{0}", data.Level);
}

// xem quảng cáo để nhận thưởng
public void OnClickAds()
{
    AdMobMaxController.ShowRewarded(AdsPlacement, rewarded =>
    {
        if (!rewarded) return;
        Finish(true);
    });
}

// báo ô được chọn, gán vào onClick trên prefab
public void OnClickSlot() => _onClick?.Invoke(_data);
```

## 8. Biên dịch và kiểm chứng

1. Sửa hết các file `.cs`, thoát Play mode, rồi `assets-refresh` một lần và `console-get-logs`. Chưa làm bước này thì Unity vẫn
   chạy code cũ. `isCompiling` treo: nhờ user bấm vào cửa sổ Unity.
2. Chạy thử trong Play mode theo skill `matrix-playmode`. Panel: mở/đóng 5 lần không nhân đôi item hay listener; thiếu một
   reference thì không kẹt luồng.
3. Tính năng khó tái hiện (hết giờ, trúng hiếm, thua) nên có hàm thử `[Button]` của Odin trong `#region Debug` cuối class.
4. Chỉ báo xong khi có bằng chứng (log, ảnh chụp). Không chạy được thì nói rõ phần nào chưa kiểm chứng, không suy từ code.

## 9. Tự kiểm trước khi báo xong

Tìm trong các file vừa sửa, mỗi mục phải ra 0 kết quả hoặc có lý do rõ:

- `GetComponent`/`TryGetComponent` ngoài `OnValidate` (trừ object chỉ biết lúc chạy); `Button` + `AddListener`.
- `Find`, `.tag ==`, `new WaitForSeconds`, `System.Linq`, `+ "` trong code mỗi frame.
- `?.` / `??` sau biến kiểu Unity Object.
- `void Update()` / `FixedUpdate()` / `LateUpdate()` ngoài `CustomBehaviour`; `Start()`/`Update()` rỗng.
- `PlayerPrefs`, `async void`, `Instantiate(` của object có pool, `.material` không cache.
- `using UnityEditor` ngoài `#if UNITY_EDITOR`.
- Code gameplay thiếu check `GameState.Playing`, tween gameplay thiếu `SetId`, timer gameplay dùng `Delay`/`WaitForSeconds`.
- Hàm thiếu comment; nhiều câu lệnh trên cùng một dòng.
