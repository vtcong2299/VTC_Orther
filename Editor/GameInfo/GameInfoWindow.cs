using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    internal class GameInfoWindow : EditorWindow
    {
        private const string FirstVersion = "0.1";
        private const int FirstCode = 1;

        private static readonly string[] OrientationNames = { "Portrait", "Portrait Upside Down", "Landscape Right", "Landscape Left", "Auto Rotation" };
        private static readonly int[] OrientationValues =
        {
            (int)UIOrientation.Portrait, (int)UIOrientation.PortraitUpsideDown, (int)UIOrientation.LandscapeRight,
            (int)UIOrientation.LandscapeLeft, (int)UIOrientation.AutoRotation
        };

        private Vector2 scroll;
        private GoogleServicesFile androidFile, iosFile;
        private string[] androidPaths, iosPaths;
        // file vừa thả, chờ bấm nút mới ghi
        private GoogleServicesFile pending;
        private string dropError;

        [MenuItem("VTC/Game Info", priority = 0)]
        private static void Open() => GetWindow<GameInfoWindow>("Game Info").minSize = new Vector2(400, 620);

        // đọc file google services khi mở cửa sổ
        private void OnEnable() => RefreshGoogleFiles();

        // đọc lại khi bấm vào cửa sổ, phòng khi file bị sửa từ bên ngoài
        private void OnFocus() => RefreshGoogleFiles();

        // đọc lại khi asset trong project đổi
        private void OnProjectChange()
        {
            RefreshGoogleFiles();
            Repaint();
        }

        // tìm và đọc file google services đang có
        private void RefreshGoogleFiles()
        {
            androidPaths = GoogleServicesFile.FindInProject(GoogleServicesFile.AndroidName);
            iosPaths = GoogleServicesFile.FindInProject(GoogleServicesFile.IosName);
            androidFile = GoogleServicesFile.Read(androidPaths.FirstOrDefault());
            iosFile = GoogleServicesFile.Read(iosPaths.FirstOrDefault());
        }

        // vẽ cả bảng, đổi ô nào là gán vào Player Settings ngay
        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUIUtility.labelWidth = 180;
            EditorGUI.BeginChangeCheck();
            DrawIdentity();
            DrawVersion();
            DrawScreen();
            if (EditorGUI.EndChangeCheck()) AssetDatabase.SaveAssets();
            DrawGoogleServices();
            EditorGUILayout.EndScrollView();
        }

        // tên game, công ty, package id, icon
        private static void DrawIdentity()
        {
            EditorGUILayout.LabelField("Thông tin game", EditorStyles.boldLabel);
            var product = EditorGUILayout.DelayedTextField("Tên game", PlayerSettings.productName).Trim();
            if (product != PlayerSettings.productName && product.Length > 0) PlayerSettings.productName = product;
            var company = EditorGUILayout.DelayedTextField("Công ty", PlayerSettings.companyName).Trim();
            if (company != PlayerSettings.companyName && company.Length > 0) PlayerSettings.companyName = company;
            if (PlayerSettings.companyName == "DefaultCompany") EditorGUILayout.HelpBox("Tên công ty còn để mặc định.", MessageType.Warning);

            DrawPackageId("Package id (Android)", NamedBuildTarget.Android);
            DrawPackageId("Bundle id (iOS)", NamedBuildTarget.iOS);

            var icon = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any).FirstOrDefault();
            var newIcon = (Texture2D)EditorGUILayout.ObjectField("Icon", icon, typeof(Texture2D), false);
            if (newIcon != icon) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { newIcon }, IconKind.Any);
        }

        // ô package id, báo khi còn để mặc định
        private static void DrawPackageId(string label, NamedBuildTarget target)
        {
            var current = PlayerSettings.GetApplicationIdentifier(target);
            var value = EditorGUILayout.DelayedTextField(label, current).Trim();
            if (IsTemplateId(current)) EditorGUILayout.HelpBox($"{label} còn để mặc định.", MessageType.Warning);
            // hộp thoại phải hiện sau khi vẽ xong cửa sổ
            if (value != current && value.Length > 0) EditorApplication.delayCall += () => ChangePackageId(label, target, current, value);
        }

        // kiểm tra id mới, hỏi lại trước khi đổi id thật
        private static void ChangePackageId(string label, NamedBuildTarget target, string current, string value)
        {
            if (!Regex.IsMatch(value, target == NamedBuildTarget.Android ? @"^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+$" : @"^[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+$"))
            {
                EditorUtility.DisplayDialog("Game Info", $"\"{value}\" không phải id hợp lệ. Ví dụ đúng: com.nb.ten.game", "OK");
                return;
            }
            if (!IsTemplateId(current) && !EditorUtility.DisplayDialog("Game Info",
                    $"Đổi {label}\n\n{current}\n→ {value}\n\nGame đã lên store mà đổi id thì store coi là app khác, không cập nhật được bản cũ.",
                    "Đổi", "Thoát")) return;
            PlayerSettings.SetApplicationIdentifier(target, value);
            AssetDatabase.SaveAssets();
        }

        // id trống hoặc do Unity tự đặt
        private static bool IsTemplateId(string id) =>
            string.IsNullOrEmpty(id) || id.Contains("DefaultCompany") || id.Contains("unity.template");

        // version, version code và nút tăng cả hai
        private static void DrawVersion()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Phiên bản", EditorStyles.boldLabel);
            var version = EditorGUILayout.DelayedTextField("Version", PlayerSettings.bundleVersion).Trim();
            if (version != PlayerSettings.bundleVersion && version.Length > 0) PlayerSettings.bundleVersion = version;
            var code = Mathf.Max(1, EditorGUILayout.DelayedIntField("Version Code (Android)", PlayerSettings.Android.bundleVersionCode));
            if (code != PlayerSettings.Android.bundleVersionCode) PlayerSettings.Android.bundleVersionCode = code;

            var next = NextVersion(PlayerSettings.bundleVersion);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(next == null))
                {
                    var preview = next == null ? "Version phải kết thúc bằng số" : $"Tăng: {PlayerSettings.bundleVersion} ({code}) → {next} ({code + 1})";
                    if (GUILayout.Button(preview, GUILayout.Height(24))) SetVersion(next, code + 1);
                }
                using (new EditorGUI.DisabledScope(PlayerSettings.bundleVersion == FirstVersion && code == FirstCode))
                {
                    if (GUILayout.Button($"Đặt về {FirstVersion} ({FirstCode})", GUILayout.Width(110), GUILayout.Height(24))) EditorApplication.delayCall += ResetVersion;
                }
            }
        }

        // ghi version và version code cùng lúc
        private static void SetVersion(string version, int code)
        {
            GUIUtility.keyboardControl = 0;
            PlayerSettings.bundleVersion = version;
            PlayerSettings.Android.bundleVersionCode = code;
            AssetDatabase.SaveAssets();
        }

        // về version của game mới, hỏi lại khi code đang lớn hơn
        private static void ResetVersion()
        {
            if (PlayerSettings.Android.bundleVersionCode > FirstCode && !EditorUtility.DisplayDialog("Game Info",
                    $"Đặt version về {FirstVersion} ({FirstCode})?\n\nGame đã lên Google Play thì Version Code phải lớn hơn bản trước, hạ xuống là không upload được.",
                    "Đặt về", "Thoát")) return;
            SetVersion(FirstVersion, FirstCode);
        }

        // cộng 1 vào số cuối: 0.12 thành 0.13, không có số cuối thì null
        internal static string NextVersion(string version)
        {
            var match = Regex.Match(version, @"^(.*?)(\d{1,8})$");
            return match.Success ? match.Groups[1].Value + (int.Parse(match.Groups[2].Value) + 1) : null;
        }

        // hướng màn hình, vùng an toàn, splash
        private static void DrawScreen()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Màn hình", EditorStyles.boldLabel);
            var orientation = (int)PlayerSettings.defaultInterfaceOrientation;
            var newOrientation = EditorGUILayout.IntPopup("Default Orientation", orientation, OrientationNames, OrientationValues);
            if (newOrientation != orientation) PlayerSettings.defaultInterfaceOrientation = (UIOrientation)newOrientation;
            if (newOrientation == (int)UIOrientation.AutoRotation) DrawAutoRotation();

            var outside = EditorGUILayout.Toggle("Render Outside Safe Area", PlayerSettings.Android.renderOutsideSafeArea);
            if (outside != PlayerSettings.Android.renderOutsideSafeArea) PlayerSettings.Android.renderOutsideSafeArea = outside;

            var splash = EditorGUILayout.Toggle("Show Splash Screen", PlayerSettings.SplashScreen.show);
            if (splash != PlayerSettings.SplashScreen.show) PlayerSettings.SplashScreen.show = splash;
#if !UNITY_6000_0_OR_NEWER
            if (!splash && !Application.HasProLicense())
                EditorGUILayout.HelpBox("Unity trước bản 6 dùng license Personal thì khi build vẫn hiện splash.", MessageType.Warning);
#endif
        }

        // 4 hướng được phép xoay, luôn giữ ít nhất 1 hướng
        private static void DrawAutoRotation()
        {
            EditorGUI.indentLevel++;
            var portrait = EditorGUILayout.Toggle("Portrait", PlayerSettings.allowedAutorotateToPortrait);
            var upsideDown = EditorGUILayout.Toggle("Portrait Upside Down", PlayerSettings.allowedAutorotateToPortraitUpsideDown);
            var right = EditorGUILayout.Toggle("Landscape Right", PlayerSettings.allowedAutorotateToLandscapeRight);
            var left = EditorGUILayout.Toggle("Landscape Left", PlayerSettings.allowedAutorotateToLandscapeLeft);
            EditorGUI.indentLevel--;
            // bỏ tích hướng cuối cùng thì không nhận
            if (!portrait && !upsideDown && !right && !left) return;

            if (portrait != PlayerSettings.allowedAutorotateToPortrait) PlayerSettings.allowedAutorotateToPortrait = portrait;
            if (upsideDown != PlayerSettings.allowedAutorotateToPortraitUpsideDown) PlayerSettings.allowedAutorotateToPortraitUpsideDown = upsideDown;
            if (right != PlayerSettings.allowedAutorotateToLandscapeRight) PlayerSettings.allowedAutorotateToLandscapeRight = right;
            if (left != PlayerSettings.allowedAutorotateToLandscapeLeft) PlayerSettings.allowedAutorotateToLandscapeLeft = left;
        }

        // file google services đang dùng và ô thả file mới
        private void DrawGoogleServices()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Google Services (Firebase)", EditorStyles.boldLabel);
            DrawCurrentFile("Android", androidPaths, androidFile, PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android));
            DrawCurrentFile("iOS", iosPaths, iosFile, PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS));

            var rect = GUILayoutUtility.GetRect(0, 56, GUILayout.ExpandWidth(true));
            var style = new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
            GUI.Box(rect, "Kéo thả google-services.json hoặc\nGoogleService-Info.plist vào đây để thay file cũ", style);
            DrawPending();
            HandleDrop(rect);
        }

        // một dòng file đang dùng, báo khi lệch package id hoặc bị trùng
        private static void DrawCurrentFile(string label, string[] paths, GoogleServicesFile file, string packageId)
        {
            if (paths.Length == 0)
            {
                EditorGUILayout.LabelField(label, "chưa có file");
                return;
            }
            EditorGUILayout.ObjectField(label, AssetDatabase.LoadMainAssetAtPath(paths[0]), typeof(Object), false);
            if (paths.Length > 1)
                EditorGUILayout.HelpBox("Có nhiều file trùng tên, tool chỉ thay file đầu:\n" + string.Join("\n", paths), MessageType.Warning);
            if (file == null) EditorGUILayout.HelpBox($"Không đọc được {paths[0]}.", MessageType.Warning);
            else if (!file.packageIds.Contains(packageId))
                EditorGUILayout.HelpBox($"File của Firebase project \"{file.projectId}\" không có id {packageId}.", MessageType.Warning);
        }

        // nhận file thả vào khung
        private void HandleDrop(Rect rect)
        {
            var e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !rect.Contains(e.mousePosition)) return;
            var path = DragAndDrop.paths.Length == 1 ? DragAndDrop.paths[0] : null;
            var supported = path != null && Regex.IsMatch(path, @"\.(json|plist)$", RegexOptions.IgnoreCase);
            DragAndDrop.visualMode = supported ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            if (supported && e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                SetPending(path);
            }
            e.Use();
        }

        // nhớ file vừa thả, chưa ghi gì vào project
        private void SetPending(string source)
        {
            pending = GoogleServicesFile.Read(source);
            dropError = pending == null ? $"{Path.GetFileName(source)} không phải file cấu hình Google Services." : null;
        }

        // thông tin file vừa thả và nút thay file
        private void DrawPending()
        {
            if (dropError != null) EditorGUILayout.HelpBox(dropError, MessageType.Error);
            if (pending == null) return;

            var isAndroid = pending.fileName == GoogleServicesFile.AndroidName;
            var target = (isAndroid ? androidPaths : iosPaths).FirstOrDefault();
            var old = isAndroid ? androidFile : iosFile;
            var packageId = PlayerSettings.GetApplicationIdentifier(isAndroid ? NamedBuildTarget.Android : NamedBuildTarget.iOS);
            var matches = pending.packageIds.Contains(packageId);
            EditorGUILayout.HelpBox($"File mới: {Path.GetFileName(pending.path)}\nGhi vào: {target ?? "Assets/" + pending.fileName}\n" +
                                    $"Firebase project: {(old == null ? "" : old.projectId + " → ")}{pending.projectId}\nId trong file: {string.Join(", ", pending.packageIds)}" +
                                    (matches ? "" : $"\nCHÚ Ý: file này không có id của game ({packageId})."), matches ? MessageType.Info : MessageType.Warning);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(target == null ? "Thêm vào project" : "Thay file", GUILayout.Height(28))) EditorApplication.delayCall += ApplyPending;
                if (GUILayout.Button("Bỏ", GUILayout.Width(60), GUILayout.Height(28))) pending = null;
            }
        }

        // ghi file đang chờ vào project
        private void ApplyPending()
        {
            if (pending == null) return;
            var file = pending;
            pending = null;
            var target = GoogleServicesFile.FindInProject(file.fileName).FirstOrDefault() ?? "Assets/" + file.fileName;
            if (Path.GetFullPath(file.path) != Path.GetFullPath(target))
            {
                var backup = file.CopyTo(target);
                Debug.Log($"[Game Info] Đã cập nhật {target}." + (backup == null ? "" : $" Bản cũ: {backup}"));
            }
            RefreshGoogleFiles();
            Repaint();
        }
    }
}
