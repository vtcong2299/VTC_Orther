using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class ArrowToTarget : MonoBehaviour
{
    public Transform player; // Kéo Player vào
    public Transform target; // Kéo Target vào
    public GameObject arrowHeadPrefab; // Prefab hình mũi tên đầu

    private LineRenderer line;
    private GameObject arrowHead;

    void Start()
    {
        line = GetComponent<LineRenderer>();
        line.positionCount = 2;

        if (arrowHeadPrefab != null)
            arrowHead = Instantiate(arrowHeadPrefab);
    }

    void Update()
    {
        if (player == null || target == null) return;

        // Vẽ Line
        Vector3 start = player.position + Vector3.up * 2f; // Nâng line lên cho dễ thấy
        Vector3 end = target.position + Vector3.up * 2f;

        line.SetPosition(0, start);
        line.SetPosition(1, end);

        // Cập nhật vị trí và hướng mũi tên
        if (arrowHead != null)
        {
            arrowHead.transform.position = Vector3.Lerp(start, end, 0.9f); // Đặt gần cuối line
            arrowHead.transform.rotation = Quaternion.LookRotation(end - start);
        }
    }
}