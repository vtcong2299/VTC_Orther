using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Vtcong.Scroll.Editor
{
    // tab của Inspector
    internal enum ScrollTab { Items = 0, Layout, Scroll, Animation, Advanced }

    // một vấn đề setup, có thể kèm nút sửa
    internal sealed class ScrollIssue
    {
        public MessageType Severity;
        public ScrollTab Tab;
        public string Message;
        public string FixLabel;
        public Action Fix;

        // chỉ chạy khi người dùng bấm riêng (có hộp xác nhận hoặc chỉ để xem)
        public bool SkipInFixAll;
    }

    // kiểm tra setup của LoopScroll
    internal static class ScrollValidator
    {
        // trả về danh sách vấn đề của một LoopScroll
        public static List<ScrollIssue> Validate(LoopScroll scroll)
        {
            var issues = new List<ScrollIssue>();
            if (!scroll) return issues;

            using (var so = new SerializedObject(scroll))
            {
                CheckHierarchy(scroll, so, issues);
                CheckItems(scroll, so, issues);
                CheckLayout(scroll, so, issues);
                CheckAdvanced(scroll, so, issues);
                CheckAnimation(so, issues);
            }
            CheckRuntime(scroll, issues);

            if (EditorUtility.IsPersistent(scroll)) DisableAssetFixes(issues);

            return issues;
        }

        // điều runtime chặn lúc Bind mà các bước trên chưa thấy
        private static void CheckRuntime(LoopScroll scroll, List<ScrollIssue> issues)
        {
            if (issues.Exists(issue => issue.Severity == MessageType.Error)) return;
            string error = ScrollSetupCheck.FindError(scroll);
            if (error != null) Add(issues, MessageType.Error, ScrollTab.Advanced, error);
        }

        // chọn prefab asset trong Project thì không sửa hierarchy được, phải mở prefab
        private static void DisableAssetFixes(List<ScrollIssue> issues)
        {
            foreach (var issue in issues)
            {
                if (issue.Tab == ScrollTab.Animation || issue.Fix == null) continue;
                issue.Fix = null;
                issue.Message += " (Mở prefab để sửa.)";
            }
        }

        // thêm một vấn đề vào danh sách
        private static void Add(List<ScrollIssue> issues, MessageType severity, ScrollTab tab, string message, string fixLabel = null, Action fix = null, bool skipInFixAll = false)
        {
            issues.Add(new ScrollIssue { Severity = severity, Tab = tab, Message = message, FixLabel = fixLabel, Fix = fix, SkipInFixAll = skipInFixAll });
        }

        // sửa field của component, có Undo
        private static void Edit(LoopScroll scroll, Action<SerializedObject> change)
        {
            using (var so = new SerializedObject(scroll))
            {
                change(so);
                so.ApplyModifiedProperties();
            }
        }

        // sửa một component Unity, có Undo và giữ dấu override
        private static void Change(UnityEngine.Object target, string undoName, Action change)
        {
            Undo.RecordObject(target, undoName);
            change();
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        // ScrollRect, Viewport, Content, mask, scrollbar, Canvas
        private static void CheckHierarchy(LoopScroll scroll, SerializedObject so, List<ScrollIssue> issues)
        {
            var rect = ScrollEditorData.GetScrollRect(so);
            if (!rect)
            {
                Add(issues, MessageType.Error, ScrollTab.Advanced, "Object chưa có ScrollRect.", "Thêm ScrollRect", () =>
                {
                    var added = Undo.AddComponent<ScrollRect>(scroll.gameObject);
                    Edit(scroll, s => s.FindProperty(ScrollProps.ScrollRect).objectReferenceValue = added);
                });
                return;
            }

            if (so.FindProperty(ScrollProps.ScrollRect).objectReferenceValue != rect)
                Add(issues, MessageType.Error, ScrollTab.Advanced, "Ô Scroll Rect chưa được gán.", "Gán", () => Edit(scroll, s => s.FindProperty(ScrollProps.ScrollRect).objectReferenceValue = rect));

            if (!rect.viewport)
                Add(issues, MessageType.Warning, ScrollTab.Advanced, "ScrollRect chưa có Viewport, đang dùng chính khung ScrollRect.", "Tạo Viewport", () => CreateViewport(rect));

            if (!rect.content)
                Add(issues, MessageType.Error, ScrollTab.Advanced, "ScrollRect chưa có Content.", "Tạo Content", () => CreateContent(rect));

            var viewport = ScrollEditorData.GetViewport(rect);
            if (!viewport.GetComponent<RectMask2D>() && !viewport.GetComponent<Mask>())
                Add(issues, MessageType.Warning, ScrollTab.Advanced, $"Viewport '{viewport.name}' không có Mask, item sẽ tràn ra ngoài khung.", "Thêm RectMask2D", () => Undo.AddComponent<RectMask2D>(viewport.gameObject));

            if (!HasRaycastTarget(rect.gameObject) && !HasRaycastTarget(viewport.gameObject))
                Add(issues, MessageType.Warning, ScrollTab.Scroll, "Khung cuộn không có Graphic nhận chạm, chỉ kéo được khi chạm trúng item.", "Thêm Image trong suốt", () => AddHitArea(viewport.gameObject));

            CheckScrollbar(rect, true, issues);
            CheckScrollbar(rect, false, issues);
            CheckContent(rect, issues);
            CheckAxis(rect, so, issues);

            if (!EditorUtility.IsPersistent(scroll) && PrefabStageUtility.GetPrefabStage(scroll.gameObject) == null) CheckScene(scroll, issues);
        }

        // component tự xếp bố cục trên Content tranh quyền với LoopScroll
        private static void CheckContent(ScrollRect rect, List<ScrollIssue> issues)
        {
            if (!rect.content) return;

            var viewport = ScrollEditorData.GetViewport(rect);
            if (rect.content.parent != viewport)
                Add(issues, MessageType.Error, ScrollTab.Advanced, $"Content '{rect.content.name}' phải là con trực tiếp của '{viewport.name}'.", "Đưa vào Viewport", () => Undo.SetTransformParent(rect.content, viewport, "Move Content"));

            var group = rect.content.GetComponent<LayoutGroup>();
            if (group) Add(issues, MessageType.Error, ScrollTab.Layout, $"Content có {group.GetType().Name}, tranh quyền đặt vị trí với LoopScroll.", "Gỡ component", () => Undo.DestroyObjectImmediate(group));

            var fitter = rect.content.GetComponent<ContentSizeFitter>();
            if (fitter) Add(issues, MessageType.Error, ScrollTab.Layout, "Content có ContentSizeFitter, tranh quyền đặt kích thước với LoopScroll.", "Gỡ component", () => Undo.DestroyObjectImmediate(fitter));
        }

        // Grid cuộn theo trục người dùng bật trên ScrollRect; List và Staggered tự đặt trục lúc Bind
        private static void CheckAxis(ScrollRect rect, SerializedObject so, List<ScrollIssue> issues)
        {
            if (so.FindProperty(ScrollProps.Layout).intValue != (int)ScrollLayout.Grid) return;
            bool vertical = so.FindProperty(ScrollProps.GridFixed).intValue == (int)GridFixed.Columns;
            if (vertical ? rect.vertical : rect.horizontal) return;

            string axis = vertical ? "Vertical" : "Horizontal";
            Add(issues, MessageType.Warning, ScrollTab.Scroll, $"Lưới dài ra theo trục {axis} nhưng ScrollRect đang tắt trục này nên không cuộn tới các ô phía sau được.", $"Bật {axis}", () => Change(rect, "Scroll Axis", () =>
            {
                if (vertical) rect.vertical = true;
                else rect.horizontal = true;
            }));
        }

        // Canvas, GraphicRaycaster, EventSystem
        private static void CheckScene(LoopScroll scroll, List<ScrollIssue> issues)
        {
            var canvas = scroll.GetComponentInParent<Canvas>(true);
            if (!canvas)
                Add(issues, MessageType.Error, ScrollTab.Advanced, "LoopScroll không nằm trong Canvas nên không hiển thị. Hãy kéo vào trong một Canvas.");
            else if (!scroll.GetComponentInParent<GraphicRaycaster>(true))
                Add(issues, MessageType.Error, ScrollTab.Advanced, $"Canvas '{canvas.name}' thiếu GraphicRaycaster nên không kéo được.", "Thêm GraphicRaycaster", () => Undo.AddComponent<GraphicRaycaster>(canvas.gameObject));

            if (StageUtility.GetCurrentStageHandle().FindComponentsOfType<EventSystem>().Length == 0)
                Add(issues, MessageType.Info, ScrollTab.Advanced, "Scene đang mở không có EventSystem. Bỏ qua nếu nó nằm ở scene khác hoặc được tạo lúc chạy.", "Tạo EventSystem", ScrollCreateMenu.CreateEventSystem);
        }

        // scrollbar kiểu co giãn viewport làm sai kích thước khung
        private static void CheckScrollbar(ScrollRect rect, bool vertical, List<ScrollIssue> issues)
        {
            var bar = vertical ? rect.verticalScrollbar : rect.horizontalScrollbar;
            var visibility = vertical ? rect.verticalScrollbarVisibility : rect.horizontalScrollbarVisibility;
            if (!bar || visibility != ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport) return;

            Add(issues, MessageType.Warning, ScrollTab.Scroll, $"Scrollbar {(vertical ? "dọc" : "ngang")} đang là Auto Hide And Expand Viewport, LoopScroll không hỗ trợ nên lúc chạy sẽ tự dùng Auto Hide.", "Đổi sang Auto Hide", () => Change(rect, "Scrollbar Visibility", () =>
            {
                if (vertical) rect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
                else rect.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }));
        }

        // có Graphic nào nhận chạm trên object này không
        private static bool HasRaycastTarget(GameObject target)
        {
            var graphic = target.GetComponent<Graphic>();
            return graphic && graphic.raycastTarget;
        }

        // bật raycast của Graphic có sẵn hoặc thêm Image trong suốt
        private static void AddHitArea(GameObject target)
        {
            var graphic = target.GetComponent<Graphic>();
            if (graphic) Change(graphic, "Raycast Target", () => graphic.raycastTarget = true);
            else Undo.AddComponent<Image>(target).color = Color.clear;
        }

        // tạo Viewport và đưa Content cũ vào trong
        private static void CreateViewport(ScrollRect rect)
        {
            var viewport = ScrollPrefabWrapper.CreateStretched("Viewport", rect.transform, true);
            Undo.AddComponent<RectMask2D>(viewport.gameObject);
            viewport.SetAsFirstSibling();
            if (rect.content && rect.content.parent == rect.transform) Undo.SetTransformParent(rect.content, viewport, "Create Viewport");
            Change(rect, "Create Viewport", () => rect.viewport = viewport);
        }

        // tạo Content trong Viewport
        private static void CreateContent(ScrollRect rect)
        {
            var content = ScrollPrefabWrapper.CreateStretched("Content", ScrollEditorData.GetViewport(rect), true);
            Change(rect, "Create Content", () => rect.content = content);
        }

        // danh sách prefab item
        private static void CheckItems(LoopScroll scroll, SerializedObject so, List<ScrollIssue> issues)
        {
            var items = so.FindProperty(ScrollProps.Items);
            if (items.arraySize == 0)
            {
                Add(issues, MessageType.Error, ScrollTab.Items, "Chưa có prefab item. Kéo prefab vào ô thả ở tab Items.", "Tạo item mẫu", () => ScrollCreateMenu.AddSampleItem(scroll), true);
                return;
            }

            var seen = new HashSet<GameObject>();
            var names = new HashSet<string>();
            bool hasEmpty = false;
            bool hasDuplicate = false;

            for (int i = 0; i < items.arraySize; i++)
            {
                var prefab = items.GetArrayElementAtIndex(i).FindPropertyRelative(ScrollProps.ItemPrefab).objectReferenceValue as GameObject;
                if (!prefab) hasEmpty = true;
                else if (!seen.Add(prefab)) hasDuplicate = true;
                else CheckPrefab(scroll, prefab, names, issues);
            }

            if (hasEmpty) Add(issues, MessageType.Error, ScrollTab.Items, "Có phần tử prefab bị trống.", "Xóa phần tử trống", () => RemoveBadItems(scroll));
            if (hasDuplicate) Add(issues, MessageType.Warning, ScrollTab.Items, "Một prefab bị khai hai lần.", "Bỏ bản trùng", () => RemoveBadItems(scroll));
        }

        // tên trùng, thiếu RectTransform, kích thước không suy ra được
        private static void CheckPrefab(LoopScroll scroll, GameObject prefab, HashSet<string> names, List<ScrollIssue> issues)
        {
            Action ping = () => EditorGUIUtility.PingObject(prefab);

            if (!names.Add(prefab.name))
                Add(issues, MessageType.Warning, ScrollTab.Items, $"Có hai prefab cùng tên '{prefab.name}', dễ chọn nhầm. Hãy đổi tên một prefab.", "Chỉ cho xem", ping, true);

            if (!(prefab.transform is RectTransform))
                Add(issues, MessageType.Error, ScrollTab.Items, $"Prefab '{prefab.name}' không có RectTransform (không phải object UI).", "Chỉ cho xem", ping, true);
            else if (scroll.Layout != ScrollLayout.Grid && !HasLength(prefab, new ScrollAxis(scroll.Direction)))
                Add(issues, MessageType.Warning, ScrollTab.Items, $"Prefab '{prefab.name}' kéo giãn hoặc dài 0 px theo chiều cuộn, không suy ra được độ dài item.", "Chỉ cho xem", ping, true);
        }

        // prefab có độ dài riêng trên trục cuộn, hoặc tự co theo nội dung; bề ngang được phép kéo giãn
        private static bool HasLength(GameObject prefab, ScrollAxis axis)
        {
            if (prefab.TryGetComponent(out ContentSizeFitter _)) return true;
            var rect = (RectTransform)prefab.transform;
            return Mathf.Approximately(axis.Main(rect.anchorMin), axis.Main(rect.anchorMax)) && axis.SizeOf(rect) > 0f;
        }

        // xóa phần tử trống và trùng
        private static void RemoveBadItems(LoopScroll scroll)
        {
            Edit(scroll, so =>
            {
                var items = so.FindProperty(ScrollProps.Items);
                var seen = new HashSet<UnityEngine.Object>();
                for (int i = 0; i < items.arraySize; i++)
                {
                    var prefab = items.GetArrayElementAtIndex(i).FindPropertyRelative(ScrollProps.ItemPrefab).objectReferenceValue;
                    if (prefab && seen.Add(prefab)) continue;

                    items.DeleteArrayElementAtIndex(i);
                    i--;
                }
            });
        }

        // kích thước ô, số cột, độ rộng cột so le
        private static void CheckLayout(LoopScroll scroll, SerializedObject so, List<ScrollIssue> issues)
        {
            var layout = (ScrollLayout)so.FindProperty(ScrollProps.Layout).intValue;
            if (layout == ScrollLayout.List) return;

            if (so.FindProperty(ScrollProps.LineCount).intValue < 1)
                Add(issues, MessageType.Error, ScrollTab.Layout, "Line Count phải từ 1 trở lên.", "Đặt 1", () => Edit(scroll, s => s.FindProperty(ScrollProps.LineCount).intValue = 1));

            var first = ScrollEditorData.FindFirstItem(so);
            var prefab = first?.FindPropertyRelative(ScrollProps.ItemPrefab).objectReferenceValue as GameObject;
            bool hasSize = ScrollEditorData.TryGetPrefabSize(prefab, out var size);

            if (layout == ScrollLayout.Staggered)
            {
                CheckStaggeredWidth(scroll, so, size, hasSize, issues);
                return;
            }

            CheckGridWidth(scroll, size, hasSize, issues);
            var cell = so.FindProperty(ScrollProps.CellSize).vector2Value;
            bool broken = cell == Vector2.zero ? prefab && !hasSize : cell.x <= 0f || cell.y <= 0f;
            if (!broken) return;

            Add(issues, MessageType.Error, ScrollTab.Layout, "Không xác định được Cell Size (cả hai cạnh phải lớn hơn 0, hoặc để (0,0) và dùng prefab không kéo giãn).", "Điền Cell Size",
                () => Edit(scroll, s => s.FindProperty(ScrollProps.CellSize).vector2Value = hasSize ? size : new Vector2(100f, 100f)));
        }

        // lưới rộng hơn khung nhìn mà trục đó không cuộn được thì các ô ngoài mép bị che
        private static void CheckGridWidth(LoopScroll scroll, Vector2 size, bool hasSize, List<ScrollIssue> issues)
        {
            ScrollRect rect = scroll.ScrollRect;
            bool isColumns = scroll.GridFixed == GridFixed.Columns;
            if (!rect || scroll.LineCount < 1 || (isColumns ? rect.horizontal : rect.vertical)) return;

            Vector2 cell = scroll.CellSize;
            if (cell.x <= 0f || cell.y <= 0f)
            {
                if (!hasSize) return;
                cell = size;
            }
            RectOffset padding = scroll.GridPadding;
            int axis = isColumns ? 0 : 1;
            float view = scroll.Viewport.rect.size[axis];
            float free = view - (isColumns ? padding.horizontal : padding.vertical) - scroll.CellSpacing[axis] * (scroll.LineCount - 1);
            if (view <= 1f || scroll.LineCount * cell[axis] <= free + 0.5f) return;

            float fit = Mathf.Floor(free / scroll.LineCount);
            cell[axis] = fit;
            Action fix = fit > 0f ? () => Edit(scroll, s => s.FindProperty(ScrollProps.CellSize).vector2Value = cell) : (Action)null;
            Add(issues, MessageType.Warning, ScrollTab.Layout, $"{scroll.LineCount} {(isColumns ? "cột" : "hàng")} không vừa Viewport ({view:0} px) nên có ô bị che.", fix != null ? "Vừa khít Viewport" : null, fix);
        }

        // tổng rộng các cột so le không được vượt khung nhìn
        private static void CheckStaggeredWidth(LoopScroll scroll, SerializedObject so, Vector2 size, bool hasSize, List<ScrollIssue> issues)
        {
            var viewport = ScrollEditorData.GetViewport(ScrollEditorData.GetScrollRect(so));
            if (!viewport) return;

            bool vertical = ScrollPreviewGeometry.IsVertical((ScrollDirection)so.FindProperty(ScrollProps.Direction).intValue);
            float view = vertical ? viewport.rect.width : viewport.rect.height;
            float width = so.FindProperty(ScrollProps.CrossItemSize).floatValue;
            if (width <= 0f && hasSize) width = vertical ? size.x : size.y;
            if (view <= 1f || width <= 0f) return;

            int lanes = Mathf.Max(1, so.FindProperty(ScrollProps.LineCount).intValue);
            float start = so.FindProperty(ScrollProps.CrossPaddingStart).floatValue;
            float end = so.FindProperty(ScrollProps.CrossPaddingEnd).floatValue;
            float need = lanes * width + start + end;
            if (need <= view + 0.5f) return;

            float fit = Mathf.Floor((view - start - end) / lanes);
            Action fix = fit > 0f ? () => Edit(scroll, s => s.FindProperty(ScrollProps.CrossItemSize).floatValue = fit) : (Action)null;
            Add(issues, MessageType.Warning, ScrollTab.Layout, $"{lanes} {(vertical ? "cột" : "hàng")} cần {need:0} px, lớn hơn Viewport ({view:0} px) nên sẽ chồng lên nhau.", fix != null ? "Vừa khít Viewport" : null, fix);
        }

        // khoảng giữ và tạo item
        private static void CheckAdvanced(LoopScroll scroll, SerializedObject so, List<ScrollIssue> issues)
        {
            float keep = so.FindProperty(ScrollProps.KeepDistance).floatValue;
            float create = so.FindProperty(ScrollProps.CreateDistance).floatValue;
            if (create < keep && create >= 0f) return;

            Add(issues, MessageType.Warning, ScrollTab.Advanced, "Create Distance phải nhỏ hơn Keep Distance (và không âm), nếu không item bị tạo rồi thu hồi liên tục.", "Đặt 200 / 300", () => Edit(scroll, s =>
            {
                s.FindProperty(ScrollProps.KeepDistance).floatValue = 300f;
                s.FindProperty(ScrollProps.CreateDistance).floatValue = 200f;
            }));
        }

        // hiệu ứng có biến đổi hình thì item phải có Fx > Content
        private static void CheckAnimation(SerializedObject so, List<ScrollIssue> issues)
        {
            var anim = ScrollEditorData.GetAnim(so);
            if (anim == null || !ScrollAnimStyleAdapter.NeedsEffectNodes(anim)) return;

            var items = so.FindProperty(ScrollProps.Items);
            var seen = new HashSet<GameObject>();
            for (int i = 0; i < items.arraySize; i++)
            {
                var prefab = items.GetArrayElementAtIndex(i).FindPropertyRelative(ScrollProps.ItemPrefab).objectReferenceValue as GameObject;
                if (!prefab || !seen.Add(prefab)) continue;

                if (anim.pressFeedback && prefab.GetComponentInChildren<ScrollRect>(true))
                    Add(issues, MessageType.Info, ScrollTab.Animation, $"'{prefab.name}' có ScrollRect lồng bên trong: nhấn lên vùng đó sẽ không thấy hiệu ứng Press.");

                if (ScrollPrefabWrapper.HasEffectNodes(prefab))
                {
                    var driven = ScrollPrefabWrapper.FindLayoutDrivenNode(prefab);
                    if (driven != null)
                        Add(issues, MessageType.Warning, ScrollTab.Animation, $"'{prefab.name}': node {driven} bị LayoutGroup của node cha điều khiển vị trí, hiệu ứng sẽ bị ghi đè. Hãy gỡ LayoutGroup hoặc bật Ignore Layout cho node đó.",
                            "Chỉ cho xem", () => EditorGUIUtility.PingObject(prefab), true);
                    continue;
                }

                string message = $"'{prefab.name}' không có node Fx hay Content nên chỉ chạy được hiệu ứng mờ (Fade).";
                if (ScrollPrefabWrapper.CanWrap(prefab, out var reason))
                    Add(issues, MessageType.Warning, ScrollTab.Animation, message, "Bọc Fx > Content", () => ScrollPrefabWrapper.WrapWithDialog(prefab), true);
                else
                    Add(issues, MessageType.Warning, ScrollTab.Animation, $"{message} Không tự sửa được: {reason}");
            }
        }

        // kiểm tra mọi LoopScroll trong scene hoặc prefab đang mở
        [MenuItem("VTC/Scroll View/Validate Scene", false, 120)]
        private static void ValidateScene() => EditorUtility.DisplayDialog("Validate Scroll View", LogScene(), "OK");

        // ghi mọi vấn đề ra Console, trả về câu tổng kết
        internal static string LogScene()
        {
            var scrolls = StageUtility.GetCurrentStageHandle().FindComponentsOfType<LoopScroll>();
            int errors = 0;
            int warnings = 0;

            foreach (var scroll in scrolls)
            {
                foreach (var issue in Validate(scroll))
                {
                    string message = $"[LoopScroll] {scroll.name} (tab {issue.Tab}): {issue.Message}";
                    if (issue.Severity == MessageType.Info) Debug.Log(message, scroll);
                    else if (issue.Severity == MessageType.Error)
                    {
                        errors++;
                        Debug.LogError(message, scroll);
                    }
                    else
                    {
                        warnings++;
                        Debug.LogWarning(message, scroll);
                    }
                }
            }

            string summary = scrolls.Length == 0
                ? "Không có LoopScroll nào đang mở."
                : $"Đã kiểm tra {scrolls.Length} LoopScroll: {errors} lỗi, {warnings} cảnh báo.";
            if (errors + warnings > 0) summary += "\nXem Console, bấm vào dòng để tới object; bấm Fix trong Inspector.";
            return summary;
        }
    }
}
