using UnityEngine;

public class ArrowDebug : MonoBehaviour
{
    Vector3 last;
    bool logged;

    Vector3 startPos;

    void Start() { last = transform.position; startPos = transform.position; }

    void Update()
    {
        Vector3 pos = transform.position;
        float speed = (pos - last).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
        if (speed > 5f)
        {
            if (!logged)
            {
                logged = true;
                Debug.Log($"Arrow first moving dir={(pos - last).normalized} speed={speed:F1}");
            }
            Debug.DrawLine(last, pos, Color.yellow, 30f);   // trail in the Scene view
        }
        last = pos;
    }

    void OnCollisionEnter(Collision c)
    {
        Vector3 hit = c.GetContact(0).point;
        Vector3 dir = (hit - startPos).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
        Vector3 off = hit - BowDraw.LastSightPoint;
        Debug.Log($"Hit {c.collider.name}: missed sight point by right={Vector3.Dot(off, right):F2} m, up={off.y:F2} m");
    }
    void OnTriggerEnter(Collider c) { Debug.Log("Arrow hit (trigger): " + c.name); }
}