using UnityEditor;
using UnityEngine;

namespace Vtcong.NavMeshLinkPainter.Editor
{
    public class NavMeshLinkPainterSettings
    {
        private const string PrefPrefix = "NMLP_";

        public float Width { get; set; } = 1.0f;
        public float SampleDistance { get; set; } = 2.0f;
        public bool Bidirectional { get; set; } = true;
        public bool Activated { get; set; } = true;
        public bool AutoSnap { get; set; } = true;
        public bool AutoParent { get; set; } = true;
        public Transform ParentTransform { get; set; }
        public int Area { get; set; } = 0;
        public int AgentTypeID { get; set; } = 0;
        public float CheckerSampleDistance { get; set; } = 0.5f;
        public bool ShowAllLinks { get; set; }
        
        public Color PreviewColor { get; set; } = new Color(0, 1, 0, 0.8f);
        public Color ErrorColor { get; set; } = new Color(1, 0, 0, 0.8f);
        public Color LinkColor { get; set; } = new Color(0, 0.8f, 1f, 0.8f);
        public Color SnapColor { get; set; } = new Color(1, 0.8f, 0, 1f);

        public void Load()
        {
            Width = EditorPrefs.GetFloat(PrefPrefix + "Width", 1.0f);
            SampleDistance = EditorPrefs.GetFloat(PrefPrefix + "SampleDist", 2.0f);
            Bidirectional = EditorPrefs.GetBool(PrefPrefix + "Bidirectional", true);
            Activated = EditorPrefs.GetBool(PrefPrefix + "Activated", true);
            AutoSnap = EditorPrefs.GetBool(PrefPrefix + "AutoSnap", true);
            AutoParent = EditorPrefs.GetBool(PrefPrefix + "AutoParent", true);
            Area = EditorPrefs.GetInt(PrefPrefix + "Area", 0);
            AgentTypeID = EditorPrefs.GetInt(PrefPrefix + "AgentTypeID", 0);
            CheckerSampleDistance = EditorPrefs.GetFloat(PrefPrefix + "CheckerSampleDist", 0.5f);
            ShowAllLinks = EditorPrefs.GetBool(PrefPrefix + "ShowAllLinks", false);

            PreviewColor = LoadColor("PreviewColor", new Color(0, 1, 0, 0.8f));
            ErrorColor = LoadColor("ErrorColor", new Color(1, 0, 0, 0.8f));
            LinkColor = LoadColor("LinkColor", new Color(0, 0.8f, 1f, 0.8f));
            SnapColor = LoadColor("SnapColor", new Color(1, 0.8f, 0, 1f));
        }

        public void Save()
        {
            EditorPrefs.SetFloat(PrefPrefix + "Width", Width);
            EditorPrefs.SetFloat(PrefPrefix + "SampleDist", SampleDistance);
            EditorPrefs.SetBool(PrefPrefix + "Bidirectional", Bidirectional);
            EditorPrefs.SetBool(PrefPrefix + "Activated", Activated);
            EditorPrefs.SetBool(PrefPrefix + "AutoSnap", AutoSnap);
            EditorPrefs.SetBool(PrefPrefix + "AutoParent", AutoParent);
            EditorPrefs.SetInt(PrefPrefix + "Area", Area);
            EditorPrefs.SetInt(PrefPrefix + "AgentTypeID", AgentTypeID);
            EditorPrefs.SetFloat(PrefPrefix + "CheckerSampleDist", CheckerSampleDistance);
            EditorPrefs.SetBool(PrefPrefix + "ShowAllLinks", ShowAllLinks);

            SaveColor("PreviewColor", PreviewColor);
            SaveColor("ErrorColor", ErrorColor);
            SaveColor("LinkColor", LinkColor);
            SaveColor("SnapColor", SnapColor);
        }

        private Color LoadColor(string key, Color defaultColor)
        {
            string htmlString = EditorPrefs.GetString(PrefPrefix + key, ColorUtility.ToHtmlStringRGBA(defaultColor));
            if (ColorUtility.TryParseHtmlString("#" + htmlString, out Color color))
                return color;
            return defaultColor;
        }

        private void SaveColor(string key, Color color)
        {
            EditorPrefs.SetString(PrefPrefix + key, ColorUtility.ToHtmlStringRGBA(color));
        }
    }
}