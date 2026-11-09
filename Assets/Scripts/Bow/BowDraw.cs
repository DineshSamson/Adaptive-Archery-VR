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
    public float maxArrowSpeed = 30f;

    Arrow arrow;
    bool drawing;

    [Header("Audio")]
    public AudioSource bowAudio;
    public AudioClip drawClip, releaseClip;

    void Awake()
    {
        if (stringLine != null)
        {
            stringLine.positionCount = 3;
            stringLine.useWorldSpace = true;
        }
    }

    void Update()
    {
        bool held = bowGrabbable != null && bowGrabbable.SelectingPointsCount > 0;
        bool pinching = arrowHand.GetFingerIsPinching(HandFinger.Index);
        bool tracked = GetPinchPosition(out Vector3 pinchPos);

        if (!drawing && held && pinching && tracked &&
            Vector3.Distance(pinchPos, nockRest.position) < startDistance)
            StartDraw();

        if (drawing)
        {
            Vector3 pull = Vector3.ClampMagnitude(pinchPos - nockRest.position, maxDraw);
            Vector3 pullPoint = nockRest.position + pull;
            //Vector3 aim = (arrowRestPoint.position - pullPoint).normalized;
            Vector3 aim = nockRest.forward;

            // release check first, so nothing can block it
            if (!pinching || !tracked)
            {
                Release(pull.magnitude, aim);
                UpdateString(nockRest.position);
                return;
            }

            if (arrow != null)
                arrow.transform.SetPositionAndRotation(pullPoint, Quaternion.LookRotation(aim));
            UpdateString(pullPoint);
        }
        else UpdateString(nockRest.position);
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
        var obj = Instantiate(arrowPrefab, nockRest.position, nockRest.rotation);
        arrow = obj.GetComponent<Arrow>();
        if (arrow == null)
        {
            Debug.LogWarning("Arrow prefab has no Arrow script!");
            Destroy(obj);
            return;
        }
        drawing = true;
        if (bowAudio != null && drawClip != null) 
            bowAudio.PlayOneShot(drawClip);
    }

    void Release(float drawDistance, Vector3 aim)
    {
        drawing = false;

        if (bowAudio != null)
        {
            bowAudio.Stop();                                   // cut the draw creak
            if (releaseClip != null && drawDistance >= minDrawToFire)
                bowAudio.PlayOneShot(releaseClip, Mathf.Lerp(0.4f, 1f, drawDistance / maxDraw));
        }

        if (drawDistance < minDrawToFire) { Destroy(arrow.gameObject); }
        else arrow.Launch(aim * maxArrowSpeed * (drawDistance / maxDraw));
        arrow = null;
    }

    void UpdateString(Vector3 mid)
    {
        if (stringLine == null || stringTop == null || stringBottom == null) return;
        stringLine.SetPosition(0, stringTop.position);
        stringLine.SetPosition(1, mid);
        stringLine.SetPosition(2, stringBottom.position);
    }
}