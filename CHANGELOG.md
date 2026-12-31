# Changelog

## [1.42.0] - 2026-12-31

### Added
- **Skill Agent**: skill `3d-preview` (`/3d-preview <việc>`), dựng 1 trang HTML 3D offline với 4 mẫu trên model và góc camera thật của
  game để chọn trước khi làm model, material, VFX, chuyển động 3D trong Unity. Khi update, bảng skill trong `CLAUDE.md` tự có thêm
  `3d-preview` nếu dòng VFX chưa sửa tay.

## [1.41.0] - 2026-12-30

### Added
- **Core**: `SpriteFill` cùng 2 shader `VTC/Sprite Fill Horizontal` và `VTC/Sprite Fill Radial`, fill `SpriteRenderer` trong 3D theo chiều
  ngang hoặc vòng tròn, đảo chiều được, đúng với sprite trong atlas. Project đã import Core thì chép tay `Samples~/Core/SpriteFill`.

## [1.40.0] - 2026-12-30

### Added
- **Touch**: phần mới, chép vào project bằng **VTC > Orther Parts > Import Touch**. `TouchManager` báo tap, double tap, giữ, vuốt, pinch,
  xoay cho cả cảm ứng lẫn chuột, chạy với Input Manager cũ và Input System. Component có sẵn: `TouchEvents`, `TouchSelector`,
  `TouchSelectable`, `TouchDrag`, `TouchPinchScale`, `TouchTwistRotate`, `TouchCamera`. Giới hạn được số ngón bằng ô `Max Fingers`.
  Kèm scene `Scn_TouchDemo`.

### Changed
- **Skill Agent**: định sẵn số subagent bằng `<việc> /agent <số>` (ví dụ `/agent 5`), thay cho `/agent-<số>` vì menu gợi ý lệnh tự đổi
  `/agent-5` thành `/agent-n`. Khi update, luật cũ trong `CLAUDE.md` tự được thay nếu chưa sửa tay.

### Removed
- **Skill Agent**: skill `agent-n`, gộp vào `agent`. Update xong thì bản cũ trong `.claude/skills` tự được xoá nếu chưa sửa tay (bản sao
  nằm trong `Library/SkillAgentBackup/`).

## [1.39.0] - 2026-12-30

### Added
- **Game Info**: menu **VTC > Game Info** gom tên game, công ty, package id, icon, Version, Version Code, hướng màn hình (kể cả
  Auto Rotation và 4 hướng được xoay), Render Outside Safe Area, Show Splash Screen vào một cửa sổ. Kéo thả `google-services.json`
  hoặc `GoogleService-Info.plist` vào để thay file cũ mà vẫn giữ reference.
- **Time Scale**: ô chỉnh `Time.timeScale` trên thanh công cụ chính, bên trái cụm nút Play (Unity 6.3 trở lên). Tự về 1 khi bấm Play
  và khi tắt Play.

## [1.38.0] - 2026-12-30

### Changed
- **Skill Agent**: lệnh gọi subagent còn 2 skill, gõ ở cuối tin nhắn: `<việc> /agent` (tự chọn số agent) và `<việc> /agent-<số>`
  (số nào cũng được, ví dụ `/agent-5`). Khi update, luật cũ trong `CLAUDE.md` tự được thay nếu chưa sửa tay.

### Removed
- **Skill Agent**: skill `agent-1`, `agent-2`, `agent-3`, thay bằng `agent-n`. Update xong thì bản cũ trong `.claude/skills` tự được
  xoá nếu chưa sửa tay (bản sao nằm trong `Library/SkillAgentBackup/`).

## [1.37.0] - 2026-12-29

### Added
- **Skill Agent**: 4 lệnh `/agent` (tự chọn số subagent), `/agent-1`, `/agent-2`, `/agent-3` (định sẵn số lượng).

### Changed
- **Skill Agent**: mặc định session chính tự làm, không còn tự cử subagent cho mọi việc. Khi update, mục `## Manager và subagent` cũ
  trong `CLAUDE.md` tự được thay (bản cũ nằm trong `Library/SkillAgentBackup/`); mục đã sửa tay thì giữ nguyên và báo trong Console.

## [1.36.0] - 2026-12-29

### Changed
- **Split Application Binary**: build APK thì tool tự bỏ tích ô này (trước đây chỉ cảnh báo), để dữ liệu không bị tách ra file `.obb`.
  Export Project khi không tích Build App Bundle cũng bị bỏ tích. Build AAB vẫn tự tích như cũ.

## [1.35.0] - 2026-12-29

### Added
- **Skill Agent**: mục `## Manager và subagent` trong `CLAUDE.md`. Giao việc bất kỳ thì session chính tự cử subagent làm, bản thân chỉ
  trao đổi với user, chia việc và kiểm tra kết quả. Project đã có `CLAUDE.md` thì mục này tự được chèn vào cuối file khi update.

## [1.34.0] - 2026-12-29

### Added
- **2D Rig**: menu **VTC > 2D Rig** biến thư mục PNG đã cắt part của một nhân vật dạng người thành prefab có xương (`SpriteSkin`),
  7 animation `Idle`, `Walk`, `Run`, `Attack`, `Hit`, `Die`, `Jump` và `AnimatorController`. Không cần license Spine. Có nút nhờ
  Claude Code nhận diện part và đặt khớp. Kéo thả folder, nhiều PNG, một ảnh chứa nhiều part hoặc file Spine (`.json` + `.atlas` + ảnh) vào cửa sổ.
  Lấy được animation gốc trong file Spine làm mẫu, kể cả mượn cho nhân vật khác. Nhân vật tự lưu và nằm trong danh sách để mở lại. Cần `com.unity.2d.sprite` và `com.unity.2d.animation` từ 10.1.2, thiếu thì phần này không biên dịch.

## [1.33.1] - 2026-12-29

### Fixed
- **Agent Progress**: thanh agent nằm gọn trong bề ngang ô chat thay vì kéo ra sát hai viền, mỗi thanh rộng tối đa 240px. Tên agent
  bị cắt thì rê chuột vào để xem đủ.

## [1.33.0] - 2026-12-28

### Added
- **Agent Progress**: menu **VTC > Skill Agent > Agent Progress (thanh tiến độ agent)** bật/tắt thanh tiến độ của từng subagent
  Claude Code, hiện ngay trên ô chat của plugin Swttch trong Rider. Có %, số bước, tool đang dùng, thời gian; agent xong thì thu
  gọn, agent lỗi thì giữ bar đỏ. Mặc định tắt. Cần Node.js 18+. Ảnh nhân vật không nằm trong package.

## [1.32.0] - 2026-12-25

### Changed
- **Scene Loader**: các scene ngoài Build Settings chia theo folder, bấm tên folder để thu gọn (có ghi nhớ). Menu
  **Add Additive** trên thanh công cụ cũng chia theo folder. Phần Build Settings giữ nguyên.

## [1.31.0] - 2026-12-24

### Added
- **ScrollView** (Samples): `LoopScroll`, danh sách cuộn chỉ dựng item trong khung nhìn rồi dùng lại, có kiểu `List`, `Grid`,
  `Staggered`, chọn item, thêm/xóa, tải thêm, snap, lật trang, cuộn vòng và các bộ animation làm sẵn. Menu tạo sẵn
  **VTC > Scroll View** (hoặc chuột phải trong Hierarchy **VTC > Scroll View**), kèm scene demo `Scn_LoopScrollDemo` và
  `Scn_SwordDemo` (ví dụ tối thiểu cho người mới: 1 panel, 1 item).
- Menu **VTC > Orther Parts > Import ScrollView** chép vào `Assets/VTC_Orther/ScrollView`. Phần này chỉ chép khi bấm, update
  package từ bản cũ không tự chép.

## [1.30.0] - 2026-12-24

### Added
- **Skill Agent**: update package hoặc bấm **Install Skills (overwrite)** thì bảng chọn skill trong `CLAUDE.md` đã có cũng được cập
  nhật. Mục skill bản cũ chưa sửa tay thì thay bằng bảng mới, chưa có thì chèn cuối file, đã sửa tay thì giữ nguyên và báo trong
  Console. Các mục khác của project không đổi.

### Fixed
- Bản sao lưu `CLAUDE.md` trong `Library/SkillAgentBackup` không còn bị ghi đè khi file được sửa nhiều lần trong một lượt update.

## [1.29.1] - 2026-12-24

### Changed
- 6 skill chuyển thân bài và `reference/` sang tiếng Anh để tốn ít token hơn, giữ nguyên các luật. Comment code và câu trả lời
  vẫn dùng tiếng Việt, câu gọi skill trong `description` giữ tiếng Việt.
- `game-coding`: tạo file mới thì mở `prefab-naming` trước để lấy tên và folder.
- `prefab-naming`: luật đọc `reference/ui-layout.md` đưa lên đầu, thêm câu gọi "nút/icon bị lệch, bị trôi".
- `CLAUDE.template.md`: layout UI thành dòng riêng trong bảng chọn skill, để câu hỏi về nút, icon bị lệch cũng mở `prefab-naming`.

## [1.29.0] - 2026-12-23

### Added
- **Skill Agent**: `CLAUDE.md` có thêm mục `Viết skill mới`: agent phải hỏi trước khi tạo, sửa hoặc xoá skill. Project đã có
  `CLAUDE.md` được chèn mục này vào cuối file khi update.
- **Check Package Update**: thêm nút **Gỡ** cho từng package, hỏi lại trước khi gỡ và báo package VTC nào đang cần nó.

### Changed
- Viết gọn 6 skill, giữ nguyên các luật. Chi tiết pool của `game-coding` và bảng đổi web sang Unity của `ui-preview` chuyển sang
  `reference/`, chỉ đọc khi cần.
- Mục `## graphify` trong `CLAUDE.md` gộp thêm bảng chọn công cụ giữa graphify và Unity MCP. Project đã có mục này được cập nhật
  khi update.
- `CLAUDE.template.md`: bảng chọn skill theo việc.
- Gộp phần có ích của plugin `unity-core`, `unity-ui`, `unity-vfx` vào skill của studio, không cần cài các plugin đó nữa:
  `game-coding` thêm mục biên dịch và kiểm chứng; `prefab-naming` thêm `reference/ui-layout.md`; `vtc-vfx` thêm luật cho VFX
  combat, UI, môi trường.

### Removed
- **VTC > Add Package**: bỏ mục **VTC Core (cài tất cả)** khỏi menu và cửa sổ công dụng. Project đã cài `com.vtcong.core` vẫn dùng và
  nhận cập nhật như cũ qua **Check Package Update**.

### Fixed
- Ví dụ trong `game-coding` và `startclass-flow` trái với luật của chính skill (hàm `onClick` để private, thiếu comment, khai báo
  field `Button`).
- **Graphify**: bản đồ code có thể mất toàn bộ package nằm trong `.gitignore` khi `graphify-out` bị xoá, và lẫn file không phải code ở
  gốc project. Phạm vi giờ nằm trong `.graphifyignore`, chỉ lấy `Assets` và `Packages`. Project cũ được thêm luật này khi update.
- `CLAUDE.md` không còn chỉ tới tool `script-update-or-create` đã bị gỡ khỏi MCP.

## [1.28.0] - 2026-12-23

### Removed
- **Build Check**: bỏ menu **VTC > Build Check** và bước tự kiểm tra mỗi lần bấm Build. Project đang để cấu hình build test
  bằng tool này thì bấm **Khôi phục cấu hình release** trước khi update, hoặc chỉnh lại tay trong Player Settings.

## [1.27.0] - 2026-12-23

### Changed
- **`Core`, `UI`, `Joystick` chuyển thành Samples** để từng project sửa được: code nằm trong `Assets/VTC_Orther` của project thay
  vì trong package chỉ đọc. Tên class, namespace, assembly và GUID giữ nguyên nên prefab, scene, code không mất reference.
- Project đang ở 1.26.0 hoặc 1.26.1: lúc update, 3 phần này tự được chép sang `Assets/VTC_Orther`. Console có thể báo lỗi thiếu class vài
  giây trong lúc chép. Sau đó commit thư mục này vào git của game.
- Project ở bản cũ hơn 1.26.0 nên update lên 1.26.1 trước (thêm `#6a7289a` vào cuối URL). Nhảy thẳng mà code game có gọi class
  trong 3 phần này thì phải tự bấm Import trong **Package Manager > VTC Orther > Samples**.
- Phần đã chép sang `Assets` không tự nhận bản mới khi update package.

### Added
- Menu **VTC > Orther Parts > Import Core / Import UI / Import Joystick** cho project cài mới. Phần đã có thì menu bị khoá,
  không ghi đè code đã sửa.

## [1.26.1] - 2026-12-23

### Fixed
- **HighlightPanel**: project dùng NabaGame UI (`com.nabagame.ui`) đóng panel xong thì lớp tối trong suốt nhưng vẫn bật và chặn
  mọi cú bấm. Panel giờ tự nghe `OnOutAnimationsFinish` để tắt lớp tối, không cần nối event trên prefab. Prefab đã nối tay
  vẫn chạy đúng. Project dùng VTC UI không bị lỗi này.

## [1.26.0] - 2026-12-23

### Added
- Chuẩn bị cho bản 1.27.0, khi `Core`, `UI`, `Joystick` chuyển thành Samples để từng project sửa được. Bản này chưa chuyển
  gì: chỉ thêm script tự chép 3 phần đó sang `Assets/VTC_Orther` lúc project update lên 1.27.0, giữ nguyên GUID nên
  prefab, scene và code không mất reference. Phần nào project đã có thì không ghi đè.
- Project có code gọi class trong 3 phần này nên update lên 1.26.0 và đợi biên dịch xong trước khi lên 1.27.0. Nhảy thẳng
  từ bản cũ hơn thì phải tự bấm Import trong **Package Manager > VTC Orther > Samples**.

## [1.25.0] - 2026-12-23

### Added
- **SafeAreaFitter** (`Core/SafeArea`): co panel vào vùng an toàn (tai thỏ, camera đục lỗ, thanh home), tự tính lại khi
  xoay màn hình, lật máy 180 độ hoặc đổi kích thước. Chọn cạnh cần né riêng cho màn dọc và màn ngang, tuỳ chọn cân đều
  hai lề khi màn ngang.
- Menu **VTC > Safe Area: Only Notch Side** (mặc định tắt): màn ngang trên iPhone chỉ né bên có tai thỏ thay vì cả hai bên,
  áp dụng cho mọi `SafeAreaFitter` trong project. Android không bị ảnh hưởng.
- `SafeAreaFitter` cảnh báo trong Console khi gắn sai chỗ (chỉ trong Editor).

## [1.24.0] - 2026-12-22

### Added
- **Build Target Version**: menu **VTC > Build Target Version** chọn Minimum API, Target API (Android) và Minimum iOS, mặc
  định API 26 / API 36 / iOS 15. Lựa chọn lưu theo project ở `ProjectSettings/VtcPlatformVersion.asset`, áp dụng ngay vào
  Player Settings và đặt lại trước mỗi lần build. Project chưa lưu lựa chọn thì không bị đổi gì.
- Build iOS: các pod khai báo iOS thấp hơn mức đã chọn được nâng lên mức đó, tránh lỗi `IPHONEOS_DEPLOYMENT_TARGET` của Xcode.

## [1.23.0] - 2026-12-21

### Added
- **Joystick**: hàm `Release()` nhả joystick dù ngón tay vẫn đang giữ (vd lúc mở popup): input về 0 ngay, bỏ qua mọi drag
  của lần chạm hiện tại tới khi người chơi chạm lại. `DynamicJoystick` ẩn luôn vòng joystick.

## [1.22.0] - 2026-12-21

### Removed
- **Build Check**: bỏ phần đo size APK/AAB (Check size, Build thử đo size thật, danh sách asset theo size, in size sau
  khi build) vì số ước lượng không đủ tin cậy. Các phần kiểm tra lỗi, Build nhanh hơn và Lần build gần nhất giữ nguyên.

## [1.21.0] - 2026-12-21

### Added
- **Build Check**: nút **Check size APK/AAB** tính size file sắp build từ size thật của lần build gần nhất cộng trừ asset đã
  đổi, hiện trong ô màu theo ngưỡng. Nút **Build thử đo size thật** build một bản vào thư mục tạm để lấy số chính xác.
- Project Android chưa build lần nào: **Check size** đoán trước một khoảng size APK/AAB, kèm khoảng của từng phần.
- Size từng phần trong APK/AAB: asset, code IL2CPP, engine, SDK.
- Danh sách asset thu gọn theo loại (dùng khung Odin nếu có), lọc theo tên, size, gợi ý, và sắp xếp.
- Build xong thì Console in size file thật.

### Fixed
- Size Android lấy từ `totalSize` của Unity sai nhiều lần, giờ đọc thẳng file APK/AAB.
- Build lại mà không đổi asset, hoặc build AssetBundle, không còn làm mất số đo của lần build game trước.

## [1.20.0] - 2026-12-21

### Added
- **Build Check**: mục **Ước lượng size** cộng size asset sẽ vào build (scene đang bật, `Resources`, `StreamingAssets`,
  thư viện native) trước khi build, chia theo loại, liệt kê asset nặng nhất kèm gợi ý giảm size. Đã có lần build trước
  thì tính tổng từ size thật lần đó cộng trừ phần asset đã đổi.
- Ngưỡng cảnh báo size (mặc định 150 MB, lưu theo project). **Kiểm tra đầy đủ** báo khi vượt ngưỡng, không chặn build.
- Menu **VTC > VFX Ref Images (tải / cập nhật)**: tải kho ảnh ref VFX về `~/.vtc/VTC_Ref_VFXImage`, mọi project trên máy
  dùng chung một bản.

### Changed
- Kho ảnh ref VFX tách khỏi package sang repo `VTC_Ref_VFXImage`, package giảm từ khoảng 52 MB còn khoảng 1,3 MB.
  Skill `vtc-vfx` tra kho ở thư mục dùng chung, máy chưa có kho thì bấm menu trên.

## [1.19.0] - 2026-12-21

### Added
- **Setup Graphify** và update package (project đã setup graphify) tự thêm `graphify-out/` vào gitignore global của máy,
  nên mọi project đều không đẩy graph lên git. Project đã lỡ commit thư mục này thì Console in cảnh báo kèm lệnh gỡ.

### Changed
- Luật graphify trong `CLAUDE.md`: bỏ dòng nói `graph.json` được commit, thay bằng `graphify-out/` không đưa lên git.

## [1.18.2] - 2026-12-18

### Changed
- Graphify bỏ qua thêm `Assets/StompyRobot/`, `Assets/BuildReport/`, `Assets/NiceVibrations/`, `Assets/Ultimate Joystick/`.
  Project đã setup graphify tự được thêm các dòng còn thiếu vào `.graphifyignore` khi update package.

## [1.18.1] - 2026-12-18

### Fixed
- Skill `game-coding`: phần pause dùng đúng `GameController.Instance.state` / `ChangeGameState` và id tween
  `TweenId.GameState` (game cũ chưa có `TweenId` thì dùng `"Playing"`).

## [1.18.0] - 2026-12-18

### Added
- Update package là skill trong `.claude/skills/` tự cập nhật theo, không cần bấm menu. File bị thay được chép vào
  `Library/SkillAgentBackup/<thời điểm>/` trước.
- Project đã có mục `## graphify` trong `CLAUDE.md` cũng được cập nhật mục này khi update package. Các mục khác giữ nguyên.

### Changed
- Luật graphify đổi từ "luôn `graphify query` trước khi grep/đọc file" sang tra theo điều kiện: đã biết tên thì grep
  thẳng, chưa biết class nào mới query. Hai hook `PreToolUse` nhắc query (`graphify hook-guard search` / `read`) được gỡ.
- **Setup Graphify** ghi luật mới này thay cho mục mặc định của graphify.

## [1.17.0] - 2026-12-18

### Added
- Add Package: thêm **Push Notification (local)** (`com.vtcong.pushnoti`), có trong cửa sổ công dụng và Check Package Update.

## [1.16.4] - 2026-12-17

### Fixed
- SdfShape gizmo: cache terrain list instead of FindObjectsByType per shape per repaint.

## [1.16.3] - 2026-12-17

### Fixed
- Assembly `vtcong.orther.ui` (EdgeSlide, HighlightPanel, UIAnim...) giờ biên dịch cả ở project dùng `com.nabagame.ui`
  thay cho `com.vtcong.ui`. Trước đây Unity bỏ qua cả assembly nên không gắn được các script này vào object.

## [1.16.2] - 2026-12-17

### Added
- Kho ảnh ref VFX `Vfx/RefImages~` (khoảng 4000 contact sheet 2x2 của prefab VFX, kèm `index.txt`). Thư mục đuôi `~`
  nên Unity không import. Skill `vtc-vfx` dùng kho này khi VFX làm chưa giống ref hoặc cần texture, hình khối đẹp hơn.

## [1.16.1] - 2026-12-16

### Fixed
- Build Check không còn báo nhầm plugin trùng làm chặn build:
  - Bỏ qua dll trong thư mục Tests của package không có trong `testables` (Unity không đưa các dll này vào build).
  - Dll trùng tên nhưng khác phiên bản giờ chỉ là cảnh báo vàng, vì Unity tự dùng bản mới nhất. Chỉ trùng cùng phiên
    bản mới là lỗi đỏ. Danh sách hiện phiên bản của từng bản.
  - Phần tự kiểm tra lúc bấm Build chạy sau các bước preprocess khác (ví dụ tool tắt plugin theo platform), nên thấy
    đúng bộ plugin sẽ vào build.

## [1.16.0] - 2026-12-16

### Added
- Menu **VTC > Build Check**: kiểm tra lỗi build trước khi build. Kiểm tra nhanh xem scene, plugin trùng, thư viện
  Android trùng, package name, keystore, shader lỗi, đường dẫn project. Kiểm tra đầy đủ compile script như lúc build
  player cho platform đã chọn mà không cần đổi platform. Mỗi lần bấm Build sẽ tự chạy kiểm tra nhanh, có lỗi thì
  dừng build ngay. Mục **Build nhanh hơn** đổi các setting làm build chậm sang cấu hình build test và khôi phục lại
  được. Mục **Lần build gần nhất** cho xem các bước build lâu nhất.

## [1.15.0] - 2026-12-16

### Added
- Menu **VTC > Skill Agent > Setup Graphify (bản đồ code)**: cài graphify cho project trong một lần bấm. Tạo
  `.graphifyignore`, thêm mục graphify vào `CLAUDE.md` cùng hook Claude Code (nhắc dùng graph, tự update sau mỗi
  lần agent sửa file), dựng graph chỉ từ code và cài git hook cập nhật sau commit, pull, đổi nhánh. Cần
  `uv tool install graphifyy` trước.

### Fixed
- Output của lệnh ngoài chạy qua `VtcProcess` đọc theo UTF-8, ký tự như `—` không còn bị lỗi font trong Console.

## [1.14.3] - 2026-12-16

### Changed
- Cửa sổ và menu **VTC > Add Package** chia lại nhóm: package VTC đứng đầu (code nền; công cụ, dữ liệu và AI), package
  ngoài chia theo chức năng (Game 2D: sprite, animation, map; UI: hiệu ứng và mask; Tiện ích Editor và desktop). Menu có
  vạch ngăn giữa các nhóm. Asset Browser chuyển sang nhóm VTC, NavMeshPlus chuyển sang nhóm Game 2D.
- **Check Package Update** chuyển vào **VTC > Add Package**, ngay dưới **Xem công dụng và cài...**.

## [1.14.2] - 2026-12-16

### Added
- Tab Texture: thẻ texture đang chọn có **Độ bóng** (Mờ, Hơi bóng, Bóng, Ướt), thanh Smoothness và Metallic.
- Tab Object: **Đặt vào (object cha)** chọn object cha chứa các object vẽ ra; để trống vẫn là nhóm `MapObjects`.
- Tab Nặn đất: 8 **Hình cọ** (Tròn, Vuông, Chóp nhọn, Sao, Đá, Vòng, Sọc, Đốm) có ảnh xem trước, tuỳ chọn xoay ngẫu nhiên
  mỗi chấm.

### Fixed
- Texture sơn bằng Map Painter ra màu trơn, không có hoa văn khi ảnh nhập dạng Sprite (Wrap Mode Clamp, tắt mipmap). Ảnh
  của texture đất giờ tự chuyển sang Repeat và bật mipmap lúc thêm vào bảng, lúc mở cửa sổ và lúc sơn; Texture Type giữ nguyên.
- Mặt Unity Terrain bóng loáng: Terrain Layer mới tạo từ ảnh giờ có độ bóng cố định 0 (trước lấy theo alpha của ảnh, ảnh
  không trong suốt thành bóng tối đa).

## [1.14.1] - 2026-12-16

### Added
- Map Painter thêm tab **Nặn đất**: nâng, hạ, làm mịn, san phẳng Unity Terrain bằng cọ tròn (cỡ, độ mạnh, độ mềm mép).
  `Shift` làm ngược nâng/hạ, mỗi nét là một bước Undo.
- Tab Địa hình chọn chiều cao trục Y của vùng SDF (24 / 48 / 80 / 128 m hoặc số Y), cả lúc tạo và khi đổi cỡ vùng đang chọn.
  Vùng gắn Unity Terrain giữ đáy cũ, phần cao thêm nằm phía trên.

### Fixed
- Kéo texture, Terrain Layer, prefab, model hoặc folder vào bảng Map Painter không thêm được gì: lúc thả bị bỏ qua. Lúc rê qua
  bảng cũng không còn tạo sẵn file Terrain Layer.

## [1.14.0] - 2026-12-16

### Added
- `Vibration`: `VibrationData` gọi Nice Vibrations theo kiểu rung (`VibrationData.Play(VibraType.mild)`), bật/tắt bằng
  `VibrationData.IsOn`. Chỉ biên dịch khi project có Nice Vibrations (define `VTC_NICEVIBRATIONS` tự bật/tắt).
- Menu **VTC > Vibration Data**: tạo, tìm và chuyển asset rung vào `Assets/Resources`.
- SDF Terrain Painter thành cửa sổ **Map Painter** 3 tab: Địa hình, Texture, Object.
- Tab **Texture**: bảng texture kéo thả (ảnh, Terrain Layer, folder), sơn lên Unity Terrain bằng cọ tròn (cỡ, độ đậm, độ
  mềm mép), chỉnh độ lặp, phủ kín terrain, tạo Unity Terrain mới.
- Vùng SDF hiện đủ 8 lớp sơn của Unity Terrain (trước đây 4). Shader đọc thẳng alphamap của terrain theo từng điểm ảnh nên
  sơn hiện ngay trên SDF, không phải dựng lại mesh hay tô lại màu đỉnh.
- Giao diện Map Painter mới cho người ít dùng Unity: tab bo tròn có màu, thẻ đánh số bước, ô ảnh lớn có dấu ✓, nút
  **BẮT ĐẦU VẼ** ghim dưới đáy (đỏ nhấp nháy **DỪNG VẼ** khi đang vẽ). Cỡ cọ, độ đậm, vùng rải, độ dày và to nhỏ chọn
  bằng nút nhanh; số chính xác nằm trong **Tinh chỉnh**.
- Tab Địa hình chọn cỡ vùng SDF trước khi tạo (32 / 64 / 96 / 128 m hoặc số X, Z), và đổi cỡ vùng đang chọn trong Hierarchy.
- Tab Địa hình lúc đang vẽ: lăn chuột đổi cỡ hình, `Ctrl` + lăn xoay 15°, trước khi click đặt.
- 10 preset góc cạnh: `Ridge`, `Spike`, `Terrace`, `Butte`, `RockCluster`, `Ramp`, `CliffWall` (đắp), `Trench`, `SquarePit`
  (khoét), `Canyon` (combo).
- Tab Địa hình có ảnh 3D thu nhỏ cho từng hình khối, dựng từ chính SDF của preset (cả preset riêng của project).
- Tab **Object**: bảng prefab/model kéo thả, đặt từng cái hoặc giữ chuột rải theo cỡ cọ, mật độ, khoảng cách tối thiểu; phóng
  to, tỉ lệ và xoay ngẫu nhiên, nghiêng theo dốc, lún xuống đất; chọn nhiều để rải lẫn; `Shift` để xoá.
- Bảng và thông số cọ lưu ở `Assets/SdfTerrain/MapPalette.asset`. Phím `[` `]` đổi cỡ cọ, mỗi nét là 1 lần Undo.
- Nút gắn Unity Terrain cho vùng SDF nền phẳng để sơn texture được.

### Fixed
- Shader `VTC/SDF Terrain Triplanar` không nhận ánh sáng Mặt Trời khi URP chạy Forward+, nên vùng SDF tối hơn Unity Terrain
  bên cạnh. Thêm đủ keyword của URP 17 và pass `DepthNormals` cho SSAO.
- Kéo vùng SDF bị giật: mỗi 0.12 giây lúc kéo tool dựng lại toàn bộ chunk và đục lại lỗ terrain. Giờ chờ thả chuột mới dựng.
- Sơn texture không còn dựng lại mesh và collider SDF ở mỗi nét, hết giật khi vẽ.
- Live preview không đọc lại độ cao và lớp sơn của Unity Terrain khi không có shape nào đổi, hết tạo rác bộ nhớ mỗi 0.12 giây.

## [1.13.0] - 2026-12-14

### Added
- `HighlightPanel`: prefab mẫu `UI/Prefabs/HighlightPanel.prefab` (lỗ, viền, lớp tối, click xuyên lỗ).
- `HighlightPanel`: lỗ xoay và co giãn theo target (`followRotation`), thu từ cả màn hình khi mở (`shrinkFromScreen`),
  chặn click khi lỗ đang chạy (`blockClickWhileMorphing`), tự đóng khi target bị huỷ hoặc bị tắt (`closeWhenTargetLost`).
- `HighlightPanel`: `SnapToTarget`, `Padding`, `Target`, `IsFocused`, event `Focused` và `TargetLost`.
- `RaycastHole.Passthrough`: tắt để vùng lỗ cũng chặn click.

### Changed
- `SetTarget(null)` chỉ cảnh báo, không còn mở lớp chặn khi chưa có target.
- Target bị huỷ hoặc bị tắt thì panel tự đóng. Tắt `closeWhenTargetLost` để giữ như cũ.

### Fixed
- `HighlightPanel` đứng hình khi `Time.timeScale = 0`, trễ theo target đang di chuyển và cấp phát bộ nhớ mỗi frame.
- Lỗ sai vị trí khi target nằm ở canvas khác render mode hoặc camera với panel, hoặc khi lỗ có anchor/pivot khác giữa.
- `ClosePanel` tắt lớp tối ngay nên không thấy hiệu ứng ẩn.
- `BackGroundsMask` lỗi khi scene không có EventSystem (chế độ `OutsideEnabledTutorialObjects`) và cấp phát mỗi lần raycast.
- `MaskFixForHighlight` không trả material stencil khi bị tắt.

## [1.12.0] - 2026-12-14

### Added
- Add Package: thêm **Asset Browser** (`com.vtcong.assetbrowser`), **SuperTiled2Unity**, **Spine Runtime 4.3** và
  **TexturePacker Importer** (mở trang Asset Store).
- **VTC > Add Package > Xem công dụng và cài...**: cửa sổ liệt kê mọi package kèm công dụng tiếng Việt, lưu ý, ô tìm và nút cài.
- Menu **Check Update** đổi tên thành **Check Package Update**, đứng cùng **Add Package** trong một phần riêng của menu VTC, và có
  nút mở trong cửa sổ công dụng.
- **VTC > External Tools**: mở trang tải chính thức của Aseprite, Tiled, Sprite Fusion, Material Maker, Affinity,
  TexturePacker, Spine.

## [1.11.0] - 2026-12-14

### Added
- Add Package: thêm **Soft Mask (SoftMaskForUGUI)**, **NavMeshPlus (NavMesh 2D)** và **Asset Usage Detector**.

## [1.10.1] - 2026-12-14

### Changed
- Chia lại nhóm trong menu VTC: Skill Agent cạnh Unity MCP; Create KeyStore và Scene Loader cùng nhóm Auto Reload Domain;
  tool dựng scene (NavMesh Link Painter, Collider Setup, SDF Terrain Painter); tool tạo asset (Sculta, PixelFX, Pixel Art).

### Fixed
- Auto Reload Domain vẫn hiện dấu tích khi Auto Refresh trong Preferences của Unity đang Disabled, dù Unity không tự biên dịch.
  Giờ dấu tích theo trạng thái thật, và bật menu sẽ bật lại cả tuỳ chọn đó.

## [1.10.0] - 2026-12-14

### Added
- **VTC > SDF Terrain Painter** (`Ctrl+Shift+T`): vẽ terrain có hang, hầm, ụ đất bằng cách đặt shape đắp / khoét, mesh dựng
  lại ngay trong Scene view. Vẽ lên nền phẳng hoặc lên Unity Terrain có sẵn. Kèm 19 preset, shader URP và material mẫu.
  Chuyển từ tool của Ant Evolution, giữ nguyên GUID; namespace `AntEvolution` đổi thành `Vtcong.Sdf`.

## [1.9.0] - 2026-12-11

### Added
- **VTC > Check Update**: so version các package VTC đang cài với bản mới nhất trên GitHub, cập nhật package git
  (từng cái hoặc tất cả), Pull cho package nhúng là repo git. Tuỳ chọn tự kiểm tra mỗi ngày một lần khi mở Unity.

### Changed
- Add Package lấy URL repo từ cùng bảng với Check Update.

## [1.8.0] - 2026-12-11

### Added
- Add Package: mục **Google Sheet Importer** (`com.vtcong.sheetimporter`), cài từ
  https://github.com/vtcong2299/VTC_GoogleSheetImporter.git. Mở bằng **VTC > Sheet Importer**.

## [1.7.0] - 2026-12-11

### Added
- Pixel Art: cột **Phóng** (`scale`) cho từng loại asset. Lưới phải gõ nhỏ hơn khung bấy nhiêu lần rồi tool phóng nguyên
  lần: khung 128x128 phóng 4 là lưới 32x32, số ký tự phải gõ giảm 16 lần, texture và PPU giữ nguyên.
- Pixel Art: lưới JSON có thêm `scale`, `from`, `move`, `put`. Chỉ frame gốc (frame 0 của animation đầu tiên) gõ đủ `rows`,
  frame khác là chép frame có sẵn, dời khối và vá vùng nhỏ, nên nét không lệch giữa các frame. Đo với `sonnet` + effort
  `low`: nhân vật 128x128 phóng 4 đủ Idle + Walk + Attack (14 frame) khoảng 80 giây, riêng Idle khoảng 20 giây, icon 32x32
  khoảng 22 giây.
- Pixel Art: cột **Giữ** (`holds`, số nhịp 1/fps cho từng frame) và **Dáng** (`notes`, kịch bản dáng gửi kèm prompt) cho
  animation. Clip và preview chạy theo nhịp giữ.
- Pixel Art: pivot đo trên hình khi pivot Y = 0 (hàng có hình thấp nhất và tâm bề ngang bàn chân của frame gốc), luôn rơi
  vào góc ô lưới. Trang bị dùng đúng pivot của thân.
- Pixel Art: trang bị chỉ cần vẽ frame gốc. Frame không vẽ được tự dời theo chuyển động của thân, và tự dời lại khi thân
  được nhập lại.
- Pixel Art: ô **Soát lỗi** và cảnh báo trong Console (sai số hàng, chân hở đất, bàn chân trụ đổi pixel, đỉnh đầu nhảy, hai
  frame giống hệt nhau, hình chạm mép khung, hàng trống giữa hình, trang bị không khớp thân).
- Pixel Art: dòng **Ước tính** số ký tự và thời gian. Lần vẽ trên 25.000 ký tự hoặc quá timeout bị khoá, kèm nút
  **Phóng x2 / x4** và nút **Dùng sonnet + low**.
- Pixel Art: preview có **Dừng**, thanh frame, **Bóng mờ** frame trước, vạch mặt đất và pivot, thân gốc hiện mờ dưới trang bị.

### Changed
- Pixel Art: sheet của mỗi biến thể luôn đủ mọi animation trong cài đặt. Cột **Vẽ** chỉ chọn animation sẽ vẽ ở lần tới;
  file JSON chỉ chứa một animation thì chỉ animation đó được thay.
- Pixel Art: state trong Animator đặt theo tên animation (`Idle`, không còn `Hero_Idle`), state mặc định là animation đầu
  tiên, gốc prefab có `SortingGroup`. Code đang gọi `Play("Hero_Idle")` phải đổi thành `Play("Idle")`.
- Pixel Art: cài đặt đã có của project được nâng một lần. Animation còn nguyên mặc định cũ đổi sang nhịp mới: Idle 6 -> 10
  fps giữ `3,2,3,2`, Walk 10 -> 8 fps, Attack 12 -> 24 fps giữ `1,3,2,2`. Clip đã có nhận nhịp mới ở lần nhập tới.
- Pixel Art: trang bị khác khung hoặc PPU với thân bị từ chối nhập thay vì nhập lệch. Mọi biến thể của nhân vật (kể cả
  biến thể thân khác) dùng chung pivot của sheet thân gốc.
- Pixel Art: kết quả đang xem luôn được nhập vào đúng nhân vật, slot, biến thể mà nó được vẽ cho; nút nhập ghi rõ đích và
  bị khoá trong lúc một lần vẽ khác đang chạy.
- Pixel Art: backend ClaudeCode không còn in lại palette và ghi thời gian, số token của mỗi lần vẽ ra Console.

### Fixed
- Pixel Art: nhập khi tắt bớt animation không còn xoá sprite của các animation khác.
- Pixel Art: nhập một slot xếp trước slot đã có (Body, Weapon rồi Armor) không còn bỏ sót slot mới trong clip và thứ tự vẽ.
- Pixel Art: frame thiếu hàng được canh theo đáy nên bàn chân không còn trôi lên.
- Pixel Art: pivot giữa khung lẻ không còn rơi vào nửa pixel.
- Pixel Art: backend Http trả ảnh bằng URL không còn báo lỗi texture không đọc được; trường ảnh chứa dữ liệu hỏng thì báo lỗi
  thay vì treo ở trạng thái đang vẽ.
- Pixel Art: số đo của **Đo pixel ảnh ref** được xoá khi đổi ảnh bằng **File...** hoặc **X**.
- Pixel Art: ô **Mô tả** tự xuống dòng, không còn đẩy cửa sổ rộng ra theo dòng chữ dài.

## [1.6.0] - 2026-12-10

### Added
- **VTC > Add Package > UI Particle (ParticleEffectForUGUI)** và **Uni Window Controller**: cài
  `com.coffee.ui-particle` và `com.kirurobo.uniwinc` từ git.

## [1.5.0] - 2026-12-10

### Added
- **VTC > Pixel Art > Generator**: vẽ pixel art (nhân vật có animation, trang bị theo slot, icon, prop, tile,
  background) từ mô tả hoặc ảnh ref bằng Claude Code (`claude -p`, trả lưới pixel JSON) hoặc API sinh ảnh bất kỳ qua
  HTTP. Có preview, rồi nhập thành sprite đã cắt. Loại có animation ra Sprite Library Asset cho từng slot, prefab paper doll
  (`SpriteLibrary` + `SpriteResolver` cho mỗi slot) và `AnimationClip` đổi label mọi slot cùng lúc.
- Tab **Cài đặt** trong cửa sổ Pixel Art (vẽ bằng Odin, lưu ở `ProjectSettings/VtcPixelArt.asset`): kích thước, pivot, palette, phong cách,
  slot, animation, backend, theo từng project.
- **VTC > Add Package > Pixel Art (2D Animation + Aseprite)**: cài `com.unity.2d.sprite`, `com.unity.2d.animation`,
  `com.unity.2d.aseprite`. Phần Pixel Art cần thêm Odin Inspector.
- Mỗi animation có cột **Vẽ** (bật/tắt nhanh ở tab Vẽ) để bỏ animation không cần cho từng con.
- Palette mặc định 48 màu, tối đa 62 (chỉ số `0-9 a-z A-Z`).
- Nút **Đo pixel ảnh ref**: tìm tỉ lệ phóng, kích thước gốc, khung vật thể của ảnh pixel art; áp nhanh vào khung loại hoặc PPU.
- Backend Claude Code mặc định `sonnet` + effort `low` và chạy tối giản (không MCP, hook, CLAUDE.md): icon 32x32 từ khoảng 140 giây ($0.60) xuống khoảng 30 giây ($0.05). Cảnh báo khi lưới quá lớn.
- Skill `pixel-art` cho Claude Code.
- Tool MCP `vtc-vfx` (cần `com.vtcong.mcp`): material `VTC/VFX/Uber` từ recipe (gradient map, mask, noise distort,
  dissolve có viền, fresnel, soft particle, chế độ pixel), vertex stream và curve Custom1 cho emitter uber, mesh VFX
  sinh bằng code (cung, vòng, đĩa, nón, trụ, vòm, cầu), bản pixel art của texture VFX, nhập hiệu ứng pixelfx thành
  prefab ParticleSystem. Kèm skill `vtc-vfx`.

### Changed
- PixelFX: logic xuất tách sang `PixelFxExporter` (gọi được từ code). Khi có Unity MCP, Export ParticleSystem dùng
  material `VTC/VFX/Uber` chế độ pixel thay cho URP Particles.

## [1.4.0] - 2026-12-10

### Added
- **VTC > Add Package > PixelFX (2D pixel art)**: clone pixelfx vào `PixelFX~/`, chép skill cho Claude Code, cài
  `com.unity.2d.sprite`.
- **VTC > PixelFX > Export Effect**: preview hiệu ứng ngay trong cửa sổ (nền, zoom, palette), rồi xuất thành sprite
  đã cắt kèm `AnimationClip` (Export Animation) hoặc prefab `ParticleSystem` (Export ParticleSystem, Alpha/Additive). Chỉ biên dịch khi project có `com.unity.2d.sprite`.

## [1.3.0] - 2026-12-10

### Added
- **VTC > Sculta**: thêm Sculta MCP vào `.mcp.json`, cài glTFast, tạo script `.sculta` mẫu, dựng `.sculta`
  thành `.glb` qua `npx sculta-3d`.

## [1.2.0] - 2026-12-09

### Added
- `CLAUDE.template.md` có mục `Cách trả lời`: agent in đậm ý chính, đánh dấu `⚠️`/`✅`/`❌`, thêm mục
  `📌 Cần chú ý` cuối câu trả lời dài.
- Skill Agent tự chèn mục `Cách trả lời` vào `CLAUDE.md` đã có của project nếu chưa có.

## [1.1.0] - 2026-12-09

### Added
- **VTC > Add Package > Multi-Leg Locomotion** cài `com.vtcong.multileg` từ git.

## [1.0.0] - 2026-12-08

### Changed
- Cài bằng git URL (`https://github.com/vtcong2299/VTC_Orther.git`) thay cho `.unitypackage`.
- `UI` chỉ biên dịch khi project có VTC UI (`com.vtcong.ui`) và Odin Inspector.
- `CameraForward` tách ra assembly riêng `vtcong.orther.cameraforward`, chỉ biên dịch khi có VTC Custom Behaviour;
  phần còn lại của `Core` không cần package đó nữa.
- Skill Agent đọc skill từ đúng thư mục của package (git package nằm trong `Library/PackageCache`).
- `UiCapture` nhận cả prefab nằm trong `Packages/`.
