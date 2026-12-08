using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.NavMeshLinkPainter.Editor
{
    public class NavMeshLinkPainterScene
    {
        private readonly NavMeshLinkPainterSettings _settings;
        private bool _isPainting;
        private bool _hasStartPoint;
        private Vector3 _startPoint;
        
        private Vector3 _currentMousePos;
        private bool _isCurrentMouseValid;
        private bool _isSnapping;

        private Stack<GameObject> _currentChainLinks = new Stack<GameObject>();

        public NavMeshLinkPainterScene(NavMeshLinkPainterSettings settings)
        {
            _settings = settings;
        }

        public void OnSceneGUI(SceneView sceneView)
        {
            NavMeshLinkPainterStyles.Initialize();
            Event e = Event.current;
            int controlID = GUIUtility.GetControlID(FocusType.Passive);

            if (_settings.ShowAllLinks && e.type == EventType.Repaint) DrawAllLinks();

            HandleInputAndState(e, controlID);

            if (_isPainting)
            {
                UpdateMousePosition(e);
                DrawPreview();
                DrawInstructions(sceneView);
                sceneView.Repaint();
            }
            else
            {
                ResetState();
            }
        }

        private void HandleInputAndState(Event e, int controlID)
        {
            // Nếu người dùng chưa bấm nút Start Painting trong cửa sổ Tool, không làm gì cả
            if (!_settings.Activated)
            {
                _isPainting = false;
                return;
            }

            _isPainting = e.modifiers == EventModifiers.Shift;

            if (!_isPainting) return;

            // Force Tool to steal focus
            if (e.type == EventType.Layout)
            {
                HandleUtility.AddDefaultControl(controlID);
            }

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                ProcessClick();
                e.Use();
            }

            if (e.type == EventType.ScrollWheel)
            {
                float scrollDelta = e.delta.y != 0 ? e.delta.y : e.delta.x;

                if (scrollDelta > 0)
                {
                    AdjustWidth(-0.2f);
                }
                else if (scrollDelta < 0)
                {
                    AdjustWidth(0.2f);
                }
                
                e.Use();
            }

            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    CancelPaintChain();
                    e.Use();
                }
                else if (e.keyCode == KeyCode.Backspace)
                {
                    UndoLastLinkInChain();
                    e.Use();
                }
                else if (e.keyCode == KeyCode.LeftBracket)
                {
                    AdjustWidth(-0.2f);
                    e.Use();
                }
                else if (e.keyCode == KeyCode.RightBracket)
                {
                    AdjustWidth(0.2f);
                    e.Use();
                }
            }
        }

        private void AdjustWidth(float delta)
        {
            _settings.Width += delta;
            
            // Làm tròn 1 chữ số thập phân (tránh các số như 1.2000001f do float precision)
            _settings.Width = Mathf.Round(_settings.Width * 10f) / 10f; 
            
            // Giới hạn Width từ 0.1 đến 10
            _settings.Width = Mathf.Clamp(_settings.Width, 0.1f, 15f);
            
            _settings.Save(); // Lưu vào EditorPrefs ngay lập tức

            // Cập nhật lại giao diện Window nếu nó đang mở để thanh Slider chạy theo
            if (EditorWindow.HasOpenInstances<NavMeshLinkPainterWindow>())
            {
                EditorWindow.GetWindow<NavMeshLinkPainterWindow>().Repaint();
            }
        }

        private void UpdateMousePosition(Event e)
        {
            if (NavMeshLinkPainterUtility.GetMouseHitPoint(e.mousePosition, out Vector3 hitPoint))
            {
                if (_settings.AutoSnap && NavMeshLinkPainterUtility.TrySnapToExistingLink(hitPoint, out Vector3 snappedPoint))
                {
                    _currentMousePos = snappedPoint;
                    _isCurrentMouseValid = true;
                    _isSnapping = true;
                }
                else
                {
                    _isSnapping = false;
                    _isCurrentMouseValid = NavMeshLinkPainterUtility.TrySampleNavMesh(hitPoint, _settings.SampleDistance, out _currentMousePos);
                }
            }
            else
            {
                _isCurrentMouseValid = false;
                _isSnapping = false;
            }
        }

        private void ProcessClick()
        {
            if (!_isCurrentMouseValid) return;

            if (!_hasStartPoint)
            {
                _startPoint = _currentMousePos;
                _hasStartPoint = true;
                _currentChainLinks.Clear();
            }
            else
            {
                if (Vector3.Distance(_startPoint, _currentMousePos) > 0.05f)
                {
                    if (!NavMeshLinkPainterUtility.IsDuplicate(_startPoint, _currentMousePos, _settings.Bidirectional))
                    {
                        GameObject newLink = NavMeshLinkPainterUtility.CreateNavMeshLink(_startPoint, _currentMousePos, _settings);
                        if (newLink != null)
                        {
                            _currentChainLinks.Push(newLink);
                            // End becomes new Start
                            _startPoint = _currentMousePos;
                        }
                    }
                }
            }
        }

        private void CancelPaintChain()
        {
            _hasStartPoint = false;
            _currentChainLinks.Clear();
        }

        private void UndoLastLinkInChain()
        {
            if (_currentChainLinks.Count > 0)
            {
                GameObject lastLink = _currentChainLinks.Pop();
                if (lastLink != null)
                {
                    // Update start point back to previous link's end
                    Unity.AI.Navigation.NavMeshLink nml = lastLink.GetComponent<Unity.AI.Navigation.NavMeshLink>();
                    if (nml != null)
                    {
                        _startPoint = lastLink.transform.TransformPoint(nml.startPoint);
                    }
                    Undo.DestroyObjectImmediate(lastLink);
                }
            }
            else
            {
                _hasStartPoint = false;
            }
        }

        private void ResetState()
        {
            if (_hasStartPoint || _currentChainLinks.Count > 0)
            {
                _hasStartPoint = false;
                _currentChainLinks.Clear();
            }
        }

        // Vẽ mọi NavMeshLink: đường nối hai đầu, mũi tên ở giữa (hai chiều thì hai mũi tên)
        private void DrawAllLinks()
        {
            Handles.color = _settings.LinkColor;
            foreach (var link in Object.FindObjectsByType<Unity.AI.Navigation.NavMeshLink>(FindObjectsSortMode.None))
            {
                Vector3 start = link.transform.TransformPoint(link.startPoint);
                Vector3 end = link.transform.TransformPoint(link.endPoint);
                Vector3 direction = end - start;
                if (direction.sqrMagnitude < 0.0001f) continue;

                Handles.DrawAAPolyLine(4f, start, end);
                Vector3 middle = (start + end) * 0.5f;
                float size = Mathf.Min(HandleUtility.GetHandleSize(middle) * 0.22f, direction.magnitude * 0.3f);
                Handles.ConeHandleCap(0, middle + direction.normalized * size * 0.5f, Quaternion.LookRotation(direction), size, EventType.Repaint);
                if (link.bidirectional)
                    Handles.ConeHandleCap(0, middle - direction.normalized * size * 0.5f, Quaternion.LookRotation(-direction), size, EventType.Repaint);
            }
        }

        private void DrawPreview()
        {
            Color handleColor = _isCurrentMouseValid ? (_isSnapping ? _settings.SnapColor : _settings.PreviewColor) : _settings.ErrorColor;
            Handles.color = handleColor;

            // Draw cursor position
            Handles.SphereHandleCap(0, _currentMousePos, Quaternion.identity, 0.2f, EventType.Repaint);
            DrawWidthPreview(_currentMousePos, handleColor);

            if (!_isCurrentMouseValid)
            {
                Handles.Label(_currentMousePos + Vector3.up * 0.5f, "No NavMesh Found", NavMeshLinkPainterStyles.SceneLabelError);
            }

            if (_hasStartPoint)
            {
                Handles.color = _settings.PreviewColor;
                Handles.SphereHandleCap(0, _startPoint, Quaternion.identity, 0.2f, EventType.Repaint);
                Handles.Label(_startPoint + Vector3.up * 0.5f, "Start", NavMeshLinkPainterStyles.SceneLabelValid);

                // Draw Bezier / Line to mouse
                Handles.DrawBezier(_startPoint, _currentMousePos, 
                                   _startPoint + Vector3.up * 1f, 
                                   _currentMousePos + Vector3.up * 1f, 
                                   handleColor, null, 3f);
            }
        }

        private void DrawWidthPreview(Vector3 center, Color color)
        {
            if (_hasStartPoint)
            {
                Vector3 direction = (_currentMousePos - _startPoint).normalized;
                if (direction == Vector3.zero) return;
                
                Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
                Vector3 p1 = center - right * (_settings.Width * 0.5f);
                Vector3 p2 = center + right * (_settings.Width * 0.5f);
                
                Handles.color = color;
                Handles.DrawAAPolyLine(5f, p1, p2);
            }
        }

        private void DrawInstructions(SceneView sceneView)
        {
            Handles.BeginGUI();
            string instructionText = "Painting...\n" +
                                     "Shift + Click : Paint Link\n" +
                                     "Esc : Cancel Chain\n" +
                                     "Backspace : Undo Last\n" +
                                     (_settings.AutoSnap ? "Snap: Active" : "Snap: Disabled");
                                     
            Rect rect = new Rect(10, sceneView.position.height - 130, 200, 100);
            GUI.Label(rect, instructionText, NavMeshLinkPainterStyles.SceneLabelInstruction);
            Handles.EndGUI();
        }
    }
}