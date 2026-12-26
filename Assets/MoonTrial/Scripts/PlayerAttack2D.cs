using System.Collections.Generic;
using UnityEngine;

namespace MoonTrial
{
    [DisallowMultipleComponent]
    public sealed class PlayerAttack2D : MonoBehaviour
    {
        [Header("判定点为 Player 的直接子物体，按朝右摆放")]
        public Transform attackPoint;
        public LayerMask hitLayers = 1;
        [Min(0.01f)] public float radius = 0.78f;
        [Min(1)] public int damage = 25;
        [Min(0.02f)] public float duration = 0.32f;
        [Min(0)] public float hitDelay = 0.24f;
        [Min(0)] public float cooldown = 0.28f;
        public bool IsAttacking { get; private set; }

        int direction = 1;
        bool pending;
        double hitAt, endAt, readyAt;
        readonly List<Collider2D> hits = new List<Collider2D>();
        readonly HashSet<IDamageable> victims = new HashSet<IDamageable>();

        [Header("四段普攻")]
        [Min(0)] public float comboWindow = 0.22f;
        public bool showCombo = true;
        public const string StepKey = "ComboStep";
        public int Step { get; private set; }
        int queued;
        Animator anim;
        bool comboEnabled;
        double chainUntil = -1;

        void Start()
        {
            var player = GetComponent<PlayerController2D>();
            anim = player && player.animator ? player.animator : GetComponentInChildren<Animator>();
            if (!anim || !anim.runtimeAnimatorController) return;
            foreach (var p in anim.parameters)
                if (p.name == StepKey && p.type == AnimatorControllerParameterType.Int)
                    comboEnabled = true;
        }

        public void QueueNext()
        {
            if (comboEnabled && IsAttacking && Step + queued < 4) queued++;
        }

        // 保留原控制器调用接口，收招后的短时间内也允许续招。
        public void TryStart(double now, int facing)
        {
            if (IsAttacking) return;
            bool chain = comboEnabled && Step > 0 && Step < 4 && now <= chainUntil + 0.00001;
            if (!chain && now + 0.00001 < readyAt) return;
            direction = facing;
            queued = 0;
            Begin(now, chain ? Step + 1 : 1);
            Tick(now);
        }

        void Begin(double now, int step)
        {
            Step = step;
            if (comboEnabled && anim && anim.runtimeAnimatorController)
                anim.SetInteger(StepKey, step);
            IsAttacking = pending = true;
            // 1A 沿用原值。2A、3A 各 4 帧，4A 共 8 帧，均为 12.5 FPS。
            float length = step == 1 ? Mathf.Max(0.02f, duration) : step == 4 ? 0.64f : 0.32f;
            float delay = step == 1 ? hitDelay : step == 4 ? 0.32f : 0.16f;
            hitAt = now + Mathf.Clamp(delay, 0f, length);
            endAt = now + length;
            readyAt = endAt + Mathf.Max(0f, cooldown);
            chainUntil = endAt + Mathf.Max(0f, comboWindow);
        }

        public void Tick(double now)
        {
            if (!IsAttacking) return;
            if (pending && now + 0.00001 >= hitAt)
            {
                pending = false;
                Strike();
            }
            if (now + 0.00001 < endAt) return;
            if (queued > 0 && Step < 4)
            {
                queued--;
                Begin(now, Step + 1);
            }
            else IsAttacking = false;
        }

        void OnGUI()
        {
            if (!showCombo || !comboEnabled || !IsAttacking) return;
            var player = GetComponent<PlayerController2D>();
            if (player && player.showDebug)
                GUI.Box(new Rect(12, 68, 150, 26), $"Combo  {Step}A  /  4");
        }

        Vector2 Center(int facing)
        {
            Vector3 offset = attackPoint ? attackPoint.localPosition : new Vector3(1.14f, 0.64f, 0f);
            offset.x = Mathf.Abs(offset.x) * facing;
            return transform.TransformPoint(offset);
        }

        void Strike()
        {
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(hitLayers);
            Physics2D.OverlapCircle(Center(direction), radius, filter, hits);
            victims.Clear();
            foreach (var hit in hits)
            {
                if (!hit || hit.transform.IsChildOf(transform)) continue;
                var target = hit.GetComponentInParent<IDamageable>();
                // 同一目标即使有多个碰撞体，本次攻击也只扣一次血。
                if (target != null && victims.Add(target))
                    target.TakeDamage(damage, Vector2.right * direction);
            }
        }

        void OnDisable()
        {
            IsAttacking = pending = false;
            Step = queued = 0;
            chainUntil = -1;
        }

        void OnDrawGizmos()
        {
            var player = GetComponent<PlayerController2D>();
            if (!player || !player.showDebug) return;
            Gizmos.color = IsAttacking ? Color.red : Color.yellow;
            Gizmos.DrawWireSphere(Center(IsAttacking ? direction : player.Facing), radius);
        }
    }
}
