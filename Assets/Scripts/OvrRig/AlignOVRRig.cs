using System.Collections;
using UnityEngine;

public class AlignOVRRig : MonoBehaviour
{
    [SerializeField] OVRCameraRig rig;
    [SerializeField] Transform playerStart;   // forward = direction to the targets

    IEnumerator Start()
    {
        if (rig == null) rig = GetComponent<OVRCameraRig>();

        // Wait until the headset is actually tracking
        yield return new WaitForSeconds(0.5f);
        Recenter();

        // Re-align if the user long-presses the Meta button to recenter
        OVRManager.display.RecenteredPose += Recenter;
    }

    void OnDisable()
    {
        if (OVRManager.display != null)
            OVRManager.display.RecenteredPose -= Recenter;
    }

    public void Recenter()
    {
        Transform head = rig.centerEyeAnchor;

        Vector3 headFwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        Vector3 targetFwd = Vector3.ProjectOnPlane(playerStart.forward, Vector3.up);
        if (headFwd.sqrMagnitude < 0.001f) return;

        // 1. Rotate the rig around the head so the head faces PlayerStart's forward
        float angle = Vector3.SignedAngle(headFwd, targetFwd, Vector3.up);
        rig.transform.RotateAround(head.position, Vector3.up, angle);

        // 2. Move the rig so the head sits over PlayerStart (horizontal only)
        Vector3 delta = playerStart.position - head.position;
        delta.y = 0f;
        rig.transform.position += delta;
    }
}