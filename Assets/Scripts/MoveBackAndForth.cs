
using UnityEngine;

public class MoveBackAndForth : MonoBehaviour
{
    [SerializeField] private float moveDistance = 0.2f;
    [SerializeField] private float moveSpeed = 0.5f;

    private Vector3 startPosition;
    private float timer;

    private void OnEnable()
    {
        startPosition = transform.localPosition;
        timer = 0f;
    }

    private void Update()
    {
        timer += Time.deltaTime * moveSpeed;

        float movement = Mathf.PingPong(timer, moveDistance * 2f) - moveDistance;

        transform.localPosition = startPosition + Vector3.right * movement;
    }
}
