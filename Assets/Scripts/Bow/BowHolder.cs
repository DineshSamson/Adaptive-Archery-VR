using UnityEngine;

/// <summary>
/// Controller version of "pick up the bow". Put this on the bow root object.
/// Move the bow-hand controller near the bow and hold the GRIP button to pick it up.
/// While the grip is held the bow follows the controller. Let go and the bow goes back to where it started.
/// (Disable any hand-tracking grab components on the bow, such as Grabbable / HandGrabInteractable.)
/// </summary>
public class BowHolder : MonoBehaviour
{
    [Header("Controller")]
    public OVRInput.Controller hand = OVRInput.Controller.LTouch;

    [Tooltip("A transform that follows this controller. If empty, it is taken from the OVRCameraRig automatically.")]
    public Transform handAnchor;

    [Header("Picking up")]
    [Tooltip("The point of the bow your hand holds (the handle). If empty, the bow's own position is used.")]
    public Transform gripPoint;
    [Tooltip("How close the controller must be to ANY part of the bow (metres)")]
    public float grabDistance = 0.4f;
    public bool returnHomeOnRelease = true;

    [Header("Held pose (tune this in Play mode)")]
    [Tooltip("Where the handle sits relative to the controller, in metres")]
    public Vector3 heldPositionOffset = Vector3.zero;
    [Tooltip("Rotation of the bow relative to the controller, in degrees. Adjust until the bow points straight forward.")]
    public Vector3 heldEulerOffset = Vector3.zero;
    [Tooltip("0 = follow the controller exactly. 15 to 25 = slight smoothing.")]
    public float rotationSharpness = 0f;

    public bool debugLogs = true;

    public bool IsHeld { get; private set; }

    Vector3 homePos;
    Quaternion homeRot;
    Vector3 gripLocal;      // handle position in the bow's own space
    Renderer[] renderers;
    bool prevGrip;
    bool warnedNoAnchor;

    void Start()
    {
        homePos = transform.position;
        homeRot = transform.rotation;
        if (gripPoint == null) gripPoint = transform;
        gripLocal = transform.InverseTransformPoint(gripPoint.position);
        renderers = GetComponentsInChildren<Renderer>(true);

        // physics must not fight the controller
        var rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        if (handAnchor == null)
        {
            var rig = FindFirstObjectByType<OVRCameraRig>();
            if (rig != null)
                handAnchor = hand == OVRInput.Controller.LTouch ? rig.leftControllerAnchor : rig.rightControllerAnchor;
        }

        Log(handAnchor != null
            ? $"Hand anchor = '{handAnchor.name}'"
            : "NO HAND ANCHOR. Drag the transform that follows your bow-hand controller into 'Hand Anchor'.");
    }

    void Update()
    {
        if (handAnchor == null)
        {
            if (!warnedNoAnchor) { warnedNoAnchor = true; Log("Cannot pick up: Hand Anchor is empty"); }
            return;
        }

        bool grip = OVRInput.Get(OVRInput.Button.PrimaryHandTrigger, hand);
        float dist = DistanceToBow();

        // tell the player (and you) why a grab did not work
        if (grip && !prevGrip && !IsHeld)
        {
            Log($"Grip pressed. Controller is {dist:0.00} m from the bow (needs under {grabDistance:0.00} m). " +
                $"Controller connected: {OVRInput.IsControllerConnected(hand)}. Anchor '{handAnchor.name}'");
        }
        prevGrip = grip;

        if (!IsHeld)
        {
            if (grip && dist <= grabDistance)
            {
                IsHeld = true;
                Log("Bow picked up");
                Pulse();
            }
        }
        else if (!grip)
        {
            IsHeld = false;
            Log("Bow released");
            if (returnHomeOnRelease) transform.SetPositionAndRotation(homePos, homeRot);
        }
    }

    // Late, so the bow is placed after the controller pose has been updated this frame
    void LateUpdate()
    {
        if (!IsHeld || handAnchor == null) return;

        Quaternion targetRot = handAnchor.rotation * Quaternion.Euler(heldEulerOffset);
        Quaternion rot = rotationSharpness > 0f
            ? Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime))
            : targetRot;

        Vector3 gripWorld = handAnchor.TransformPoint(heldPositionOffset);
        Vector3 pos = gripWorld - rot * Vector3.Scale(gripLocal, transform.lossyScale);

        transform.SetPositionAndRotation(pos, rot);
    }

    // Distance from the controller to the nearest part of the bow (uses the bow's visible size, not just its pivot)
    float DistanceToBow()
    {
        Vector3 p = handAnchor.position;
        Bounds b = new Bounds(gripPoint.position, Vector3.zero);
        foreach (var r in renderers)
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            b.Encapsulate(r.bounds);
        }
        return Vector3.Distance(p, b.ClosestPoint(p));
    }

    void Pulse()
    {
        OVRInput.SetControllerVibration(1f, 0.5f, hand);
        Invoke(nameof(StopPulse), 0.08f);
    }

    void StopPulse()
    {
        OVRInput.SetControllerVibration(0f, 0f, hand);
    }

    void Log(string message)
    {
        if (debugLogs) Debug.Log("[BowHolder] " + message);
    }
}