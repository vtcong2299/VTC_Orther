# VTC Orther

Các component lẻ dùng chung, phát hành dạng `.unitypackage` (không phải package UPM).
Import vào project sẽ nằm ở `Assets/VTC_Orther`.

## Cần có sẵn trong project

| Thư mục | Assembly | Cần |
|---|---|---|
| `UI` | `vtcong.orther.ui` | VTC UI (cài qua git URL), DOTween, Odin Inspector |
| `Core` | `vtcong.orther.core` | VTC Custom Behaviour (cài qua git URL), uGUI + TextMeshPro. URP không bắt buộc |
| `Editor` | `vtcong.orther.editor` | Không cần gì thêm |

## UI

| Component | Việc |
|---|---|
| `UIAnim` | Anim lặp hoặc phát một lần cho nút/icon (Scale, Pulse, Bounce, Shake, Float, Spin, Move, FadeIn, Tada, Flip, Blink...) |
| `EdgeSlide` | Dạt nút/icon ra 4 biên khi panel ẩn, dạt về khi panel hiện. Đóng panel bằng `HidePanel()` để anim dạt chạy đủ |
| `ReplaceTMPFont` | Nút Odin đổi mọi TMP_Text trong scene đang dùng `oldFont` sang `newFont` |
| `HighlightPanel`, `HighlightItem`, `RaycastHole`, `BackGroundsMask`, `MaskFixForHighlight` | Làm nổi một phần tử UI và chặn click phần còn lại |

Giá trị số của `UIAnimType` được lưu trong prefab: chỉ thêm kiểu mới ở cuối, không đánh lại số.

## Core

| Component | Việc |
|---|---|
| `CameraForward` (`Vtcong.Extensions`) | Xoay object luôn hướng về camera đang hiển thị; tuỳ chọn khoá trục Y, lật 180 độ |
| `QuickOutline` | Viền quanh mesh; material nằm trong `QuickOutline/Resources/Materials` |
| `Scroll_Texture` | Cuộn texture tại chỗ cho RawImage, Image, Renderer, TMP |
| `ArrowToTarget`, `ScrollingArrow` | Mũi tên chỉ đường cho tutorial; prefab `ArrowRenderer` dùng sẵn |
| `BigNumberExtension` | `ToReadableString` (K, M, B...), `ToShortString` |
| `BotPoint` (`Common`) | Gizmo điểm đặt bot trong Scene view |
| `SC_FPSCounter` | Hiện FPS trên màn hình |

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

### Cài package VTC

Menu **VTC > Add Package**:

- **VTC Core (cài tất cả)**: cài cả 9 package VTC một lần.
- Từng package riêng, đánh số theo thứ tự nên cài. Package có phụ thuộc (Custom Behaviour, UI) tự cài
  package nó cần.

Package đã cài hiện dấu tích và không bấm được. Cài qua git URL không gắn tag nên bộ tự cập nhật nhận
được bản mới. VTC UI cần DOTween có sẵn trong project.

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

### Build AAB tự bật Split Application Binary

Mỗi lần build Android với **Build App Bundle (Google Play)**, tool tự tích **Split Application Binary**
(Player Settings > Android > Publishing Settings) trước khi build, để dữ liệu game nằm trong asset pack
install-time và module base của AAB không vượt giới hạn dung lượng của Google Play. Ô này giữ nguyên trạng thái tích sau
khi build.

Build APK thì không đổi gì. Nếu ô đang tích, Console cảnh báo vì Unity sẽ tách dữ liệu ra file `.obb`
và cài riêng file APK sẽ thiếu dữ liệu.
