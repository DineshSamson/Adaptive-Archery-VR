using UnityEngine;

/// <summary>
/// Put this on your arrow prefab (needs a Rigidbody and a Collider).
/// - Detects the moment the arrow is released (speed rises above a threshold) and fires OnShotFired.
/// - Applies wind while the arrow is flying.
/// - Reports a miss when the arrow lands on anything that is not the target.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class ArrowTracker : MonoBehaviour
{
    /// <summary>World-space wind acceleration (m/s^2). Set by RoundManager.</summary>
    public static Vector3 Wind = Vector3.zero;

    [Tooltip("Speed (m/s) above which the arrow counts as 'shot'")]
    public float launchSpeed = 2f;

    [Tooltip("Ignore collisions right after release (bow / hand overlap)")]
    public float graceTime = 0.15f;

    Rigidbody rb;
    bool flying;
    bool landed;
    float launchTime;

    public bool IsFlying => flying && !landed;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // stops tunnelling through the target
    }

    void FixedUpdate()
    {
        if (landed || rb.isKinematic) return;

        if (!flying)
        {
            if (rb.linearVelocity.sqrMagnitude > launchSpeed * launchSpeed)
            {
                flying = true;
                launchTime = Time.time;
                GameEvents.OnShotFired?.Invoke();
            }
            return;
        }

        rb.AddForce(Wind, ForceMode.Acceleration);
    }

    void OnCollisionEnter(Collision c)
    {
        if (!flying || landed) return;
        if (Time.time - launchTime < graceTime) return;
        if (c.collider.GetComponentInParent<Target>() != null) return; // Target handles its own hits

        Freeze();
        GameEvents.OnMiss?.Invoke();
    }

    /// <summary>Called by Target: arrow sticks into the target and moves with it.</summary>
    public void StickTo(Transform parent)
    {
        Freeze();
        transform.SetParent(parent, true);
    }

    void Freeze()
    {
        landed = true;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
    }

    /// <summary>Only needed if you re-use one arrow object: call when re-nocking it.</summary>
    public void ResetArrow()
    {
        flying = false;
        landed = false;
    }
}