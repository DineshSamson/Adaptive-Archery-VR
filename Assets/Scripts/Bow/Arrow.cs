using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Arrow : MonoBehaviour
{
    // ADDED: wind pushing every flying arrow sideways (set by RoundManager)
    public static Vector3 Wind = Vector3.zero;

    public Transform tip;                          // child at the arrowhead
    public LayerMask hitMask = ~0;                 // layers the arrow can hit (not Player/Arrow)
    public ArrowHitType defaultHit = ArrowHitType.Stick;
    public float embedDepth = 0.08f;               // how far a stuck arrow sinks in
    public float bounceSpeedKeep = 0.25f;
    public float despawnAfterBounce = 6f;

    Rigidbody rb;
    Vector3 velocity;
    Vector3 tipLocal;
    bool flying;
    float tipDistance;

    [Header("Audio")]
    public AudioClip defaultStickClip, defaultBounceClip;
    AudioSource audioSrc;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        audioSrc = GetComponent<AudioSource>();
    }

    public void Launch(Vector3 launchVelocity)
    {
        transform.SetParent(null);
        tipLocal = tip != null ? transform.InverseTransformPoint(tip.position) : Vector3.zero;

        tipDistance = tip != null ? Vector3.Dot(tip.position - transform.position, transform.forward) : 0f;

        // no physics during flight: raycasts detect hits instead
        rb.isKinematic = true;
        foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;

        velocity = launchVelocity;
        flying = true;

        if (audioSrc != null && audioSrc.clip != null)
        {
            audioSrc.volume = GameSettings.SfxVolume;
            audioSrc.Play();
        }
        Destroy(gameObject, 20f);

        Debug.Log("[Arrow] Launched");                   // ADDED
        GameEvents.OnShotFired?.Invoke();                // ADDED
    }

    Vector3 TipWorld() => transform.TransformPoint(tipLocal);

    void FixedUpdate()
    {
        if (!flying) return;

        float dt = Time.fixedDeltaTime;
        Vector3 tipStart = TipWorld();

        velocity += Physics.gravity * dt;           // gives the curved path
        velocity += Wind * dt;                      // ADDED: wind
        Vector3 move = velocity * dt;

        if (Physics.Raycast(tipStart, move.normalized, out RaycastHit hit,
                            move.magnitude, hitMask, QueryTriggerInteraction.Ignore))
        {
            Hit(hit);
            return;
        }

        transform.position += move;
        transform.rotation = Quaternion.LookRotation(velocity);
    }

    void Hit(RaycastHit hit)
    {
        flying = false;

        var surface = hit.collider.GetComponentInParent<ArrowSurface>();
        ArrowHitType type = surface != null ? surface.hitType : defaultHit;

        // ADDED: tell the scoring system what was hit
        var target = hit.collider.GetComponentInParent<Target>();
        Debug.Log($"[Arrow] Hit '{hit.collider.name}'" + (target != null ? " (Target)" : ""));
        if (target != null)
        {
            type = ArrowHitType.Stick;              // arrows always stick into the target
            target.RegisterHit(hit.point);
        }
        else
        {
            GameEvents.OnMiss?.Invoke();
        }

        if (audioSrc != null) audioSrc.Stop();                              // stop whoosh

        AudioClip clip = (surface != null && surface.hitSound != null)
            ? surface.hitSound
            : (type == ArrowHitType.Stick ? defaultStickClip : defaultBounceClip);
        if (clip != null) AudioSource.PlayClipAtPoint(clip, hit.point, GameSettings.SfxVolume);

        Vector3 dir = velocity.normalized;
        transform.rotation = Quaternion.LookRotation(dir);   // exact angle of arrival

        if (type == ArrowHitType.Stick) Stick(hit, dir);
        else Bounce(hit, dir);
    }

    void Stick(RaycastHit hit, Vector3 dir)
    {
        transform.position = hit.point - dir * tipDistance + dir * embedDepth;

        var surface = hit.collider.GetComponentInParent<ArrowSurface>();
        Transform anchor = surface != null ? surface.transform : hit.collider.transform;

        Vector3 s = anchor.lossyScale;
        bool uniform = Mathf.Abs(s.x - s.y) < 0.01f && Mathf.Abs(s.y - s.z) < 0.01f;
        if (uniform) transform.SetParent(anchor, true);   // skip parenting to skewed targets
    }

    void Bounce(RaycastHit hit, Vector3 dir)
    {
        // put the arrowhead just in front of the surface, shaft on the player's side
        transform.position = hit.point - dir * tipDistance - hit.normal * -0.03f;

        foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = true;
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.linearVelocity = Vector3.Reflect(velocity, hit.normal) * bounceSpeedKeep;  // rb.velocity on older Unity
        rb.angularVelocity = Random.insideUnitSphere * 8f;
        Destroy(gameObject, despawnAfterBounce);
    }
}