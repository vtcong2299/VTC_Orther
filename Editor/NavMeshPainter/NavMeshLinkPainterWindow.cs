using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

namespace Vtcong.NavMeshLinkPainter.Editor
{
    public class NavMeshLinkPainterWindow : EditorWindow
    {
        private NavMeshLinkPainterSettings _settings;
        private NavMeshLinkPainterScene _sceneHandler;

        private Vector2 _scrollPos;
        
        // Checker State
        private List<(NavMeshLink link, string reason)> _invalidLinks = new List<(NavMeshLink link, string reason)>();
        private bool _hasChecked;

        [MenuItem("VTC/NavMesh Link Painter", priority = 60)]
        public static void ShowWindow()
        {
            var window = GetWindow<NavMeshLinkPainterWindow>("Link Painter");
            window.minSize = new Vector2(320, 500);
            window.Show();
        }

        private void OnEnable()
        {
            _settings = new NavMeshLinkPainterSettings();
            _settings.Load();

            _sceneHandler = new NavMeshLinkPainterScene(_settings);
            
            SceneView.duringSceneGui -= _sceneHandler.OnSceneGUI;
            SceneView.duringSceneGui += _sceneHandler.OnSceneGUI;
        }

        private void OnDisable()
        {
            if (_settings != null)
                _settings.Save();
                
            if (_sceneHandler != null)
                SceneView.duringSceneGui -= _sceneHandler.OnSceneGUI;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("NavMesh Link Painter", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);

            EditorGUI.BeginChangeCheck();

            // Vẽ nút Start/Stop Painting to và rõ ràng
            DrawActivationToggle();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawSettings();
            
            EditorGUILayout.Space(10);
            DrawColors();
            
            EditorGUILayout.Space(10);
            DrawChecker();

            EditorGUILayout.EndScrollView();

            if (EditorGUI.EndChangeCheck())
            {
                _settings.Save();
                SceneView.RepaintAll();
            }
        }

        private void DrawActivationToggle()
        {
            GUIStyle toggleStyle = new GUIStyle(GUI.skin.button);
            toggleStyle.fontStyle = FontStyle.Bold;
            toggleStyle.fontSize = 14;
            toggleStyle.fixedHeight = 35;

            EditorGUILayout.BeginHorizontal();
            if (_settings.Activated)
            {
                GUI.backgroundColor = new Color(1f, 0.4f, 0.4f); // Màu đỏ nhạt
                if (GUILayout.Button("Stop Painting (Active)", toggleStyle))
                {
                    _settings.Activated = false;
                }
            }
            else
            {
                GUI.backgroundColor = new Color(0.4f, 1f, 0.4f); // Màu xanh lá nhạt
                if (GUILayout.Button("Start Painting (Inactive)", toggleStyle))
                {
                    _settings.Activated = true;
                }
            }
            GUI.backgroundColor = Color.white; // Trả lại màu mặc định
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(10);
        }

        private void DrawSettings()
        {
            EditorGUILayout.LabelField("Core Settings", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            _settings.Width = EditorGUILayout.Slider("Width", _settings.Width, 0.1f, 15f);
            _settings.SampleDistance = EditorGUILayout.Slider("Sample Distance", _settings.SampleDistance, 0.1f, 10f);
            _settings.Bidirectional = EditorGUILayout.Toggle("Bidirectional", _settings.Bidirectional);
            
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(5);

            EditorGUILayout.LabelField("Workflow", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            _settings.AutoSnap = EditorGUILayout.Toggle("Auto Snap", _settings.AutoSnap);
            _settings.AutoParent = EditorGUILayout.Toggle("Auto Parent", _settings.AutoParent);
            
            if (_settings.AutoParent)
            {
                _settings.ParentTransform = (Transform)EditorGUILayout.ObjectField("Parent Transform", _settings.ParentTransform, typeof(Transform), true);
                if (_settings.ParentTransform == null)
                {
                    EditorGUILayout.HelpBox("If unassigned, a 'NavMesh Links' GameObject will be created.", MessageType.Info);
                }
            }
            
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(5);

            EditorGUILayout.LabelField("Navigation Properties", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            string[] areaNames = NavMesh.GetAreaNames();
            int currentAreaIndex = ArrayUtility.IndexOf(areaNames, GetAreaName(_settings.Area));
            if (currentAreaIndex < 0) currentAreaIndex = 0;
            currentAreaIndex = EditorGUILayout.Popup("Area", currentAreaIndex, areaNames);
            _settings.Area = NavMesh.GetAreaFromName(areaNames[currentAreaIndex]);

            int agentCount = NavMesh.GetSettingsCount();
            string[] agentNames = new string[agentCount];
            int[] agentIDs = new int[agentCount];
            int currentAgentIndex = 0;
            
            for (int i = 0; i < agentCount; i++)
            {
                var buildSettings = NavMesh.GetSettingsByIndex(i);
                agentNames[i] = NavMesh.GetSettingsNameFromID(buildSettings.agentTypeID);
                agentIDs[i] = buildSettings.agentTypeID;
                if (buildSettings.agentTypeID == _settings.AgentTypeID)
                {
                    currentAgentIndex = i;
                }
            }
            
            if (agentCount > 0)
            {
                currentAgentIndex = EditorGUILayout.Popup("Agent Type", currentAgentIndex, agentNames);
                _settings.AgentTypeID = agentIDs[currentAgentIndex];
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawColors()
        {
            EditorGUILayout.LabelField("Visuals", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            _settings.PreviewColor = EditorGUILayout.ColorField("Preview Color", _settings.PreviewColor);
            _settings.LinkColor = EditorGUILayout.ColorField("Link Color", _settings.LinkColor);
            _settings.SnapColor = EditorGUILayout.ColorField("Snap Color", _settings.SnapColor);
            _settings.ErrorColor = EditorGUILayout.ColorField("Error Color", _settings.ErrorColor);
            EditorGUI.BeginChangeCheck();
            _settings.ShowAllLinks = EditorGUILayout.Toggle(new GUIContent("Show All Links", "Vẽ mọi NavMeshLink kèm mũi tên chỉ chiều trong Scene view khi cửa sổ này đang mở"), _settings.ShowAllLinks);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            EditorGUILayout.EndVertical();
        }

        private void DrawChecker()
        {
            EditorGUILayout.LabelField("Validation Tools", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            _settings.CheckerSampleDistance = EditorGUILayout.Slider("Checker Sample Dist", _settings.CheckerSampleDistance, 0.1f, 5f);

            if (GUILayout.Button("Check Invalid NavMesh Links", GUILayout.Height(30)))
            {
                _invalidLinks = NavMeshLinkPainterUtility.GetLinkIssues(_settings.CheckerSampleDistance);
                _hasChecked = true;
            }

            if (_hasChecked)
            {
                _invalidLinks.RemoveAll(issue => issue.link == null);

                if (_invalidLinks.Count > 0)
                {
                    EditorGUILayout.Space(5);
                    EditorGUILayout.HelpBox($"Found {_invalidLinks.Count} link issues!", MessageType.Error);
                    
                    if (GUILayout.Button("Select All Invalid"))
                    {
                        List<Object> objectsToSelect = new List<Object>();
                        foreach (var issue in _invalidLinks) objectsToSelect.Add(issue.link.gameObject);
                        Selection.objects = objectsToSelect.ToArray();
                    }

                    EditorGUILayout.Space(5);
                    EditorGUI.indentLevel++;
                    for (int i = 0; i < _invalidLinks.Count; i++)
                    {
                        EditorGUILayout.BeginHorizontal();
                        EditorGUILayout.ObjectField(_invalidLinks[i].reason, _invalidLinks[i].link, typeof(NavMeshLink), true);
                        if (GUILayout.Button("Focus", GUILayout.Width(50)))
                        {
                            Selection.activeGameObject = _invalidLinks[i].link.gameObject;
                            SceneView.FrameLastActiveSceneView();
                        }
                        EditorGUILayout.EndHorizontal();
                    }
                    EditorGUI.indentLevel--;
                }
                else
                {
                    EditorGUILayout.Space(5);
                    EditorGUILayout.HelpBox("All NavMesh Links are valid!", MessageType.Info);
                }
            }
            
            EditorGUILayout.EndVertical();
        }

        private string GetAreaName(int areaIndex)
        {
            string[] names = NavMesh.GetAreaNames();
            foreach (var name in names)
            {
                if (NavMesh.GetAreaFromName(name) == areaIndex)
                    return name;
            }
            return "Walkable";
        }
    }
}