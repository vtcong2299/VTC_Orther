using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    internal static class VtcPackageMenu
    {
        public const string Root = "VTC/Add Package/";

        private static AddRequest _request;
        private static string _adding;

        [MenuItem(Root + "VTC Core (cài tất cả)", priority = 100)] private static void Core() => Add("com.vtcong.core");
        [MenuItem(Root + "VTC Core (cài tất cả)", true)] private static bool CoreValidate() => Validate(Root + "VTC Core (cài tất cả)", "com.vtcong.core");

        [MenuItem(Root + "1. Singleton", priority = 200)] private static void Singleton() => Add("com.vtcong.singleton");
        [MenuItem(Root + "1. Singleton", true)] private static bool SingletonValidate() => Validate(Root + "1. Singleton", "com.vtcong.singleton");

        [MenuItem(Root + "2. Extensions", priority = 201)] private static void Extensions() => Add("com.vtcong.extensions");
        [MenuItem(Root + "2. Extensions", true)] private static bool ExtensionsValidate() => Validate(Root + "2. Extensions", "com.vtcong.extensions");

        [MenuItem(Root + "3. Event", priority = 202)] private static void Event() => Add("com.vtcong.event");
        [MenuItem(Root + "3. Event", true)] private static bool EventValidate() => Validate(Root + "3. Event", "com.vtcong.event");

        [MenuItem(Root + "4. Custom Behaviour", priority = 203)] private static void CustomBehaviour() => Add("com.vtcong.custombehaviour");
        [MenuItem(Root + "4. Custom Behaviour", true)] private static bool CustomBehaviourValidate() => Validate(Root + "4. Custom Behaviour", "com.vtcong.custombehaviour");

        [MenuItem(Root + "5. Fast Pool", priority = 204)] private static void FastPool() => Add("com.vtcong.fastpool");
        [MenuItem(Root + "5. Fast Pool", true)] private static bool FastPoolValidate() => Validate(Root + "5. Fast Pool", "com.vtcong.fastpool");

        [MenuItem(Root + "6. Fast Save", priority = 205)] private static void FastSave() => Add("com.vtcong.fastsave");
        [MenuItem(Root + "6. Fast Save", true)] private static bool FastSaveValidate() => Validate(Root + "6. Fast Save", "com.vtcong.fastsave");

        [MenuItem(Root + "7. FSM", priority = 206)] private static void Fsm() => Add("com.vtcong.fsm");
        [MenuItem(Root + "7. FSM", true)] private static bool FsmValidate() => Validate(Root + "7. FSM", "com.vtcong.fsm");

        [MenuItem(Root + "8. Weighted Randomizer", priority = 207)] private static void WeightedRandomizer() => Add("com.vtcong.weightedrandomizer");
        [MenuItem(Root + "8. Weighted Randomizer", true)] private static bool WeightedRandomizerValidate() => Validate(Root + "8. Weighted Randomizer", "com.vtcong.weightedrandomizer");

        [MenuItem(Root + "9. UI (cần DOTween)", priority = 208)] private static void Ui() => Add("com.vtcong.ui");
        [MenuItem(Root + "9. UI (cần DOTween)", true)] private static bool UiValidate() => Validate(Root + "9. UI (cần DOTween)", "com.vtcong.ui");

        [MenuItem(Root + "Unity MCP (AI)", priority = 300)] private static void Mcp() => Add("com.vtcong.mcp");
        [MenuItem(Root + "Unity MCP (AI)", true)] private static bool McpValidate() => Validate(Root + "Unity MCP (AI)", "com.vtcong.mcp");

        [MenuItem(Root + "Multi-Leg Locomotion", priority = 301)] private static void MultiLeg() => Add("com.vtcong.multileg");
        [MenuItem(Root + "Multi-Leg Locomotion", true)] private static bool MultiLegValidate() => Validate(Root + "Multi-Leg Locomotion", "com.vtcong.multileg");

        [MenuItem(Root + "Google Sheet Importer", priority = 302)] private static void SheetImporter() => Add("com.vtcong.sheetimporter");
        [MenuItem(Root + "Google Sheet Importer", true)] private static bool SheetImporterValidate() => Validate(Root + "Google Sheet Importer", "com.vtcong.sheetimporter");

        [MenuItem(Root + "PixelFX (2D pixel art)", priority = 401)] private static void PixelFx() => PixelFxSetup.Install();
        [MenuItem(Root + "PixelFX (2D pixel art)", true)]
        private static bool PixelFxValidate()
        {
            Menu.SetChecked(Root + "PixelFX (2D pixel art)", PixelFxSetup.IsInstalled);
            return !PixelFxSetup.IsInstalled;
        }

        [MenuItem(Root + "UI Particle (ParticleEffectForUGUI)", priority = 500)] private static void UiParticle() => AddUrl("com.coffee.ui-particle", "https://github.com/mob-sakai/ParticleEffectForUGUI.git");
        [MenuItem(Root + "UI Particle (ParticleEffectForUGUI)", true)] private static bool UiParticleValidate() => Validate(Root + "UI Particle (ParticleEffectForUGUI)", "com.coffee.ui-particle");

        [MenuItem(Root + "Uni Window Controller", priority = 601)] private static void UniWindow() => AddUrl("com.kirurobo.uniwinc", "https://github.com/kirurobo/UniWindowController.git#upm");
        [MenuItem(Root + "Uni Window Controller", true)] private static bool UniWindowValidate() => Validate(Root + "Uni Window Controller", "com.kirurobo.uniwinc");

        [MenuItem(Root + "Soft Mask (SoftMaskForUGUI)", priority = 501)] private static void SoftMask() => AddUrl("com.coffee.softmask-for-ugui", "https://github.com/mob-sakai/SoftMaskForUGUI.git?path=Packages/src");
        [MenuItem(Root + "Soft Mask (SoftMaskForUGUI)", true)] private static bool SoftMaskValidate() => Validate(Root + "Soft Mask (SoftMaskForUGUI)", "com.coffee.softmask-for-ugui");

        [MenuItem(Root + "NavMeshPlus (NavMesh 2D)", priority = 405)] private static void NavMeshPlus() => AddUrl("com.h8man.2d.navmeshplus", "https://github.com/h8man/NavMeshPlus.git");
        [MenuItem(Root + "NavMeshPlus (NavMesh 2D)", true)] private static bool NavMeshPlusValidate() => Validate(Root + "NavMeshPlus (NavMesh 2D)", "com.h8man.2d.navmeshplus");

        [MenuItem(Root + "Asset Usage Detector", priority = 600)] private static void AssetUsageDetector() => AddUrl("com.yasirkula.assetusagedetector", "https://github.com/yasirkula/UnityAssetUsageDetector.git");
        [MenuItem(Root + "Asset Usage Detector", true)] private static bool AssetUsageDetectorValidate() => Validate(Root + "Asset Usage Detector", "com.yasirkula.assetusagedetector");

        [MenuItem(Root + "Asset Browser (Poly Haven, ambientCG)", priority = 303)] private static void AssetBrowser() => Add("com.vtcong.assetbrowser");
        [MenuItem(Root + "Asset Browser (Poly Haven, ambientCG)", true)] private static bool AssetBrowserValidate() => Validate(Root + "Asset Browser (Poly Haven, ambientCG)", "com.vtcong.assetbrowser");

        [MenuItem(Root + "Push Notification (local)", priority = 304)] private static void PushNoti() => Add("com.vtcong.pushnoti");
        [MenuItem(Root + "Push Notification (local)", true)] private static bool PushNotiValidate() => Validate(Root + "Push Notification (local)", "com.vtcong.pushnoti");

        [MenuItem(Root + "SuperTiled2Unity (map Tiled)", priority = 404)] private static void SuperTiled() => AddUrl("com.seanba.super-tiled2unity", "https://github.com/Seanba/SuperTiled2Unity.git?path=SuperTiled2Unity/Packages/com.seanba.super-tiled2unity");
        [MenuItem(Root + "SuperTiled2Unity (map Tiled)", true)] private static bool SuperTiledValidate() => Validate(Root + "SuperTiled2Unity (map Tiled)", "com.seanba.super-tiled2unity");

        private const string SpineGit = "https://github.com/EsotericSoftware/spine-runtimes.git?path=";

        // cài runtime Spine 4.3 và shader URP, cả ba phải cùng phiên bản
        [MenuItem(Root + "Spine Runtime 4.3 (cần license Spine)", priority = 402)]
        private static void Spine()
        {
            Client.AddAndRemove(new[]
            {
                SpineGit + "spine-csharp/src#4.3",
                SpineGit + "spine-unity/Assets/Spine#4.3",
                SpineGit + "spine-unity/Modules/com.esotericsoftware.spine.urp-shaders#4.3",
            });
            Debug.Log("[VTC] Đang cài Spine Runtime 4.3, repo lớn nên có thể mất vài phút.");
        }

        [MenuItem(Root + "Spine Runtime 4.3 (cần license Spine)", true)] private static bool SpineValidate() => Validate(Root + "Spine Runtime 4.3 (cần license Spine)", "com.esotericsoftware.spine.spine-unity");

        // Asset Store không cho cài bằng git URL nên chỉ mở trang
        [MenuItem(Root + "TexturePacker Importer (mở Asset Store)", priority = 403)] private static void TexturePackerImporter() => Application.OpenURL("https://assetstore.unity.com/packages/tools/sprite-management/texturepacker-importer-16641");

        public static readonly string[] PixelArtPackages = { "com.unity.2d.sprite", "com.unity.2d.animation", "com.unity.2d.aseprite" };

        // cài 2D Sprite, 2D Animation, Aseprite Importer cho VTC > Pixel Art
        [MenuItem(Root + "Pixel Art (2D Animation + Aseprite)", priority = 400)]
        private static void PixelArt()
        {
            Client.AddAndRemove(PixelArtPackages.Where(p => !IsInstalled(p)).ToArray());
            Debug.Log("[VTC] Đang cài " + string.Join(", ", PixelArtPackages) + ". Xong thì mở VTC > Pixel Art > Generator.");
        }

        [MenuItem(Root + "Pixel Art (2D Animation + Aseprite)", true)]
        private static bool PixelArtValidate()
        {
            var installed = PixelArtPackages.All(IsInstalled);
            Menu.SetChecked(Root + "Pixel Art (2D Animation + Aseprite)", installed);
            return !installed;
        }

        // đã cài thì hiện dấu tích và khoá mục; đang cài một package thì khoá cả menu
        private static bool Validate(string path, string name)
        {
            bool installed = IsInstalled(name);
            Menu.SetChecked(path, installed);
            return !installed && _request == null;
        }

        private static bool IsInstalled(string name) =>
            UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Any(p => p.name == name);

        private static void Add(string name) => AddUrl(name, VtcPackageUpdate.Url(name));

        private static void AddUrl(string name, string url)
        {
            if (_request != null || IsInstalled(name)) return;
            _adding = name;
            _request = Client.Add(url);
            Debug.Log($"[VTC] Đang cài {name} từ {url} ...");
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (_request == null)
            {
                EditorApplication.update -= Poll;
                return;
            }
            if (!_request.IsCompleted) return;
            EditorApplication.update -= Poll;

            if (_request.Status == StatusCode.Success)
                Debug.Log($"[VTC] Đã cài {_request.Result.displayName} {_request.Result.version}. Package phụ thuộc (nếu có) được tự cài sau đó.");
            else
                Debug.LogError($"[VTC] Không cài được {_adding}: {_request.Error?.message}");
            _request = null;
        }
    }
}
