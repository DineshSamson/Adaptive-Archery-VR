using TMPro;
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

    [Tooltip("Optional: the arrow tip. Used for scoring when the target collider is a trigger.")]
    public Transform tip;

    [Tooltip("Print what this script detects in the Console")]
    public bool debugLogs = true;

    public bool IsFlying => flying && !landed;
    public Vector3 TipPosition => tip != null ? tip.position : transform.position;

    //public TMP_Text log;



    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // stops tunnelling through the target
        //log.text = "";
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
                if (debugLogs)
                {
                    Debug.Log("[ArrowTracker] Shot detected");// log.text = "[ArrowTracker] Shot detected";

                    //Hud.set\ "[ArrowTracker] Shot detected");

                    Hud.instance.SetText("[ArrowTracker] Shot detected");
                }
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
        if (debugLogs)
        {
            Debug.Log($"[ArrowTracker] MISS: arrow hit '{c.collider.name}', which is not part of the Target object"); 
            //log.text = $"[ArrowTracker] MISS: arrow hit '{c.collider.name}', which is not part of the Target object";

            Hud.instance.SetText($"[ArrowTracker] MISS: arrow hit '{c.collider.name}', which is not part of the Target object");

            //Set(log, $"[ArrowTracker] MISS: arrow hit '{c.collider.name}', which is not part of the Target object");
        }
            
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