using UnityEngine;

public class Target : MonoBehaviour
{
    public float ringFraction = 0.95f;
    float radius;
    void Awake()
    {
        var b = GetComponent<Renderer>().bounds;
        radius = Mathf.Max(b.extents.x, b.extents.y, b.extents.z) * ringFraction;
    }

    void OnCollisionEnter(Collision c)
    {
        if (!c.collider.GetComponent<Arrow>()) return;
        Vector3 off = c.GetContact(0).point - transform.position;
        float dist = Vector3.ProjectOnPlane(off, transform.forward).magnitude; // ignore depth
        int score = Mathf.Clamp(10 - Mathf.FloorToInt(dist / radius * 10f), 1, 10);

        c.rigidbody.isKinematic = true;
        c.rigidbody.transform.SetParent(transform);
      //  GameEvents.OnHit?.Invoke(this, score, 0f);
    }
}
