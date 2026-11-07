using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Arrow : MonoBehaviour
{
    public LayerMask stickMask = ~0;     // set to your target/environment layers
    public float graceTime = 0.1f;

    Rigidbody rb;
    bool flying;
    float launchTime;

    void Awake() => rb = GetComponent<Rigidbody>();

    public void Launch(Vector3 velocity)
    {
        transform.SetParent(null);
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.linearVelocity = velocity;        // use rb.velocity on older Unity
        flying = true;
        launchTime = Time.time;
        Destroy(gameObject, 20f);
    }

    void FixedUpdate()
    {
        if (flying && rb.linearVelocity.sqrMagnitude > 0.1f)
            rb.MoveRotation(Quaternion.LookRotation(rb.linearVelocity));
    }

    void OnCollisionEnter(Collision c)
    {
        if (!flying) return;
        if (Time.time - launchTime < graceTime) return;
        if ((stickMask.value & (1 << c.gameObject.layer)) == 0) return;

        flying = false;
        rb.isKinematic = true;
        transform.SetParent(c.transform, true);
    }
}