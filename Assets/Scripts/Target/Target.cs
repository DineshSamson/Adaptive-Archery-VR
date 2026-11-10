using UnityEngine;

/// <summary>
/// Put this on the target object that has the face collider.
/// Scores a hit from the distance between the contact point and the bullseye (10 = centre, 1 = outer ring).
/// Can also slide left/right (set by RoundManager).
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Target : MonoBehaviour
{
    [Header("Scoring")]
    [Tooltip("Renderer of the target face. If empty, the first Renderer found is used.")]
    public Renderer faceRenderer;

    [Tooltip("Where ring 1 ends, as a fraction of the model radius (the rest is blank margin)")]
    [Range(0.5f, 1f)] public float ringFraction = 0.95f;

    [Tooltip("Local axis that points OUT of the target face (usually Z). Change it if the scoring looks wrong.")]
    public Vector3 faceAxisLocal = Vector3.forward;

    [Tooltip("If above 0, use this world radius (metres) instead of calculating it")]
    public float radiusOverride = 0f;

    Rigidbody rb;
    float radius;
    bool active;
    bool locked;
    float activatedAt;

    // sliding
    Vector3 slideCenter;
    Vector3 slideAxis = Vector3.right;
    float slideAmplitude = 1.5f;
    float slideSpeed;          // metres per second, 0 = standing still
    float slideStart;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        if (radiusOverride > 0f)
        {
            radius = radiusOverride;
        }
        else
        {
            if (faceRenderer == null) faceRenderer = GetComponentInChildren<Renderer>();
            Vector3 e = faceRenderer.bounds.extents;
            radius = Mathf.Max(e.x, e.y, e.z) * ringFraction; // flat disc: biggest extent = radius
        }
    }

    // ---------- called by RoundManager ----------

    public void Activate()
    {
        active = true;
        locked = false;
        activatedAt = Time.time;
        slideStart = Time.time;   // every target starts its slide from the centre
    }

    public void Lock() { locked = true; }

    public void SetMotion(Vector3 axis, float amplitude, float speed)
    {
        slideCenter = transform.position;
        slideAxis = axis.normalized;
        slideAmplitude = Mathf.Max(0.01f, amplitude);
        slideSpeed = speed;
        slideStart = Time.time;
    }

    public void ClearArrows()
    {
        foreach (var a in GetComponentsInChildren<ArrowTracker>())
            Destroy(a.gameObject);
    }

    // ---------- physics ----------

    void FixedUpdate()
    {
        if (slideSpeed <= 0f) return;
        float omega = slideSpeed / slideAmplitude;
        float offset = Mathf.Sin((Time.time - slideStart) * omega) * slideAmplitude;
        rb.MovePosition(slideCenter + slideAxis * offset);
    }

    void OnCollisionEnter(Collision c)
    {
        if (!active || locked) return;

        var arrow = c.collider.GetComponentInParent<ArrowTracker>();
        if (arrow == null || !arrow.IsFlying) return;

        locked = true;
        int score = ScoreFor(c.GetContact(0).point);
        arrow.StickTo(transform);
        GameEvents.OnHit?.Invoke(score, Time.time - activatedAt);
    }

    int ScoreFor(Vector3 worldPoint)
    {
        Vector3 faceNormal = transform.TransformDirection(faceAxisLocal).normalized;
        Vector3 offset = worldPoint - transform.position;
        float dist = Vector3.ProjectOnPlane(offset, faceNormal).magnitude; // ignore depth

        if (dist > radius) return 0; // landed in the blank margin
        return Mathf.Clamp(10 - Mathf.FloorToInt(dist / radius * 10f), 1, 10);
    }
}