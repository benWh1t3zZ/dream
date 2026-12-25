using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public sealed class PlayerMovement : MonoBehaviour
{
    [SerializeField, Min(0)] private float moveSpeed = 7f;
    [SerializeField, Min(0)] private float jumpSpeed = 12f;

    private Rigidbody2D body;
    private float direction;
    private bool jumpRequested;
    private ContactFilter2D floorFilter;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        // Only contacts facing up can support a jump.
        floorFilter.SetNormalAngle(45f, 135f);
    }

    private void Update()
    {
        bool left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
        direction = (right ? 1 : 0) - (left ? 1 : 0);
        jumpRequested |= Input.GetKeyDown(KeyCode.Space);
    }

    private void FixedUpdate()
    {
        Vector2 velocity = body.velocity;
        velocity.x = direction * moveSpeed;
        if (jumpRequested && body.IsTouching(floorFilter))
            velocity.y = jumpSpeed;

        jumpRequested = false;
        body.velocity = velocity;
    }
}
