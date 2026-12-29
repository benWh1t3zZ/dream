using UnityEngine;
using UnityEngine.Events;

namespace DreamHero
{
    // Attach to the actor root. Call TryCancel before checking the ordinary attack lock.
    public sealed class PrismCancel : MonoBehaviour
    {
        public DreamCancelSet frames;
        public Animator animator;
        public SpriteRenderer actor;
        public Rigidbody2D body;
        public LayerMask solidLayers = ~0;
        public bool driveBody = true;
        public bool checkSprite = true;
        public string idleState = "Base Layer.Idle", runState = "Base Layer.Run";
        public Collider2D[] meleeHitboxes = new Collider2D[0];
        public UnityEvent cancelOldAttack = new UnityEvent();
        public UnityEvent finished = new UnityEvent();
        public bool Active { get; private set; }
        public bool RunAfter { get; private set; }
        public int Facing { get; private set; }
        public float AgeFrames => Mathf.Max(0f, (Time.time - start) * 60f);
        public float DurationFrames => RunAfter ? 28 : 40;
        public float WorldPerPixel { get; private set; }

        readonly RaycastHit2D[] hits = new RaycastHit2D[16];
        SpriteRenderer echo;
        float start, lastDistance, fixedAge;
        Color oldColor;
        bool wasEnabled;

        public static float Pixels(float f, bool run)
        {
            float t = Mathf.Clamp01(f/13f);
            return 468f*t*t*(3-2*t) + (run ? 6.5f*Mathf.Clamp(f,0,28) : 0f);
        }

        public bool TryCancel(bool runAfter)
        {
            if (!isActiveAndEnabled || Active || !actor || !actor.sprite || !animator ||
                !frames || !frames.Ready || (driveBody && !body)) return false;
            if (checkSprite && !frames.Allows(actor.sprite)) return false;
            string target = runAfter ? runState : idleState;
            if (!animator.runtimeAnimatorController || !animator.HasState(0, Animator.StringToHash(target))) {
                Debug.LogWarning("Dream Hero: check layer 0 state path: " + target, this);
                return false;
            }
            RunAfter = runAfter;
            oldColor = actor.color;
            WorldPerPixel = Mathf.Abs(actor.transform.lossyScale.x) / actor.sprite.pixelsPerUnit;
            Facing = (actor.flipX ? 1 : -1) * (actor.transform.lossyScale.x < 0 ? -1 : 1);
            echo = new GameObject("Prism pose").AddComponent<SpriteRenderer>();
            echo.transform.SetPositionAndRotation(actor.transform.position, actor.transform.rotation);
            echo.transform.localScale = actor.transform.lossyScale;
            echo.gameObject.layer = actor.gameObject.layer;
            echo.flipX = actor.flipX;
            echo.flipY = actor.flipY;
            echo.sprite = actor.sprite;
            echo.sharedMaterial = actor.sharedMaterial;
            echo.sortingLayerID = actor.sortingLayerID;
            echo.sortingOrder = actor.sortingOrder - 1;
            echo.color = oldColor;
            wasEnabled = animator.enabled;
            animator.enabled = false;
            start = Time.time;
            fixedAge = lastDistance = 0;
            Active = true;
            foreach (var box in meleeHitboxes) if (box && box.isTrigger) box.enabled = false;
            cancelOldAttack.Invoke();
            if (Active) Sample(0);
            return true;
        }

        void Sample(float f)
        {
            int k = Mathf.Clamp(Mathf.FloorToInt(f), 0, (int)DurationFrames-1);
            actor.sprite = k < 8 ? frames.meteor[k+8] : (RunAfter ? frames.toRun : frames.toIdle)[k+8];
            if (echo) {
                Color c = Color.Lerp(oldColor, new Color(.66f,.76f,1f,oldColor.a), Mathf.Clamp01(f/4f));
                c.a *= 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,15,f));
                echo.color = c;
                if (f >= 15) Destroy(echo.gameObject);
            }
        }

        void FixedUpdate()
        {
            if (!Active || !driveBody) return;
            fixedAge = Mathf.Min(DurationFrames, fixedAge + Time.fixedDeltaTime * 60f);
            float d = Pixels(fixedAge, RunAfter);
            float step = Mathf.Max(0f,d-lastDistance)*WorldPerPixel;
            lastDistance = d;
            if (step <= 0f) return;
            Vector2 dir = Vector2.right * Facing;
            var filter = new ContactFilter2D();
            filter.SetLayerMask(solidLayers);
            filter.useTriggers = false;
            int count = body.Cast(dir,filter,hits,step+.01f);
            for(int i=0;i<count;i++)
                if (Vector2.Dot(hits[i].normal,dir) < -.3f)
                    step = Mathf.Min(step,Mathf.Max(0f,hits[i].distance-.01f));
            body.MovePosition(body.position + dir * step);
        }

        void LateUpdate()
        {
            if (!Active) return;
            float f = AgeFrames;
            Sample(f);
            if (f < DurationFrames || (driveBody && fixedAge < DurationFrames)) return;
            Release();
            if (animator && animator.isActiveAndEnabled)
                animator.Play(RunAfter ? runState : idleState, 0, RunAfter ? 36f/168f : 0f);
            finished.Invoke();
        }

        // Use before switching to death, forced stun, or returning this object to a pool.
        public void Abort() { if (Active) Release(); }

        void Release()
        {
            Active = false;
            if (echo) Destroy(echo.gameObject);
            if (animator) animator.enabled = wasEnabled;
            if (actor) actor.color = oldColor;
        }

        void OnDisable() { Abort(); }
    }
}
