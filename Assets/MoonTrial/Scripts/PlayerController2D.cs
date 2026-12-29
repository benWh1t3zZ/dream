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

        [Header("棱镜闪避 · 冷却按秒，无敌按物理步")]
        [Min(0)] public int dashInvincibleFrames = 15;
        [Min(0)] public float dashCooldown = 0.325f;
        public bool allowAirDash = true;
        public bool showDebug = true;

        // 保留旧版编辑器工具依赖的常量。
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
        int dashFrame;
        
        float? gravityBeforeAirDash;
        CapsuleCollider2D terrainCollider;
        float normalX;
        readonly ContactPoint2D[] contacts = new ContactPoint2D[16];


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
            if (!body || !bodyCollider || !feet || !art || groundLayer.value == 0)
            {
                Debug.LogError("请绑定刚体、碰撞体、Feet 和 Ground Layer。", this);
                enabled = false;
            }
            view = new PrismPlayback(art);
            if(!view.Ready){enabled=false;return;}
            if(animator) animator.enabled=false;
            body.collisionDetectionMode=CollisionDetectionMode2D.Continuous;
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
            attackKey = strike;
            pressedAt = Time.timeAsDouble;
            jumpPressX = jump ? feet.position.x : (float?)null;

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

        PrismPlayback view;
        bool air,runExit,second,dead,interrupted;
        float DashEnd => air?21:(runExit?36:48)-(interrupted?8:0);
        double dashStart,deathStart;
        float savedY;
        float Units => Mathf.Abs(art.transform.lossyScale.x)/120f;
        float RunRate => Mathf.Max(.1f,moveSpeed/Mathf.Max(.01f,390*Units));
        public bool IsDead => dead;
        public bool DeathFinished => dead && Time.timeAsDouble-deathStart>=6;
        [ContextMenu("Prism/Preview Death")]
        public void Die()
        {
            if(!Application.isPlaying || dead || view==null)return;
            dead=true;deathStart=Time.timeAsDouble;
            if(attack)attack.Cancel();
            IsDashing=false;RestoreDashGravity();SetInvulnerable(false);
            ClearKeyPresses();bufferedAction=ActionInput.None;axis=0;normalX=0;
            Velocity=Vector2.zero;view.Clear();view.Play("Death",deathStart);
        }
        [ContextMenu("Prism/Revive")]
        public void Revive()
        {
            if(!Application.isPlaying || !dead)return;
            dead=false;dashReady=0;second=false;
            ClearKeyPresses();bufferedAction=ActionInput.None;
            view.Clear();view.Play("Idle",Time.timeAsDouble);
        }
        void StartDash(double now)
        {
            air=!IsGrounded;
            runExit=axis!=0;
            if(air)airDashUsed=true;
            interrupted=IsAttacking;
            if(interrupted || air)view.Snapshot(now,air);
            if(attack)attack.Cancel();
            Face(axis);
            view.SyncFx();
            dashStart=now;
            IsDashing=true;dashFrame=0;
            dashReady=now+DashEnd/60.0+dashCooldown;
            if(air){savedY=Velocity.y;gravityBeforeAirDash=body.gravityScale;body.gravityScale=0;}
            bufferedAction=ActionInput.None;
        }
        float Travel(float f)
        {
            float d=Mathf.SmoothStep(0,468,Mathf.InverseLerp(!air&&interrupted?0:8,!air&&interrupted?13:21,f))*Units;
            if(!air&&runExit)d+=moveSpeed*Mathf.Clamp(f,0,DashEnd)/60;
            return d;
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
            if(!body || !bodyCollider || !feet || view==null || !view.Ready)return;
            if(dead){Velocity=new Vector2(0,Velocity.y);ClearKeyPresses();return;}
            double now=Time.fixedTimeAsDouble;float dt=Time.fixedDeltaTime;
            Vector2 v=Velocity;
            bool before=IsGrounded;
            UpdateJumpBudget(v.y,now);
            if(!before && IsGrounded)landPending=true;
            if(IsDashing && (now-dashStart)*60+.0001 >=DashEnd)
            {
                IsDashing=false; SetInvulnerable(false);
                if(air){RestoreDashGravity();v.y=savedY;}
                else view.Play(runExit?"Run":"Idle",now,runExit?36:0,runExit?RunRate:1);
            }
            ReadActionBuffer(now);
            // A dodge requested on the damage tick is processed before the hit.
            if(!IsDashing && dashKey && now+.00001>=dashReady && (IsGrounded || (allowAirDash && !airDashUsed)))
                StartDash(now);
            bool wantsJump=jumpKey && (GroundJumpAvailable||AirJumpAvailable);
            if(IsDashing){
                float f=(float)((now-dashStart)*60);
                SetInvulnerable(dashFrame++ < dashInvincibleFrames);
                v.x=Facing*(Travel(f+60*dt)-Travel(f))/dt;
                if(air)v.y=0;
                Velocity=v;ClearKeyPresses();return;
            }
            bool held=IsAttacking;
            if(held){
                attack.Tick(now,axis,IsGrounded,attackKey);
                if(attackKey)bufferedAction=ActionInput.None;
                if(!IsAttacking) view.Play(attack.IntoRun?"Run":"Idle",now,attack.IntoRun?1:attack.IdleResume,attack.IntoRun?RunRate:1);
            }
            if(!IsAttacking){
                Face(axis);
                if(IsGrounded||allowAirControl)normalX=axis*moveSpeed;
                if(wantsJump){
                    second=!GroundJumpAvailable;
                    if(second)airJumpUsed=true;
                    GroundJumpAvailable=false;JumpCount++;IsGrounded=false;landPending=false;
                    v.y=jumpSpeed; view.Play(second?"DoubleJump":"Jump",now,second?0:14);
                    bufferedAction=ActionInput.None;
                }
                else if(!held && attackKey && attack && attack.isActiveAndEnabled){
                    attack.TryStart(now,Facing);
                    if(IsAttacking)bufferedAction=ActionInput.None;
                }
            }
            if(IsAttacking){
                Face(attack.Direction);
                v.x=attack.HorizontalSpeed(now,dt,Units);
            }
            else v.x=normalX;
            if(!IsGrounded && v.y<=0){
                float step=Physics2D.gravity.y*body.gravityScale*dt;
                v.y+=step*(fallSpeedMultiplier*fallSpeedMultiplier-1);
                v.y=Mathf.Max(v.y,-jumpSpeed*fallSpeedMultiplier-step);
            }
            Velocity=v;ClearKeyPresses();
        }
        bool landPending;
        void LateUpdate()
        {
            if(view==null || !view.Ready)return;
            double now=Time.timeAsDouble;
            view.Effects(now);
            if(dead){view.Show("Death",view.Elapsed(now));return;}
            if(IsDashing){
                float f=(float)((now-dashStart)*60);
                if(!air){
                    int i=Mathf.Max(0,(int)f)+(interrupted?8:0);
                    view.Show(interrupted && i<16?"AirDodgeFX":runExit?"DodgeRun":"Dodge",i);
                }
                return;
            }
            if(IsAttacking){view.Show(attack.Clip,attack.Frame(now));landPending=false;return;}
            view.Locomotion(now,IsGrounded,axis!=0,Velocity.y,second,landPending,RunRate);
            if(IsGrounded)second=false;
            landPending=false;
        }
        void OnDisable()
        {
            if(view!=null && art)view.Clear();
            if(attack)attack.Cancel();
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
    // No Animator or second motion controller writes to this renderer.
    internal sealed class PrismPlayback
    {
        readonly SpriteRenderer art;
        readonly System.Collections.Generic.Dictionary<string,Sprite[]> bank =
            new System.Collections.Generic.Dictionary<string,Sprite[]>();
        SpriteRenderer echo, fx;
        Color original;
        double echoStart, fxStart=-100;
        string state;
        double start;
        float rate=1;
        public bool Ready=true;
        public bool Dead => state=="Death";
        public PrismPlayback(SpriteRenderer sr)
        {
            art=sr; original=art.color;
            string[] names={"Idle","Run","Jump","DoubleJump","FallToRun","SecondToRun","AirDodgeFX","Dodge","DodgeRun",
                "A1","A2","A3","Exit1","Exit2","Exit3","AttackToRun1","AttackToRun2","AttackToRun3",
                "Stop_021","Stop_042","Stop_063","Stop_084","Stop_105","Stop_126","Stop_147","Stop_168","Death"};
            int[] counts={180,168,87,76,13,13,28,48,36,26,32,36,24,26,30,24,26,30,39,39,39,39,39,39,39,39,360};
            for(int j=0;j<names.Length;j++){
                string name=names[j];
                Sprite[] frames=Resources.LoadAll<Sprite>("PrismFollow/"+name);
                ArraySort(frames);
                if(frames.Length!=counts[j]){Debug.LogError("PrismFollow: "+name+" needs "+counts[j]+" frames.");Ready=false;}
                bank[name]=frames;
            }
            if(Ready) art.sprite=bank["Idle"][0];
        }
        static void ArraySort(Sprite[] a){System.Array.Sort(a,(l,r)=>string.CompareOrdinal(l.name,r.name));}
        SpriteRenderer Copy(string name,bool moving)
        {
            var r=new GameObject(name).AddComponent<SpriteRenderer>();
            r.gameObject.layer=art.gameObject.layer;
            if(moving)r.transform.SetParent(art.transform,false);
            else{
                r.transform.SetPositionAndRotation(art.transform.position,art.transform.rotation);
                r.transform.localScale=art.transform.lossyScale;
            }
            r.sharedMaterial=art.sharedMaterial;
            r.flipX=art.flipX; r.flipY=art.flipY;
            r.sortingLayerID=art.sortingLayerID;
            r.sortingOrder=art.sortingOrder+(moving?1:-1);
            return r;
        }
        public void Clear()
        {
            if(echo)Object.Destroy(echo.gameObject);
            if(fx)Object.Destroy(fx.gameObject);
            echo=fx=null;fxStart=-100;art.color=original;state=null;
        }
        public void SyncFx(){if(fx)fx.flipX=art.flipX;}
        public void Snapshot(double now,bool air)
        {
            if(echo)Object.Destroy(echo.gameObject);
            echo=Copy("Prism afterimage",false);
            echoStart=now;echo.sprite=art.sprite;echo.color=original;
            if(air){if(!fx)fx=Copy("Air meteor",true);fxStart=now;}
        }
        public void Play(string name,double now,float offset=0,float speed=1)
        {
            state=name;rate=speed;start=now-offset/(60*rate);
        }
        public void Show(string name,float u){
            var a=bank[name];
            art.sprite=a[Mathf.Clamp((int)u,0,a.Length-1)];
        }
        public float Elapsed(double now)=>Mathf.Max(0,(float)((now-start)*60*rate));
        public void Effects(double now)
        {
            if(echo){
                float u=(float)((now-echoStart)*60);
                var c=Color.Lerp(original,new Color(.64f,.75f,1,original.a),Mathf.Clamp01(u/4));
                c.a*=1-Mathf.SmoothStep(0,1,u/16);
                echo.color=c;
                if(u>=16){Object.Destroy(echo.gameObject);echo=null;}
            }
            float f=(float)((now-fxStart)*60);
            if(fx && f<28){
                fx.sprite=bank["AirDodgeFX"][Mathf.Clamp((int)f,0,27)];
                var c=original;c.a*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,10,f))+Mathf.SmoothStep(0,1,Mathf.InverseLerp(17,23,f));
                art.color=c;
            }else if(fx){fx.enabled=false;Object.Destroy(fx.gameObject);fx=null;art.color=original;}
        }
        public void Locomotion(double now,bool ground,bool moving,float vy,bool second,bool landed,float runRate)
        {
            if(!ground){
                if(state!="Jump" && state!="DoubleJump")Play(second?"DoubleJump":"Jump",now,second?0:15);
                float phase=Elapsed(now);
                int apex=second?20:38,contact=second?51:62;
                if(vy>0) Show(state,Mathf.Min(apex,phase));
                else{
                    float t=Mathf.Clamp01(-vy/16f);
                    if(moving && t>.58f) Show(second?"SecondToRun":"FallToRun",Mathf.InverseLerp(.58f,1,t)*11);
                    else Show(state,apex+(contact-apex-2)*t);
                }
                return;
            }
            if(landed){
                if(moving)Play("Run",now,0,runRate);
                else Play(second?"DoubleJump":"Jump",now,second?51:62);
            }
            if(moving){
                if(state!="Run")Play("Run",now,0,runRate);
                Show("Run",Elapsed(now)%168);return;
            }
            if(state=="Run"){
                int k=(Mathf.RoundToInt((Elapsed(now)%168)/21f)*21)%168;
                Play("Stop_"+(k==0?168:k).ToString("D3"),now);
            }
            if(state!=null && (state.StartsWith("Stop_")||state=="DoubleJump"||state=="Jump") && Elapsed(now)<bank[state].Length){
                Show(state,Elapsed(now));return;
            }
            if(state!="Idle")Play("Idle",now);
            Show("Idle",Elapsed(now)%180);
        }
    }
}
