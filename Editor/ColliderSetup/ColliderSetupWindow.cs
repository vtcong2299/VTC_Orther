#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vtcong.ColliderSetup
{
    // Setup map: mesh collider đắt hơn primitive nhiều, mà đa số prop trên map là hộp hoặc trụ.
    // Tool đoán hình dạng từ mesh rồi gán Box/Capsule, chỉ vật thể quá đặc thù mới để mesh collider
    // và chỉ khi allowMeshCollider bật (tắt thì những obj đó rơi về Box).
    //
    // Chế độ prefab: obj trùng mesh + material được gom thành một prefab trong folder khai báo,
    // collider nằm trong prefab, obj trên scene nối lại thành instance. Obj vốn đã là instance thì
    // collider đi thẳng vào prefab gốc của nó chứ không gắn lên scene.
    public class ColliderSetupWindow : OdinEditorWindow
    {
        private const string ScopeGroup = "Phạm vi";
        private const string RuleGroup = "Luật";
        private const string PrefabGroup = "Prefab";
        private const string ThresholdGroup = "Ngưỡng đoán hình";
        private const string WallGroup = "Wall bao quanh obj";
        private const string ForceGroup = "Ép thủ công cho obj đang chọn";

        private enum Kind { Box, Capsule, Mesh, Skip, ConvexMesh }

        private enum RoundFallback { Mesh, Box, ConvexMesh }

        private enum Scope { Selection, ActiveScene }

        private enum WallShape { Auto, Box, Circle }

        private const string UndoName = "Collider Setup";

        // SerializeField để cài đặt không bị reset mỗi lần recompile
        [FoldoutGroup(ScopeGroup), LabelText("Chạy trên")]
        [SerializeField] private Scope scope = Scope.Selection;

        [FoldoutGroup(ScopeGroup), LabelText("Gồm cả obj tắt")]
        [SerializeField] private bool includeInactive = true;

        // cỏ, đá vụn, decal: cạnh lớn nhất (đã nhân scale) nhỏ hơn ngần này thì không gắn collider
        [FoldoutGroup(ScopeGroup), LabelText("Bỏ qua vật nhỏ hơn (0 = tắt)"), MinValue(0f)]
        [SerializeField] private float minObjectSize;

        [FoldoutGroup(ScopeGroup), LabelText("Bỏ qua layer")]
        [SerializeField] private LayerMask skipLayers;

        [FoldoutGroup(ScopeGroup), LabelText("Bỏ qua tên chứa (cách nhau dấu phẩy)")]
        [SerializeField] private string skipNames = "";

        [FoldoutGroup(ScopeGroup), LabelText("Preview vẽ khung trong Scene")]
        [SerializeField] private bool drawPreview = true;

        // Preview/Apply/Force phải đi theo MeshFilter vì chúng cần mesh để đoán hình. Riêng Clear thì
        // không: đi theo MeshFilter là bỏ sót collider nằm trên obj rỗng (vùng trigger, tường chắn vô
        // hình, chính mấy obj _Walls tool này tạo ra) — vốn chiếm đa số collider dựng tay trên map.
        [FoldoutGroup(ScopeGroup), LabelText("Clear: quét cả obj không có mesh")]
        [InfoBox("Clear sẽ xoá MỌI collider trong phạm vi, kể cả obj không có MeshRenderer.",
            InfoMessageType.Info, VisibleIf = nameof(clearEveryCollider))]
        [SerializeField] private bool clearEveryCollider = true;

        // Loại nào tắt thì Analyze bỏ hẳn nhánh xét của loại đó, nên ngưỡng của nó cũng ngừng ảnh
        // hưởng tới kết quả — chỉnh thoải mái mà không đụng gì tới các loại đang bật.
        [FoldoutGroup(RuleGroup), LabelText("Cho phép Box Collider")]
        [InfoBox("Tắt hết cả ba loại thì Apply sẽ không gắn collider nào.", InfoMessageType.Warning,
            VisibleIf = nameof(NoColliderKind))]
        [SerializeField] private bool allowBoxCollider = true;

        [FoldoutGroup(RuleGroup), LabelText("Cho phép Capsule Collider")]
        [SerializeField] private bool allowCapsuleCollider = true;

        [FoldoutGroup(RuleGroup), LabelText("Cho phép Mesh Collider")]
        [SerializeField] private bool allowMeshCollider = true;

        [FoldoutGroup(RuleGroup), LabelText("Convex"), Indent, EnableIf(nameof(allowMeshCollider))]
        [InfoBox("Đang tắt: obj hình đặc thù sẽ rơi về loại khác đang bật.", InfoMessageType.Info,
            VisibleIf = nameof(MeshColliderOff))]
        [SerializeField] private bool convexMesh;

        // trụ thấp/bệ tròn/bàn tròn: tiết diện tròn nhưng capsule không ôm vừa (đầu trụ phẳng)
        [FoldoutGroup(RuleGroup), LabelText("Trụ không vừa Capsule thành")]
        [SerializeField] private RoundFallback roundFallback = RoundFallback.Mesh;

        // mesh hở (thiếu đáy, chỉ có mặt trước) làm thể tích tính sai nên đoán sai loại
        [FoldoutGroup(RuleGroup), LabelText("Mesh hở thành Box")]
        [SerializeField] private bool openMeshAsBox = true;

        [FoldoutGroup(RuleGroup), LabelText("Ghi đè collider cũ")]
        [SerializeField] private bool replaceExisting = true;

        [FoldoutGroup(RuleGroup), LabelText("Giữ lại trigger"), Indent, EnableIf(nameof(replaceExisting))]
        [SerializeField] private bool keepTriggers = true;

        [FoldoutGroup(PrefabGroup), LabelText("Gom obj giống nhau")]
        [SerializeField] private bool usePrefab;

        [FoldoutGroup(PrefabGroup), LabelText("Folder prefab"), Indent, EnableIf(nameof(usePrefab))]
        [InfoBox("Kéo một folder trong Project vào ô Folder prefab.", InfoMessageType.Warning,
            VisibleIf = nameof(MissingFolder))]
        [SerializeField] private DefaultAsset prefabFolder;

        // obj độc nhất mà cũng tạo prefab thì folder ngập rác, mặc định phải trùng từ 2 cái trở lên
        [FoldoutGroup(PrefabGroup), LabelText("Tạo prefab mới từ (obj)"), Indent, EnableIf(nameof(usePrefab))]
        [MinValue(1)]
        [SerializeField] private int minGroupSize = 2;

        // nhiều map cùng model nhưng mỗi map một prefab riêng: gom hết về một prefab chuẩn
        [FoldoutGroup(PrefabGroup), LabelText("Gom cả prefab trùng model"), Indent, EnableIf(nameof(usePrefab))]
        [InfoBox("$" + nameof(PrefabNote), InfoMessageType.Warning, VisibleIf = nameof(ShowPrefabNote))]
        [SerializeField] private bool mergeSamePrefabs = true;

        // mesh đặc gần bằng hộp bao thì là hộp; trụ nằm quanh 0.785, cầu quanh 0.524.
        // Ngưỡng bị khoá theo bool của chính loại đó: loại tắt thì ngưỡng không còn tác dụng gì.
        [FoldoutGroup(ThresholdGroup), LabelText("Đặc >= (Box)"), PropertyRange(0.5f, 1f)]
        [EnableIf(nameof(allowBoxCollider))]
        [SerializeField] private float boxFill = 0.85f;

        [FoldoutGroup(ThresholdGroup), LabelText("Đặc >= (Capsule)"), PropertyRange(0.1f, 0.9f)]
        [EnableIf(nameof(allowCapsuleCollider))]
        [SerializeField] private float capsuleMinFill = 0.4f;

        // độ đặc phải bám sát giá trị lý thuyết của capsule; nới rộng ra là hộp vuông cũng lọt vào Capsule
        [FoldoutGroup(ThresholdGroup), LabelText("Lệch độ đặc tối đa (Capsule)"), PropertyRange(0.02f, 0.3f)]
        [EnableIf(nameof(allowCapsuleCollider))]
        [SerializeField] private float capsuleFillTolerance = 0.1f;

        // hai cạnh đáy lệch nhau dưới ngần này mới coi là tiết diện tròn
        [FoldoutGroup(ThresholdGroup), LabelText("Lệch đáy tối đa"), PropertyRange(0f, 0.5f)]
        [EnableIf(nameof(allowCapsuleCollider))]
        [SerializeField] private float roundTolerance = 0.2f;

        // mỏng như tường/sàn/tấm ván thì thể tích ~0, đo fill vô nghĩa, cứ Box
        [FoldoutGroup(ThresholdGroup), LabelText("Coi là mỏng <="), PropertyRange(0.01f, 0.3f)]
        [SerializeField] private float flatRatio = 0.05f;

        [FoldoutGroup(WallGroup), LabelText("Hình khung")]
        [SerializeField] private WallShape wallShape = WallShape.Auto;

        // vòng tròn ghép từ ngần này đoạn box, nhiều đoạn thì bám rìa sát hơn
        [FoldoutGroup(WallGroup), LabelText("Số đoạn vòng"), Indent, PropertyRange(6, 64)]
        [EnableIf(nameof(RoundWallEnabled))]
        [SerializeField] private int wallSegments = 16;

        // 0 = lấy đúng chiều cao obj
        [FoldoutGroup(WallGroup), LabelText("Chiều cao (0 = theo obj)")]
        [SerializeField] private float wallHeight;

        [FoldoutGroup(WallGroup), LabelText("Độ dày"), MinValue(0.01f)]
        [SerializeField] private float wallThickness = 0.5f;

        [FoldoutGroup(WallGroup), LabelText("Nới ra")]
        [SerializeField] private float wallPadding;

        [FoldoutGroup(WallGroup), LabelText("Có sàn")]
        [SerializeField] private bool wallFloor;

        [FoldoutGroup(WallGroup), LabelText("Có trần")]
        [SerializeField] private bool wallCeiling;

        [FoldoutGroup(WallGroup), LabelText("Là trigger")]
        [SerializeField] private bool wallTrigger;

        [FoldoutGroup(WallGroup), LabelText("Layer"), ValueDropdown(nameof(LayerOptions))]
        [SerializeField] private int wallLayer;

        // nhiều obj đang chọn: một khung bao hết, hay mỗi obj một khung
        [FoldoutGroup(WallGroup), LabelText("Gộp chung 1 khung")]
        [SerializeField] private bool combineSelection;

        private string report = "";
        // số khung wall bị parent làm méo, đếm lại để report nói ra
        private int skewed;
        // obj theo từng loại collider mà Analyze chốt, để bấm một phát chọn hết ra soát lại
        private readonly List<GameObject> boxColliderObjects = new();
        private readonly List<GameObject> capsuleColliderObjects = new();
        private readonly List<GameObject> meshColliderObjects = new();
        private readonly List<GameObject> directObjects = new();
        private readonly List<string> orphanPrefabs = new();
        private readonly List<string> problemPrefabs = new();
        // id cục bộ cho mesh/material thay cho GetInstanceID (đã deprecated ở Unity 6)
        private readonly Dictionary<Object, int> keyIds = new();
        // cùng mesh luôn ra cùng loại: map nhiều prop lặp lại chỉ tính thể tích một lần mỗi mesh
        private readonly Dictionary<Mesh, Kind> analysisCache = new();
        // obj bị bộ lọc phạm vi loại ra ở lần quét gần nhất (LOD phụ, vật nhỏ, layer, tên)
        private int lodSkipped, filteredOut;
        // kết quả Preview để vẽ khung collider dự kiến trong Scene view
        private readonly List<(MeshFilter filter, Kind kind)> previewItems = new();

        [MenuItem("VTC/Collider Setup", priority = 65)]
        private static void Open()
        {
            ColliderSetupWindow window = GetWindow<ColliderSetupWindow>("Collider Setup");
            window.minSize = new Vector2(360f, 600f);
        }

        #region GUI

        private bool MeshColliderOff => !allowMeshCollider;

        private bool NoColliderKind => !allowBoxCollider && !allowCapsuleCollider && !allowMeshCollider;

        private bool RoundWallEnabled => wallShape != WallShape.Box;

        private bool MissingFolder => usePrefab && string.IsNullOrEmpty(FolderPath());

        private bool ShowPrefabNote => usePrefab && !MissingFolder;

        private string PrefabNote => mergeSamePrefabs
            ? $"Prefab mới lưu vào {FolderPath()}.\n" +
              "Nhiều prefab khác nhau cùng mesh + material sẽ bị gom về một prefab chuẩn, " +
              "instance trên scene này nối lại hết vào đó.\n" +
              "Instance ở SCENE KHÁC vẫn trỏ prefab cũ. Sửa prefab asset không undo được bằng Ctrl+Z."
            : $"Prefab mới lưu vào {FolderPath()}.\n" +
              "Obj đã là prefab instance: collider ghi thẳng vào prefab gốc, không đụng scene.\n" +
              "Sửa prefab asset KHÔNG undo được bằng Ctrl+Z.";

        private static IEnumerable<ValueDropdownItem<int>> LayerOptions()
        {
            for (int i = 0; i < 32; i++)
            {
                string name = LayerMask.LayerToName(i);
                if (!string.IsNullOrEmpty(name)) yield return new ValueDropdownItem<int>($"{i}: {name}", i);
            }
        }

        [PropertyOrder(10), Button("Preview (không sửa gì)")]
        private void PreviewButton() => Run(true);

        [PropertyOrder(10), Button("Apply", ButtonHeight = 28)]
        private void ApplyButton()
        {
            ClearPreview();
            Run(false);
        }

        [PropertyOrder(10), GUIColor(1f, 0.6f, 0.6f), Button("Clear Collider")]
        private void ClearButton() => ClearAll();

        [PropertyOrder(20), BoxGroup(ForceGroup), ButtonGroup(ForceGroup + "/Nút"), Button("Box")]
        private void ForceBox() => Force(Kind.Box);

        [PropertyOrder(20), ButtonGroup(ForceGroup + "/Nút"), Button("Capsule")]
        private void ForceCapsule() => Force(Kind.Capsule);

        [PropertyOrder(20), ButtonGroup(ForceGroup + "/Nút"), Button("Mesh")]
        private void ForceMesh() => Force(Kind.Mesh);

        // report và các nút chọn kết quả có label động theo số lượng, để IMGUI cho gọn
        [PropertyOrder(30), OnInspectorGUI]
        private void DrawReport()
        {
            if (string.IsNullOrEmpty(report)) return;

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(report, MessageType.Info);

            if (boxColliderObjects.Count > 0 &&
                GUILayout.Button($"Chọn {boxColliderObjects.Count} obj đang dùng Box Collider"))
                Selection.objects = boxColliderObjects.ToArray();

            if (capsuleColliderObjects.Count > 0 &&
                GUILayout.Button($"Chọn {capsuleColliderObjects.Count} obj đang dùng Capsule Collider"))
                Selection.objects = capsuleColliderObjects.ToArray();

            if (meshColliderObjects.Count > 0 &&
                GUILayout.Button($"Chọn {meshColliderObjects.Count} obj đang dùng Mesh Collider"))
                Selection.objects = meshColliderObjects.ToArray();

            if (directObjects.Count > 0 &&
                GUILayout.Button($"Chọn {directObjects.Count} obj gắn thẳng trên scene"))
                Selection.objects = directObjects.ToArray();

            if (orphanPrefabs.Count > 0 &&
                GUILayout.Button($"Chọn {orphanPrefabs.Count} prefab cũ đã bị thay"))
                SelectAssets(orphanPrefabs);

            if (problemPrefabs.Count > 0 &&
                GUILayout.Button($"Chọn {problemPrefabs.Count} prefab lỗi (missing script)"))
                SelectAssets(problemPrefabs);
        }

        private string FolderPath()
        {
            if (prefabFolder == null) return null;
            string path = AssetDatabase.GetAssetPath(prefabFolder);
            return AssetDatabase.IsValidFolder(path) ? path : null;
        }

        private static void SelectAssets(List<string> paths)
        {
            List<Object> assets = new();
            foreach (string path in paths)
            {
                Object asset = AssetDatabase.LoadAssetAtPath<Object>(path);
                if (asset != null) assets.Add(asset);
            }

            Selection.objects = assets.ToArray();
        }

        #endregion

        #region Phân loại

        // một obj trên scene cùng quyết định đã chốt cho nó
        private class Member
        {
            public MeshFilter filter;
            public Kind kind;
            // prefab asset mà obj này đang là instance ở root, null nếu là obj thường
            public string prefabPath;
        }

        private void Run(bool dryRun)
        {
            List<MeshFilter> targets = CollectTargets();
            if (targets.Count == 0)
            {
                report = "Không tìm thấy MeshFilter nào trong phạm vi đang chọn.";
                ClearLists();
                return;
            }

            string folder = usePrefab ? FolderPath() : null;
            if (usePrefab && folder == null)
            {
                report = "Chưa khai báo folder prefab hợp lệ.";
                return;
            }

            Undo.SetCurrentGroupName(UndoName);
            int undoGroup = Undo.GetCurrentGroup();

            Counters counters = new();
            ClearLists();

            Dictionary<string, PrefabJob> prefabJobs = new();
            Dictionary<string, List<Member>> groups = new();
            List<Member> direct = new();

            foreach (MeshFilter filter in targets)
            {
                Mesh sharedMesh = filter.sharedMesh;
                if (sharedMesh == null)
                {
                    counters.skipped++;
                    continue;
                }

                // đã có collider mà không ghi đè thì để nguyên, chạy lại tool nhiều lần vẫn an toàn
                if (!replaceExisting && filter.GetComponent<Collider>() != null)
                {
                    counters.kept++;
                    continue;
                }

                if (!analysisCache.TryGetValue(sharedMesh, out Kind kind))
                    analysisCache[sharedMesh] = kind = Analyze(sharedMesh);
                if (kind == Kind.Skip)
                {
                    counters.skipped++;
                    continue;
                }

                counters.Count(kind);
                Track(kind, filter.gameObject);
                if (dryRun) previewItems.Add((filter, kind));

                Classify(filter, kind, prefabJobs, groups, direct, ref counters);
            }

            if (dryRun) PreviewGroups(groups, folder, ref counters);
            else
            {
                foreach (Member member in direct) ApplyToScene(member.filter, member.kind);
                foreach (KeyValuePair<string, PrefabJob> job in prefabJobs) ApplyToPrefabAsset(job.Key, job.Value);
                foreach (List<Member> group in groups.Values) ApplyGroup(group, folder, ref counters);
                AssetDatabase.SaveAssets();
            }

            Undo.CollapseUndoOperations(undoGroup);

            counters.directCount += direct.Count;
            report = counters.Describe(dryRun, targets.Count, usePrefab, prefabJobs.Count, orphanPrefabs.Count,
                problemPrefabs.Count) + FilterNote();
            if (dryRun && drawPreview) SceneView.RepaintAll();
            Debug.Log($"[ColliderSetupWindow] {report.Replace('\n', ' ')}");
        }

        private void Classify(MeshFilter filter, Kind kind, Dictionary<string, PrefabJob> prefabJobs,
            Dictionary<string, List<Member>> groups, List<Member> direct, ref Counters counters)
        {
            GameObject go = filter.gameObject;
            Member member = new() { filter = filter, kind = kind };

            if (!usePrefab)
            {
                AddDirect(direct, member);
                return;
            }

            // instance của .fbx là model prefab: Unity cấm sửa, coi như obj thường để gom thành .prefab thật
            if (PrefabUtility.IsPartOfPrefabInstance(filter) && IsEditablePrefabInstance(go))
            {
                // MeshFilter phải nằm ngay root instance mới thay được nguyên con bằng prefab khác
                bool atRoot = PrefabUtility.GetNearestPrefabInstanceRoot(go) == go;

                if (!mergeSamePrefabs || !atRoot || !IsReplaceable(go))
                {
                    // không gom được thì vẫn ghi collider vào đúng prefab gốc của nó
                    if (TryQueuePrefabInstance(filter, kind, prefabJobs))
                    {
                        counters.intoExisting++;
                        return;
                    }

                    AddDirect(direct, member);
                    return;
                }

                member.prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                AddToGroup(groups, filter, member);
                return;
            }

            if (!IsReplaceable(go))
            {
                // có script / con / component lạ: thay bằng instance là mất, cứ gắn thẳng lên scene
                AddDirect(direct, member);
                return;
            }

            AddToGroup(groups, filter, member);
        }

        private void AddDirect(List<Member> direct, Member member)
        {
            direct.Add(member);
            directObjects.Add(member.filter.gameObject);
        }

        // chỉ .prefab mới sửa được; .fbx/.obj là model prefab, LoadPrefabContents ném ArgumentException
        private static bool IsEditablePrefabInstance(GameObject go)
        {
            if (PrefabUtility.IsPartOfImmutablePrefab(go)) return false;

            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            return !string.IsNullOrEmpty(path) && path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase);
        }

        private void AddToGroup(Dictionary<string, List<Member>> groups, MeshFilter filter, Member member)
        {
            string key = GroupKey(filter);
            if (!groups.TryGetValue(key, out List<Member> list)) groups[key] = list = new List<Member>();
            list.Add(member);
        }

        #endregion

        #region Gom prefab

        // chốt prefab chuẩn cho nhóm. Ưu tiên prefab đã nằm trong folder đích, rồi tới prefab
        // đang có nhiều instance nhất, cuối cùng mới tính chuyện tạo file mới.
        private string PlanGroup(List<Member> group, string folder, out bool needCreate)
        {
            needCreate = false;

            // instance có thể override material, prefab gốc khác material thì không làm chuẩn cho nhóm được
            Dictionary<string, int> counts = new();
            foreach (Member member in group)
            {
                if (member.prefabPath == null) continue;
                if (!counts.ContainsKey(member.prefabPath) &&
                    !MatchesSource(AssetDatabase.LoadAssetAtPath<GameObject>(member.prefabPath), group[0].filter))
                    continue;

                counts.TryGetValue(member.prefabPath, out int count);
                counts[member.prefabPath] = count + 1;
            }

            string best = null;
            int bestCount = -1;
            foreach (KeyValuePair<string, int> entry in counts)
            {
                bool inFolder = entry.Key.StartsWith(folder + "/", System.StringComparison.Ordinal);
                bool bestInFolder = best != null && best.StartsWith(folder + "/", System.StringComparison.Ordinal);

                if (best == null || (inFolder && !bestInFolder) ||
                    (inFolder == bestInFolder && entry.Value > bestCount))
                {
                    best = entry.Key;
                    bestCount = entry.Value;
                }
            }

            if (best != null) return best;

            // cả nhóm là obj thường: chỉ tạo prefab mới khi đủ số lượng
            if (group.Count < minGroupSize) return null;

            // folder có thể đã sẵn prefab đúng mesh dù scene này chưa dùng instance nào của nó
            string path = ResolvePrefabPath(folder, group[0].filter, out bool reused);
            needCreate = !reused;
            return path;
        }

        private void PreviewGroups(Dictionary<string, List<Member>> groups, string folder, ref Counters counters)
        {
            foreach (List<Member> group in groups.Values)
            {
                string canonical = PlanGroup(group, folder, out bool needCreate);
                if (canonical == null)
                {
                    counters.directCount += group.Count;
                    foreach (Member member in group) directObjects.Add(member.filter.gameObject);
                    continue;
                }

                if (needCreate) counters.prefabCount++;
                else counters.prefabReused++;

                foreach (Member member in group)
                {
                    if (member.prefabPath == canonical) continue;
                    counters.linked++;
                    if (member.prefabPath != null && !orphanPrefabs.Contains(member.prefabPath))
                        orphanPrefabs.Add(member.prefabPath);
                }
            }
        }

        private void ApplyGroup(List<Member> group, string folder, ref Counters counters)
        {
            if (group.Count == 0) return;

            string canonical = PlanGroup(group, folder, out bool needCreate);
            if (canonical == null)
            {
                // chưa đủ số lượng để đáng gom, gán thẳng cho nhanh
                foreach (Member member in group)
                {
                    directObjects.Add(member.filter.gameObject);
                    ApplyToScene(member.filter, member.kind);
                    counters.directCount++;
                }

                return;
            }

            if (needCreate)
            {
                GameObject created = PrefabUtility.SaveAsPrefabAsset(group[0].filter.gameObject, canonical);
                if (created == null)
                {
                    Debug.LogError($"[ColliderSetupWindow] không tạo được prefab tại {canonical}", group[0].filter);
                    return;
                }

                counters.prefabCount++;
            }
            else
            {
                counters.prefabReused++;
            }

            PrefabJob job = new();
            job.Add("", group[0].kind);
            ApplyToPrefabAsset(canonical, job);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(canonical);
            if (prefab == null) return;

            foreach (Member member in group)
            {
                if (member.filter == null) continue;
                if (member.prefabPath == canonical) continue;

                if (member.prefabPath != null && !orphanPrefabs.Contains(member.prefabPath))
                    orphanPrefabs.Add(member.prefabPath);

                if (ReplaceWithInstance(member.filter.gameObject, prefab) != null) counters.linked++;
            }
        }

        // obj vốn đã là prefab instance: đẩy collider vào asset gốc, không gắn gì lên scene
        private bool TryQueuePrefabInstance(MeshFilter filter, Kind kind, Dictionary<string, PrefabJob> jobs)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(filter)) return false;
            if (!IsEditablePrefabInstance(filter.gameObject)) return false;

            MeshFilter source = PrefabUtility.GetCorrespondingObjectFromSource(filter);
            if (source == null) return false;

            string path = AssetDatabase.GetAssetPath(source);
            // nguồn có thể là .fbx lồng trong prefab, cũng không sửa được
            if (string.IsNullOrEmpty(path) ||
                !path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)) return false;

            GameObject assetRoot = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (assetRoot == null) return false;

            string indexPath = IndexPath(source.transform, assetRoot.transform);
            if (indexPath == null) return false;

            if (!jobs.TryGetValue(path, out PrefabJob job)) jobs[path] = job = new PrefabJob();
            job.Add(indexPath, kind);
            return true;
        }

        private void ApplyToPrefabAsset(string path, PrefabJob job)
        {
            EditPrefabAsset(path, contents =>
            {
                foreach (KeyValuePair<string, Kind> entry in job.entries)
                {
                    Transform target = FindByIndexPath(contents.transform, entry.Key);
                    if (target == null) continue;

                    MeshFilter filter = target.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) continue;

                    ClearColliders(target.gameObject, entry.Value, false);
                    SetCollider(target.gameObject, filter.sharedMesh, entry.Value, false);
                }
            });
        }

        // một prefab hỏng không được phép làm chết cả lượt chạy, gom lại báo cuối cùng
        private void EditPrefabAsset(string path, System.Action<GameObject> edit)
        {
            GameObject contents = null;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(path);
                if (contents == null) return;

                // Unity từ chối save prefab còn missing script, sửa xong cũng mất công vô ích
                if (HasMissingScript(contents))
                {
                    if (!problemPrefabs.Contains(path)) problemPrefabs.Add(path);
                    return;
                }

                edit(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            catch (System.Exception e)
            {
                if (!problemPrefabs.Contains(path)) problemPrefabs.Add(path);
                Debug.LogError($"[ColliderSetupWindow] bỏ qua {path}: {e.Message}");
            }
            finally
            {
                if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static bool HasMissingScript(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0) return true;
            }

            return false;
        }

        #endregion

        #region Apply

        private void ApplyToScene(MeshFilter filter, Kind kind)
        {
            if (kind == Kind.Skip || filter == null || filter.sharedMesh == null) return;

            GameObject go = filter.gameObject;
            ClearColliders(go, kind, true);
            SetCollider(go, filter.sharedMesh, kind, true);
            EditorSceneManager.MarkSceneDirty(go.scene);
        }

        private void SetCollider(GameObject go, Mesh mesh, Kind kind, bool useUndo)
        {
            switch (kind)
            {
                case Kind.Box:
                {
                    BoxCollider box = EnsureSolid<BoxCollider>(go, useUndo);
                    if (useUndo) Undo.RecordObject(box, UndoName);
                    box.center = mesh.bounds.center;
                    box.size = mesh.bounds.size;
                    EditorUtility.SetDirty(box);
                    break;
                }

                case Kind.Capsule:
                {
                    CapsuleCollider capsule = EnsureSolid<CapsuleCollider>(go, useUndo);
                    Vector3 size = mesh.bounds.size;
                    int axis = LongestAxis(size);

                    if (useUndo) Undo.RecordObject(capsule, UndoName);
                    capsule.center = mesh.bounds.center;
                    capsule.direction = axis;
                    // radius lấy nửa cạnh đáy lớn hơn để không bị lọt vào trong mesh
                    capsule.radius = Mathf.Max(size[(axis + 1) % 3], size[(axis + 2) % 3]) * 0.5f;
                    capsule.height = size[axis];
                    EditorUtility.SetDirty(capsule);
                    break;
                }

                case Kind.Mesh:
                case Kind.ConvexMesh:
                {
                    MeshCollider meshCollider = EnsureSolid<MeshCollider>(go, useUndo);
                    if (useUndo) Undo.RecordObject(meshCollider, UndoName);
                    meshCollider.sharedMesh = mesh;
                    meshCollider.convex = convexMesh || kind == Kind.ConvexMesh;
                    EditorUtility.SetDirty(meshCollider);
                    break;
                }
            }
        }

        private void Force(Kind kind)
        {
            List<MeshFilter> targets = CollectTargets();
            if (targets.Count == 0) return;

            Undo.SetCurrentGroupName(UndoName);
            int undoGroup = Undo.GetCurrentGroup();
            ClearLists();

            int count = 0;
            Dictionary<string, PrefabJob> jobs = new();

            foreach (MeshFilter filter in targets)
            {
                if (filter.sharedMesh == null) continue;

                Track(kind, filter.gameObject);

                if (usePrefab && TryQueuePrefabInstance(filter, kind, jobs))
                {
                    count++;
                    continue;
                }

                ApplyToScene(filter, kind);
                count++;
            }

            foreach (KeyValuePair<string, PrefabJob> job in jobs) ApplyToPrefabAsset(job.Key, job.Value);
            if (jobs.Count > 0) AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(undoGroup);
            report = $"Đã ép {kind} cho {count} obj" + (jobs.Count > 0 ? $" ({jobs.Count} prefab)." : ".") +
                     (problemPrefabs.Count > 0 ? $"\n{problemPrefabs.Count} prefab bị bỏ qua vì còn missing script." : "");
        }

        #endregion

        #region Wall

        private const string WallSuffix = "_Walls";

        // khung box quanh obj: 4 vách, tuỳ chọn thêm sàn và trần. Obj chứa wall là CON của obj được bao,
        // để wall đi theo khi obj bị dời/nhân bản. Bù lại phải khử xoay và scale của parent: mọi phép tính
        // size/center dưới đây đều theo world, parent mà xoay hay scale thì khung méo ngay.
        [FoldoutGroup(WallGroup), ButtonGroup(WallGroup + "/Nút"), Button("Tạo Wall", ButtonHeight = 24)]
        private void CreateWalls()
        {
            List<GameObject> selection = WallTargets();
            if (selection.Count == 0)
            {
                report = "Chọn obj cần bao wall trước đã.";
                return;
            }

            Undo.SetCurrentGroupName("Create Walls");
            int undoGroup = Undo.GetCurrentGroup();

            int made = 0;
            int circles = 0;

            skewed = 0;

            if (combineSelection)
            {
                if (TryGetBounds(selection, out Bounds bounds))
                {
                    // gộp chung một khung thì treo vào obj đầu tiên, cả nhóm coi như thuộc về nó
                    if (BuildWalls(selection[0].name + WallSuffix, bounds, selection[0], selection)) circles++;
                    made = 1;
                }
            }
            else
            {
                foreach (GameObject go in selection)
                {
                    List<GameObject> one = new() { go };
                    if (!TryGetBounds(one, out Bounds bounds)) continue;
                    if (BuildWalls(go.name + WallSuffix, bounds, go, one)) circles++;
                    made++;
                }
            }

            Undo.CollapseUndoOperations(undoGroup);
            report = made > 0
                ? $"Đã dựng {made} khung wall ({circles} vòng tròn, {made - circles} hộp)."
                : "Obj đang chọn không có renderer/collider nào để đo kích thước.";

            if (skewed > 0)
                report += $"\n{skewed} khung nằm dưới parent vừa xoay vừa scale không đều nên bị méo. " +
                          "Khung đó phải tự chỉnh tay, hoặc chuẩn hoá scale của obj trước.";
            Debug.Log($"[ColliderSetupWindow] {report}");
        }

        [ButtonGroup(WallGroup + "/Nút"), Button("Xoá Wall", ButtonHeight = 24)]
        private void DeleteWalls()
        {
            List<GameObject> selection = new(Selection.gameObjects);
            if (selection.Count == 0) return;

            Undo.SetCurrentGroupName("Delete Walls");
            int undoGroup = Undo.GetCurrentGroup();

            int removed = 0;
            foreach (GameObject go in selection)
            {
                // chọn thẳng obj wall cũng xoá được, khỏi phải nhớ nó thuộc về obj nào
                GameObject root = go.name.EndsWith(WallSuffix, System.StringComparison.Ordinal)
                    ? go
                    : FindWallRoot(go.name + WallSuffix, go) ??
                      FindLegacyWallRoot(go.name + WallSuffix, go.scene);

                if (root == null) continue;

                EditorSceneManager.MarkSceneDirty(root.scene);
                Undo.DestroyObjectImmediate(root);
                removed++;
            }

            Undo.CollapseUndoOperations(undoGroup);
            report = $"Đã xoá {removed} khung wall.";
        }

        // trả về true nếu khung được dựng theo vòng tròn
        private bool BuildWalls(string name, Bounds bounds, GameObject owner, List<GameObject> sources)
        {
            GameObject root = FindWallRoot(name, owner);
            if (root == null)
            {
                root = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(root, "Create Walls");
            }
            else
            {
                // dựng lại từ đầu, chạy nhiều lần không chồng box
                foreach (BoxCollider old in root.GetComponents<BoxCollider>()) Undo.DestroyObjectImmediate(old);
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                    Undo.DestroyObjectImmediate(root.transform.GetChild(i).gameObject);
            }

            Undo.RecordObject(root.transform, "Create Walls");
            Undo.SetTransformParent(root.transform, owner.transform, "Create Walls");
            root.transform.SetPositionAndRotation(
                new Vector3(bounds.center.x, bounds.min.y, bounds.center.z), Quaternion.identity);
            // scale của parent phải bị khử, nếu không box size tính theo world sẽ bị nhân thêm lần nữa
            root.transform.localScale = Reciprocal(owner.transform.lossyScale);
            root.layer = wallLayer;

            // parent vừa xoay vừa scale lệch trục thì không transform con nào biểu diễn được "world scale 1"
            if ((root.transform.lossyScale - Vector3.one).sqrMagnitude > 0.0001f) skewed++;

            float inner = wallPadding * 2f;
            float height = wallHeight > 0f ? wallHeight : bounds.size.y + inner;
            float t = wallThickness;

            bool round = IsRoundFootprint(sources, bounds, out float measured);
            bool circle = wallShape == WallShape.Circle || (wallShape == WallShape.Auto && round);

            if (circle)
            {
                // bán kính lấy theo rìa thật chứ không theo bounds, nếu không vòng wall nở ra tới góc hộp bao
                float radius = measured > 0f ? measured : Mathf.Max(bounds.extents.x, bounds.extents.z);
                BuildCircleWalls(root, radius + wallPadding, height, t);
            }
            else
            {
                BuildBoxWalls(root, bounds.size.x + inner, bounds.size.z + inner, height, t);
            }

            EditorSceneManager.MarkSceneDirty(owner.scene);
            return circle;
        }

        // 1/scale, chặn chia cho 0 khi obj bị scale dẹt một trục
        private static Vector3 Reciprocal(Vector3 scale) => new(
            Mathf.Abs(scale.x) > 0.00001f ? 1f / scale.x : 1f,
            Mathf.Abs(scale.y) > 0.00001f ? 1f / scale.y : 1f,
            Mathf.Abs(scale.z) > 0.00001f ? 1f / scale.z : 1f);

        private void BuildBoxWalls(GameObject root, float sizeX, float sizeZ, float height, float t)
        {
            // vách dọc trục Z dài thêm 2t để bịt kín bốn góc
            AddWall(root, new Vector3(0f, height * 0.5f, (sizeZ + t) * 0.5f), new Vector3(sizeX + t * 2f, height, t));
            AddWall(root, new Vector3(0f, height * 0.5f, -(sizeZ + t) * 0.5f), new Vector3(sizeX + t * 2f, height, t));
            AddWall(root, new Vector3((sizeX + t) * 0.5f, height * 0.5f, 0f), new Vector3(t, height, sizeZ));
            AddWall(root, new Vector3(-(sizeX + t) * 0.5f, height * 0.5f, 0f), new Vector3(t, height, sizeZ));

            AddCap(root, sizeX + t * 2f, sizeZ + t * 2f, height, t);
        }

        // BoxCollider không xoay riêng được, nên mỗi đoạn vòng phải là một obj con có rotation
        private void BuildCircleWalls(GameObject root, float radius, float height, float t)
        {
            int segments = Mathf.Clamp(wallSegments, 6, 64);
            float ring = radius + t * 0.5f;
            // đa giác ngoại tiếp: mặt trong của mỗi đoạn tiếp xúc đúng đường tròn, cộng t cho hai đoạn chờm nhau
            float chord = 2f * ring * Mathf.Tan(Mathf.PI / segments) + t;

            for (int i = 0; i < segments; i++)
            {
                float angle = 360f / segments * i;
                Quaternion rotation = Quaternion.Euler(0f, angle, 0f);

                GameObject segment = new($"Wall_{i:00}");
                Undo.RegisterCreatedObjectUndo(segment, "Create Walls");
                segment.transform.SetParent(root.transform, false);
                segment.transform.localRotation = rotation;
                segment.transform.localPosition = rotation * Vector3.forward * ring + Vector3.up * (height * 0.5f);
                segment.layer = wallLayer;

                BoxCollider box = Undo.AddComponent<BoxCollider>(segment);
                box.size = new Vector3(chord, height, t);
                box.isTrigger = wallTrigger;
                EditorUtility.SetDirty(box);
            }

            float span = (radius + t) * 2f;
            AddCap(root, span, span, height, t);
        }

        // sàn/trần luôn là một box vuông phủ hết, nằm ngoài tầm đi lại nên không cần bám rìa tròn
        private void AddCap(GameObject root, float sizeX, float sizeZ, float height, float t)
        {
            if (wallFloor)
                AddWall(root, new Vector3(0f, -t * 0.5f, 0f), new Vector3(sizeX, t, sizeZ));

            if (wallCeiling)
                AddWall(root, new Vector3(0f, height + t * 0.5f, 0f), new Vector3(sizeX, t, sizeZ));
        }

        // chia mặt bằng thành các múi quạt, lấy bán kính xa nhất mỗi múi. Tròn thì các múi bằng nhau,
        // vuông thì múi ở góc dài hơn múi ở cạnh khoảng 1.41 lần.
        private bool IsRoundFootprint(List<GameObject> objects, Bounds bounds, out float radius)
        {
            const int bins = 32;
            float[] maxRadius = new float[bins];
            radius = 0f;
            bool any = false;

            Vector2 center = new(bounds.center.x, bounds.center.z);

            foreach (GameObject go in objects)
            {
                foreach (MeshFilter filter in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh mesh = filter.sharedMesh;
                    if (mesh == null || !mesh.isReadable) continue;

                    Transform t = filter.transform;
                    foreach (Vector3 vertex in mesh.vertices)
                    {
                        Vector3 world = t.TransformPoint(vertex);
                        Vector2 offset = new(world.x - center.x, world.z - center.y);
                        float r = offset.magnitude;
                        if (r <= 0.0001f) continue;

                        float angle = Mathf.Atan2(offset.y, offset.x) + Mathf.PI;
                        int bin = Mathf.Clamp(Mathf.FloorToInt(angle / (Mathf.PI * 2f) * bins), 0, bins - 1);
                        if (r > maxRadius[bin]) maxRadius[bin] = r;
                        any = true;
                    }
                }
            }

            if (!any) return false;

            float min = float.MaxValue;
            float max = 0f;
            foreach (float r in maxRadius)
            {
                // múi rỗng nghĩa là mặt bằng khuyết, không phải hình tròn
                if (r <= 0.0001f) return false;
                min = Mathf.Min(min, r);
                max = Mathf.Max(max, r);
            }

            radius = max;
            return min / max >= 1f - roundTolerance;
        }

        private void AddWall(GameObject root, Vector3 center, Vector3 size)
        {
            BoxCollider box = Undo.AddComponent<BoxCollider>(root);
            box.center = center;
            box.size = size;
            box.isTrigger = wallTrigger;
            EditorUtility.SetDirty(box);
        }

        private static GameObject FindWallRoot(string name, GameObject owner)
        {
            if (owner == null) return null;

            Transform found = owner.transform.Find(name);
            return found != null ? found.gameObject : null;
        }

        // wall dựng bằng bản tool cũ nằm ngoài root scene, vẫn phải xoá được chứ không bỏ lại rác
        private static GameObject FindLegacyWallRoot(string name, UnityEngine.SceneManagement.Scene scene)
        {
            if (!scene.IsValid()) return null;

            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == name) return go;
            }

            return null;
        }

        // obj wall không có renderer, chọn trúng nó mà đem đo là ra khung rỗng
        private static List<GameObject> WallTargets()
        {
            List<GameObject> list = new();
            foreach (GameObject go in Selection.gameObjects)
            {
                if (go.name.EndsWith(WallSuffix, System.StringComparison.Ordinal)) continue;
                list.Add(go);
            }

            return list;
        }

        private static bool TryGetBounds(List<GameObject> objects, out Bounds bounds)
        {
            bounds = default;
            bool has = false;

            foreach (GameObject go in objects)
            {
                foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (!has) { bounds = renderer.bounds; has = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
            }

            if (has) return true;

            // obj chỉ có collider (vùng logic, spawn zone) vẫn đo được
            foreach (GameObject go in objects)
            {
                foreach (Collider collider in go.GetComponentsInChildren<Collider>(true))
                {
                    if (!has) { bounds = collider.bounds; has = true; }
                    else bounds.Encapsulate(collider.bounds);
                }
            }

            return has;
        }

        #endregion

        #region Clear

        private void ClearAll()
        {
            List<GameObject> owners = ClearTargets();
            if (owners.Count == 0)
            {
                report = "Không tìm thấy obj nào trong phạm vi đang chọn.";
                return;
            }

            string keepNote = keepTriggers ? "\n(Trigger vẫn được giữ lại.)" : "";
            string scopeNote = clearEveryCollider ? "\n(Gồm cả obj không có MeshRenderer.)" : "";
            if (!EditorUtility.DisplayDialog("Clear Collider",
                    $"Xoá collider của {owners.Count} obj trong phạm vi đang chọn?\n" +
                    "Obj là prefab instance sẽ bị xoá collider ngay trong prefab gốc, " +
                    "thao tác đó không undo được." + keepNote + scopeNote,
                    "Xoá", "Huỷ"))
                return;

            Undo.SetCurrentGroupName("Clear Collider");
            int undoGroup = Undo.GetCurrentGroup();
            ClearLists();

            int scene = 0;
            Dictionary<string, PrefabJob> jobs = new();

            foreach (GameObject go in owners)
            {
                // Collider do prefab mang xuống thì sửa trong prefab gốc. Nhưng collider được thêm
                // THẲNG lên instance thì prefab không có gì để xoá — route sang prefab là xoá hụt,
                // collider vẫn nằm nguyên trên scene. Nên chỉ route khi thật sự có collider kế thừa.
                bool routed = usePrefab
                              && HasInheritedCollider(go)
                              && TryQueuePrefabObject(go, jobs);

                int removed = ClearColliders(go, Kind.Skip, true, routed);
                if (removed <= 0) continue;

                scene += removed;
                EditorSceneManager.MarkSceneDirty(go.scene);
            }

            foreach (KeyValuePair<string, PrefabJob> job in jobs) ClearInPrefabAsset(job.Key, job.Value);
            if (jobs.Count > 0) AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(undoGroup);
            report = $"Đã xoá {scene} collider trên scene" +
                     (jobs.Count > 0 ? $" và dọn trong {jobs.Count} prefab." : ".") +
                     (problemPrefabs.Count > 0 ? $"\n{problemPrefabs.Count} prefab bị bỏ qua vì còn missing script." : "");
            Debug.Log($"[ColliderSetupWindow] {report}");
        }

        // Danh sách obj mà Clear sẽ dọn. Bật clearEveryCollider thì quét thẳng Collider (bắt được cả
        // obj rỗng), tắt thì giữ hành vi cũ là chỉ đụng obj có MeshFilter.
        private List<GameObject> ClearTargets()
        {
            List<GameObject> owners = new();
            HashSet<GameObject> seen = new();

            if (!clearEveryCollider)
            {
                foreach (MeshFilter filter in CollectTargets())
                {
                    if (filter != null && seen.Add(filter.gameObject)) owners.Add(filter.gameObject);
                }

                return owners;
            }

            foreach (Collider collider in CollectColliders())
            {
                if (collider == null) continue;
                if (keepTriggers && collider.isTrigger) continue;
                if (seen.Add(collider.gameObject)) owners.Add(collider.gameObject);
            }

            return owners;
        }

        private List<Collider> CollectColliders()
        {
            List<Collider> list = new();

            if (scope == Scope.ActiveScene)
            {
                list.AddRange(FindObjectsByType<Collider>(
                    includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude));
                return list;
            }

            // cùng một obj có thể nằm trong nhiều nhánh đang chọn, lọc trùng để không xoá hai lần
            HashSet<Collider> seen = new();
            foreach (GameObject go in Selection.gameObjects)
            {
                foreach (Collider collider in go.GetComponentsInChildren<Collider>(includeInactive))
                {
                    if (seen.Add(collider)) list.Add(collider);
                }
            }

            return list;
        }

        // component có nguồn trong prefab, hay do thêm tay thẳng lên instance
        private static bool IsAddedOnInstance(Component component) =>
            PrefabUtility.IsPartOfPrefabInstance(component) &&
            PrefabUtility.GetCorrespondingObjectFromSource(component) == null;

        private bool HasInheritedCollider(GameObject go)
        {
            foreach (Collider collider in go.GetComponents<Collider>())
            {
                if (collider == null) continue;
                if (keepTriggers && collider.isTrigger) continue;
                if (!IsAddedOnInstance(collider)) return true;
            }

            return false;
        }

        // bản route prefab đi theo GameObject; TryQueuePrefabInstance bám vào MeshFilter nên không
        // dùng được cho collider nằm trên obj rỗng
        private bool TryQueuePrefabObject(GameObject go, Dictionary<string, PrefabJob> jobs)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(go)) return false;
            if (!IsEditablePrefabInstance(go)) return false;

            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(go);
            if (source == null) return false;

            string path = AssetDatabase.GetAssetPath(source);
            // nguồn có thể là .fbx lồng trong prefab, cũng không sửa được
            if (string.IsNullOrEmpty(path) ||
                !path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)) return false;

            GameObject assetRoot = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (assetRoot == null) return false;

            string indexPath = IndexPath(source.transform, assetRoot.transform);
            if (indexPath == null) return false;

            if (!jobs.TryGetValue(path, out PrefabJob job)) jobs[path] = job = new PrefabJob();
            job.Add(indexPath, Kind.Skip);
            return true;
        }

        private void ClearInPrefabAsset(string path, PrefabJob job)
        {
            EditPrefabAsset(path, contents =>
            {
                foreach (KeyValuePair<string, Kind> entry in job.entries)
                {
                    Transform target = FindByIndexPath(contents.transform, entry.Key);
                    if (target != null) ClearColliders(target.gameObject, Kind.Skip, false);
                }
            });
        }

        // dọn collider cũ trước khi gắn cái mới, nếu không obj sẽ đeo hai lớp va chạm chồng nhau.
        // onlyAdded = true: phần kế thừa từ prefab đã được route sang sửa trong prefab gốc rồi,
        // ở đây chỉ gỡ nốt collider thêm tay lên instance.
        private int ClearColliders(GameObject go, Kind keep, bool useUndo, bool onlyAdded = false)
        {
            int removed = 0;
            foreach (Collider collider in go.GetComponents<Collider>())
            {
                if (collider == null) continue;
                if (keepTriggers && collider.isTrigger) continue;
                if (Matches(collider, keep)) continue;
                if (onlyAdded && !IsAddedOnInstance(collider)) continue;

                if (useUndo) Undo.DestroyObjectImmediate(collider);
                else DestroyImmediate(collider, true);
                removed++;
            }

            return removed;
        }

        #endregion

        #region Prefab helpers

        // trả về path prefab cho nhóm; reused = true nếu đã có sẵn prefab đúng mesh + material ở đó.
        // Trùng tên mà khác mesh/material là prop khác: dò tiếp "name 1", "name 2"... để chạy lại tool
        // vẫn tìm ra đúng biến thể đã tạo lần trước thay vì đẻ thêm file.
        private static string ResolvePrefabPath(string folder, MeshFilter source, out bool reused)
        {
            string name = SanitizeName(source.sharedMesh.name);

            for (int i = 0; ; i++)
            {
                string path = i == 0 ? $"{folder}/{name}.prefab" : $"{folder}/{name} {i}.prefab";
                GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (existing == null)
                {
                    reused = false;
                    return path;
                }

                if (MatchesSource(existing, source))
                {
                    reused = true;
                    return path;
                }
            }
        }

        // prefab có root cùng mesh và cùng bộ material với obj nguồn
        private static bool MatchesSource(GameObject prefab, MeshFilter source)
        {
            if (prefab == null) return false;

            MeshFilter filter = prefab.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh != source.sharedMesh) return false;

            MeshRenderer renderer = prefab.GetComponent<MeshRenderer>();
            MeshRenderer sourceRenderer = source.GetComponent<MeshRenderer>();
            if (renderer == null || sourceRenderer == null) return renderer == sourceRenderer;

            Material[] materials = renderer.sharedMaterials;
            Material[] sourceMaterials = sourceRenderer.sharedMaterials;
            if (materials.Length != sourceMaterials.Length) return false;

            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] != sourceMaterials[i]) return false;
            }

            return true;
        }

        private GameObject ReplaceWithInstance(GameObject old, GameObject prefab)
        {
            Transform t = old.transform;
            GameObject instance = t.parent != null
                ? PrefabUtility.InstantiatePrefab(prefab, t.parent) as GameObject
                : PrefabUtility.InstantiatePrefab(prefab, old.scene) as GameObject;

            if (instance == null) return null;

            Undo.RegisterCreatedObjectUndo(instance, UndoName);

            instance.transform.SetLocalPositionAndRotation(t.localPosition, t.localRotation);
            instance.transform.localScale = t.localScale;
            instance.transform.SetSiblingIndex(t.GetSiblingIndex());
            instance.name = old.name;
            instance.layer = old.layer;
            instance.tag = old.tag;
            instance.SetActive(old.activeSelf);
            GameObjectUtility.SetStaticEditorFlags(instance, GameObjectUtility.GetStaticEditorFlags(old));

            EditorSceneManager.MarkSceneDirty(instance.scene);
            Undo.DestroyObjectImmediate(old);
            return instance;
        }

        // chỉ thay obj "sạch": có con hoặc component lạ là có công sức của designer trong đó
        private static bool IsReplaceable(GameObject go)
        {
            if (go.transform.childCount > 0) return false;

            foreach (Component component in go.GetComponents<Component>())
            {
                if (component is Transform or MeshFilter or MeshRenderer or Collider) continue;
                return false;
            }

            return true;
        }

        // khoá gom: cùng mesh + cùng bộ material là cùng một prop, kể cả đang nằm trong prefab khác nhau
        private string GroupKey(MeshFilter filter)
        {
            StringBuilder builder = new();
            builder.Append(KeyId(filter.sharedMesh));

            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (renderer == null) return builder.ToString();

            foreach (Material material in renderer.sharedMaterials)
            {
                builder.Append('|');
                builder.Append(KeyId(material));
            }

            return builder.ToString();
        }

        private int KeyId(Object asset)
        {
            if (asset == null) return 0;
            if (keyIds.TryGetValue(asset, out int id)) return id;

            id = keyIds.Count + 1;
            keyIds[asset] = id;
            return id;
        }

        private static string SanitizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Prop";

            foreach (char invalid in System.IO.Path.GetInvalidFileNameChars())
                name = name.Replace(invalid, '_');

            return name.Trim();
        }

        // đường đi theo sibling index: tên có thể trùng nhau giữa các con, index thì không
        private static string IndexPath(Transform target, Transform root)
        {
            if (target == root) return "";

            List<int> parts = new();
            Transform current = target;
            while (current != null && current != root)
            {
                parts.Add(current.GetSiblingIndex());
                current = current.parent;
            }

            if (current == null) return null;

            parts.Reverse();
            return string.Join("/", parts);
        }

        private static Transform FindByIndexPath(Transform root, string path)
        {
            if (string.IsNullOrEmpty(path)) return root;

            Transform current = root;
            foreach (string part in path.Split('/'))
            {
                if (!int.TryParse(part, out int index) || index < 0 || index >= current.childCount) return null;
                current = current.GetChild(index);
            }

            return current;
        }

        private class PrefabJob
        {
            public readonly Dictionary<string, Kind> entries = new();

            public void Add(string indexPath, Kind kind) => entries[indexPath] = kind;
        }

        #endregion

        #region Đoán hình

        private Kind Analyze(Mesh mesh)
        {
            if (mesh == null) return Kind.Skip;

            Vector3 size = mesh.bounds.size;
            float max = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (max <= 0.0001f) return Kind.Skip;

            float min = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            if (min / max <= flatRatio) return Fallback(Kind.Box);

            // trong Editor vẫn đọc được vertex của mesh tắt Read/Write, nên không cần rơi về Box như trước
            // chỉ chặn chia cho 0: mesh nhỏ trong không gian của nó (rồi scale to lên) vẫn phải đo được độ đặc
            float boundsVolume = size.x * size.y * size.z;
            if (boundsVolume <= 1e-12f) return Fallback(Kind.Box);

            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            if (openMeshAsBox && !IsClosed(vertices, triangles)) return Fallback(Kind.Box);

            float fill = MeshVolume(vertices, triangles) / boundsVolume;

            // Box tắt thì bỏ luôn nhánh này, boxFill không còn ảnh hưởng gì tới hai loại kia
            if (allowBoxCollider && fill >= boxFill) return Kind.Box;

            if (allowCapsuleCollider)
            {
                int axis = LongestAxis(size);
                float side1 = size[(axis + 1) % 3];
                float side2 = size[(axis + 2) % 3];

                // tiết diện vuông mới CÓ THỂ là trụ/cầu, nhưng cột vuông hay thùng vuông cũng vuông y
                // hệt, nên một mình điều kiện này không đủ để kết luận capsule
                bool round = Mathf.Abs(side1 - side2) / Mathf.Max(side1, side2) <= roundTolerance;

                if (round && fill >= capsuleMinFill)
                {
                    // so độ đặc đo được với độ đặc LÝ THUYẾT của đúng cái capsule sắp gán (cùng radius,
                    // cùng height). Trụ dài ~0.785, cầu ~0.524; lệch nhiều thì không phải capsule.
                    float radius = Mathf.Max(side1, side2) * 0.5f;
                    float expected = ExpectedCapsuleFill(size[axis], radius);
                    if (Mathf.Abs(fill - expected) <= capsuleFillTolerance) return Kind.Capsule;
                }
            }

            // tiết diện tròn và độ đặc của trụ (pi/4) nhưng capsule không ôm vừa: trụ thấp, bệ tròn, bàn tròn
            if (roundFallback != RoundFallback.Mesh && IsCylinder(size, fill))
                return Fallback(roundFallback == RoundFallback.Box ? Kind.Box : Kind.ConvexMesh);

            return Fallback(Kind.Mesh);
        }

        // trụ quanh bất kỳ trục nào: hai cạnh còn lại bằng nhau và fill ~ pi/4
        private bool IsCylinder(Vector3 size, float fill)
        {
            if (Mathf.Abs(fill - Mathf.PI / 4f) > capsuleFillTolerance) return false;
            for (int axis = 0; axis < 3; axis++)
            {
                float side1 = size[(axis + 1) % 3], side2 = size[(axis + 2) % 3];
                if (Mathf.Abs(side1 - side2) / Mathf.Max(side1, side2) <= roundTolerance) return true;
            }

            return false;
        }

        // mesh kín: mỗi cạnh (gộp đỉnh trùng vị trí, vì seam UV/normal tách đỉnh) thuộc đúng 2 tam giác
        private static bool IsClosed(Vector3[] vertices, int[] triangles)
        {
            if (triangles.Length < 12) return false;
            Dictionary<Vector3, int> weld = new();
            int[] ids = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                if (!weld.TryGetValue(vertices[i], out int id)) weld[vertices[i]] = id = weld.Count;
                ids[i] = id;
            }

            Dictionary<long, int> edges = new();
            for (int i = 0; i + 2 < triangles.Length; i += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = ids[triangles[i + e]], b = ids[triangles[i + (e + 1) % 3]];
                if (a == b) continue;
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                edges.TryGetValue(key, out int count);
                edges[key] = count + 1;
            }

            foreach (int count in edges.Values)
                if (count < 2) return false;
            return true;
        }

        // loại muốn gán mà bị tắt thì rơi sang loại khác đang bật: Box rẻ và an toàn nhất nên ưu tiên,
        // Mesh là phương án cuối. Tắt cả ba thì Skip — không gắn gì, collider cũ giữ nguyên.
        private Kind Fallback(Kind wanted)
        {
            if (Allowed(wanted)) return wanted;
            if (allowBoxCollider) return Kind.Box;
            if (allowMeshCollider) return Kind.Mesh;
            if (allowCapsuleCollider) return Kind.Capsule;
            return Kind.Skip;
        }

        // ghi obj vào đúng rổ theo loại collider nó nhận, để DrawReport có nút chọn nhanh từng loại
        private void Track(Kind kind, GameObject go)
        {
            switch (kind)
            {
                case Kind.Box: boxColliderObjects.Add(go); break;
                case Kind.Capsule: capsuleColliderObjects.Add(go); break;
                case Kind.Mesh:
                case Kind.ConvexMesh: meshColliderObjects.Add(go); break;
            }
        }

        private bool Allowed(Kind kind) => kind switch
        {
            Kind.Box => allowBoxCollider,
            Kind.Capsule => allowCapsuleCollider,
            Kind.Mesh or Kind.ConvexMesh => allowMeshCollider,
            _ => false,
        };

        // capsule bán kính r, cao h nhét vừa hộp bao (2r, h, 2r):
        //   V = pi*r^2*(h - 2r) + 4/3*pi*r^3   ->   fill = V / (4*r^2*h) = pi/4 * (h - 2r/3) / h
        // h >> r cho pi/4 ~ 0.785 (trụ), h = 2r cho pi/6 ~ 0.524 (cầu)
        private static float ExpectedCapsuleFill(float height, float radius)
        {
            if (radius <= 0.0001f) return 0f;

            // Unity kẹp height tối thiểu bằng đường kính, dưới mức đó capsule thành hình cầu
            float h = Mathf.Max(height, 2f * radius);
            return Mathf.PI / 4f * (h - 2f * radius / 3f) / h;
        }

        // tổng thể tích tứ diện có dấu, chỉ đúng với mesh kín nhưng prop trên map đều kín
        private static float MeshVolume(Vector3[] vertices, int[] triangles)
        {
            float volume = 0f;

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]];
                Vector3 b = vertices[triangles[i + 1]];
                Vector3 c = vertices[triangles[i + 2]];
                volume += Vector3.Dot(Vector3.Cross(a, b), c);
            }

            return Mathf.Abs(volume) / 6f;
        }

        private static int LongestAxis(Vector3 size)
        {
            if (size.x >= size.y && size.x >= size.z) return 0;
            return size.y >= size.z ? 1 : 2;
        }

        #endregion

        #region Chung

        private List<MeshFilter> CollectTargets()
        {
            List<MeshFilter> list = new();

            if (scope == Scope.ActiveScene)
            {
                list.AddRange(FindObjectsByType<MeshFilter>(
                    includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude));
            }
            else
            {
                // cùng một obj có thể nằm trong nhiều nhánh đang chọn, lọc trùng để không apply hai lần
                HashSet<MeshFilter> seen = new();
                foreach (GameObject go in Selection.gameObjects)
                {
                    foreach (MeshFilter filter in go.GetComponentsInChildren<MeshFilter>(includeInactive))
                    {
                        if (seen.Add(filter)) list.Add(filter);
                    }
                }
            }

            lodSkipped = filteredOut = 0;
            string[] names = skipNames.Split(',');
            Dictionary<LODGroup, HashSet<Renderer>> lod0 = new();
            list.RemoveAll(filter =>
            {
                if (IsLowerLod(filter, lod0)) { lodSkipped++; return true; }
                if (IsFilteredOut(filter, names)) { filteredOut++; return true; }
                return false;
            });
            return list;
        }

        // LOD1, LOD2... cùng vị trí với LOD0: gắn collider cho cả ba là chồng ba lớp, chỉ LOD0 cần
        private static bool IsLowerLod(MeshFilter filter, Dictionary<LODGroup, HashSet<Renderer>> lod0)
        {
            LODGroup group = filter.GetComponentInParent<LODGroup>(true);
            if (group == null || !filter.TryGetComponent(out Renderer renderer)) return false;

            if (!lod0.TryGetValue(group, out HashSet<Renderer> first))
            {
                LOD[] lods = group.GetLODs();
                first = lods.Length > 0 ? new HashSet<Renderer>(lods[0].renderers) : new HashSet<Renderer>();
                lod0[group] = first;
            }

            if (first.Contains(renderer)) return false;
            foreach (LOD lod in group.GetLODs())
                if (System.Array.IndexOf(lod.renderers, renderer) >= 0) return true;
            return false;
        }

        private bool IsFilteredOut(MeshFilter filter, string[] names)
        {
            GameObject go = filter.gameObject;
            if ((skipLayers.value & (1 << go.layer)) != 0) return true;

            foreach (string part in names)
            {
                string key = part.Trim();
                if (key.Length > 0 && go.name.IndexOf(key, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }

            if (minObjectSize <= 0f || filter.sharedMesh == null) return false;
            Vector3 size = Vector3.Scale(filter.sharedMesh.bounds.size, filter.transform.lossyScale);
            return Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Abs(size.z))) < minObjectSize;
        }

        private string FilterNote()
        {
            string note = "";
            if (lodSkipped > 0) note += $"\nBỏ qua {lodSkipped} obj LOD phụ (chỉ gắn cho LOD0)";
            if (filteredOut > 0) note += $"\nBỏ qua {filteredOut} obj theo bộ lọc (nhỏ / layer / tên)";
            return note;
        }

        #region Preview Scene

        protected override void OnEnable()
        {
            base.OnEnable();
            SceneView.duringSceneGui += DrawPreview;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= DrawPreview;
            ClearPreview();
        }

        private void ClearPreview()
        {
            if (previewItems.Count == 0) return;
            previewItems.Clear();
            SceneView.RepaintAll();
        }

        // vẽ khung collider dự kiến theo màu loại: Box xanh lá, Capsule xanh dương, Convex vàng, Mesh cam
        private void DrawPreview(SceneView view)
        {
            if (!drawPreview || previewItems.Count == 0 || Event.current.type != EventType.Repaint) return;

            Matrix4x4 old = Handles.matrix;
            Color oldColor = Handles.color;
            foreach ((MeshFilter filter, Kind kind) in previewItems)
            {
                if (filter == null || filter.sharedMesh == null) continue;
                Bounds b = filter.sharedMesh.bounds;
                Handles.matrix = filter.transform.localToWorldMatrix;
                switch (kind)
                {
                    case Kind.Box:
                        Handles.color = new Color(0.3f, 1f, 0.4f);
                        Handles.DrawWireCube(b.center, b.size);
                        break;
                    case Kind.Capsule:
                        Handles.color = new Color(0.3f, 0.7f, 1f);
                        DrawWireCapsule(b);
                        break;
                    case Kind.ConvexMesh:
                        Handles.color = new Color(1f, 0.9f, 0.2f);
                        Handles.DrawWireCube(b.center, b.size);
                        break;
                    default:
                        Handles.color = new Color(1f, 0.5f, 0.1f);
                        Handles.DrawWireCube(b.center, b.size);
                        break;
                }
            }

            Handles.matrix = old;
            Handles.color = oldColor;
        }

        // cùng radius/height như SetCollider gán, vẽ bằng 2 vòng đáy + 4 đường dọc + 2 vòng xích đạo ở đầu
        private static void DrawWireCapsule(Bounds b)
        {
            Vector3 size = b.size;
            int axis = LongestAxis(size);
            float radius = Mathf.Max(size[(axis + 1) % 3], size[(axis + 2) % 3]) * 0.5f;
            float half = Mathf.Max(size[axis] * 0.5f - radius, 0f);
            Vector3 up = Vector3.zero; up[axis] = 1f;
            Vector3 u = Vector3.zero; u[(axis + 1) % 3] = 1f;
            Vector3 v = Vector3.zero; v[(axis + 2) % 3] = 1f;
            Vector3 top = b.center + up * half, bottom = b.center - up * half;

            Handles.DrawWireDisc(top, up, radius);
            Handles.DrawWireDisc(bottom, up, radius);
            foreach (Vector3 side in new[] { u, -u, v, -v })
                Handles.DrawLine(top + side * radius, bottom + side * radius);
            Handles.DrawWireArc(top, u, v, 180f, radius);
            Handles.DrawWireArc(top, v, -u, 180f, radius);
            Handles.DrawWireArc(bottom, u, -v, 180f, radius);
            Handles.DrawWireArc(bottom, v, u, 180f, radius);
        }

        #endregion

        private void ClearLists()
        {
            boxColliderObjects.Clear();
            capsuleColliderObjects.Clear();
            meshColliderObjects.Clear();
            directObjects.Clear();
            orphanPrefabs.Clear();
            problemPrefabs.Clear();
            keyIds.Clear();
            analysisCache.Clear();
            previewItems.Clear();
        }

        private static bool Matches(Collider collider, Kind kind) => kind switch
        {
            Kind.Box => collider is BoxCollider,
            Kind.Capsule => collider is CapsuleCollider,
            Kind.Mesh or Kind.ConvexMesh => collider is MeshCollider,
            _ => false,
        };

        // trigger được giữ lại vẫn là collider cùng loại, vớ trúng nó là biến trigger của designer thành collider đặc
        private static T EnsureSolid<T>(GameObject go, bool useUndo) where T : Collider
        {
            foreach (T collider in go.GetComponents<T>())
            {
                if (!collider.isTrigger) return collider;
            }

            return useUndo ? Undo.AddComponent<T>(go) : go.AddComponent<T>();
        }

        private struct Counters
        {
            public int box, capsule, mesh, convex, skipped, kept;
            public int prefabCount, prefabReused, linked, intoExisting, directCount;

            public void Count(Kind kind)
            {
                switch (kind)
                {
                    case Kind.Box: box++; break;
                    case Kind.Capsule: capsule++; break;
                    case Kind.Mesh: mesh++; break;
                    case Kind.ConvexMesh: convex++; break;
                }
            }

            public string Describe(bool dryRun, int total, bool usePrefab, int touchedPrefabs, int orphans,
                int problems)
            {
                string text = $"{(dryRun ? "Preview" : "Đã setup")} {total} MeshFilter\n" +
                              $"Box {box} · Capsule {capsule} · Mesh {mesh}" +
                              (convex > 0 ? $" · Convex Mesh {convex}" : "") + "\n" +
                              $"Giữ nguyên {kept} · Bỏ qua {skipped}";

                if (usePrefab)
                    text += $"\nPrefab mới {prefabCount} · dùng lại {prefabReused} · nối instance {linked}" +
                            $"\nGhi vào prefab có sẵn: {intoExisting} obj ({touchedPrefabs} prefab)" +
                            $"\nGán thẳng trên scene: {directCount} obj" +
                            (orphans > 0 ? $"\nPrefab cũ bị thay: {orphans}" : "");

                if (problems > 0)
                    text += $"\n{problems} prefab bị bỏ qua vì còn missing script.";

                return text;
            }
        }

        #endregion
    }
}
#endif
