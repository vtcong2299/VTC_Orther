using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ScrollingArrow : MonoBehaviour
{
    public Transform target;
    public Material arrowMaterial;
    public LineRenderer line;
    public float deltaDistance = 1.5f;
    Coroutine _coroutine;

    void Start()
    {
        line.material = arrowMaterial;
        line.useWorldSpace = true;
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        line.enabled = true;
        if (_coroutine != null) StopCoroutine(_coroutine);
        _coroutine = StartCoroutine(UpdateLineTarget());
    }

    public void UnsetTarget()
    {
        line.enabled = false;
        target = null;
        if (_coroutine != null) StopCoroutine(_coroutine);
    }
    IEnumerator UpdateLineTarget()
    {
        while (true)
        {
            if (target == null) yield break;

            Vector3 start = transform.position;
            // Vector3 end = target.position;
            Vector3 end = new Vector3(target.position.x, target.position.y + 0.5f, target.position.z);

            line.SetPosition(0, start);
            line.SetPosition(1, end);

            float distance = Vector3.Distance(start, end);
            line.material.mainTextureScale = new Vector2(distance * deltaDistance, 1);
            yield return null;
        }
    }
}