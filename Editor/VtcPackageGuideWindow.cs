using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using PackageEvents = UnityEditor.PackageManager.Events;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using PackageRegistrationEventArgs = UnityEditor.PackageManager.PackageRegistrationEventArgs;

namespace Vtcong.Orther.Editor
{
    // danh sách package trong VTC > Add Package kèm công dụng và nút cài
    internal sealed class VtcPackageGuideWindow : EditorWindow
    {
        private sealed class Entry
        {
            public string Group;
            public string Menu;
            public string Use;
            public string Note;
            public string Button = "Cài";
            public string[] Packages = Array.Empty<string>();
            public Func<bool> Installed;
        }

        // package VTC đứng đầu, package ngoài chia theo chức năng
        private const string Code = "VTC: code nền cho game";
        private const string Tool = "VTC: công cụ, dữ liệu và AI";
        private const string Game2D = "Game 2D: sprite, animation, map";
        private const string Ui = "UI: hiệu ứng và mask";
        private const string Util = "Tiện ích Editor và desktop";

        // Menu phải trùng tên mục trong VtcPackageMenu vì nút Cài gọi đúng mục đó
        private static readonly Entry[] Entries =
        {
            new Entry { Group = Code, Menu = "VTC Core (cài tất cả)", Packages = new[] { "com.vtcong.core" }, Use = "Cài một lần cả 9 package VTC bên dưới. Dùng khi bắt đầu project mới.", Note = "Cần import DOTween trước." },
            new Entry { Group = Code, Menu = "1. Singleton", Packages = new[] { "com.vtcong.singleton" }, Use = "Tạo class chỉ có một bản duy nhất, gọi được từ mọi nơi, ví dụ GameManager.Instance." },
            new Entry { Group = Code, Menu = "2. Extensions", Packages = new[] { "com.vtcong.extensions" }, Use = "Hàm viết tắt cho Transform, Vector, List, Color... và tiện ích mã hoá, thời gian, đổi số, rung máy." },
            new Entry { Group = Code, Menu = "3. Event", Packages = new[] { "com.vtcong.event" }, Use = "Gửi và nhận sự kiện giữa các class mà không cần tham chiếu nhau, ví dụ nhặt vàng thì UI tự cập nhật." },
            new Entry { Group = Code, Menu = "4. Custom Behaviour", Packages = new[] { "com.vtcong.custombehaviour" }, Use = "Gom Update của nhiều object về một vòng lặp để game chạy nhẹ hơn khi có hàng trăm, hàng nghìn object.", Note = "Tự cài Singleton." },
            new Entry { Group = Code, Menu = "5. Fast Pool", Packages = new[] { "com.vtcong.fastpool" }, Use = "Dùng lại object thay vì tạo và xoá liên tục (đạn, quái, hiệu ứng, âm thanh), giúp game không bị khựng." },
            new Entry { Group = Code, Menu = "6. Fast Save", Packages = new[] { "com.vtcong.fastsave" }, Use = "Lưu và đọc dữ liệu người chơi: vàng, level, cài đặt, class tự viết. File nhỏ, đọc ghi nhanh." },
            new Entry { Group = Code, Menu = "7. FSM", Packages = new[] { "com.vtcong.fsm" }, Use = "Máy trạng thái cho nhân vật, quái: đứng yên, đuổi, tấn công, chết. Mỗi trạng thái một class riêng." },
            new Entry { Group = Code, Menu = "8. Weighted Randomizer", Packages = new[] { "com.vtcong.weightedrandomizer" }, Use = "Random theo tỉ lệ: rơi đồ, mở rương, vòng quay. Ví dụ đồ thường 90%, đồ hiếm 10%." },
            new Entry { Group = Code, Menu = "9. UI (cần DOTween)", Packages = new[] { "com.vtcong.ui" }, Use = "Khung làm UI: panel, popup có hiệu ứng mở và đóng, nút bấm, nền mờ, mask khoét lỗ cho hướng dẫn.", Note = "Cần DOTween. Tự cài Singleton, Extensions, Event." },

            new Entry { Group = Tool, Menu = "Unity MCP (AI)", Packages = new[] { "com.vtcong.mcp" }, Use = "Cho AI như Claude Code điều khiển Unity: sửa scene, prefab, đọc Console, chạy thử game." },
            new Entry { Group = Tool, Menu = "Multi-Leg Locomotion", Packages = new[] { "com.vtcong.multileg" }, Use = "Làm sinh vật nhiều chân tự bước đi bằng code, không cần animation: nhện, kiến, rết, mech. Bò được lên tường, trần." },
            new Entry { Group = Tool, Menu = "Google Sheet Importer", Packages = new[] { "com.vtcong.sheetimporter" }, Use = "Đưa bảng số liệu từ Google Sheet vào game thành class C# và ScriptableObject. Hợp với chỉ số quái, giá đồ, level." },
            new Entry { Group = Tool, Menu = "Asset Browser (Poly Haven, ambientCG)", Packages = new[] { "com.vtcong.assetbrowser" }, Use = "Tìm và tải texture, bầu trời HDRI, model 3D miễn phí ngay trong Unity, tự tạo Material.", Note = "Chỉ hỗ trợ URP." },
            new Entry { Group = Tool, Menu = "Push Notification (local)", Packages = new[] { "com.vtcong.pushnoti" }, Use = "Hẹn thông báo ngay trên điện thoại để nhắc người chơi quay lại, báo rương mở được, năng lượng đầy. Không cần server hay Firebase.", Note = "Android và iOS. Không gửi được push từ server." },

            new Entry { Group = Game2D, Menu = "Pixel Art (2D Animation + Aseprite)", Packages = VtcPackageMenu.PixelArtPackages, Use = "Các package Unity cần cho VTC > Pixel Art: nhân vật pixel đổi trang bị, animation, đọc file Aseprite." },
            new Entry { Group = Game2D, Menu = "PixelFX (2D pixel art)", Installed = () => PixelFxSetup.IsInstalled, Use = "Kho hiệu ứng pixel có sẵn (lửa, nổ, băng, sét, chém...), chỉnh màu rồi xuất vào Unity.", Note = "Cần cài Git và Node.js trên máy." },
            new Entry { Group = Game2D, Menu = "Spine Runtime 4.3 (cần license Spine)", Packages = new[] { "com.esotericsoftware.spine.spine-unity" }, Use = "Chạy animation xương 2D làm bằng app Spine.", Note = "Cần mua license Spine. Chỉ đọc file xuất từ Spine 4.3." },
            new Entry { Group = Game2D, Menu = "TexturePacker Importer (mở Asset Store)", Button = "Mở trang", Use = "Đọc atlas (nhiều ảnh gộp vào một) xuất từ app TexturePacker, tự cắt thành từng sprite.", Note = "Importer miễn phí, app TexturePacker trả phí khi làm game thương mại." },
            new Entry { Group = Game2D, Menu = "SuperTiled2Unity (map Tiled)", Packages = new[] { "com.seanba.super-tiled2unity" }, Use = "Đưa map 2D vẽ bằng app Tiled (file .tmx) vào Unity thành prefab có tilemap và collider." },
            new Entry { Group = Game2D, Menu = "NavMeshPlus (NavMesh 2D)", Packages = new[] { "com.h8man.2d.navmeshplus" }, Use = "Tìm đường cho game 2D: quái tự đi vòng qua tường trên tilemap." },

            new Entry { Group = Ui, Menu = "UI Particle (ParticleEffectForUGUI)", Packages = new[] { "com.coffee.ui-particle" }, Use = "Hiện hiệu ứng particle trong Canvas: pháo hoa nhận thưởng, sao bay, nút lấp lánh." },
            new Entry { Group = Ui, Menu = "Soft Mask (SoftMaskForUGUI)", Packages = new[] { "com.coffee.softmask-for-ugui" }, Use = "Mask UI có viền mềm, mờ dần. Mask mặc định của Unity bị răng cưa ở viền." },

            new Entry { Group = Util, Menu = "Asset Usage Detector", Packages = new[] { "com.yasirkula.assetusagedetector" }, Use = "Tìm một asset đang được dùng ở đâu trong project. Dùng trước khi xoá file để không làm hỏng scene." },
            new Entry { Group = Util, Menu = "Uni Window Controller", Packages = new[] { "com.kirurobo.uniwinc" }, Use = "Làm cửa sổ game trong suốt, luôn nổi trên app khác, nhận file kéo thả. Hợp làm game thú cưng trên desktop.", Note = "Chỉ Windows và macOS." },
        };

        private readonly HashSet<string> _installed = new HashSet<string>();
        private string _filter = "";
        private Vector2 _scroll;

        // mở cửa sổ
        [MenuItem(VtcPackageMenu.Root + "Xem công dụng và cài...", priority = 94)]
        private static void Open()
        {
            var window = GetWindow<VtcPackageGuideWindow>();
            window.titleContent = new GUIContent("VTC Add Package");
            window.minSize = new Vector2(560f, 320f);
        }

        // đọc package đã cài và theo dõi thay đổi
        private void OnEnable()
        {
            PackageEvents.registeredPackages += OnPackagesChanged;
            RefreshInstalled();
        }

        // ngừng theo dõi
        private void OnDisable() => PackageEvents.registeredPackages -= OnPackagesChanged;

        // cập nhật khi quay lại cửa sổ
        private void OnFocus() => RefreshInstalled();

        // Package Manager vừa cài hoặc gỡ package
        private void OnPackagesChanged(PackageRegistrationEventArgs args) => RefreshInstalled();

        // đọc lại danh sách package đã cài
        private void RefreshInstalled()
        {
            _installed.Clear();
            _installed.UnionWith(PackageInfo.GetAllRegisteredPackages().Select(p => p.name));
            Repaint();
        }

        // vẽ ô tìm và danh sách theo nhóm
        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _filter = EditorGUILayout.TextField(_filter, EditorStyles.toolbarSearchField);
                if (GUILayout.Button("Check Package Update", EditorStyles.toolbarButton, GUILayout.Width(150f))) EditorApplication.ExecuteMenuItem(VtcPackageMenu.Root + "Check Package Update");
            }

            using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll))
            {
                _scroll = scroll.scrollPosition;
                string group = null;
                foreach (var entry in Entries)
                {
                    if (!Matches(entry)) continue;
                    if (entry.Group != group)
                    {
                        group = entry.Group;
                        EditorGUILayout.Space();
                        EditorGUILayout.LabelField(group, EditorStyles.boldLabel);
                    }
                    DrawEntry(entry);
                }
                if (group == null) EditorGUILayout.HelpBox("Không có package nào khớp với từ khoá.", MessageType.Info);
            }
        }

        // lọc theo tên, công dụng và ghi chú
        private bool Matches(Entry entry) =>
            $"{entry.Menu} {entry.Use} {entry.Note}".IndexOf(_filter.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0;

        // một package: tên, công dụng, ghi chú và nút cài
        private void DrawEntry(Entry entry)
        {
            bool installed = entry.Installed?.Invoke() ?? entry.Packages.Length > 0 && entry.Packages.All(_installed.Contains);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField(entry.Menu, EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(entry.Use, EditorStyles.wordWrappedLabel);
                    if (entry.Note != null) EditorGUILayout.LabelField("Lưu ý: " + entry.Note, EditorStyles.wordWrappedMiniLabel);
                }
                using (new EditorGUI.DisabledScope(installed))
                    if (GUILayout.Button(installed ? "Đã cài" : entry.Button, GUILayout.Width(80f), GUILayout.Height(26f))) EditorApplication.ExecuteMenuItem(VtcPackageMenu.Root + entry.Menu);
            }
        }
    }
}
