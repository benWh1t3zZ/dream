using UnityEngine;

[RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
public sealed class TravellerView : MonoBehaviour
{
    private Rigidbody2D body;
    private Animator animator;
    private SpriteRenderer visual;
    private ContactFilter2D floor;
    private string current;

    private void Awake()
    {
        body = GetComponentInParent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        visual = GetComponent<SpriteRenderer>();
        floor.SetNormalAngle(45, 135);
    }

    private void Update()
    {
        Vector2 velocity = body.velocity;
        bool moving = Mathf.Abs(velocity.x) > 0.05f;
        if (moving) visual.flipX = velocity.x > 0;
        bool airborne = velocity.y > 0.1f || !body.IsTouching(floor);
        string next = airborne ? "jump" : moving ? "run" : "idle";
        if (next == current) return;
        animator.Play(next, 0, 0f);
        current = next;
    }
}
