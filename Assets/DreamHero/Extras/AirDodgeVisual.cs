using UnityEngine;

// Call Begin before the first movement tick. Sample after moving the player.
public sealed class AirDodgeVisual : MonoBehaviour
{
    public SpriteRenderer actor, meteor;
    public Sprite[] frames; // 001..028, AirDodgeFX
    SpriteRenderer ghost;
    Sprite saved;
    Color tint;
    bool active;

    public bool Begin()
    {
        if (active || !actor || !actor.sprite || !meteor || frames == null || frames.Length != 28) return false;
        active = true;
        saved = actor.sprite;
        tint = actor.color;
        ghost = new GameObject("Air pose").AddComponent<SpriteRenderer>();
        ghost.transform.SetPositionAndRotation(actor.transform.position, actor.transform.rotation);
        ghost.transform.localScale = actor.transform.lossyScale;
        ghost.sprite = saved;
        ghost.flipX = meteor.flipX = actor.flipX;
        ghost.flipY = meteor.flipY = actor.flipY;
        ghost.sortingLayerID = meteor.sortingLayerID = actor.sortingLayerID;
        ghost.sortingOrder = actor.sortingOrder - 1;
        meteor.sortingOrder = actor.sortingOrder + 1;
        meteor.enabled = true;
        Sample(0);
        return true;
    }

    static float Ease(float a, float b, float f) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, f));

    public static bool CanMove(float f) => f >= 21f;
    public static float ForwardPixels(float f, float speedPxPerSecond = 390f) =>
        DistancePixels(f) + Mathf.Max(0f, f - 21f) * speedPxPerSecond / 60f;
    public static float DistancePixels(float f) => Mathf.Round(468f * Ease(8, 21, f));

    public void Sample(float f)
    {
        if (!active) return;
        if (f >= 28) { End(); return; }
        if (!CanMove(f)) actor.sprite = saved;
        Color c = tint;
        c.a *= 1 - Ease(3, 10, f) + Ease(17, 23, f);
        actor.color = c;
        meteor.sprite = frames[Mathf.Clamp(Mathf.FloorToInt(f), 0, 27)];
        ghost.color = new Color(.72f, .74f, 1f, tint.a * .74f * Ease(2, 7, f) * (1 - Ease(9, 22, f)));
    }

    public void End()
    {
        if (!active) return;
        if (actor) actor.color = tint;
        if (meteor) meteor.enabled = false;
        if (ghost) Destroy(ghost.gameObject);
        active = false;
    }
    void OnDisable() { End(); }
}
