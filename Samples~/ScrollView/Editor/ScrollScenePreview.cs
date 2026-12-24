using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vtcong.Scroll.Editor
{
    // vẽ khung item trong Scene view khi chưa Play, mặc định tắt
    [InitializeOnLoad]
    internal static class ScrollScenePreview
    {
        private const string MenuPath = "VTC/Scroll View/Edit Mode Preview";
        private const string PrefKey = "Vtcong.Scroll.EditModePreview";
        public const string CountKey = "Vtcong.Scroll.PreviewCount";
        public const int DefaultCount = 12;

        private static readonly List<Rect> Rects = new List<Rect>(64);
        private static readonly Vector3[] Corners = new Vector3[5];
        private static readonly Color Outline = new Color(0.3f, 0.75f, 1f, 0.95f);

        private static LoopScroll[] _scrolls;

        // nối lại sau mỗi lần nạp code
        static ScrollScenePreview()
        {
            EditorApplication.delayCall += () => Apply(EditorPrefs.GetBool(PrefKey, false));
            EditorApplication.hierarchyChanged += () => _scrolls = null;
            PrefabStage.prefabStageOpened += _ => _scrolls = null;
            PrefabStage.prefabStageClosing += _ => _scrolls = null;
        }

        // bật tắt xem trước
        [MenuItem(MenuPath, false, 121)]
        private static void Toggle()
        {
            bool enabled = !EditorPrefs.GetBool(PrefKey, false);
            EditorPrefs.SetBool(PrefKey, enabled);
            Apply(enabled);
        }

        // cập nhật dấu tick và việc vẽ
        private static void Apply(bool enabled)
        {
            Menu.SetChecked(MenuPath, enabled);
            SceneView.duringSceneGui -= Draw;
            if (enabled) SceneView.duringSceneGui += Draw;
            _scrolls = null;
            SceneView.RepaintAll();
        }

        // vẽ mọi LoopScroll đang bật
        private static void Draw(SceneView view)
        {
            if (Application.isPlaying || Event.current.type != EventType.Repaint) return;

            if (_scrolls == null) _scrolls = StageUtility.GetCurrentStageHandle().FindComponentsOfType<LoopScroll>();

            int count = SessionState.GetInt(CountKey, DefaultCount);
            foreach (var scroll in _scrolls)
                if (scroll && scroll.isActiveAndEnabled) DrawOne(scroll, count);
        }

        // vẽ khung một danh sách, chỉ các item chạm khung nhìn
        private static void DrawOne(LoopScroll scroll, int count)
        {
            if (!scroll.ScrollRect) return;

            var viewport = scroll.Viewport;
            ScrollPreviewGeometry.Build(scroll, count, Rects);

            Rect bounds = viewport.rect;
            var visible = new Rect(0f, 0f, bounds.width, bounds.height);
            Handles.color = Outline;

            for (int i = 0; i < Rects.Count; i++)
            {
                var item = Rects[i];
                if (!item.Overlaps(visible)) continue;

                float left = bounds.xMin + item.xMin;
                float right = bounds.xMin + item.xMax;
                float top = bounds.yMax - item.yMin;
                float bottom = bounds.yMax - item.yMax;
                Corners[0] = viewport.TransformPoint(left, top, 0f);
                Corners[1] = viewport.TransformPoint(right, top, 0f);
                Corners[2] = viewport.TransformPoint(right, bottom, 0f);
                Corners[3] = viewport.TransformPoint(left, bottom, 0f);
                Corners[4] = Corners[0];
                Handles.DrawAAPolyLine(2f, Corners);
                Handles.Label(Corners[0], i.ToString());
            }
        }
    }
}
