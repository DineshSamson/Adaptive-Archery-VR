using UnityEngine;

[DefaultExecutionOrder(1000)]
public class HideBonesFirstPerson : MonoBehaviour
{
    public Transform[] bonesToHide;

    void LateUpdate()
    {
        foreach (var bone in bonesToHide)
            if (bone != null) bone.localScale = Vector3.zero;
    }
}