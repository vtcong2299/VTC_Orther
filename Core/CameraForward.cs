using UnityEngine;
#if VTC_URP
using UnityEngine.Rendering.Universal;
#endif
using Vtcong.Core;

namespace Vtcong.Extensions
{
    public class CameraForward : CustomBehaviour, ILateUpdateBehaviour
    {
        private static readonly Quaternion Flip180 = Quaternion.Euler(0f, 180f, 0f);
        private static readonly Quaternion[] Rotations = { Quaternion.identity, Quaternion.identity, Quaternion.identity, Quaternion.identity };
        private static Camera[] _buffer = new Camera[3];
        private static Camera _override;
        private static int _resolvedFrame = -1;
        private static bool _hasCamera;

        [SerializeField] private bool _lockY;
        [SerializeField] private bool _flip;

        private Transform _tf;

        public static void SetCamera(Camera cam) => _override = cam;

        protected override void OnBehaviourEnable()
        {
            _tf = transform;
            base.OnBehaviourEnable();
            Face();
        }

        public void OnBehaviourLateUpdate(float dt) => Face();

        private void Face()
        {
            if (!Resolve()) return;
            var target = Rotations[(_lockY ? 2 : 0) + (_flip ? 1 : 0)];
            if (_tf.rotation != target) _tf.rotation = target;
        }

        private static bool Resolve()
        {
            var frame = Time.frameCount;
            if (_resolvedFrame == frame) return _hasCamera;
            _resolvedFrame = frame;

            var cam = _override && _override.isActiveAndEnabled ? _override : FindDisplayCamera();
            _hasCamera = cam;
            if (!_hasCamera) return false;

            var rot = cam.transform.rotation;
            Rotations[0] = rot;
            Rotations[1] = rot * Flip180;

            var flat = rot * Vector3.forward;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.0001f) return true;
            Rotations[2] = Quaternion.LookRotation(flat);
            Rotations[3] = Quaternion.LookRotation(-flat);
            return true;
        }

        private static Camera FindDisplayCamera()
        {
            if (_buffer.Length < Camera.allCamerasCount) _buffer = new Camera[Camera.allCamerasCount * 2];
            var count = Camera.GetAllCameras(_buffer);
            Camera best = null;
            for (var i = 0; i < count; i++)
            {
                var cam = _buffer[i];
                if (cam.targetTexture) continue;
                var rect = cam.rect;
                if (rect.width < 1f || rect.height < 1f) continue;
#if VTC_URP
                if (cam.TryGetComponent(out UniversalAdditionalCameraData data) && data.renderType == CameraRenderType.Overlay) continue;
#endif
                if (!best || cam.depth > best.depth) best = cam;
            }

            return best;
        }
    }
}
