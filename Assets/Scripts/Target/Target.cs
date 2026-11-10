using UnityEngine;

/// <summary>
/// Put this on the target object (the one that holds the face collider, or its parent).
/// The Arrow script calls RegisterHit() with the exact point where the arrow hit.
/// Score = distance from that point to the bullseye (10 = centre, 1 = outer ring, 0 = blank margin).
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

    [Header("Debug")]
    public bool debugLogs = true;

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
        Log($"Ready. Scoring radius = {radius:0.00} m");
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
        foreach (var a in GetComponentsInChildren<Arrow>())
            Destroy(a.gameObject);
    }

    // ---------- called by Arrow ----------

    public void RegisterHit(Vector3 worldPoint)
    {
        if (!active) { Log("Hit ignored: no target is active right now"); return; }
        if (locked) { Log("Hit ignored: this target was already scored"); return; }

        locked = true;
        int score = ScoreFor(worldPoint);
        Log($"HIT: score {score}");
        GameEvents.OnHit?.Invoke(score, Time.time - activatedAt);
    }

    // ---------- sliding ----------

    void FixedUpdate()
    {
        if (slideSpeed <= 0f) return;
        float omega = slideSpeed / slideAmplitude;
        float offset = Mathf.Sin((Time.time - slideStart) * omega) * slideAmplitude;
        rb.MovePosition(slideCenter + slideAxis * offset);
    }

    int ScoreFor(Vector3 worldPoint)
    {
        Vector3 faceNormal = transform.TransformDirection(faceAxisLocal).normalized;
        Vector3 offset = worldPoint - transform.position;
        float dist = Vector3.ProjectOnPlane(offset, faceNormal).magnitude; // ignore depth

        Log($"Distance from centre {dist:0.00} m, scoring radius {radius:0.00} m");
        if (dist > radius) return 0; // landed in the blank margin
        return Mathf.Clamp(10 - Mathf.FloorToInt(dist / radius * 10f), 1, 10);
    }

    void Log(string message)
    {
        if (debugLogs) Debug.Log("[Target] " + message);
    }
}