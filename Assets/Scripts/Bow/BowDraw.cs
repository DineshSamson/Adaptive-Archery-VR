using UnityEngine;
using Oculus.Interaction;
using Oculus.Interaction.Input;

public class BowDraw : MonoBehaviour
{
    [Header("Bow parts")]
    public Transform stringTop, stringBottom, nockRest, arrowRestPoint;
    public LineRenderer stringLine;
    public Grabbable bowGrabbable;      // the Grabbable on the bow

    [Header("Arrow hand")]
    public Hand arrowHand;              // the hand NOT holding the bow
    public GameObject arrowPrefab;

    [Header("Tuning")]
    public float startDistance = 0.15f; // how close the pinch must be to the string
    public float maxDraw = 0.6f;        // metres
    public float minDrawToFire = 0.1f;
    public float minArrowSpeed = 20f;   // speed at the shortest valid draw
    public float maxArrowSpeed = 40f;   // speed at full draw

    [Header("Arrow shelf")]
    public Vector3 arrowOffset = new Vector3(-0.0266f, 0f, 0f);  // left, up, forward of the string centre
    public bool ignoreBowCollisions = true;   // arrow never collides with the bow it rests on

    [Header("Ring sight")]
    public Transform ringCenter;        // the "Center" child inside the ring
    public Transform eye;               // LeftEyeAnchor / RightEyeAnchor (the eye you aim with)
    public LayerMask aimMask = ~0;      // terrain and targets only
    public bool useTargetDistance = true;  // true: hits what you see in the ring
    public float fixedDistance = 30f;      // used when useTargetDistance is false or nothing is hit

    [Header("Ring sight safety")]
    public float minAimDistance = 3f;    // ignore hits closer than this
    public float maxSightAngle = 25f;    // beyond this, fall back to the bow axis
    public bool debugAim = false;

    [Header("Audio")]
    public AudioSource bowAudio;
    public AudioClip drawClip, releaseClip;

    public static Vector3 LastSightPoint;   // used by ArrowDebug

    Arrow arrow;
    bool drawing;
    bool wasHeld;
    float lastDraw;          // last valid draw distance, used when the pinch opens
    Collider[] bowColliders;

    // Bow axis. Pull direction = opposite. Aim itself comes from the ring.
    Vector3 Aim => nockRest.forward;
    Vector3 Back => -nockRest.forward;
    Vector3 Offset => nockRest.rotation * arrowOffset;   // metres, ignores any scale on the bow

    void Awake()
    {
        if (stringLine != null)
        {
            stringLine.positionCount = 3;
            stringLine.useWorldSpace = true;
        }
        if (bowGrabbable != null)
            bowColliders = bowGrabbable.GetComponentsInChildren<Collider>(true);
    }

    void Update()
    {
        bool held = bowGrabbable != null && bowGrabbable.SelectingPointsCount > 0;

        if (held != wasHeld)
        {
            wasHeld = held;
            if (held) GameEvents.OnBowGrabbed?.Invoke();
            else GameEvents.OnBowReleased?.Invoke();
        }

        bool pinching = arrowHand.GetFingerIsPinching(HandFinger.Index);
        bool tracked = GetPinchPosition(out Vector3 pinchPos);

        if (!drawing && held && pinching && tracked &&
            Vector3.Distance(pinchPos, nockRest.position) < startDistance)
            StartDraw();

        if (!drawing)
        {
            StraightString();
            return;
        }

        // Bow dropped mid-draw: cancel
        if (!held)
        {
            CancelDraw();
            return;
        }

        // Release first, using the last valid draw (finger positions are
        // unreliable on the exact frame the pinch opens)
        if (!pinching || !tracked)
        {
            Release(lastDraw);
            StraightString();
            return;
        }

        // Only the distance BEHIND the string counts. Sideways/up/down is ignored.
        float draw = Mathf.Clamp(
            Vector3.Dot(pinchPos - nockRest.position, Back), 0f, maxDraw);
        lastDraw = draw;

        GameEvents.OnBowDrawn?.Invoke(draw / maxDraw);

        Vector3 stringPoint = nockRest.position + Back * draw;   // string on the bow's centre line
        Vector3 arrowPoint = stringPoint + Offset;               // arrow sits beside the bow

        if (arrow != null)
            arrow.transform.SetPositionAndRotation(
                arrowPoint, Quaternion.LookRotation(Aim, nockRest.up));
        UpdateString(stringPoint);
    }

    float SpeedFor(float drawDistance)
    {
        return Mathf.Lerp(minArrowSpeed, maxArrowSpeed, drawDistance / maxDraw);
    }

    // Direction from 'start' that sends the arrow to the point seen through the ring
    Vector3 RingAim(Vector3 start, float speed)
    {
        if (ringCenter == null || eye == null) return Aim;

        Vector3 ringPos = ringCenter.position;
        Vector3 eyeRay = (ringPos - eye.position).normalized;

        if (debugAim)
            Debug.Log($"eye={eye.name} ringCenter={ringCenter.name} " +
                      $"angle to bow axis={Vector3.Angle(eyeRay, Aim):F1}");

        // Not looking through the ring: fall back to the bow axis
        if (Vector3.Angle(eyeRay, Aim) > maxSightAngle) return Aim;

        // Ray starts at the ring, so nothing behind it (bow, hands, arrow) can be hit
        float dist = fixedDistance;
        if (useTargetDistance &&
            Physics.Raycast(ringPos, eyeRay, out RaycastHit hit, 200f, aimMask,
                            QueryTriggerInteraction.Ignore) &&
            hit.distance > minAimDistance)
        {
            dist = hit.distance;
            if (debugAim) Debug.Log("Aim hit: " + hit.collider.name + " at " + dist.ToString("F1") + " m");
        }

        Vector3 point = ringPos + eyeRay * dist;
        LastSightPoint = point;

        // Lift the aim point to cancel gravity drop over the flight time
        float t = Vector3.Distance(start, point) / Mathf.Max(speed, 0.01f);
        point += -Physics.gravity * 0.5f * t * t;

        Vector3 dir = (point - start).normalized;
        if (debugAim) Debug.DrawRay(start, dir * 30f, Color.red);
        return dir;
    }

    bool GetPinchPosition(out Vector3 pos)
    {
        pos = Vector3.zero;
        if (!arrowHand.GetJointPose(HandJointId.HandIndexTip, out Pose index)) return false;
        if (!arrowHand.GetJointPose(HandJointId.HandThumbTip, out Pose thumb)) return false;
        pos = (index.position + thumb.position) * 0.5f;
        return true;
    }

    void StartDraw()
    {
        // Arrow spawns beside the string centre, not at the hand
        var obj = Instantiate(arrowPrefab, nockRest.position + Offset,
                              Quaternion.LookRotation(Aim, nockRest.up));
        arrow = obj.GetComponent<Arrow>();
        if (arrow == null)
        {
            Debug.LogWarning("Arrow prefab has no Arrow script!");
            Destroy(obj);
            return;
        }

        // The arrow touches the bow, so stop it colliding with the bow and being knocked off line
        if (ignoreBowCollisions && bowColliders != null)
        {
            foreach (var a in obj.GetComponentsInChildren<Collider>())
                foreach (var b in bowColliders)
                    if (a != null && b != null) Physics.IgnoreCollision(a, b, true);
        }

        drawing = true;

        GameEvents.OnArrowNocked?.Invoke();

        lastDraw = 0f;
        if (bowAudio != null && drawClip != null)
            bowAudio.PlayOneShot(drawClip);
    }

    void Release(float drawDistance)
    {
        drawing = false;

        if (bowAudio != null)
        {
            bowAudio.Stop();   // cut the draw creak
            if (releaseClip != null && drawDistance >= minDrawToFire)
                bowAudio.PlayOneShot(releaseClip, Mathf.Lerp(0.4f, 1f, drawDistance / maxDraw));
        }

        if (arrow != null)
        {
            if (drawDistance < minDrawToFire)
            {
                Destroy(arrow.gameObject);
            }
            else
            {
                float speed = SpeedFor(drawDistance);
                Vector3 dir = RingAim(arrow.transform.position, speed);

                // Turn to the sight direction only at the moment of release
                arrow.transform.rotation = Quaternion.LookRotation(dir, nockRest.up);
                arrow.Launch(dir * speed);
            }
        }
        arrow = null;
        lastDraw = 0f;
    }

    void CancelDraw()
    {
        GameEvents.OnBowDrawn?.Invoke(0f);

        drawing = false;
        if (bowAudio != null) bowAudio.Stop();
        if (arrow != null) Destroy(arrow.gameObject);
        arrow = null;
        lastDraw = 0f;
        StraightString();
    }

    // String at rest: a perfectly straight line from the top tip to the bottom tip
    void StraightString()
    {
        if (stringTop == null || stringBottom == null) return;
        UpdateString((stringTop.position + stringBottom.position) * 0.5f);
    }

    void UpdateString(Vector3 mid)
    {
        if (stringLine == null || stringTop == null || stringBottom == null) return;
        stringLine.SetPosition(0, stringTop.position);
        stringLine.SetPosition(1, mid);
        stringLine.SetPosition(2, stringBottom.position);
    }

    // Scene view check: the green line should pass through the ring and hit the target
    void OnDrawGizmos()
    {
        if (eye == null || ringCenter == null) return;
        Gizmos.color = Color.green;
        Gizmos.DrawRay(eye.position, (ringCenter.position - eye.position).normalized * 30f);
    }
}