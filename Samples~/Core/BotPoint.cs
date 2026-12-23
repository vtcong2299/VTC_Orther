using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Common
{
    public class BotPoint : MonoBehaviour
    {
#if UNITY_EDITOR
        public Color detectColor = Color.blue;
        public float radius = 1f;

        private void OnDrawGizmos()
        {
            // Viền
            Gizmos.color = detectColor;
            Gizmos.DrawWireSphere(transform.position, radius);

            // Ruột trong suốt
            Handles.color = new Color(detectColor.r, detectColor.g, detectColor.b, 0.50f);
            Handles.SphereHandleCap(0, transform.position, Quaternion.identity, radius * 2, EventType.Repaint);
        }
#endif
    }
}