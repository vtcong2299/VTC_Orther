using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Vtcong.NavMeshLinkPainter.Editor
{
    public static class NavMeshLinkPainterUtility
    {
        private const float DuplicateTolerance = 0.05f;
        private const float SnapRadius = 0.2f;

        public static bool GetMouseHitPoint(Vector2 mousePosition, out Vector3 hitPoint)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                hitPoint = hit.point;
                return true;
            }
            
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (groundPlane.Raycast(ray, out float enter))
            {
                hitPoint = ray.GetPoint(enter);
                return true;
            }

            hitPoint = Vector3.zero;
            return false;
        }

        public static bool TrySampleNavMesh(Vector3 point, float distance, out Vector3 sampledPosition)
        {
            if (NavMesh.SamplePosition(point, out NavMeshHit navHit, distance, NavMesh.AllAreas))
            {
                sampledPosition = navHit.position;
                return true;
            }
            sampledPosition = point;
            return false;
        }

        public static bool TrySnapToExistingLink(Vector3 point, out Vector3 snappedPosition)
        {
            NavMeshLink[] existingLinks = Object.FindObjectsByType<NavMeshLink>(FindObjectsSortMode.None);
            foreach (var link in existingLinks)
            {
                Vector3 worldStart = link.transform.TransformPoint(link.startPoint);
                Vector3 worldEnd = link.transform.TransformPoint(link.endPoint);

                if (Vector3.Distance(point, worldStart) <= SnapRadius)
                {
                    snappedPosition = worldStart;
                    return true;
                }
                
                if (Vector3.Distance(point, worldEnd) <= SnapRadius)
                {
                    snappedPosition = worldEnd;
                    return true;
                }
            }

            snappedPosition = point;
            return false;
        }

        public static bool IsDuplicate(Vector3 start, Vector3 end, bool bidirectional)
        {
            NavMeshLink[] existingLinks = Object.FindObjectsByType<NavMeshLink>(FindObjectsSortMode.None);
            foreach (var link in existingLinks)
            {
                Vector3 worldStart = link.transform.TransformPoint(link.startPoint);
                Vector3 worldEnd = link.transform.TransformPoint(link.endPoint);

                bool isSameForward = Vector3.Distance(start, worldStart) <= DuplicateTolerance &&
                                     Vector3.Distance(end, worldEnd) <= DuplicateTolerance;

                bool isSameReverse = bidirectional &&
                                     Vector3.Distance(start, worldEnd) <= DuplicateTolerance &&
                                     Vector3.Distance(end, worldStart) <= DuplicateTolerance;

                if (isSameForward || isSameReverse) return true;
            }
            return false;
        }

        public static GameObject CreateNavMeshLink(Vector3 start, Vector3 end, NavMeshLinkPainterSettings settings)
        {
            Vector3 center = (start + end) * 0.5f;
            Vector3 direction = end - start;
            float distance = direction.magnitude;
            
            if (distance < 0.01f) return null;

            string linkName = GenerateLinkName();
            GameObject linkGO = new GameObject(linkName);
            
            linkGO.transform.position = center;
            if (direction != Vector3.zero)
            {
                linkGO.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }

            Transform parent = GetParentTransform(settings);
            if (parent != null)
            {
                linkGO.transform.SetParent(parent, true);
            }

            NavMeshLink link = linkGO.AddComponent<NavMeshLink>();
            link.startPoint = new Vector3(0, 0, -distance * 0.5f);
            link.endPoint = new Vector3(0, 0, distance * 0.5f);
            link.width = settings.Width;
            link.bidirectional = settings.Bidirectional;
            link.area = settings.Area;
            link.agentTypeID = settings.AgentTypeID;

            Undo.RegisterCreatedObjectUndo(linkGO, "Paint NavMeshLink");
            return linkGO;
        }
        
        public static List<NavMeshLink> GetInvalidLinks(float sampleDistance)
        {
            List<NavMeshLink> invalidLinks = new List<NavMeshLink>();
            NavMeshLink[] links = Object.FindObjectsByType<NavMeshLink>(FindObjectsSortMode.None);
            
            foreach (var link in links)
            {
                if (link == null) continue;
                
                Vector3 start = link.transform.TransformPoint(link.startPoint);
                Vector3 end = link.transform.TransformPoint(link.endPoint);

                bool startOK = NavMesh.SamplePosition(start, out _, sampleDistance, NavMesh.AllAreas);
                bool endOK = NavMesh.SamplePosition(end, out _, sampleDistance, NavMesh.AllAreas);

                if (!startOK || !endOK)
                {
                    invalidLinks.Add(link);
                }
            }
            return invalidLinks;
        }

        // Lỗi link: lệch khỏi NavMesh (như cũ), hai đầu trùng nhau, trùng với link khác
        public static List<(NavMeshLink link, string reason)> GetLinkIssues(float sampleDistance)
        {
            var issues = new List<(NavMeshLink link, string reason)>();
            var offMesh = new HashSet<NavMeshLink>(GetInvalidLinks(sampleDistance));
            NavMeshLink[] links = Object.FindObjectsByType<NavMeshLink>(FindObjectsSortMode.None);
            var starts = new Vector3[links.Length];
            var ends = new Vector3[links.Length];
            for (int i = 0; i < links.Length; i++)
            {
                starts[i] = links[i].transform.TransformPoint(links[i].startPoint);
                ends[i] = links[i].transform.TransformPoint(links[i].endPoint);
            }

            for (int i = 0; i < links.Length; i++)
            {
                if (offMesh.Contains(links[i])) issues.Add((links[i], "Off NavMesh"));
                if (Vector3.Distance(starts[i], ends[i]) <= DuplicateTolerance) issues.Add((links[i], "Zero length"));
                for (int j = 0; j < i; j++)
                {
                    bool same = Vector3.Distance(starts[i], starts[j]) <= DuplicateTolerance && Vector3.Distance(ends[i], ends[j]) <= DuplicateTolerance;
                    bool reversed = links[i].bidirectional && links[j].bidirectional &&
                                    Vector3.Distance(starts[i], ends[j]) <= DuplicateTolerance && Vector3.Distance(ends[i], starts[j]) <= DuplicateTolerance;
                    if (same || reversed)
                    {
                        issues.Add((links[i], "Duplicate of " + links[j].name));
                        break;
                    }
                }
            }
            return issues;
        }

        // Tên mới lấy số lớn nhất đang có + 1, nên xoá bớt link rồi vẽ tiếp không bị trùng tên
        private static string GenerateLinkName()
        {
            int max = 0;
            foreach (var link in Object.FindObjectsByType<NavMeshLink>(FindObjectsSortMode.None))
            {
                string name = link.name;
                if (name.StartsWith("Link_") && int.TryParse(name.Substring(5), out int number) && number > max) max = number;
            }
            return $"Link_{max + 1:D4}";
        }

        private static Transform GetParentTransform(NavMeshLinkPainterSettings settings)
        {
            if (!settings.AutoParent) return null;

            if (settings.ParentTransform != null) return settings.ParentTransform;

            GameObject container = GameObject.Find("NavMesh Links");
            if (container == null)
            {
                container = new GameObject("NavMesh Links");
                Undo.RegisterCreatedObjectUndo(container, "Create NavMesh Links Container");
            }
            return container.transform;
        }
    }
}