using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace Vtcong.Navigation
{
    // nhảy parabol qua NavMeshLink thay cho kiểu trượt thẳng mặc định của NavMeshAgent
    [RequireComponent(typeof(NavMeshAgent))]
    public class NavMeshLinkParabola : MonoBehaviour
    {
        [SerializeField] private float jumpHeight = 2f;
        [SerializeField] private float jumpDuration = 0.8f;
        [Tooltip("Animator nhận bool lúc nhảy, để trống nếu không dùng")]
        [SerializeField] private Animator animator;
        [SerializeField] private string jumpBool = "Jump";
        [Tooltip("true khi bắt đầu nhảy, false khi chạm đất")]
        public UnityEvent<bool> onJump = new UnityEvent<bool>();

        private NavMeshAgent agent;
        private Coroutine jumpCoroutine;
        private int jumpHash;

        public NavMeshAgent Agent => agent ? agent : agent = GetComponent<NavMeshAgent>();
        public bool IsJumping => jumpCoroutine != null;

        // tắt tự đi qua link để component tự điều khiển cú nhảy
        private void OnEnable()
        {
            Agent.autoTraverseOffMeshLink = false;
            jumpHash = Animator.StringToHash(jumpBool);
            StopJump();
        }

        // dừng cú nhảy dở và trả trạng thái animation về đất
        private void OnDisable()
        {
            StopJump();
            SetJump(false);
        }

        // bắt đầu nhảy khi agent đứng lên một off-mesh link
        private void Update()
        {
            if (jumpCoroutine != null || !Agent.enabled || !Agent.isOnNavMesh || !Agent.isOnOffMeshLink) return;
            jumpCoroutine = StartCoroutine(ParabolaJump());
        }

        // dừng coroutine nhảy nếu đang chạy
        private void StopJump()
        {
            if (jumpCoroutine == null) return;
            StopCoroutine(jumpCoroutine);
            jumpCoroutine = null;
        }

        // báo trạng thái nhảy cho Animator và onJump
        private void SetJump(bool value)
        {
            if (animator && !string.IsNullOrEmpty(jumpBool)) animator.SetBool(jumpHash, value);
            onJump.Invoke(value);
        }

        // di chuyển agent theo cung parabol từ đầu link tới cuối link rồi hoàn tất link
        private IEnumerator ParabolaJump()
        {
            Agent.isStopped = true;
            OffMeshLinkData data = Agent.currentOffMeshLinkData;
            Vector3 startPos = Agent.nextPosition;
            Vector3 endPos = data.endPos;
            Vector3 direction = endPos - startPos;
            direction.y = 0f;
            Quaternion targetRotation = direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : transform.rotation;
            SetJump(true);

            for (float timer = 0f; timer < jumpDuration; timer += Time.deltaTime)
            {
                if (!Agent.enabled || !Agent.isOnNavMesh)
                {
                    SetJump(false);
                    jumpCoroutine = null;
                    yield break;
                }

                float t = timer / jumpDuration;
                Vector3 currentPos = Vector3.Lerp(startPos, endPos, t);
                currentPos.y += 4f * jumpHeight * t * (1f - t);
                Agent.nextPosition = currentPos;
                Quaternion rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 10f);
                transform.rotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
                yield return null;
            }

            Agent.nextPosition = endPos;
            transform.rotation = Quaternion.Euler(0f, targetRotation.eulerAngles.y, 0f);
            SetJump(false);
            if (Agent.enabled && Agent.isOnNavMesh && Agent.isOnOffMeshLink) Agent.CompleteOffMeshLink();
            if (Agent.enabled && Agent.isOnNavMesh) Agent.isStopped = false;
            jumpCoroutine = null;
        }
    }
}
