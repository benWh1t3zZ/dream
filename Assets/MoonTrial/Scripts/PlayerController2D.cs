using UnityEngine;

namespace MoonTrial
{
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerController2D : MonoBehaviour
    {
        [Header("角色引用")]
        public Rigidbody2D body;
        public CapsuleCollider2D bodyCollider;
        public Animator animator;
        public SpriteRenderer art;
        public Transform feet;
        public LayerMask groundLayer;
        public bool artFacesLeft = true;

        [Header("行走与跳跃")]
        [Min(0.01f)] public float groundRadius = 0.42f;
        [Min(0)] public float moveSpeed = 6f;
        [Min(0.1f)] public float jumpSpeed = 13f;
        [UnityEngine.Serialization.FormerlySerializedAs("allowDoubleJump")]
        public bool allowAirJump = true;
        public bool allowAirControl = true;
        [Min(0f), Tooltip("脚底中心离开平台后，仍可使用地面跳的最大水平距离（游戏画面像素）")]
        public float coyotePixels = 4f;
        [Min(0f), Tooltip("地面跳宽限的最长秒数，防止贴着边缘下落时一直可用")]
        public float coyoteTime = 0.1f;
        [Min(1f), Tooltip("下落速度倍率，最大下落速度为起跳速度乘以该值")]
        public float fallSpeedMultiplier = 1.2f;

        [Header("预输入（秒）")]
        [Min(0f), Tooltip("跳跃、闪避和攻击提前按下时，保留最近一次输入，能执行时立即触发。填 0 关闭预输入。")]
        public float inputBufferTime = 0.12f;

        [Header("闪避   ·   距离按身位计算，无敌按物理帧计算")]
        [Min(0), InspectorName("闪避距离（身位）"), Tooltip("1 身位为角色碰撞体的高度。遇到墙壁会提前停下。")]
        public float dashDistance = 2.5f;
        [Min(0), InspectorName("无敌时间（帧）"), Tooltip("从闪避第一帧开始，最长持续到闪避结束。当前每帧 0.02 秒，填 0 可关闭。")]
        public int dashInvincibleFrames = 15;
        [Min(0.02f), InspectorName("闪避时长（秒）")] public float dashDuration = 0.48f;
        [Min(0.02f), InspectorName("闪避冷却（秒）"), Tooltip("闪避结束后开始计时，落地时清除剩余冷却。")]
        public float dashCooldown = 0.325f;
        public bool allowAirDash = true;
        public bool showDebug = true;

        // 编辑器和运行时共用这些参数名，运行时不按状态名播放。
        public const string Speed = "Speed", Ground = "IsGrounded";
        public const string Vertical = "VerticalVelocity", Jump = "Jump";
        public const string Dash = "IsDashing", Attack = "IsAttacking";

        public int Facing { get; private set; } = 1;
        public int VerticalInput { get; private set; }
        public int JumpCount { get; private set; }
        public bool GroundJumpAvailable { get; private set; }
        public bool AirJumpAvailable => allowAirJump && !airJumpUsed;
        public bool IsGrounded { get; private set; }
        public bool IsDashing { get; private set; }
        public bool IsInvulnerable { get; private set; }
        public bool IsAttacking => attack && attack.isActiveAndEnabled && attack.IsAttacking;

        PlayerAttack2D attack;
        Camera gameCamera;
        Bounds lastPlatform;
        double groundJumpUntil;
        bool airJumpUsed;
        float? jumpPressX;
        int axis;
        bool jumpKey, dashKey, attackKey, airDashUsed;
        enum ActionInput { None, Jump, Dash, Attack }
        ActionInput bufferedAction;
        double? pressedAt;
        double bufferedAt;
        double dashReady;
        int dashFrame, dashFrames;
        float dashVelocity;
        float? gravityBeforeAirDash;
        CapsuleCollider2D terrainCollider;
        float normalX;
        readonly ContactPoint2D[] contacts = new ContactPoint2D[16];
        RuntimeAnimatorController cachedController;
        AnimatorControllerParameter[] parameters;

        Vector2 Velocity
        {
#if UNITY_6000_0_OR_NEWER
            get => body.linearVelocity;
            set => body.linearVelocity = value;
#else
            get => body.velocity;
            set => body.velocity = value;
#endif
        }

        void Awake()
        {
            if (!body) body = GetComponent<Rigidbody2D>();
            if (!bodyCollider) bodyCollider = GetComponent<CapsuleCollider2D>();
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (!art) art = GetComponentInChildren<SpriteRenderer>();
            attack = GetComponent<PlayerAttack2D>();
            gameCamera = Camera.main;
            if (animator) animator.applyRootMotion = false;
            Face(1);
            if (!body || !bodyCollider || !feet || groundLayer.value == 0)
            {
                Debug.LogError("请绑定刚体、碰撞体、Feet 和 Ground Layer。", this);
                enabled = false;
            }
#if !ENABLE_LEGACY_INPUT_MANAGER
            Debug.LogWarning("请将 Active Input Handling 设为 Input Manager (Old) 或 Both。", this);
#endif
        }

        void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            axis = (Input.GetKey(GameControls.Right) ? 1 : 0) - (Input.GetKey(GameControls.Left) ? 1 : 0);
            VerticalInput = (Input.GetKey(GameControls.Up) ? 1 : 0) - (Input.GetKey(GameControls.Down) ? 1 : 0);
            bool jump = Input.GetKeyDown(GameControls.Jump);
            bool dash = Input.GetKeyDown(GameControls.Dash);
            bool strike = Input.GetKeyDown(GameControls.Attack);
            if (!jump && !dash && !strike) return;

            // 仅在新按下时覆盖上一次输入。长按不会反复续期。
            jumpKey = jump;
            dashKey = dash;
            attackKey = strike && !IsAttacking;
            pressedAt = Time.timeAsDouble;
            jumpPressX = jump ? feet.position.x : (float?)null;
            if (strike && IsAttacking)
            {
                // 连招仍由攻击组件处理，同一次按键不再触发新的普攻。
                bufferedAction = ActionInput.None;
                attack.QueueNext();
            }
#endif
        }

        void ReadActionBuffer(double now)
        {
            if (dashKey || jumpKey || attackKey)
            {
                // 同帧按下沿用闪避、跳跃、攻击的优先级，只保留一个待执行动作。
                bufferedAction = dashKey ? ActionInput.Dash : jumpKey ? ActionInput.Jump : ActionInput.Attack;
                bufferedAt = pressedAt ?? now;
            }
            else if (inputBufferTime <= 0f || now - bufferedAt > inputBufferTime + 0.00001)
            {
                bufferedAction = ActionInput.None;
            }
            else
            {
                dashKey = bufferedAction == ActionInput.Dash;
                jumpKey = bufferedAction == ActionInput.Jump;
                attackKey = bufferedAction == ActionInput.Attack;
            }
        }

        void ClearKeyPresses()
        {
            jumpKey = dashKey = attackKey = false;
            pressedAt = null;
            // 按下时的脚底位置仅用于第一次判定，避免预输入延长土狼距离。
            jumpPressX = null;
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            ClearKeyPresses();
            bufferedAction = ActionInput.None;
        }

        void Face(int direction)
        {
            if (direction != 0) Facing = direction;
            if (art) art.flipX = artFacesLeft == (Facing > 0);
        }

        bool OnFloor(float vy, Vector2 foot)
        {
            // 只认脚底圆内、法线朝上的真实接触，排除擦墙和顶头。
            if (vy > 0.05f) return false;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(groundLayer);
            Collider2D activeCollider = IsInvulnerable ? terrainCollider : bodyCollider;
            int count = activeCollider.GetContacts(filter, contacts);
            for (int i = 0; i < count; i++)
            {
                var contact = contacts[i];
                if (contact.normal.y <= 0.65f || Vector2.Distance(contact.point, foot) > groundRadius)
                    continue;
                // 胶囊圆角仍可能接触平台，按脚底中心越过边缘的时刻开始宽限。
                var platform = contact.collider == activeCollider ? contact.otherCollider : contact.collider;
                Bounds bounds = platform.bounds;
                if (foot.x < bounds.min.x || foot.x > bounds.max.x) continue;
                lastPlatform = bounds;
                return true;
            }
            return false;
        }

        void UpdateJumpBudget(float vy, double now)
        {
            Vector2 foot = body.position + (Vector2)(feet.position - body.transform.position);
            bool wasGrounded = IsGrounded;
            IsGrounded = OnFloor(vy, foot);
            if (IsGrounded)
            {
                // 只在落地那一帧刷新，站在地面上连续闪避仍要等冷却。
                if (!wasGrounded) dashReady = now;
                JumpCount = 0;
                airJumpUsed = airDashUsed = false;
                GroundJumpAvailable = true;
                groundJumpUntil = now + coyoteTime;
            }
            else if (GroundJumpAvailable)
            {
                float x = jumpPressX ?? foot.x;
                float overhang = Mathf.Max(lastPlatform.min.x - x, x - lastPlatform.max.x);
                float pixelSize = gameCamera && gameCamera.orthographic && gameCamera.pixelHeight > 0
                    ? 2f * gameCamera.orthographicSize / gameCamera.pixelHeight : 0f;
                GroundJumpAvailable = now <= groundJumpUntil && coyotePixels > 0f &&
                    overhang <= coyotePixels * pixelSize + 0.000001f;
            }
        }

        void StartDash(double now)
        {
            IsDashing = true;
            if (!IsGrounded) airDashUsed = true;
            dashFrame = 0;
            dashFrames = Mathf.Max(1, Mathf.RoundToInt(dashDuration / Time.fixedDeltaTime));
            float duration = dashFrames * Time.fixedDeltaTime;
            dashVelocity = Facing * dashDistance * bodyCollider.bounds.size.y / duration;
            dashReady = now + duration + dashCooldown;
        }

        void RestoreDashGravity()
        {
            if (!gravityBeforeAirDash.HasValue) return;
            if (body) body.gravityScale = gravityBeforeAirDash.Value;
            gravityBeforeAirDash = null;
        }

        void SetInvulnerable(bool active)
        {
            if (active == IsInvulnerable) return;
            if (active)
            {
                // 暂停角色碰撞箱，独立的地形胶囊只与地板、平台和边界交互。
                if (!terrainCollider)
                {
                    var terrain = new GameObject("闪避 · 仅地形碰撞");
                    terrain.layer = LayerMask.NameToLayer("Ignore Raycast");
                    terrain.transform.SetParent(bodyCollider.transform, false);
                    terrainCollider = terrain.AddComponent<CapsuleCollider2D>();
                }
                terrainCollider.direction = bodyCollider.direction;
                terrainCollider.size = bodyCollider.size;
                terrainCollider.offset = bodyCollider.offset;
                terrainCollider.sharedMaterial = bodyCollider.sharedMaterial;
                terrainCollider.excludeLayers = ~groundLayer.value;
            }
            IsInvulnerable = active;
            if (terrainCollider) terrainCollider.enabled = active;
            if (bodyCollider) bodyCollider.enabled = !active;
        }

        void FixedUpdate()
        {
            if (!body || !bodyCollider || !feet) return;
            double now = Time.fixedTimeAsDouble;
            Vector2 v = Velocity;
            UpdateJumpBudget(v.y, now);

            if (IsDashing && ++dashFrame >= dashFrames) IsDashing = false;
            if (attack && attack.isActiveAndEnabled) attack.Tick(now);
            ReadActionBuffer(now);
            bool jumped = false;
            if (!IsDashing && !IsAttacking)
            {
                Face(axis);
                // 关闭空中控制时才保留起跳时的水平速度。
                if (IsGrounded || allowAirControl) normalX = axis * moveSpeed;
                if (dashKey && now + 0.00001 >= dashReady &&
                    (IsGrounded || (allowAirDash && !airDashUsed)))
                {
                    StartDash(now);
                }
                else if (jumpKey && (GroundJumpAvailable || AirJumpAvailable))
                {
                    // 宽限内优先用地面跳。直接走下平台也始终保留一次空跳。
                    if (!GroundJumpAvailable) airJumpUsed = true;
                    GroundJumpAvailable = false;
                    JumpCount++;
                    jumped = true;
                    IsGrounded = false;
                    v.y = jumpSpeed;
                }
                else if (attackKey && attack && attack.isActiveAndEnabled)
                    attack.TryStart(now, Facing);

                if (jumped || IsDashing || IsAttacking) bufferedAction = ActionInput.None;
            }

            ClearKeyPresses();
            SetInvulnerable(IsDashing && dashFrame < dashInvincibleFrames);
            v.x = IsDashing ? dashVelocity : IsAttacking ? 0f : normalX;
            if (IsDashing && !IsGrounded)
            {
                // 上升和下落时都沿水平方向闪避，结束后从当前高度自然下落。
                gravityBeforeAirDash ??= body.gravityScale;
                body.gravityScale = 0f;
                v.y = 0f;
            }
            else RestoreDashGravity();

            if (!IsDashing && !IsGrounded && v.y <= 0f)
            {
                // 相同高度差下速度与重力的平方根成正比。Unity 在本步末尾再施加一次基础重力。
                float gravityStep = Physics2D.gravity.y * body.gravityScale * Time.fixedDeltaTime;
                v.y += gravityStep * (fallSpeedMultiplier * fallSpeedMultiplier - 1f);
                v.y = Mathf.Max(v.y, -jumpSpeed * fallSpeedMultiplier - gravityStep);
            }
            Velocity = v;
            Animate(v, jumped);
        }

        bool Has(string key, AnimatorControllerParameterType type)
        {
            foreach (var p in parameters)
                if (p.name == key && p.type == type) return true;
            return false;
        }

        void SetFlag(string key, bool value)
        {
            if (Has(key, AnimatorControllerParameterType.Bool)) animator.SetBool(key, value);
        }

        void Animate(Vector2 v, bool jumped)
        {
            if (!animator || !animator.isActiveAndEnabled ||
                !animator.runtimeAnimatorController || !animator.isInitialized) return;
            if (cachedController != animator.runtimeAnimatorController || parameters == null)
            {
                cachedController = animator.runtimeAnimatorController;
                parameters = animator.parameters;
            }
            if (Has(Speed, AnimatorControllerParameterType.Float)) animator.SetFloat(Speed, Mathf.Abs(v.x));
            if (Has(Vertical, AnimatorControllerParameterType.Float)) animator.SetFloat(Vertical, v.y);
            SetFlag(Ground, IsGrounded);
            SetFlag(Dash, IsDashing);
            SetFlag(Attack, IsAttacking);
            if (Has(Jump, AnimatorControllerParameterType.Trigger))
            {
                if (jumped) animator.SetTrigger(Jump);
                else if (IsGrounded || IsDashing || IsAttacking) animator.ResetTrigger(Jump);
            }
        }

        void OnDisable()
        {
            RestoreDashGravity();
            SetInvulnerable(false);
            if (IsDashing && body) Velocity = new Vector2(0f, Velocity.y);
            axis = VerticalInput = 0;
            normalX = 0f;
            GroundJumpAvailable = false;
            ClearKeyPresses();
            bufferedAction = ActionInput.None;
            IsDashing = false;
        }

        void OnGUI()
        {
            if (!showDebug) return;
            GUI.Box(new Rect(12, 12, 380, 52),
                $"Ground {IsGrounded}   Ground jump {(GroundJumpAvailable ? 1 : 0)}   Air jump {(AirJumpAvailable ? 1 : 0)}   Vertical {VerticalInput}\n" +
                $"Dash {IsDashing}   Invincible {IsInvulnerable}   Attack {IsAttacking}   Facing {Facing}");
        }

        void OnDrawGizmos()
        {
            if (!showDebug) return;
            Gizmos.color = IsGrounded ? Color.green : Color.red;
            if (feet) Gizmos.DrawWireSphere(feet.position, groundRadius);
            Vector3 p = transform.position + Vector3.up * 1.85f;
            Vector3 d = Vector3.right * Facing;
            Gizmos.color = IsDashing ? Color.magenta : Color.cyan;
            Gizmos.DrawLine(p, p + d);
            Gizmos.DrawLine(p + d, p + d * 0.8f + Vector3.up * 0.12f);
            Gizmos.DrawLine(p + d, p + d * 0.8f - Vector3.up * 0.12f);
            Collider2D active = IsInvulnerable ? terrainCollider : bodyCollider;
            if (IsDashing && active)
                Gizmos.DrawWireCube(active.bounds.center, active.bounds.size);
        }
    }
}
