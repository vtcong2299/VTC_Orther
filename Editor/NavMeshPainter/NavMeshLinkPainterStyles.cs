using UnityEditor;
using UnityEngine;

namespace Vtcong.NavMeshLinkPainter.Editor
{
    public static class NavMeshLinkPainterStyles
    {
        private static bool _initialized;

        public static GUIStyle SceneLabelValid { get; private set; }
        public static GUIStyle SceneLabelError { get; private set; }
        public static GUIStyle SceneLabelInstruction { get; private set; }

        public static void Initialize()
        {
            if (_initialized) return;

            SceneLabelValid = CreateLabelStyle(Color.green, 12, true);
            SceneLabelError = CreateLabelStyle(Color.red, 12, true);
            SceneLabelInstruction = CreateLabelStyle(Color.white, 14, true);
            SceneLabelInstruction.alignment = TextAnchor.UpperLeft;
            SceneLabelInstruction.normal.background = MakeTexture(1, 1, new Color(0, 0, 0, 0.6f));

            _initialized = true;
        }

        private static GUIStyle CreateLabelStyle(Color textColor, int fontSize, bool bold)
        {
            return new GUIStyle(EditorStyles.label)
            {
                normal = { textColor = textColor },
                fontSize = fontSize,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter
            };
        }

        private static Texture2D MakeTexture(int width, int height, Color col)
        {
            Color[] pix = new Color[width * height];
            for (int i = 0; i < pix.Length; ++i)
                pix[i] = col;
            Texture2D result = new Texture2D(width, height);
            result.SetPixels(pix);
            result.Apply();
            return result;
        }
    }
}