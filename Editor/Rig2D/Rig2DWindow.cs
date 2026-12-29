using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Cửa sổ VTC > 2D Rig: nạp part, ghép, đặt khớp, xem anim và xuất prefab
    public class Rig2DWindow : EditorWindow
    {
        private const float SideWidth = 340f;
        private const float HandleRadius = 9f;
        private const string ModelKey = "VtcRig2D.Model";
        private const string OutputKey = "VtcRig2D.Output";
        private const string LastKey = "VtcRig2D.Last";
        private const double SaveDelay = 1;
        private static readonly string[] Tabs = { "1. Ghép part", "2. Khớp", "3. Anim" };
        private static readonly Color Background = new(0.24f, 0.24f, 0.27f);

        [SerializeField] private Rig2DRig _rig;
        [SerializeField] private string _name = "Hero";
        [SerializeField] private int _tab;
        [SerializeField] private int _part = -1;
        [SerializeField] private int _clip;
        [SerializeField] private float _zoom = 1f;
        [SerializeField] private Vector2 _pan;
        [SerializeField] private string _note = "";

        private readonly Dictionary<Rig2DPart, Rig2DMesh> _meshes = new();
        private readonly Vector2[] _pos = new Vector2[Rig2DRig.BoneCount];
        private readonly float[] _angle = new float[Rig2DRig.BoneCount];
        private readonly float[] _rot = new float[Rig2DRig.BoneCount];
        private Rig2DClip _playing;
        private Rig2DJob _job;
        private RenderTexture _target;
        private readonly List<string> _saved = new();
        private Vector2 _scroll;
        private Vector2 _listScroll;
        private Action _next;
        private double _saveAt;
        private bool _fit;
        private int _joint = -1;
        private bool _dragging;
        private string _error;

        private static string Output
        {
            get => EditorPrefs.GetString(OutputKey, "Assets/Rig2D");
            set => EditorPrefs.SetString(OutputKey, value);
        }

        private static string Model
        {
            get => EditorPrefs.GetString(ModelKey, "sonnet");
            set => EditorPrefs.SetString(ModelKey, value);
        }

        // mở cửa sổ
        [MenuItem("VTC/2D Rig", priority = 48)]
        private static void Open() => GetWindow<Rig2DWindow>("2D Rig").minSize = new Vector2(860, 560);

        // khôi phục dữ liệu sau khi mở lại hoặc reload
        private void OnEnable()
        {
            FindSaved();
            if (!_rig) _rig = NewRig();
            Rig2DSource.Reload(_rig);
            // chờ tới lượt vẽ đầu, lúc Unity đã nạp xong asset, rồi mới mở lại nhân vật cũ
            if (_rig.parts.Count == 0) Later(Restore);
            Undo.undoRedoPerformed += Changed;
        }

        // huỷ job và dọn texture tạm
        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Changed;
            Flush();
            if (_job is { IsDone: false }) _job.Cancel();
            if (_target) DestroyImmediate(_target);
        }

        // tự lưu, theo dõi AI và chạy preview
        private void Update()
        {
            if (!EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                // rig chưa có file (làm bằng bản tool cũ): lưu luôn để không mất
                if (_rig && _rig.parts.Count > 0 && !EditorUtility.IsPersistent(_rig)) Adopt();
                if (_saveAt > 0 && EditorApplication.timeSinceStartup > _saveAt && !_dragging) Flush();
            }
            if (_job != null)
            {
                _job.Poll();
                if (_job.IsDone) FinishJob();
                Repaint();
            }
            else if (_tab == 2) Repaint();
        }

        // lưu rig đang nằm trong bộ nhớ, lỗi thì báo và bỏ qua để không lặp mỗi frame
        private void Adopt()
        {
            if (_error != null) return;
            try
            {
                Store();
            }
            catch (Exception e)
            {
                _error = e.Message;
            }
        }

        // tạo rig trống chưa lưu
        private static Rig2DRig NewRig()
        {
            var rig = CreateInstance<Rig2DRig>();
            rig.hideFlags = HideFlags.DontSave;
            Rig2DAnim.EnsureSettings(rig);
            return rig;
        }

        // bỏ lưới và anim đã tính khi dữ liệu đổi
        private void Changed()
        {
            _meshes.Clear();
            _playing = null;
            if (_rig)
            {
                Rig2DSource.Reload(_rig);
                if (EditorUtility.IsPersistent(_rig))
                {
                    EditorUtility.SetDirty(_rig);
                    _saveAt = EditorApplication.timeSinceStartup + SaveDelay;
                }
            }
            Repaint();
        }

        // vẽ toàn bộ cửa sổ
        private void OnGUI()
        {
            if (!_rig) _rig = NewRig();
            // việc đổi nhân vật hoặc đổi số part chạy ở đầu lượt vẽ để layout không lệch giữa chừng
            if (_next != null && Event.current.type == EventType.Layout)
            {
                var next = _next;
                _next = null;
                next();
            }
            var side = new Rect(0, 0, SideWidth, position.height);
            var canvas = new Rect(SideWidth, 0, position.width - SideWidth, position.height);
            GUILayout.BeginArea(side);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUIUtility.labelWidth = 110f;
            using (new EditorGUI.DisabledScope(_job != null))
            {
                DrawSource();
                if (_rig.parts.Count > 0)
                {
                    DrawAi();
                    _tab = GUILayout.Toolbar(_tab, Tabs, GUILayout.Height(24));
                    if (_tab == 0) DrawParts();
                    else if (_tab == 1) DrawJoints();
                    else DrawClips();
                    DrawExport();
                }
            }
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
            if (_job == null && DragAndDrop.paths.Length > 0) 
            {
                var paths = DragAndDrop.paths;
                AcceptDrop(() => Open(paths));
            }
            DrawCanvas(canvas);
        }

        // danh sách nhân vật đã làm, tên, nguồn và ảnh mẫu
        private void DrawSource()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"Nhân vật ({_saved.Count})", EditorStyles.boldLabel, GUILayout.MinWidth(0));
            if (GUILayout.Button("+ Mới", GUILayout.Width(60))) Later(ResetRig);
            EditorGUILayout.EndHorizontal();
            _listScroll = EditorGUILayout.BeginScrollView(_listScroll, EditorStyles.helpBox, GUILayout.Height(Mathf.Clamp(_saved.Count, 1, 5) * 21f + 8f));
            if (_saved.Count == 0) EditorGUILayout.LabelField("Chưa có. Kéo folder hoặc ảnh vào cửa sổ.", EditorStyles.miniLabel);
            foreach (var path in _saved)
            {
                var current = path == AssetDatabase.GetAssetPath(_rig);
                if (GUILayout.Toggle(current, new GUIContent(NameOf(path), path), "Button") && !current) Later(() => OpenRig(path));
            }
            EditorGUILayout.EndScrollView();

            if (_rig.parts.Count > 0)
            {
                var name = EditorGUILayout.DelayedTextField("Tên nhân vật", _name);
                if (name != _name) Later(() => Rename(name.Trim()));
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                var output = EditorGUILayout.DelayedTextField(new GUIContent("Lưu vào", "Mỗi nhân vật mới có một thư mục riêng trong đây"), Output);
                if (EditorGUI.EndChangeCheck()) Output = output;
            }
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(new GUIContent("Nguồn", "Kéo vào cửa sổ: folder part, các PNG part, một ảnh chứa nhiều part, hoặc file Spine"), new GUIContent(SourceOf(_rig)), EditorStyles.textField, GUILayout.MinWidth(0));
            if (GUILayout.Button("Folder", GUILayout.Width(50))) Browse(EditorUtility.OpenFolderPanel("Thư mục chứa part hoặc file Spine", "Assets", ""));
            if (GUILayout.Button("File", GUILayout.Width(36))) Browse(EditorUtility.OpenFilePanel("Ảnh chứa các part, hoặc Spine .json", "Assets", "png,json"));
            EditorGUILayout.EndHorizontal();
            if (_rig.parts.Count > 0)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(new GUIContent("Ảnh mẫu", "Không bắt buộc. Kéo vào ô này ảnh nhân vật đã ghép hoàn chỉnh, cùng tỉ lệ với part: tool tự dò vị trí từng part"), new GUIContent(Path.GetFileName(_rig.referenceImage)), EditorStyles.textField, GUILayout.MinWidth(0));
                if (GUILayout.Button("...", GUILayout.Width(26)))
                {
                    var path = EditorUtility.OpenFilePanel("Ảnh nhân vật đã ghép", "Assets", "png");
                    if (path.Length > 0) Later(() => SetReference(ProjectPath(path)));
                }
                if (GUILayout.Button("X", GUILayout.Width(22)))
                {
                    _rig.referenceImage = "";
                    Changed();
                }
                EditorGUILayout.EndHorizontal();
                var row = GUILayoutUtility.GetLastRect();
                if (row.Contains(Event.current.mousePosition) && DragAndDrop.paths.Length == 1 && IsPng(DragAndDrop.paths[0])) 
                {
                    var image = ProjectPath(DragAndDrop.paths[0]);
                    AcceptDrop(() => SetReference(image));
                }
                if (GUILayout.Button("Nạp lại từ nguồn (bỏ chỉnh sửa)") && EditorUtility.DisplayDialog("2D Rig", "Nạp lại sẽ mất vị trí part và khớp đã chỉnh.", "Nạp lại", "Huỷ")) Later(Reload);
            }
            if (_note.Length > 0) EditorGUILayout.HelpBox(_note, MessageType.Info);
            if (!string.IsNullOrEmpty(_error)) EditorGUILayout.HelpBox(_error, MessageType.Error);
        }

        // đường dẫn trong project nếu có, để mang sang máy khác vẫn mở được
        private static string ProjectPath(string path)
        {
            path = path.Replace('\\', '/').TrimEnd('/');
            return FileUtil.GetProjectRelativePath(path) is { Length: > 0 } relative ? relative : path;
        }

        // có phải ảnh PNG không
        private static bool IsPng(string path) => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

        // tên nhân vật từ đường dẫn file rig
        private static string NameOf(string rigPath)
        {
            var name = Path.GetFileNameWithoutExtension(rigPath);
            return name.EndsWith("_Rig") ? name[..^4] : name;
        }

        // nguồn của rig, cũng dùng để nhận ra nhân vật đã làm rồi
        private static string SourceOf(Rig2DRig rig)
        {
            if (rig.spineFile.Length > 0) return rig.spineFile;
            if (rig.sheetFile.Length > 0) return rig.sheetFile;
            return rig.sourceFiles.Count > 0 ? string.Join(", ", rig.sourceFiles) : rig.sourceFolder;
        }

        // mở đường dẫn chọn từ hộp thoại, rỗng là đã huỷ
        private void Browse(string path)
        {
            if (path.Length > 0) Later(() => Open(new[] { path }));
        }

        // đặt ảnh mẫu rồi dò lại vị trí part
        private void SetReference(string path)
        {
            _rig.referenceImage = path;
            Reload();
        }

        // để dành một việc cho đầu lượt vẽ kế tiếp
        private void Later(Action action)
        {
            _next = action;
            Repaint();
        }

        // nhận thứ đang được kéo thả tại sự kiện hiện tại
        private void AcceptDrop(Action onDrop)
        {
            var e = Event.current;
            if (e.type is not (EventType.DragUpdated or EventType.DragPerform)) return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                Later(onDrop);
            }
            e.Use();
        }

        // mở những gì kéo vào: rig đã lưu, folder, các PNG, một ảnh chứa nhiều part hoặc file Spine; lỗi thì giữ nguyên nhân vật đang mở
        private void Open(string[] dropped)
        {
            _error = null;
            try
            {
                var paths = dropped.Select(ProjectPath).Distinct().ToArray();
                var path = paths[0];
                var rig = NewRig();
                string name;
                if (paths.Length > 1)
                {
                    rig.sourceFiles = paths.Where(IsPng).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
                    if (rig.sourceFiles.Count < paths.Length) throw new InvalidOperationException("Kéo nhiều file cùng lúc thì tất cả phải là PNG.");
                    name = FolderName(Path.GetDirectoryName(path));
                }
                else if (Directory.Exists(path))
                {
                    if (Directory.GetFiles(path, "*_Rig.asset").FirstOrDefault() is { } saved && AssetDatabase.LoadAssetAtPath<Rig2DRig>(ProjectPath(saved)))
                    {
                        OpenRig(ProjectPath(saved));
                        return;
                    }
                    var spine = Directory.GetFiles(path, "*.json").Select(Rig2DSpine.FindPair).FirstOrDefault(p => p.atlas != null).json;
                    var images = Directory.GetFiles(path, "*.png");
                    if (spine != null) name = SetSpine(rig, spine);
                    else if (images.Length == 1) name = SetSheet(rig, ProjectPath(images[0]));
                    else if (images.Length == 0) throw new InvalidOperationException("Thư mục không có file PNG nào (tool không tìm trong thư mục con).");
                    else
                    {
                        rig.sourceFolder = path;
                        name = FolderName(path);
                    }
                }
                else if (path.EndsWith(".asset"))
                {
                    OpenRig(path);
                    return;
                }
                else
                {
                    var (atlas, json) = Rig2DSpine.FindPair(path);
                    if (atlas != null && json != null) name = SetSpine(rig, json);
                    else if (!IsPng(path)) throw new InvalidOperationException("Chỉ nhận folder, ảnh PNG, hoặc file Spine có đủ .json và .atlas (hoặc .atlas.txt) cùng tên.");
                    else if (path.EndsWith("_Atlas.png") && File.Exists(path[..^10] + "_Rig.asset"))
                    {
                        OpenRig(path[..^10] + "_Rig.asset");
                        return;
                    }
                    else name = SetSheet(rig, path);
                }

                // nguồn đã làm rồi thì mở lại bản đang có, không mất chỗ đã chỉnh
                var old = _saved.FirstOrDefault(p => AssetDatabase.LoadAssetAtPath<Rig2DRig>(p) is { } r && SourceOf(r) == SourceOf(rig));
                if (old != null)
                {
                    OpenRig(old);
                    _note = "Nhân vật này đã làm rồi nên mở lại bản đã lưu. Muốn đọc lại ảnh thì bấm Nạp lại từ nguồn.";
                    return;
                }
                name = FreeName(name);
                var note = Load(rig, $"{Root()}/{name}/Parts~");
                if (rig.spineFile.Length > 0) note += TakeMotion(rig, rig.spineFile);
                Flush();
                _rig = rig;
                _name = name;
                _note = note;
                Store();
                Show();
            }
            catch (Exception e)
            {
                _error = e.Message;
                if (e is not InvalidOperationException) Debug.LogException(e);
            }
        }

        // đặt nguồn là file Spine, trả tên nhân vật
        private static string SetSpine(Rig2DRig rig, string json)
        {
            rig.spineFile = ProjectPath(json);
            var name = Path.GetFileName(json);
            return name[..name.IndexOf('.')];
        }

        // đặt nguồn là một ảnh chứa nhiều part, trả tên nhân vật
        private static string SetSheet(Rig2DRig rig, string image)
        {
            rig.sheetFile = image;
            return Path.GetFileNameWithoutExtension(image);
        }

        // tên thư mục; tên chung chung như Parts thì lấy thư mục cha
        private static string FolderName(string path)
        {
            var name = Path.GetFileName(path);
            var parent = Path.GetFileName(Path.GetDirectoryName(path));
            return name.ToLowerInvariant() is "part" or "parts" or "png" or "sprite" or "sprites" or "image" or "images" && !string.IsNullOrEmpty(parent) && parent != "Assets" ? parent : name;
        }

        // tên chưa nhân vật nào dùng trong thư mục lưu
        private static string FreeName(string name)
        {
            var root = Root();
            var free = name;
            for (int i = 2; File.Exists($"{root}/{free}/{free}_Rig.asset") || Directory.Exists($"{root}/{free}/Parts~"); i++) free = $"{name}_{i}";
            return free;
        }

        // nạp part theo nguồn của rig, part tool tự cắt ghi vào cutFolder (Unity bỏ qua thư mục có ~); không có part thì báo lỗi
        private static string Load(Rig2DRig rig, string cutFolder)
        {
            string note;
            if (rig.spineFile.Length > 0)
            {
                var (atlas, json) = Rig2DSpine.FindPair(rig.spineFile);
                if (atlas == null || json == null) throw new InvalidOperationException("Không thấy file Spine: " + rig.spineFile);
                note = Rig2DSpine.Load(rig, atlas, json, cutFolder);
                rig.looseParts = false;
                return note;
            }
            if (rig.sheetFile.Length > 0)
            {
                if (!File.Exists(rig.sheetFile)) throw new InvalidOperationException("Không thấy ảnh: " + rig.sheetFile);
                if (Rig2DSource.CutSheet(rig.sheetFile, cutFolder) < 2) throw new InvalidOperationException("Ảnh này là một hình liền, tool chưa tự cắt thành part được. Cần các part rời: nhiều PNG, hoặc một ảnh có các part đặt tách nhau.");
                rig.sourceFolder = cutFolder;
            }
            else if (rig.sourceFiles.Count == 0 && !Directory.Exists(rig.sourceFolder)) throw new InvalidOperationException("Không thấy thư mục: " + rig.sourceFolder);
            note = Rig2DSource.Load(rig);
            if (rig.parts.Count == 0) throw new InvalidOperationException(note);
            rig.looseParts = note.StartsWith("Part rời");
            return note;
        }

        // lấy mọi anim gốc trong file Spine làm mẫu, trả ghi chú; không nhận ra thân thì giữ anim tool tự sinh
        private static string TakeMotion(Rig2DRig rig, string json)
        {
            var motion = Rig2DMotion.Open(json);
            if (motion.Names.Length == 0) return " File này không có animation.";
            rig.motionFile = json;
            foreach (var clip in rig.clips) clip.source = "";
            // bỏ các clip thêm từ file mẫu trước
            rig.clips.RemoveAll(c => !Rig2DAnim.Names.Contains(c.name));
            return $" Đã lấy {motion.AssignTo(rig)} anim gốc, xem ở tab Anim.";
        }

        // chọn file mẫu cho nhân vật đang mở
        private void SetMotion(string path)
        {
            _error = null;
            try
            {
                var json = path.EndsWith(".json") ? path : Rig2DSpine.FindPair(path).json;
                if (json == null) throw new InvalidOperationException("Anim gốc phải lấy từ file Spine .json.");
                Undo.RegisterCompleteObjectUndo(_rig, "Lấy anim gốc");
                _note = TakeMotion(_rig, ProjectPath(json)).Trim();
                _clip = 0;
            }
            catch (Exception e)
            {
                _error = e.Message;
                if (e is not InvalidOperationException) Debug.LogException(e);
            }
            Changed();
        }

        // đọc lại nguồn của nhân vật đang mở, bỏ các chỉnh sửa
        private void Reload()
        {
            _error = null;
            try
            {
                Undo.RegisterCompleteObjectUndo(_rig, "Nạp lại part");
                _note = Load(_rig, Folder() + "/Parts~");
            }
            catch (Exception e)
            {
                _error = e.Message;
                if (e is not InvalidOperationException) Debug.LogException(e);
            }
            Show();
        }

        // bắt đầu nhân vật mới, nhân vật đang mở vẫn nằm trong danh sách
        private void ResetRig()
        {
            Flush();
            _rig = NewRig();
            _note = "";
            _error = null;
            Show();
        }

        // mở một nhân vật đã lưu
        private void OpenRig(string path)
        {
            var rig = AssetDatabase.LoadAssetAtPath<Rig2DRig>(path);
            if (!rig)
            {
                _error = "Không mở được " + path;
                return;
            }
            Flush();
            _rig = rig;
            _name = NameOf(path);
            _note = "";
            _error = null;
            Rig2DAnim.EnsureSettings(rig);
            Rig2DSource.Reload(rig);
            if (rig.parts.Count > 0 && rig.parts.TrueForAll(p => !p.Tex)) _error = "Không thấy ảnh part, nguồn đã bị dời hoặc xoá: " + SourceOf(rig);
            EditorUserSettings.SetConfigValue(LastKey, path);
            Show();
        }

        // hiện nhân vật vừa đổi: bỏ lựa chọn cũ và canh khung
        private void Show()
        {
            _part = -1;
            _joint = -1;
            _meshes.Clear();
            _playing = null;
            _fit = true;
            if (EditorUtility.IsPersistent(_rig)) Changed();
            Repaint();
        }

        // mở lại nhân vật làm gần nhất khi cửa sổ vừa bật
        private void Restore()
        {
            if (_rig.parts.Count > 0) return;
            var last = EditorUserSettings.GetConfigValue(LastKey);
            var path = _saved.Contains(last) ? last : _saved.FirstOrDefault();
            if (path != null) OpenRig(path);
        }

        // tìm mọi nhân vật đã lưu trong project
        private void FindSaved()
        {
            _saved.Clear();
            _saved.AddRange(AssetDatabase.FindAssets("t:Rig2DRig").Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(NameOf, StringComparer.OrdinalIgnoreCase));
        }

        // cập nhật danh sách khi file trong project đổi
        private void OnProjectChange()
        {
            FindSaved();
            Repaint();
        }

        // đổi tên nhân vật kèm thư mục và các file đã xuất, giữ nguyên GUID
        private void Rename(string name)
        {
            _error = null;
            if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                _error = "Tên nhân vật trống hoặc có ký tự không hợp lệ.";
                return;
            }
            Flush();
            var old = NameOf(AssetDatabase.GetAssetPath(_rig));
            var folder = Folder();
            if (Path.GetFileName(folder) == old)
            {
                var target = folder[..^old.Length] + name;
                var fail = Directory.Exists(target) && !string.Equals(target, folder, StringComparison.OrdinalIgnoreCase) ? "Đã có thư mục " + target : AssetDatabase.MoveAsset(folder, target);
                if (!string.IsNullOrEmpty(fail))
                {
                    _error = fail;
                    return;
                }
                string Moved(string path) => path == folder || path.StartsWith(folder + "/") ? target + path[folder.Length..] : path;
                _rig.sourceFolder = Moved(_rig.sourceFolder);
                _rig.referenceImage = Moved(_rig.referenceImage);
                _rig.spineFile = Moved(_rig.spineFile);
                _rig.motionFile = Moved(_rig.motionFile);
                _rig.sheetFile = Moved(_rig.sheetFile);
                _rig.sourceFiles = _rig.sourceFiles.Select(Moved).ToList();
                foreach (var part in _rig.parts) part.file = Moved(part.file);
                folder = target;
            }
            foreach (var file in Directory.GetFiles(folder))
            {
                var tail = Path.GetFileName(file);
                if (!tail.StartsWith(old + "_") && !tail.StartsWith(old + ".") || tail.EndsWith(".meta")) continue;
                tail = tail[old.Length..];
                // chỉ đổi file do tool tạo, không đụng ảnh nguồn để chung thư mục
                if (tail is not ("_Rig.asset" or "_Atlas.png" or ".controller" or ".prefab") && !(tail.EndsWith(".anim") && _rig.clips.Exists(c => tail == $"_{c.name}.anim"))) continue;
                var fail = AssetDatabase.RenameAsset(ProjectPath(file), name + Path.GetFileNameWithoutExtension(tail == ".controller" || tail == ".prefab" ? "" : tail));
                if (fail.Length > 0) _error = fail;
            }
            _name = NameOf(AssetDatabase.GetAssetPath(_rig));
            EditorUserSettings.SetConfigValue(LastKey, AssetDatabase.GetAssetPath(_rig));
            FindSaved();
            Changed();
        }

        // nút nhờ AI phân loại và đặt khớp
        private void DrawAi()
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("AI nhận diện part + đặt khớp", GUILayout.Height(24)) && _rig.parts.TrueForAll(p => p.Tex))
            {
                _error = null;
                _job = new Rig2DJob(_rig, Model, _rig.looseParts);
            }
            var model = EditorGUILayout.DelayedTextField(Model, GUILayout.Width(70), GUILayout.Height(24));
            if (model != Model && System.Text.RegularExpressions.Regex.IsMatch(model, @"^[\w.\-\[\]]+$")) Model = model;
            EditorGUILayout.EndHorizontal();
            EditorGUI.BeginChangeCheck();
            var loose = EditorGUILayout.ToggleLeft("Cho AI dời vị trí part", _rig.looseParts);
            if (!EditorGUI.EndChangeCheck()) return;
            Undo.RecordObject(_rig, "Cho AI dời part");
            _rig.looseParts = loose;
            Changed();
        }

        // nhận kết quả AI
        private void FinishJob()
        {
            var job = _job;
            _job = null;
            _error = job.Error;
            if (_error != null) return;
            Undo.RegisterCompleteObjectUndo(_rig, "AI đặt khớp");
            try
            {
                _note = job.Apply(_rig);
                _tab = 1;
            }
            catch (Exception e)
            {
                _error = e.Message;
            }
            Changed();
        }

        // danh sách part và thông số part đang chọn
        private void DrawParts()
        {
            EditorGUILayout.HelpBox("Kéo part trên khung để ghép. Phím mũi tên: dịch 1px. Lăn chuột: zoom, chuột giữa: dời khung.", MessageType.None);
            EditorGUI.BeginChangeCheck();
            Undo.RecordObject(_rig, "Sửa part");
            var toggled = false;
            for (int i = 0; i < _rig.parts.Count; i++)
            {
                var part = _rig.parts[i];
                EditorGUILayout.BeginHorizontal();
                part.use = EditorGUILayout.Toggle(part.use, GUILayout.Width(16));
                if (GUILayout.Toggle(_part == i, part.Tex ? part.name : part.name + " (thiếu file)", "Button", GUILayout.Width(110)) && _part != i)
                {
                    _part = i;
                    toggled = true;
                }
                part.role = (Rig2DRole)EditorGUILayout.EnumPopup(part.role, GUILayout.MinWidth(0));
                if (part.role == Rig2DRole.Extra) part.bone = (Rig2DBone)EditorGUILayout.EnumPopup(part.bone, GUILayout.MinWidth(0));
                part.order = EditorGUILayout.IntField(part.order, GUILayout.Width(32));
                EditorGUILayout.EndHorizontal();
            }
            if (EditorGUI.EndChangeCheck() && !toggled) Changed();

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(_part < 0 || _part >= _rig.parts.Count))
            {
                if (GUILayout.Button(new GUIContent("Nhân đôi part", "Dùng khi hai tay hoặc hai chân chung một ảnh"))) Duplicate();
            }
            if (GUILayout.Button("Đặt lại khớp theo part"))
            {
                Undo.RegisterCompleteObjectUndo(_rig, "Đặt lại khớp");
                Rig2DSource.PlaceJoints(_rig);
                Changed();
            }
            EditorGUILayout.EndHorizontal();
        }

        // tạo bản sao dùng chung ảnh
        private void Duplicate()
        {
            Undo.RegisterCompleteObjectUndo(_rig, "Nhân đôi part");
            var src = _rig.parts[_part];
            var name = src.name + "_2";
            while (_rig.parts.Exists(p => p.name == name)) name += "_2";
            _rig.parts.Add(new Rig2DPart { name = name, file = src.file, role = src.role, bone = src.bone, order = src.order - 1, center = src.center + new Vector2(20f, 0f) });
            _part = _rig.parts.Count - 1;
            Changed();
        }

        // hướng nhìn và hướng dẫn kéo khớp
        private void DrawJoints()
        {
            EditorGUILayout.HelpBox("Kéo chấm tròn vào đúng khớp: vai, khuỷu, cổ tay, hông, gối, cổ chân. Giữ Shift để kéo cả các khớp con.", MessageType.None);
            EditorGUI.BeginChangeCheck();
            Undo.RecordObject(_rig, "Sửa rig");
            _rig.facingRight = EditorGUILayout.Popup("Nhìn về", _rig.facingRight ? 0 : 1, new[] { "Phải", "Trái" }) == 0;
            if (EditorGUI.EndChangeCheck()) Changed();
        }

        // bật tắt và chỉnh từng animation
        private void DrawClips()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(new GUIContent("Anim gốc từ", "Kéo vào ô này file Spine .json, có thể của nhân vật khác, để lấy chuyển động làm mẫu"), new GUIContent(_rig.motionFile), EditorStyles.textField, GUILayout.MinWidth(0));
            if (GUILayout.Button("...", GUILayout.Width(26)))
            {
                var path = EditorUtility.OpenFilePanel("Spine skeleton (.json)", "Assets", "json");
                if (path.Length > 0) Later(() => SetMotion(path));
            }
            EditorGUILayout.EndHorizontal();
            if (GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition) && DragAndDrop.paths.Length == 1)
            {
                var file = DragAndDrop.paths[0];
                AcceptDrop(() => SetMotion(file));
            }
            var motion = _rig.motionFile.Length > 0 ? _rig.motionFile : _rig.spineFile;
            if (motion.Length > 0 && GUILayout.Button("Lấy lại mọi anim gốc") && (_rig.motionFile.Length == 0 || EditorUtility.DisplayDialog("2D Rig", "Lấy lại sẽ đặt lại biên độ, tốc độ của các clip.", "Lấy lại", "Huỷ"))) Later(() => SetMotion(motion));
            var names = _rig.motionFile.Length > 0 && File.Exists(_rig.motionFile) ? Rig2DMotion.Open(_rig.motionFile).Names : Array.Empty<string>();
            EditorGUI.BeginChangeCheck();
            Undo.RecordObject(_rig, "Sửa anim");
            for (int i = 0; i < _rig.clips.Count; i++)
            {
                var c = _rig.clips[i];
                EditorGUILayout.BeginHorizontal();
                c.use = EditorGUILayout.Toggle(c.use, GUILayout.Width(16));
                if (GUILayout.Toggle(_clip == i, c.name, "Button")) _clip = i;
                EditorGUILayout.EndHorizontal();
            }
            _clip = Mathf.Clamp(_clip, 0, _rig.clips.Count - 1);
            var clip = _rig.clips[_clip];
            EditorGUILayout.Space(4);
            if (names.Length > 0)
            {
                // clip thêm từ file mẫu không có bản tool tự sinh
                var own = Rig2DAnim.Names.Contains(clip.name);
                var options = own ? names.Prepend("Tool tự sinh").ToArray() : names;
                var at = EditorGUILayout.Popup("Chuyển động", clip.source.Length == 0 ? 0 : Array.IndexOf(options, clip.source), options);
                if (at >= 0) clip.source = own && at == 0 ? "" : options[at];
                if (clip.source.Length > 0) clip.loop = EditorGUILayout.Toggle("Lặp", clip.loop);
            }
            using (new EditorGUI.DisabledScope(clip.name == "Die")) clip.amplitude = EditorGUILayout.Slider("Biên độ", clip.amplitude, 0.2f, 1.6f);
            clip.speed = EditorGUILayout.Slider("Tốc độ", clip.speed, 0.3f, 2.5f);
            if (clip.name == "Attack" && clip.source.Length == 0) _rig.attackWithLeft = EditorGUILayout.Popup("Tay đánh", _rig.attackWithLeft ? 0 : 1, new[] { "L (gần)", "R (xa)" }) == 0;
            if (EditorGUI.EndChangeCheck()) Changed();
        }

        // thư mục xuất và nút xuất
        private void DrawExport()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Xuất vào", Folder(), EditorStyles.miniLabel);
            EditorGUI.BeginChangeCheck();
            var ppu = EditorGUILayout.FloatField("Pixels Per Unit", _rig.pixelsPerUnit);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_rig, "Đổi PPU");
                _rig.pixelsPerUnit = Mathf.Max(1f, ppu);
                Changed();
            }
            if (GUILayout.Button("Xuất prefab + anim", GUILayout.Height(28))) Try(Export);
            EditorGUILayout.LabelField("Mọi chỉnh sửa được tự lưu.", EditorStyles.centeredGreyMiniLabel);
        }

        // chạy một việc, lỗi thì hiện lên cửa sổ
        private void Try(Action action)
        {
            _error = null;
            try
            {
                action();
            }
            catch (Exception e)
            {
                _error = e.Message;
                Debug.LogException(e);
            }
            GUIUtility.ExitGUI();
        }

        // thư mục chứa mọi nhân vật mới
        private static string Root()
        {
            var root = Output.Trim().TrimEnd('/');
            if (root != "Assets" && !root.StartsWith("Assets/") || root.Contains("..")) throw new InvalidOperationException("Thư mục lưu phải nằm trong Assets.");
            return root;
        }

        // thư mục của nhân vật đang mở
        private string Folder() => EditorUtility.IsPersistent(_rig) ? Path.GetDirectoryName(AssetDatabase.GetAssetPath(_rig)).Replace('\\', '/') : $"{Root()}/{_name}";

        // ghi rig mới thành asset để nó nằm trong danh sách
        private void Store()
        {
            _name = FreeRigName(_name);
            var folder = Folder();
            var path = $"{folder}/{_name}_Rig.asset";
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            _rig.hideFlags = HideFlags.None;
            AssetDatabase.CreateAsset(_rig, path);
            EditorUserSettings.SetConfigValue(LastKey, path);
            FindSaved();
        }

        // tên chưa có file rig, dùng ngay trước khi ghi
        private static string FreeRigName(string name)
        {
            var root = Root();
            var free = name;
            for (int i = 2; File.Exists($"{root}/{free}/{free}_Rig.asset"); i++) free = $"{name}_{i}";
            return free;
        }

        // ghi ngay thay đổi chưa lưu xuống đĩa
        private void Flush()
        {
            _saveAt = 0;
            if (_rig && EditorUtility.IsPersistent(_rig)) AssetDatabase.SaveAssetIfDirty(_rig);
        }

        // xuất prefab, hỏi trước khi ghi đè clip đã có
        private void Export()
        {
            var folder = Folder();
            var overwrite = true;
            if (_rig.clips.Any(c => c.use && File.Exists($"{folder}/{_name.Trim()}_{c.name}.anim")))
            {
                var choice = EditorUtility.DisplayDialogComplex("2D Rig", "Đã có animation của nhân vật này. Ghi đè sẽ mất keyframe bạn sửa tay.", "Ghi đè", "Huỷ", "Giữ anim cũ");
                if (choice == 1) return;
                overwrite = choice == 0;
            }
            Flush();
            var prefab = Rig2DBuilder.Build(_rig, _name.Trim(), folder, overwrite);
            AssetDatabase.SaveAssets();
            _note = $"Đã xuất vào {folder}";
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
        }

        // canh khung vừa nhân vật
        private void Fit()
        {
            _fit = false;
            var b = _rig.Bounds();
            _pan = b.center;
            _zoom = Mathf.Min((position.width - SideWidth) / b.width, position.height / b.height) * 0.7f;
        }

        // vẽ nhân vật, xương và nhận thao tác chuột
        private void DrawCanvas(Rect area)
        {
            if (area.width < 10f || area.height < 10f) return;
            if (_fit) Fit();
            var view = new Rect(_pan - area.size / _zoom / 2f, area.size / _zoom);
            if (Event.current.type == EventType.Repaint)
            {
                Rig2DClip clip = null;
                if (_tab == 2 && _rig.parts.Count > 0)
                {
                    _clip = Mathf.Clamp(_clip, 0, _rig.clips.Count - 1);
                    if (_playing == null || _playing.Name != _rig.clips[_clip].name) _playing = Play(_rig.clips[_clip]);
                    clip = _playing;
                }
                // clip không lặp thì nghỉ 0.5s rồi phát lại
                var time = clip == null ? 0f : Mathf.Repeat((float)EditorApplication.timeSinceStartup, clip.Loop ? clip.Length : clip.Length + 0.5f);
                var scale = EditorGUIUtility.pixelsPerPoint;
                int w = Mathf.CeilToInt(area.width * scale), h = Mathf.CeilToInt(area.height * scale);
                if (!_target || _target.width != w || _target.height != h)
                {
                    if (_target) DestroyImmediate(_target);
                    _target = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { hideFlags = HideFlags.HideAndDontSave };
                }
                Rig2DPreview.Render(_rig, _meshes, clip, time, _target, view, Background);
                GUI.DrawTexture(area, _target, ScaleMode.StretchToFill, false);
            }
            GUI.BeginClip(area);
            Vector2 ToGui(Vector2 p) => new((p.x - view.xMin) * _zoom, (view.yMax - p.y) * _zoom);
            if (_rig.parts.Count == 0) GUI.Label(new Rect(20, 20, area.width - 40, 60), "Kéo từ Project vào đây: folder chứa các PNG part, chọn nhiều PNG, một ảnh chứa nhiều part, hoặc file Spine.\nTên file nên có head, body, arm_l, arm_r, leg_l, leg_r... để nhận tự động.", new GUIStyle(EditorStyles.whiteLabel) { wordWrap = true });
            else
            {
                if (_tab == 0) DrawPartFrame(ToGui);
                else if (_tab == 1) DrawBones(ToGui);
                if (_job == null) HandleMouse(area, view, ToGui);
            }
            if (_job != null) DrawBusy(area);
            GUI.EndClip();
        }

        // tính clip để xem thử; lỗi thì báo và cho đứng yên
        private Rig2DClip Play(Rig2DClipSetting setting)
        {
            try
            {
                return Rig2DAnim.Build(_rig, setting);
            }
            catch (Exception e)
            {
                _error = e.Message;
                return Rig2DClip.Still(setting.name);
            }
        }

        // thông báo AI đang chạy kèm nút huỷ
        private void DrawBusy(Rect area)
        {
            var box = new Rect(area.width / 2f - 140f, 16f, 280f, 50f);
            GUI.Box(box, $"AI đang xem ảnh... {EditorApplication.timeSinceStartup - _job.StartTime:0}s", EditorStyles.helpBox);
            if (GUI.Button(new Rect(box.x + 190f, box.y + 14f, 80f, 22f), "Huỷ")) _job.Cancel();
        }

        // viền part đang chọn
        private void DrawPartFrame(Func<Vector2, Vector2> toGui)
        {
            if (_part < 0 || _part >= _rig.parts.Count) return;
            var r = _rig.parts[_part].Rect;
            Handles.color = Color.yellow;
            Handles.DrawAAPolyLine(2f, toGui(r.min), toGui(new Vector2(r.xMin, r.yMax)), toGui(r.max), toGui(new Vector2(r.xMax, r.yMin)), toGui(r.min));
        }

        // vẽ xương và chấm khớp
        private void DrawBones(Func<Vector2, Vector2> toGui)
        {
            _rig.Solve(_rot, Vector2.zero, _pos, _angle);
            for (int b = 0; b < _pos.Length; b++)
            {
                var name = ((Rig2DBone)b).ToString();
                Handles.color = name.EndsWith("L") ? new Color(0.4f, 0.9f, 1f) : name.EndsWith("R") ? new Color(1f, 0.6f, 0.4f) : new Color(0.6f, 1f, 0.5f);
                var at = toGui(_pos[b]);
                Handles.DrawAAPolyLine(3f, at, toGui(_rig.Tip(b)));
                Handles.DrawSolidDisc(at, Vector3.forward, b == _joint ? HandleRadius : HandleRadius * 0.65f);
                GUI.Label(new Rect(at.x + 9f, at.y - 9f, 90f, 18f), name, EditorStyles.whiteMiniLabel);
            }
        }

        // kéo part hoặc khớp, zoom và dời khung
        private void HandleMouse(Rect area, Rect view, Func<Vector2, Vector2> toGui)
        {
            var e = Event.current;
            var inside = new Rect(Vector2.zero, area.size).Contains(e.mousePosition);
            var world = new Vector2(view.xMin + e.mousePosition.x / _zoom, view.yMax - e.mousePosition.y / _zoom);
            switch (e.type)
            {
                case EventType.ScrollWheel when inside:
                    _zoom = Mathf.Clamp(_zoom * (1f - e.delta.y * 0.04f), 0.02f, 20f);
                    break;
                case EventType.MouseDown when inside && e.button == 0:
                    GUI.FocusControl(null);
                    if (_tab == 0) _part = Pick(world);
                    if (_tab == 1) _joint = Enumerable.Range(0, Rig2DRig.BoneCount).Where(b => (toGui(_rig.joints[b]) - e.mousePosition).magnitude < HandleRadius * 1.6f).OrderBy(b => (toGui(_rig.joints[b]) - e.mousePosition).magnitude).DefaultIfEmpty(-1).First();
                    _dragging = _tab == 0 && _part >= 0 || _tab == 1 && _joint >= 0;
                    if (_dragging) Undo.RegisterCompleteObjectUndo(_rig, "Kéo");
                    break;
                case EventType.MouseDrag when e.button == 2:
                    _pan -= new Vector2(e.delta.x, -e.delta.y) / _zoom;
                    break;
                case EventType.MouseDrag when _dragging:
                    Drag(new Vector2(e.delta.x, -e.delta.y) / _zoom, e.shift);
                    break;
                case EventType.MouseUp:
                    _dragging = false;
                    return;
                case EventType.KeyDown when _tab == 0 && _part >= 0 && _part < _rig.parts.Count && !EditorGUIUtility.editingTextField && Arrow(e.keyCode) is var step && step != Vector2.zero:
                    Undo.RecordObject(_rig, "Dịch part");
                    _rig.parts[_part].center += step;
                    Changed();
                    break;
                default:
                    return;
            }
            e.Use();
            Repaint();
        }

        // hướng dịch theo phím mũi tên
        private static Vector2 Arrow(KeyCode key) => key switch
        {
            KeyCode.LeftArrow => Vector2.left,
            KeyCode.RightArrow => Vector2.right,
            KeyCode.UpArrow => Vector2.up,
            KeyCode.DownArrow => Vector2.down,
            _ => Vector2.zero
        };

        // dời part hoặc khớp đang chọn, withChildren kéo theo khớp con
        private void Drag(Vector2 delta, bool withChildren)
        {
            if (_tab == 0) _rig.parts[_part].center += delta;
            else
            {
                for (int b = _joint; b < Rig2DRig.BoneCount; b++)
                {
                    if (b == _joint || withChildren && IsChild(b, _joint)) _rig.joints[b] += delta;
                }
            }
            Changed();
        }

        // xương có nằm dưới xương cha không
        private static bool IsChild(int bone, int parent)
        {
            for (int p = Rig2DRig.Parent(bone); p >= 0; p = Rig2DRig.Parent(p))
            {
                if (p == parent) return true;
            }
            return false;
        }

        // part trên cùng có pixel dưới con trỏ
        private int Pick(Vector2 world)
        {
            foreach (var part in _rig.parts.OrderByDescending(p => p.order))
            {
                if (!part.use || !part.Tex || !part.Rect.Contains(world)) continue;
                var p = world - part.Rect.min;
                if (part.Tex.GetPixel((int)p.x, (int)p.y).a > 0.1f) return _rig.parts.IndexOf(part);
            }
            return -1;
        }
    }
}
