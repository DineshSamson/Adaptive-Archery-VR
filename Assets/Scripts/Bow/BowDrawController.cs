using UnityEngine;

/// <summary>
/// Controller version of BowDraw (use it INSTEAD of BowDraw; disable the BowDraw component).
/// Bow hand: hold GRIP near the bow to pick it up (BowHolder).
/// Arrow hand: move the controller to the bow string and hold the TRIGGER to get an arrow,
/// pull straight back to draw, release the TRIGGER to shoot.
/// </summary>
public class BowDrawController : MonoBehaviour
{
    [Header("Bow parts")]
    public Transform stringTop, stringBottom, nockRest, arrowRestPoint;
    public LineRenderer stringLine;
    public BowHolder bow;               // the BowHolder on the bow

    [Header("Arrow hand (controller)")]
    public OVRInput.Controller arrowHand = OVRInput.Controller.RTouch;
    [Tooltip("A transform that follows the arrow-hand controller, e.g. RightControllerAnchor")]
    public Transform arrowAnchor;
    [Tooltip("Point on the controller used as the 'fingers' (metres, in controller space)")]
    public Vector3 pinchLocalOffset = new Vector3(0f, 0f, 0.05f);
    public enum DrawButton { Trigger, Grip, Either }
    [Tooltip("Which button loads, draws and shoots the arrow")]
    public DrawButton drawButton = DrawButton.Either;
    [Range(0.1f, 0.95f)] public float triggerPress = 0.6f;
    [Range(0.05f, 0.9f)] public float triggerRelease = 0.35f;
    public GameObject arrowPrefab;

    [Header("Tuning")]
    public float startDistance = 0.3f;  // how close the controller must be to the string to get an arrow
    public float maxDraw = 0.4f;        // metres
    public float minDrawToFire = 0.08f;
    public float minArrowSpeed = 20f;   // speed at the shortest valid draw
    public float maxArrowSpeed = 40f;   // speed at full draw
    [Range(0f, 1f)] public float drawHaptics = 0.25f;   // controller hum while drawing, 0 = off
    public bool debugLogs = true;
    [Tooltip("Shows a small ball at the string where the controller must go to load an arrow")]
    public bool showNockHint = true;

    [Header("Arrow shelf")]
    public Vector3 arrowOffset = new Vector3(-0.0266f, 0f, 0f);  // left, up, forward of the string centre
    public bool ignoreBowCollisions = true;

    [Header("Ring sight")]
    public Transform ringCenter;        // the "Center" child inside the ring
    public Transform eye;               // LeftEyeAnchor / RightEyeAnchor (the eye you aim with)
    public LayerMask aimMask = ~0;      // terrain and targets only. INCLUDE the target's layer
    public bool useTargetDistance = true;
    public float fixedDistance = 30f;

    [Header("Ring sight safety")]
    public float minAimDistance = 3f;
    public float maxSightAngle = 25f;
    public bool debugAim = false;

    [Header("Audio")]
    public AudioSource bowAudio;
    public AudioClip drawClip, releaseClip;

    Arrow arrow;
    bool drawing;
    bool wasHeld;
    bool triggerDown;
    bool prevTriggerDown;
    bool warnedSetup;
    float nextStatus;
    GameObject nockHint;
    Renderer nockHintRenderer;
    float lastDraw;
    Collider[] bowColliders;

    Vector3 Aim => nockRest.forward;
    Vector3 Back => -nockRest.forward;
    Vector3 Offset => nockRest.rotation * arrowOffset;

    void Awake()
    {
        if (stringLine != null)
        {
            stringLine.positionCount = 3;
            stringLine.useWorldSpace = true;
        }
        if (bow != null)
            bowColliders = bow.GetComponentsInChildren<Collider>(true);

        if (arrowAnchor == null)
        {
            var rig = FindFirstObjectByType<OVRCameraRig>();
            if (rig != null)
                arrowAnchor = arrowHand == OVRInput.Controller.LTouch ? rig.leftControllerAnchor : rig.rightControllerAnchor;
        }
        Log(arrowAnchor != null
            ? $"Arrow anchor = '{arrowAnchor.name}'"
            : "NO ARROW ANCHOR. Drag the transform that follows your arrow-hand controller into 'Arrow Anchor'.");

        Validate();
        CreateNockHint();
    }

    void Update()
    {
        if (bow == null || arrowAnchor == null || nockRest == null)
        {
            if (!warnedSetup) { warnedSetup = true; Err("Not running: 'Bow', 'Arrow Anchor' or 'Nock Rest' is empty. Assign them in the Inspector."); }
            return;
        }

        bool held = bow.IsHeld;

        // tutorial events: bow picked up / put down
        if (held != wasHeld)
        {
            wasHeld = held;
            if (held) GameEvents.OnBowGrabbed?.Invoke();
            else GameEvents.OnBowReleased?.Invoke();
        }

        // trigger with a small gap between "pressed" and "released" so it never flickers
        float index = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, arrowHand);
        float grip = OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, arrowHand);
        float trigger = drawButton == DrawButton.Trigger ? index
                      : drawButton == DrawButton.Grip ? grip
                      : Mathf.Max(index, grip);
        if (!triggerDown && trigger > triggerPress) triggerDown = true;
        else if (triggerDown && trigger < triggerRelease) triggerDown = false;

        Vector3 handPos = arrowAnchor.TransformPoint(pinchLocalOffset);

        UpdateNockHint(held, handPos);

        // tell the player (and you) why an arrow did not appear
        if (triggerDown && !drawing && Time.time >= nextStatus)
        {
            nextStatus = Time.time + 1f;
            float d = Vector3.Distance(handPos, nockRest.position);
            Log($"Draw button is down. Bow held: {held}. Controller is {d:0.00} m from the string rest (needs under {startDistance:0.00} m)");
        }
        prevTriggerDown = triggerDown;

        if (!drawing && held && triggerDown && GameEvents.CanShoot &&
            Vector3.Distance(handPos, nockRest.position) < startDistance)
            StartDraw();

        if (!drawing)
        {
            StraightString();
            return;
        }

        // Bow put down mid-draw: cancel
        if (!held)
        {
            CancelDraw();
            return;
        }

        // Trigger released: shoot with the last draw distance
        if (!triggerDown)
        {
            Release(lastDraw);
            StraightString();
            return;
        }

        // Only the distance BEHIND the string counts
        float draw = Mathf.Clamp(Vector3.Dot(handPos - nockRest.position, Back), 0f, maxDraw);
        lastDraw = draw;

        GameEvents.OnBowDrawn?.Invoke(draw / maxDraw);                  // tutorial: 0..1
        if (drawHaptics > 0f)
            GameSettings.Vibrate(0.3f, drawHaptics * (draw / maxDraw), arrowHand);

        PoseArrowAndString(draw);
    }

    void PoseArrowAndString(float draw)
    {
        Vector3 stringPoint = nockRest.position + Back * draw;
        Vector3 arrowPoint = stringPoint + Offset;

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

        if (Vector3.Angle(eyeRay, Aim) > maxSightAngle) return Aim;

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
        BowDraw.LastSightPoint = point;   // keeps your ArrowDebug script working (keep BowDraw.cs in the project)

        float t = Vector3.Distance(start, point) / Mathf.Max(speed, 0.01f);
        point += -Physics.gravity * 0.5f * t * t;

        Vector3 dir = (point - start).normalized;
        if (debugAim) Debug.DrawRay(start, dir * 30f, Color.red);
        return dir;
    }

    void StartDraw()
    {
        var obj = Instantiate(arrowPrefab, nockRest.position + Offset,
                              Quaternion.LookRotation(Aim, nockRest.up));
        arrow = obj.GetComponent<Arrow>();
        if (arrow == null)
        {
            Debug.LogWarning("Arrow prefab has no Arrow script!");
            Destroy(obj);
            return;
        }

        if (ignoreBowCollisions && bowColliders != null)
        {
            foreach (var a in obj.GetComponentsInChildren<Collider>())
                foreach (var b in bowColliders)
                    if (a != null && b != null) Physics.IgnoreCollision(a, b, true);
        }

        drawing = true;
        lastDraw = 0f;
        GameEvents.OnArrowNocked?.Invoke();   // tutorial: arrow is on the string
        Log("Arrow nocked");
        Pulse(0.6f, 0.08f);

        if (bowAudio != null && drawClip != null)
            bowAudio.PlayOneShot(drawClip, GameSettings.SfxVolume);
    }

    void Release(float drawDistance)
    {
        drawing = false;
        GameEvents.OnBowDrawn?.Invoke(0f);

        if (bowAudio != null)
        {
            bowAudio.Stop();
            if (releaseClip != null && drawDistance >= minDrawToFire)
                bowAudio.PlayOneShot(releaseClip, Mathf.Lerp(0.4f, 1f, drawDistance / maxDraw) * GameSettings.SfxVolume);
        }

        if (arrow != null)
        {
            if (drawDistance < minDrawToFire)
            {
                Log($"Draw too short ({drawDistance:0.00} m), no shot");
                Destroy(arrow.gameObject);
                StopHaptics();
            }
            else
            {
                float speed = SpeedFor(drawDistance);
                Vector3 dir = RingAim(arrow.transform.position, speed);
                Log($"Release at draw {drawDistance:0.00} m, speed {speed:0.0}");

                arrow.transform.rotation = Quaternion.LookRotation(dir, nockRest.up);
                arrow.Launch(dir * speed);
                Pulse(1f, 0.1f);   // kick when the arrow leaves
            }
        }
        else
        {
            StopHaptics();
        }
        arrow = null;
        lastDraw = 0f;
    }

    void CancelDraw()
    {
        drawing = false;
        GameEvents.OnBowDrawn?.Invoke(0f);
        if (bowAudio != null) bowAudio.Stop();
        if (arrow != null) Destroy(arrow.gameObject);
        arrow = null;
        lastDraw = 0f;
        StopHaptics();
        StraightString();
    }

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

    // ---- controller vibration ----
    void Pulse(float amplitude, float seconds)
    {
        GameSettings.Vibrate(1f, amplitude, arrowHand);
        CancelInvoke(nameof(StopHaptics));
        Invoke(nameof(StopHaptics), seconds);
    }

    void StopHaptics()
    {
        GameSettings.Vibrate(0f, 0f, arrowHand);
    }

    // ---- setup checks and the "put the controller here" ball ----
    void Validate()
    {
        if (bow == null) Err("'Bow' is empty. Drag the bow object (the one with BowHolder) into it.");
        if (nockRest == null) Err("'Nock Rest' is empty.");
        if (arrowPrefab == null) Err("'Arrow Prefab' is empty.");
        if (arrowAnchor == null) Err("'Arrow Anchor' is empty.");

        foreach (var old in FindObjectsByType<BowDraw>(FindObjectsSortMode.None))
            if (old.enabled)
                Err("The old BowDraw component is still enabled on '" + old.name + "'. Disable it.");
    }

    void CreateNockHint()
    {
        if (!showNockHint) return;

        nockHint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        nockHint.name = "NockHint";
        var col = nockHint.GetComponent<Collider>();
        col.enabled = false;
        Destroy(col);
        nockHint.transform.localScale = Vector3.one * 0.05f;
        nockHintRenderer = nockHint.GetComponent<Renderer>();
        nockHint.SetActive(false);
    }

    void UpdateNockHint(bool held, Vector3 handPos)
    {
        if (nockHint == null) return;

        bool show = held && !drawing && GameEvents.CanShoot;
        nockHint.SetActive(show);
        if (!show) return;

        nockHint.transform.position = nockRest.position;
        bool close = Vector3.Distance(handPos, nockRest.position) < startDistance;
        nockHintRenderer.material.color = close ? Color.green : Color.yellow;   // green = close enough, press the button
    }

    void Err(string message)
    {
        Debug.LogError("[BowDraw] SETUP: " + message);
    }

    void Log(string message)
    {
        if (debugLogs) Debug.Log("[BowDraw] " + message);
    }

    void OnDrawGizmos()
    {
        if (eye == null || ringCenter == null) return;
        Gizmos.color = Color.green;
        Gizmos.DrawRay(eye.position, (ringCenter.position - eye.position).normalized * 30f);
    }
}