using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody), typeof(PlayerInput))]
public sealed class PlayerController : MonoBehaviour
{
    [SerializeField] private float moveForce = 22f;
    [SerializeField] private RoundController round;

    private Rigidbody body;
    private Vector2 moveInput;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
    }

    // Player Input sends the Move action to this method.
    private void OnMove(InputValue value)
    {
        moveInput = Vector2.ClampMagnitude(value.Get<Vector2>(), 1f);
    }

    private void FixedUpdate()
    {
        if (round.IsPlaying)
        {
            Vector3 direction = new Vector3(moveInput.x, 0f, moveInput.y);
            body.AddForce(direction * moveForce);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("PickUp"))
        {
            round.Collect(other.gameObject);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.collider.CompareTag("Enemy"))
        {
            round.CaughtByEnemy();
        }
    }

    public void StopMovement()
    {
        moveInput = Vector2.zero;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
    }
}
