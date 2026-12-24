using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll.Editor
{
    // tính khung các item lúc vừa mở danh sách, trùng với vị trí lúc Play: gốc ở góc trên trái Viewport, y hướng xuống
    internal static class ScrollPreviewGeometry
    {
        private static readonly Vector2 FallbackViewport = new Vector2(600f, 800f);
        private static readonly Vector2 FallbackItem = new Vector2(100f, 100f);

        // xếp count item theo cấu hình của component, trả về kích thước khung nhìn
        public static Vector2 Build(LoopScroll scroll, int count, List<Rect> result)
        {
            result.Clear();
            Vector2 view = GetViewSize(scroll);
            switch (scroll.Layout)
            {
                case ScrollLayout.List:
                    BuildList(scroll, view, count, result);
                    break;
                case ScrollLayout.Grid:
                    BuildGrid(scroll, view, count, result);
                    break;
                case ScrollLayout.Staggered:
                    BuildStaggered(scroll, view, count, result);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(scroll), scroll.Layout, null);
            }
            return view;
        }

        // kiểm tra hướng cuộn dọc
        public static bool IsVertical(ScrollDirection direction) => new ScrollAxis(direction).IsVertical;

        // độ dài giả của item so le, khác nhau để thấy rõ kiểu xếp
        public static float GetFakeLength(float baseLength, int index) => baseLength * (0.7f + 0.15f * (index * 3 % 5));

        // cỡ khung nhìn, chưa có layout thì dùng cỡ tạm
        private static Vector2 GetViewSize(LoopScroll scroll)
        {
            if (!scroll.ScrollRect) return FallbackViewport;
            Vector2 size = scroll.Viewport.rect.size;
            return size.x > 1f && size.y > 1f ? size : FallbackViewport;
        }

        // prefab đầu tiên, chưa có thì null
        private static RectTransform GetPrefab(LoopScroll scroll)
        {
            GameObject prefab = scroll.GetFirstPrefab();
            return prefab ? prefab.transform as RectTransform : null;
        }

        // xếp danh sách một hàng, item giữ neo ngang của prefab
        private static void BuildList(LoopScroll scroll, Vector2 view, int count, List<Rect> result)
        {
            var axis = new ScrollAxis(scroll.Direction);
            RectTransform prefab = GetPrefab(scroll);
            float main = prefab ? axis.SizeOf(prefab) : axis.Main(FallbackItem);
            GetListCross(scroll, axis, prefab, axis.Cross(view), out float cross, out float width);
            float offset = scroll.Items.Count > 0 ? scroll.Items[0].crossOffset : 0f;
            cross += axis.IsVertical ? offset : -offset;

            for (int i = 0; i < count; ++i)
            {
                float position = scroll.StartPadding + i * (main + scroll.FirstSpacing);
                result.Add(MakeRect(axis, view, position, cross, main, width));
            }
        }

        // chỗ đứng và bề ngang của item List, tính từ mép trái hoặc mép trên khung nhìn
        private static void GetListCross(LoopScroll scroll, ScrollAxis axis, RectTransform prefab, float viewCross, out float start, out float size)
        {
            float contentStart = 0f;
            float contentSize = viewCross;
            RectTransform content = scroll.ScrollRect ? scroll.ScrollRect.content : null;
            if (content && content.parent == scroll.Viewport)
            {
                PlaceCross(axis, content, axis.Cross(content.anchoredPosition), 0f, viewCross, out contentStart, out contentSize);
            }
            if (!prefab)
            {
                size = axis.Cross(FallbackItem);
                start = contentStart + (contentSize - size) * 0.5f;
                return;
            }
            PlaceCross(axis, prefab, 0f, contentStart, contentSize, out start, out size);
        }

        // đoạn mà rect chiếm trên trục ngang của cha, đo từ mép trái hoặc mép trên
        private static void PlaceCross(ScrollAxis axis, RectTransform rect, float position, float parentStart, float parentSize, out float start, out float size)
        {
            float min = axis.Cross(rect.anchorMin);
            float max = axis.Cross(rect.anchorMax);
            float pivot = axis.Cross(rect.pivot);
            size = (max - min) * parentSize + axis.Cross(rect.sizeDelta);
            // mép trái hoặc mép dưới của rect tính từ mép đó của cha
            float low = Mathf.Lerp(min, max, pivot) * parentSize + position - pivot * size;
            start = parentStart + (axis.IsVertical ? low : parentSize - low - size);
        }

        // xếp lưới bằng đúng phép tính của runtime
        private static void BuildGrid(LoopScroll scroll, Vector2 view, int count, List<Rect> result)
        {
            if (scroll.LineCount < 1) return;
            Vector2 cell = scroll.CellSize;
            if (cell.x <= 0f || cell.y <= 0f)
            {
                RectTransform prefab = GetPrefab(scroll);
                cell = prefab ? prefab.rect.size : FallbackItem;
            }

            var geometry = new GridGeometry(scroll, cell);
            geometry.Resize(count, view);
            cell = geometry.CellSize;
            for (int i = 0; i < count; ++i)
            {
                Vector2 position = geometry.GetPosition(i);
                float left = (view.x - cell.x) * geometry.Pivot.x + position.x;
                float top = (view.y - cell.y) * (1f - geometry.Pivot.y) - position.y;
                result.Add(new Rect(left, top, cell.x, cell.y));
            }
        }

        // xếp so le, item mới vào cột đang ngắn nhất
        private static void BuildStaggered(LoopScroll scroll, Vector2 view, int count, List<Rect> result)
        {
            var axis = new ScrollAxis(scroll.Direction);
            int lanes = Mathf.Max(1, scroll.LineCount);
            RectTransform prefab = GetPrefab(scroll);
            float baseMain = prefab ? axis.SizeOf(prefab) : axis.Main(FallbackItem);
            float available = axis.Cross(view) - scroll.CrossPaddingStart - scroll.CrossPaddingEnd;
            float width = GetLaneSize(scroll, axis, prefab, available / lanes);
            float gap = lanes > 1 ? (available - lanes * width) / (lanes - 1) : 0f;

            var ends = new float[lanes];
            for (int lane = 0; lane < lanes; ++lane)
            {
                ends[lane] = scroll.StartPadding;
            }
            for (int i = 0; i < count; ++i)
            {
                int lane = 0;
                for (int k = 1; k < lanes; ++k)
                {
                    if (ends[k] < ends[lane])
                    {
                        lane = k;
                    }
                }
                float main = GetFakeLength(baseMain, i);
                float cross = scroll.CrossPaddingStart + lane * (width + gap);
                result.Add(MakeRect(axis, view, ends[lane], cross, main, width));
                ends[lane] += main + scroll.FirstSpacing;
            }
        }

        // bề ngang một cột so le: theo cấu hình, theo prefab, hoặc chia đều khi prefab co giãn
        private static float GetLaneSize(LoopScroll scroll, ScrollAxis axis, RectTransform prefab, float evenSize)
        {
            if (scroll.CrossItemSize > 0f) return scroll.CrossItemSize;
            if (!prefab) return axis.Cross(FallbackItem);
            bool isStretched = !Mathf.Approximately(axis.Cross(prefab.anchorMin), axis.Cross(prefab.anchorMax));
            return isStretched ? Mathf.Max(evenSize, 0f) : axis.Cross(prefab.rect.size);
        }

        // đổi vị trí tính từ đầu danh sách sang khung trên màn hình
        private static Rect MakeRect(ScrollAxis axis, Vector2 view, float position, float cross, float main, float width)
        {
            bool isFromStart = axis.IsVertical ? axis.Sign < 0f : axis.Sign > 0f;
            float shown = isFromStart ? position : axis.Main(view) - position - main;
            return axis.IsVertical ? new Rect(cross, shown, width, main) : new Rect(shown, cross, main, width);
        }
    }
}
