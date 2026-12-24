using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Editor
{
    // bọc node con của prefab item vào Fx > Content để chạy hiệu ứng
    internal static class ScrollPrefabWrapper
    {
        public const string FxName = "Fx";
        public const string ContentName = "Content";
        private const string UndoName = "Wrap Fx Content";

        // runtime nhận node Fx hoặc Content con trực tiếp của gốc
        public static bool HasEffectNodes(GameObject item) => item && (item.transform.Find(FxName) || item.transform.Find(ContentName));

        // tên node Fx hoặc Content đang bị LayoutGroup của cha đặt vị trí, không có thì null
        public static string FindLayoutDrivenNode(GameObject item)
        {
            var root = item.transform;
            var fx = root.Find(FxName);
            var content = fx ? fx.Find(ContentName) : root.Find(ContentName);
            if (fx && IsLayoutDriven(fx)) return FxName;
            return content && IsLayoutDriven(content) ? ContentName : null;
        }

        // cha có LayoutGroup và node không xin bỏ qua
        private static bool IsLayoutDriven(Transform node)
        {
            var group = node.parent.GetComponent<LayoutGroup>();
            if (!group || !group.enabled) return false;
            var element = node.GetComponent<LayoutElement>();
            return !element || !element.ignoreLayout;
        }

        // kiểm tra có bọc an toàn được không, không thì trả lý do
        public static bool CanWrap(GameObject item, out string reason)
        {
            reason = null;
            if (!item) reason = "Chưa gán prefab.";
            else if (!(item.transform is RectTransform)) reason = "Object gốc không có RectTransform.";
            else if (EditorUtility.IsPersistent(item)) reason = CheckAsset(item);
            else if (PrefabUtility.IsPartOfPrefabInstance(item)) reason = "Item đang là bản sao của một prefab trong scene. Hãy gán prefab asset vào danh sách item.";

            if (reason == null) reason = CheckStructure(item);
            return reason == null;
        }

        // hỏi xác nhận rồi bọc, trả false nếu người dùng hủy hoặc không bọc được
        public static bool WrapWithDialog(GameObject item)
        {
            if (!CanWrap(item, out var reason))
            {
                EditorUtility.DisplayDialog("Không thể tự bọc Fx > Content", $"'{(item ? item.name : "?")}': {reason}\n\nHãy tạo node Fx > Content bằng tay.", "Đóng");
                return false;
            }

            if (!EditorUtility.DisplayDialog("Bọc node con vào Fx > Content?", BuildConfirmMessage(item), "Bọc", "Hủy")) return false;

            Wrap(item);
            return true;
        }

        // tạo node kéo giãn đầy cha
        public static RectTransform CreateStretched(string name, Transform parent, bool undo)
        {
            var node = new GameObject(name, typeof(RectTransform));
            node.layer = parent.gameObject.layer;
            var rect = (RectTransform)node.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            if (undo) Undo.RegisterCreatedObjectUndo(node, UndoName);
            return rect;
        }

        // lý do không sửa được file prefab
        private static string CheckAsset(GameObject item)
        {
            if (item.transform.parent) return "Đang gán một node con của prefab, hãy gán object gốc.";

            var type = PrefabUtility.GetPrefabAssetType(item);
            if (type == PrefabAssetType.Variant) return "Đây là Prefab Variant, Unity không cho chuyển node con kế thừa từ prefab gốc. Hãy bọc ở prefab gốc.";
            if (type != PrefabAssetType.Regular) return "Đây không phải prefab thường (model hoặc asset thiếu).";

            string path = AssetDatabase.GetAssetPath(item);
            if (!path.StartsWith("Assets/")) return "Prefab nằm ngoài thư mục Assets (ví dụ trong Packages) nên không sửa.";
            return null;
        }

        // các cấu trúc mà việc bọc sẽ làm lệch hoặc hỏng
        private static string CheckStructure(GameObject item)
        {
            if (HasEffectNodes(item)) return "Item đã có node Fx hoặc Content.";
            if (item.GetComponent<LayoutGroup>() || item.GetComponent<ContentSizeFitter>()) return "Object gốc có LayoutGroup hoặc ContentSizeFitter, bọc lại sẽ làm vỡ bố cục node con.";
            if (item.GetComponent<Animator>() || item.GetComponent<Animation>()) return "Object gốc có Animator/Animation, clip tìm node con theo đường dẫn nên sẽ mất liên kết.";
            return null;
        }

        // nội dung hộp xác nhận, kèm cảnh báo những gì không tự phát hiện được
        private static string BuildConfirmMessage(GameObject item)
        {
            var message = new StringBuilder();
            message.Append($"Toàn bộ node con của '{item.name}' sẽ được chuyển vào {FxName} > {ContentName} (kéo giãn đầy khung nên vị trí giữ nguyên, tham chiếu giữ nguyên).\n");
            message.Append(EditorUtility.IsPersistent(item)
                ? "File prefab được lưu ngay và KHÔNG Undo được; prefab variant và instance của nó cũng đổi theo.\n"
                : "Có thể Undo.\n");

            if (item.GetComponent<Graphic>()) message.Append("\n• Image/Text trên object gốc vẫn ở gốc nên không chuyển động theo hiệu ứng.");

            var scripts = new List<string>();
            foreach (var script in item.GetComponents<MonoBehaviour>())
            {
                if (!script) continue;
                var type = script.GetType();
                if (type.Namespace == null || !type.Namespace.StartsWith("UnityEngine")) scripts.Add(type.Name);
            }

            if (scripts.Count > 0) message.Append($"\n• Kiểm tra script {string.Join(", ", scripts)}: code dùng transform.Find hoặc GetChild theo đường dẫn cũ sẽ không tìm thấy node.");
            return message.ToString();
        }

        // bọc và lưu, prefab asset hoặc object trong scene
        private static void Wrap(GameObject item)
        {
            if (!EditorUtility.IsPersistent(item))
            {
                Undo.SetCurrentGroupName(UndoName);
                int group = Undo.GetCurrentGroup();
                Restructure(item.transform, true);
                Undo.CollapseUndoOperations(group);
                return;
            }

            string path = AssetDatabase.GetAssetPath(item);
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Restructure(contents.transform, false);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // tạo Fx > Content rồi chuyển toàn bộ con vào, giữ thứ tự
        private static void Restructure(Transform root, bool undo)
        {
            var children = new List<Transform>(root.childCount);
            for (int i = 0; i < root.childCount; i++) children.Add(root.GetChild(i));

            var fx = CreateStretched(FxName, root, undo);
            var content = CreateStretched(ContentName, fx, undo);

            foreach (var child in children)
            {
                if (undo) Undo.SetTransformParent(child, content, UndoName);
                else child.SetParent(content, false);
            }
        }
    }
}
