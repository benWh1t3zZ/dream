using UnityEngine;

namespace MoonTrial
{
    public interface IGroundingHealth { int CurrentHP {get;} int MaxHP {get;} void RestoreHP(int amount); }
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerController2D : MonoBehaviour
    {
        [Header("角色引用")]
        public Rigidbody2D body;
        [Tooltip("常驻地形碰撞体。底部水平边决定可以站立的范围。")]
        public PolygonCollider2D bodyCollider;
        [Tooltip("独立受击触发器。无敌期间屏蔽受击，不参与地形支撑。")]
        public CapsuleCollider2D hurtbox;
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
        [Min(0f), Tooltip("脚底平面完全离开平台后，仍可使用地面跳的最大水平距离（游戏画面像素）")]
        public float coyotePixels = 4f;
        [Min(0f), Tooltip("地面跳宽限的最长秒数，防止贴着边缘下落时一直可用")]
        public float coyoteTime = 0.1f;
        [Min(1f), Tooltip("下落速度倍率，最大下落速度为起跳速度乘以该值")]
        public float fallSpeedMultiplier = 1.2f;

        [Header("预输入（秒）")]
        [Min(0f), Tooltip("跳跃、闪避和攻击提前按下时，保留最近一次输入，能执行时立即触发。填 0 关闭预输入。")]
        public float inputBufferTime = 0.12f;

        [Header("棱镜闪避 · 冷却按秒，无敌按物理步")]
        [Min(0f), Tooltip("地面和空中闪避共用的水平距离（Unity 单位），不叠加跑步位移。")]
        public float dashDistance = 3.9f;
        [Min(0)] public int dashInvincibleFrames = 15;
        [Min(0)] public float dashCooldown = 0.325f;
        public bool allowAirDash = true;
        [Tooltip("地面闪避跨过缝隙时，仅在前方有可达的同高平台时保持高度。")]
        public bool dashAcrossGaps = true;
        [Range(0f, 0.1f), Tooltip("允许跨越的两个平台顶面高度差（Unity 单位）。")]
        public float dashHeightTolerance = 0.05f;
        public bool showDebug = true;
        [Header("1 棱镜  2 弓  3 重锤")]
        public int startingForm;
        [Header("梦境棱镜 · 跟随")]
        public bool prismOrbit=true;
        [Min(0)] public float orbitDelay=3f;
        [Min(.8f)] public float orbitPeriod=3.8f;
        int form;
        internal bool UsingPrism => (Application.isPlaying ? form : startingForm) == 0;
        string Weapon => form==1?"Bow":form==2?"Hammer":"";
        static readonly string[] Forms={"Prism","Bow","Hammer"};
        int targetForm=-1;
        double changeTime;
        string transition;
        bool runningChange;
        int gaitStart;
        float changeRate;
        float ChangeFrame(double now)=>Mathf.Max(0,(float)((now-changeTime)*changeRate));
        public bool ChangingForm => targetForm>=0;
        void SelectForm(int n){
            if(GroundingLocked||dead||IsAttacking||IsDashing||ChangingForm||view==null||!IsGrounded||form==n)return;
            transition=Forms[form]+"To"+Forms[n];
            if(gallery)gallery.Play("Change"+transition,.75f);
            targetForm=n;changeTime=Time.timeAsDouble;
            runningChange=axis!=0 && n==(form+1)%3;
            if(runningChange){
                gaitStart=(7*Mathf.RoundToInt(view.RunPhase(changeTime)/7f))%42;
                transition="Run"+transition+"_"+gaitStart;
                changeRate=60*Mathf.Clamp(RunRate,.7f,2.2f);
                Face(axis);
            } else changeRate=90;
            ClearKeyPresses();bufferedAction=ActionInput.None;
        }
        void CompleteForm(double now){
            form=targetForm;targetForm=-1;view.Weapon=Weapon;
            view.Play(axis!=0?"Run":"Idle",now,runningChange && axis!=0?gaitStart+42:0,axis!=0?RunRate:1);
        }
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
        bool dashProtected;
        public bool IsInvulnerable => dashProtected || Time.timeAsDouble < protectedUntil;

        [Header("受击 · 硬直与保护按秒，击退按世界单位")]
        [Min(.02f)] public float lightStun=.12f, heavyStun=.30f, airStun=.18f;
        [Min(0)] public float lightPush=.4f, heavyPush=1.2f, airPush=.6f;
        [Min(0)] public float hitProtection=.25f, heavyProtection=.4f;
        [Tooltip("按播放顺序填写，留空时使用当前武器的内置受击帧")]
        public Sprite[] lightHitFrames,heavyHitFrames,airHitFrames;
        readonly Sprite[][] builtInHits=new Sprite[9][];
        void LoadHitFrames(){
            string[] types={"Light","Heavy","Air"};
            for(int w=0;w<Forms.Length;w++)for(int k=0;k<types.Length;k++){
                var frames=Resources.LoadAll<Sprite>("PrismFollow/Hit/"+Forms[w]+"/"+types[k]);
                System.Array.Sort(frames,(a,b)=>string.CompareOrdinal(a.name,b.name));
                builtInHits[3*w+k]=frames;
            }
        }
        double hitStart,hitEnd,protectedUntil;
        float pushDistance,hitAngle;
        Sprite[] hitFrames;
        Quaternion restRotation;
        Color restColor;
        bool reacting;
        public string LastHit {get;private set;}="未受击";
        public float StunLeft => Mathf.Max(0,(float)(hitEnd-Time.timeAsDouble));
        public float ProtectionLeft => Mathf.Max(0,(float)(protectedUntil-Time.timeAsDouble));

        public bool ReceiveHit(int damage,int direction,bool heavy)
        {
            if(!isActiveAndEnabled || dead || IsInvulnerable || damage<=0 || view==null)return false;
            int sign=direction==0?-Facing:System.Math.Sign(direction);
            int before=HP;
            if(groundingHealth){
                if(!(groundingHealth is IDamageable receiver))return false;
                receiver.TakeDamage(damage,Vector2.right*sign);
            }else if(useTestHealth)testHP=Mathf.Max(0,testHP-damage);
            else return false;
            if(!dead && HP>=before)return false;
            bool airHit=!IsGrounded;
            if(gallery && hurtbox){
                var box=hurtbox.bounds;
                gallery.PlayerImpact(box.center+new Vector3(-sign*box.extents.x*.7f,box.extents.y*.23f,0),sign,heavy,airHit);
            }
            LastHit=(airHit?"空中":heavy?"重击":"轻击")+" -"+(before-HP);
            if(dead || HP<=0){Die();return true;}
            EndReaction();
            InterruptGrounding();
            targetForm=-1;
            if(attack)attack.Cancel();
            RestoreDashGravity();
            IsDashing=false;
            ClearKeyPresses();
            bufferedAction=ActionInput.None;
            normalX=0;
            hitStart=Time.timeAsDouble;
            float duration=Mathf.Max(.02f,airHit?airStun:heavy?heavyStun:lightStun);
            hitEnd=hitStart+duration;
            protectedUntil=hitStart+Mathf.Max(duration,heavy?heavyProtection:hitProtection);
            SetInvulnerable(false);
            pushDistance=sign*(airHit?airPush:heavy?heavyPush:lightPush);
            hitAngle=-sign*(airHit?16f:heavy?22f:10f);
            hitFrames=airHit?airHitFrames:heavy?heavyHitFrames:lightHitFrames;
            if(hitFrames==null || hitFrames.Length==0)
                hitFrames=builtInHits[3*form+(airHit?2:heavy?1:0)];
            Face(-sign);
            view.Clear();
            restRotation=art.transform.localRotation;
            restColor=art.color;
            reacting=true;
            DrawReaction(hitStart);
            return true;
        }
        void EndReaction()
        {
            if(!reacting)return;
            if(art){art.transform.localRotation=restRotation;art.color=restColor;}
            reacting=false;
        }
        void DrawReaction(double now)
        {
            float t=Mathf.Clamp01((float)((now-hitStart)/(hitEnd-hitStart)));
            int count=hitFrames?.Length??0;
            if(count>0){
                var frame=hitFrames[Mathf.Min(count-1,(int)(t*count))];
                if(frame)art.sprite=frame;
            }else{
                float lean=t<.22f?Mathf.Lerp(.35f,1,t/.22f):1-Mathf.SmoothStep(0,1,(t-.22f)/.78f);
                art.transform.localRotation=restRotation*Quaternion.Euler(0,0,hitAngle*lean);
            }
            art.color=Color.Lerp(new Color(1,.35f,.38f,restColor.a),restColor,t*2.5f);
        }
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
        
        float? gravityBeforeDash;
        float dashStartY, dashFloorY;
        Collider2D lastSupport, dashLanding;
        readonly Collider2D[] dashSurfaces = new Collider2D[8];
        float soleHalfWidth;
        int hurtboxLayer;
        int ignoredLayer;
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

        [Header("感官着地 · U · 棱镜形态")]
        public MonoBehaviour groundingHealth;
        public bool useTestHealth=true;
        [Min(1)] public int testMaxHP=100;
        public int testHP=57;
        public bool showHealthBar;
        public enum Footing { Dust, Metal, Water }
        public Footing footing;
        readonly AudioClip[] groundSounds=new AudioClip[3];
        public int GroundingCharges {get;private set;}=2;
        public bool GroundingActive {get;private set;}
        public event System.Action<int,int> GroundingLanded;
        public bool GroundingLocked => GroundingActive && !loadedFoot;
        bool loadedFoot,stepIn,runOut;
        double groundStart,refillAt;
        const int RefillSeconds=18;
        AudioSource groundAudio;
        Sprite[][] skillArt;
        SpriteRenderer groundEffect;
        double fxAt;
        int surfaceIndex;
        readonly string[] keysGround={"Plant","Stride","StrideRun","PlantRun","Dust","Metal","Water"};
        IGroundingHealth Health => groundingHealth ? groundingHealth as IGroundingHealth : null;
        int HP => Health!=null?Health.CurrentHP:(!groundingHealth && useTestHealth?testHP:0);
        int Cap => Health!=null?Health.MaxHP:testMaxHP;
        void LoadGrounding(){
            skillArt=new Sprite[7][];
            for(int i=0;i<7;i++){
                var a=Resources.LoadAll<Sprite>("SensoryGrounding/"+keysGround[i]);
                System.Array.Sort(a,(l,r)=>string.CompareOrdinal(l.name,r.name));
                if(a.Length!=(i<4?45:24)){Debug.LogError("Missing SensoryGrounding/"+keysGround[i]);skillArt=null;return;}
                skillArt[i]=a;
            }
            groundAudio=gameObject.AddComponent<AudioSource>();groundAudio.playOnAwake=false;
            groundAudio.spatialBlend=0;
            for(int i=0;i<3;i++)
                groundSounds[i]=Resources.Load<AudioClip>("SensoryGrounding/Sound/Plant"+keysGround[i+4]);
        }
        public void InterruptGrounding(){
            GroundingActive=false;
        }
        void TryGrounding(double now){
            if(skillArt==null || GroundingActive || dead || ChangingForm || IsAttacking || IsDashing || form!=0 ||
               !IsGrounded || HP<=0 || HP>=Cap || GroundingCharges<1 || Time.timeScale<=0)return;
            stepIn=axis==Facing && Velocity.x*Facing>.05f;
            GroundingActive=true;loadedFoot=runOut=false;
            groundStart=now;normalX=0;ClearKeyPresses();bufferedAction=ActionInput.None;
        }
        void TickGrounding(double now,bool dodgePressed,bool jumpPressed,bool strikePressed){
            while(GroundingCharges<2 && now>=refillAt){GroundingCharges++;refillAt+=RefillSeconds;}
            if(!GroundingActive)return;
            if(dead || !IsGrounded || HP<=0){InterruptGrounding();return;}
            double elapsed=now-groundStart;
            if(!loadedFoot && elapsed<.5 && dodgePressed && now>=dashReady){InterruptGrounding();return;}
            if(!loadedFoot && elapsed>=.5){
                int before=HP;
                if(before>=Cap){InterruptGrounding();return;}
                int amount=Mathf.Clamp(Mathf.RoundToInt(Cap*.15f),1,Cap-before);
                if(Health!=null)Health.RestoreHP(amount);else testHP+=amount;
                if(HP<=before){InterruptGrounding();return;}
                loadedFoot=true;
                if(GroundingCharges==2)refillAt=now+RefillSeconds;
                GroundingCharges--;
                runOut=axis==Facing;
                int material=Mathf.Clamp((int)footing,0,2);
                if(groundAudio && groundSounds[material])groundAudio.PlayOneShot(groundSounds[material]);
                {
                    if(!groundEffect)groundEffect=new GameObject("Grounding contact").AddComponent<SpriteRenderer>();
                    groundEffect.gameObject.layer=art.gameObject.layer;
                    groundEffect.sortingLayerID=art.sortingLayerID;groundEffect.sortingOrder=art.sortingOrder+1;
                    groundEffect.transform.position=feet.position+new Vector3(Facing*33*Units,0,0);
                    groundEffect.transform.localScale=new Vector3(120*Units,120*Units,1);
                    surfaceIndex=4+material;fxAt=now;groundEffect.enabled=true;
                }
                GroundingLanded?.Invoke(before,HP);
            }
            if(loadedFoot && (elapsed>=.75 || jumpPressed || strikePressed || dodgePressed || ChangingForm ||
                (axis!=0 && (!runOut || axis!=Facing)) || (runOut && axis==0))){
                GroundingActive=false;
                view.Play(axis==0?"Idle":"Run",now,axis==0?45:runOut?10:0,axis==0?1:RunRate);
            }
        }
        bool ShowGrounding(double now){
            if(groundEffect && groundEffect.enabled){
                int i=(int)((now-fxAt)*60);
                if(i>=24)groundEffect.enabled=false;else groundEffect.sprite=skillArt[surfaceIndex][Mathf.Max(i,0)];
            }
            if(!GroundingActive)return false;
            int j=stepIn?(runOut?2:1):runOut?3:0;
            int f=Mathf.Clamp((int)((now-groundStart)*60+.00001),0,loadedFoot?44:29);
            art.sprite=skillArt[j][f];return true;
        }
        GalleryFeedback gallery;
        void Awake()
        {
            if (!body) body = GetComponent<Rigidbody2D>();
            if (!bodyCollider) bodyCollider = GetComponentInChildren<PolygonCollider2D>();
            if (!hurtbox) hurtbox = GetComponentInChildren<CapsuleCollider2D>();
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (!art) art = GetComponentInChildren<SpriteRenderer>();
            gallery=GetComponent<GalleryFeedback>();
            attack = GetComponent<PlayerAttack2D>();
            gameCamera = Camera.main;
            if (animator) animator.applyRootMotion = false;
            Face(1);
            if (!body || !bodyCollider || !hurtbox || !feet || !art || groundLayer.value == 0 ||
                bodyCollider.attachedRigidbody != body || hurtbox.attachedRigidbody != body ||
                bodyCollider.isTrigger || !hurtbox.isTrigger || hurtbox.transform == transform ||
                hurtbox.gameObject == bodyCollider.gameObject)
            {
                Debug.LogError("请检查 Player 的刚体、地形碰撞体、受击触发器、Feet、Art 和 Ground Layer。", this);
                enabled = false;
                return;
            }

            bodyCollider.excludeLayers = ~groundLayer.value;
            hurtboxLayer = hurtbox.gameObject.layer;
            ignoredLayer = LayerMask.NameToLayer("Ignore Raycast");
            CacheSoleWidth();
            view = new PrismPlayback(art);
            view.Prepare();LoadGrounding();LoadHitFrames();
            form=Mathf.Clamp(startingForm,0,2);view.Weapon=Weapon;
            if(!view.Ready){enabled=false;return;}
            if(animator) animator.enabled=false;
            body.collisionDetectionMode=CollisionDetectionMode2D.Continuous;
#if !ENABLE_LEGACY_INPUT_MANAGER
            Debug.LogWarning("请将 Active Input Handling 设为 Input Manager (Old) 或 Both。", this);
#endif
        }

        void Update()
        {
            if(protectedUntil>0 && Time.timeAsDouble>=protectedUntil){
                protectedUntil=0;
                SetInvulnerable(dashProtected);
            }
            if(StunLeft>0){ClearKeyPresses();return;}
#if ENABLE_LEGACY_INPUT_MANAGER
            axis = (Input.GetKey(GameControls.Right) ? 1 : 0) - (Input.GetKey(GameControls.Left) ? 1 : 0);
            VerticalInput = (Input.GetKey(GameControls.Up) ? 1 : 0) - (Input.GetKey(GameControls.Down) ? 1 : 0);
            UpdateExit();
            if(Input.GetKeyDown(KeyCode.R))SelectForm((form+1)%3);
            else if(Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            {
                if (TryGetComponent<WNB.NuIntegration.NuSpawner>(out var spawner) && spawner.isActiveAndEnabled)
                    spawner.Spawn(this);
                else if (Input.GetKeyDown(KeyCode.Alpha1)) SelectForm(0);
            }
            else if(Input.GetKeyDown(KeyCode.Alpha2))SelectForm(1);
            else if(Input.GetKeyDown(KeyCode.Alpha3))SelectForm(2);
            bool jump = Input.GetKeyDown(GameControls.Jump);
            bool dash = Input.GetKeyDown(GameControls.Dash);
            bool strike = Input.GetKeyDown(GameControls.Attack);
            double skillNow=Time.timeAsDouble;
            TickGrounding(skillNow,dash,jump,strike);
            if(!dash && !jump && !strike && Input.GetKeyDown(KeyCode.U))TryGrounding(skillNow);
            if(GroundingLocked || (!jump && !dash && !strike)) return;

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

        // 从实体的水平底边读取支撑宽度，不把两侧倒角算进站立区域。
        void CacheSoleWidth()
        {
            var points = bodyCollider.points;
            float bottom = float.PositiveInfinity;
            foreach (var point in points) bottom = Mathf.Min(bottom, point.y);
            float left = float.PositiveInfinity, right = float.NegativeInfinity;
            foreach (var point in points)
            {
                if (!Mathf.Approximately(point.y, bottom)) continue;
                left = Mathf.Min(left, point.x);
                right = Mathf.Max(right, point.x);
            }
            soleHalfWidth = (right - left) * 0.5f * Mathf.Abs(bodyCollider.transform.lossyScale.x);
        }

        bool OnFloor(float vy, Vector2 foot)
        {
            // 只认脚底圆内、法线朝上的真实接触，排除擦墙和顶头。
            if (vy > 0.05f) return false;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(groundLayer);
            int count = bodyCollider.GetContacts(filter, contacts);
            for (int i = 0; i < count; i++)
            {
                var contact = contacts[i];
                if (contact.normal.y <= 0.75f || (contact.point - foot).sqrMagnitude > groundRadius * groundRadius)
                    continue;

                // 以物理引擎的支撑接触为准，避免几何边界与接触容差不一致而误判离地。
                lastSupport = contact.collider == bodyCollider ? contact.otherCollider : contact.collider;
                lastPlatform = lastSupport.bounds;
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
                // 跨缝后的接地属于同一次地面闪避，保留其冷却。
                if (dashLanding && lastSupport == dashLanding) RestoreDashGravity();
                else if (!wasGrounded) dashReady = now;
                JumpCount = 0;
                airJumpUsed = airDashUsed = false;
                GroundJumpAvailable = true;
                groundJumpUntil = now + coyoteTime;
            }
            else if (GroundJumpAvailable)
            {
                float x = jumpPressX ?? foot.x;
                float overhang = Mathf.Max(lastPlatform.min.x - x, x - lastPlatform.max.x) - soleHalfWidth;
                float pixelSize = gameCamera && gameCamera.orthographic && gameCamera.pixelHeight > 0
                    ? 2f * gameCamera.orthographicSize / gameCamera.pixelHeight : 0f;
                GroundJumpAvailable = now <= groundJumpUntil && coyotePixels > 0f &&
                    overhang <= coyotePixels * pixelSize + 0.000001f;
            }
        }

        PrismPlayback view;
        bool air,runExit,second,dead,interrupted;
        // Commit the running exit on late direction input. Keep the attack skip offset.
        internal static bool MovingExit(bool launchedMoving, int input, bool airborne)
        {
            return !airborne && (launchedMoving || input != 0);
        }
        void UpdateExit()
        {
            if (!IsDashing || air || runExit || !MovingExit(false,axis,air)) return;
            runExit=true;
            dashReady=System.Math.Min(dashReady,dashStart+DashEnd/60.0+dashCooldown);
        }
        float DashEnd => air?21:interrupted?20:26;
        double dashStart,deathStart;
        float savedY;
        float Units => Mathf.Abs(art.transform.lossyScale.x)/120f;
        float RunRate => Mathf.Max(.1f,moveSpeed/Mathf.Max(.01f,(form==2?335.4f:390)*Units));
        public bool IsDead => dead;
        public bool DeathFinished => dead && Time.timeAsDouble-deathStart>=6;
        [ContextMenu("Prism/Preview Death")]
        public void Die()
        {
            if(!Application.isPlaying || dead || view==null)return;
            RestoreSlamPose();
            EndReaction();hitEnd=protectedUntil=0;
            InterruptGrounding();targetForm=-1;dead=true;deathStart=Time.timeAsDouble;
            if(attack)attack.Cancel();
            IsDashing=false;RestoreDashGravity();SetInvulnerable(false);
            ClearKeyPresses();bufferedAction=ActionInput.None;axis=0;normalX=0;
            if(gallery)gallery.Play("Dissolve");
            Velocity=Vector2.zero;view.Clear();view.Play("Death",deathStart);
        }
        [ContextMenu("Prism/Revive")]
        public void Revive()
        {
            if(!Application.isPlaying || !dead)return;
            dead=false;dashReady=0;second=false;
            if (!groundingHealth && useTestHealth && testHP<=0) testHP=testMaxHP;
            SetInvulnerable(false);
            ClearKeyPresses();bufferedAction=ActionInput.None;
            view.Clear();view.Play("Idle",Time.timeAsDouble);
        }
        void StartDash(double now)
        {
            air=!IsGrounded;
            runExit=axis!=0;
            if(air)airDashUsed=true;
            interrupted=IsAttacking;
            if(gallery)gallery.Play("Meteor");
            view.Snapshot(now,air);
            if(attack)attack.Cancel();
            Face(axis);
            view.SyncFx();
            dashStart=now;
            IsDashing=true;dashFrame=0;
            dashReady=now+DashEnd/60.0+dashCooldown;
            if(air){savedY=Velocity.y;gravityBeforeDash=body.gravityScale;body.gravityScale=0;}
            else {dashStartY=body.position.y;dashFloorY=lastPlatform.max.y;}
            bufferedAction=ActionInput.None;
        }
        float Travel(float f)
        {
            float progress = Mathf.InverseLerp(air ? 8f : 0f, air ? 21f : interrupted ? 14f : 20f, f);
            return Mathf.SmoothStep(0f, dashDistance, progress);
        }
        bool TryFindDashLanding(float edge, float reach, out Collider2D landing)
        {
            landing = null;
            if (reach <= 0f) return false;

            // 从出发平台边缘查到闪避结束时脚底能踩到的位置，墙和高台也要参与遮挡。
            float bottom = dashFloorY - dashHeightTolerance - Physics2D.defaultContactOffset;
            float height = bodyCollider.bounds.max.y - bottom;
            var center = new Vector2(edge + Facing * reach * 0.5f, bottom + height * 0.5f);
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(groundLayer);
            int count = gameObject.scene.GetPhysicsScene2D().OverlapBox(
                center, new Vector2(reach, height), 0f, filter, dashSurfaces);
            if (count == dashSurfaces.Length) return false;

            float nearest = reach;
            for (int i = 0; i < count; i++)
            {
                var surface = dashSurfaces[i];
                if (surface == lastSupport || surface.attachedRigidbody == body) continue;
                Bounds bounds = surface.bounds;
                float gap = (bounds.center.x - edge) * Facing - bounds.extents.x;
                if (gap >= nearest) continue;
                nearest = gap;
                landing = surface;
            }
            // 当前关卡的平台均为水平矩形。斜坡或其他形状继续使用正常物理碰撞。
            if (nearest <= 0f || !(landing is BoxCollider2D) ||
                Mathf.Abs(landing.transform.up.y) < 0.9999f ||
                Mathf.Abs(landing.bounds.max.y - dashFloorY) > dashHeightTolerance + 0.00001f)
            {
                landing = null;
                return false;
            }
            return true;
        }

        bool TryClearDashEdge(float lift, float step)
        {
            if (lift <= 0.00001f) return true;
            // 第一步就贴着平台时，先检查头顶和本步前方，再补足微小的高度差。
            if (lift > dashHeightTolerance + 2f * Physics2D.defaultContactOffset) return false;
            Bounds bounds = bodyCollider.bounds;
            float height = lift + 2f * Physics2D.defaultContactOffset;
            var center = new Vector2(bounds.center.x + Facing * step * 0.5f, bounds.max.y + height * 0.5f);
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(groundLayer);
            if (gameObject.scene.GetPhysicsScene2D().OverlapBox(center,
                new Vector2(bounds.size.x + step, height), 0f, filter, dashSurfaces) != 0) return false;

            body.position += Vector2.up * lift;
            return true;
        }

        void UpdateDashHeight(float frame, float dt, ref Vector2 velocity)
        {
            if (!dashAcrossGaps) { RestoreDashGravity(); return; }
            float remaining = Travel(DashEnd) - Travel(frame);
            float step = velocity.x * Facing * dt;
            float skin = Physics2D.defaultContactOffset;
            float front = step + bodyCollider.bounds.extents.x + skin;
            if (!dashLanding)
            {
                if (gravityBeforeDash.HasValue) RestoreDashGravity();
                if (!IsGrounded || !(lastSupport is BoxCollider2D) ||
                    Mathf.Abs(lastSupport.transform.up.y) < 0.9999f) return;
                float edge = Facing > 0 ? lastPlatform.max.x : lastPlatform.min.x;
                float toEdge = (edge - body.position.x) * Facing;
                // 窄缝中前脚可能先于角色中心碰到对岸。
                if (toEdge > front ||
                    !TryFindDashLanding(edge, remaining - toEdge + soleHalfWidth, out dashLanding)) return;
            }

            Bounds target = dashLanding.bounds;
            float distance = (target.center.x - body.position.x) * Facing - target.extents.x;
            float rise = target.max.y - dashFloorY;
            if (!dashLanding.isActiveAndEnabled || distance > remaining + soleHalfWidth ||
                Mathf.Abs(rise) > dashHeightTolerance + 0.00001f)
            {
                RestoreDashGravity();
                return;
            }

            // 前脚已越过平台边缘，恢复下落，等真实接触再结算接地。
            float toeGap = distance - soleHalfWidth;
            if (toeGap < -skin)
            {
                ResumeGravity();
                return;
            }
            if (distance <= front)
            {
                float holdY = dashStartY + rise;
                // 脚尖恰好停在边角时避开两个碰撞体的接触容差，防止解算出斜向冲量。
                if (Mathf.Abs(toeGap) <= 2f * skin || Mathf.Abs(toeGap - step) <= 2f * skin)
                    holdY = Mathf.Max(holdY, target.max.y + 2f * skin + 0.001f);
                if (!TryClearDashEdge(holdY - body.position.y, step))
                {
                    RestoreDashGravity();
                    return;
                }
            }
            if (!gravityBeforeDash.HasValue) gravityBeforeDash = body.gravityScale;
            body.gravityScale = 0f;
            velocity.y = 0f;
        }

        void RestoreDashGravity()
        {
            dashLanding = null;
            ResumeGravity();
        }

        void ResumeGravity()
        {
            if (!gravityBeforeDash.HasValue) return;
            if (body) body.gravityScale = gravityBeforeDash.Value;
            gravityBeforeDash = null;
        }

        void SetInvulnerable(bool active)
        {
            dashProtected = active;
            if (!hurtbox) return;

            // 不增删刚体的碰撞形状，避免在平台边缘丢失接触。
            // 层过滤攻击查询，excludeLayers 过滤触发器接触。
            bool hittable = !IsInvulnerable && !dead && isActiveAndEnabled;
            int layer = hittable ? hurtboxLayer : ignoredLayer;
            int excluded = hittable ? groundLayer.value : ~0;
            if (hurtbox.gameObject.layer != layer) hurtbox.gameObject.layer = layer;
            if (hurtbox.excludeLayers.value != excluded) hurtbox.excludeLayers = excluded;
        }

        void OnEnable() => SetInvulnerable(false);

        void FixedUpdate()
        {
            if(!body || !bodyCollider || !feet || view==null || !view.Ready)return;
            if(dead){Velocity=new Vector2(0,Velocity.y);ClearKeyPresses();return;}
            double now=Time.fixedTimeAsDouble;float dt=Time.fixedDeltaTime;
            Vector2 v=Velocity;
            bool before=IsGrounded;
            UpdateJumpBudget(v.y,now);
            if(now<hitEnd){
                float duration=(float)(hitEnd-hitStart);
                float t=Mathf.Clamp01((float)(now-hitStart)/duration);
                float next=Mathf.Clamp01(t+dt/duration);
                v.x=pushDistance*(next-t)*(2-t-next)/dt;
                Velocity=v;
                ClearKeyPresses();
                return;
            }
            if(!before && IsGrounded){landPending=true;if(gallery && v.y<-.5f)gallery.Play("Land",.75f);}
            if(GroundingActive && !IsGrounded)InterruptGrounding();
            if(GroundingLocked){
                float fraction=Mathf.Clamp01((float)((now-groundStart+dt*.5)*2));
                v.x=stepIn?Facing*moveSpeed*(1-fraction):0;
                Velocity=v;ClearKeyPresses();return;
            }
            if(ChangingForm){
                if(!IsGrounded||dashKey||jumpKey){targetForm=-1;}
                else if(ChangeFrame(now)>=(runningChange?42:72))CompleteForm(now);
                else if(runningChange && axis==0){
                    float progress=ChangeFrame(now)/42f;
                    transition=Forms[form]+"To"+Forms[targetForm];
                    runningChange=false;changeTime=now-progress*.8;changeRate=90;
                    normalX=v.x=0;Velocity=v;ClearKeyPresses();return;
                }
                else{
                    if(runningChange)Face(axis);
                    normalX=runningChange?axis*moveSpeed:0;v.x=normalX;Velocity=v;ClearKeyPresses();bufferedAction=ActionInput.None;return;
                }
            }
            UpdateExit();
            if(IsDashing && (now-dashStart)*60+.0001 >=DashEnd)
            {
                if(gallery){
                    gallery.Play("Return");
                    gallery.BurstAt(2,transform.position+new Vector3(0,122*Units,0),Facing);
                }
                IsDashing=false; SetInvulnerable(false);
                RestoreDashGravity();
                if(air)v.y=savedY;
                if(IsGrounded && axis!=0){
                    landPending=false;
                    view.Play("Run",now,air?0:36,RunRate);
                }
                else if(!air) view.Play("Idle",now,form==0?0:26);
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
                else UpdateDashHeight(f,dt,ref v);
                Velocity=v;ClearKeyPresses();return;
            }
            bool held=IsAttacking;
            if(held){
                attack.Tick(now,axis,IsGrounded,attackKey);
                if(attackKey)bufferedAction=ActionInput.None;
                if(!IsAttacking) view.Play(attack.IntoRun?"Run":"Idle",now,attack.IntoRun?attack.RunStart:attack.IdleResume,attack.IntoRun?RunRate:1);
            }
            if(!IsAttacking){
                Face(axis);
                if(IsGrounded||allowAirControl)normalX=axis*moveSpeed;
                if(wantsJump){
                    second=!GroundJumpAvailable;
                    if(second)airJumpUsed=true;
                    GroundJumpAvailable=false;JumpCount++;IsGrounded=false;landPending=false;
                    if(gallery)gallery.Play(second?"DoubleJump":"Jump");
                    v.y=jumpSpeed; view.Play(second?"DoubleJump":"Jump",now,second?0:14);
                    bufferedAction=ActionInput.None;
                }
                else if(!held && attackKey && attack && attack.isActiveAndEnabled){
                    attack.Configure(form,!IsGrounded);attack.TryStart(now,Facing);
                    if(IsAttacking)bufferedAction=ActionInput.None;
                }
            }
            if(IsAttacking){
                Face(attack.Direction);
                if(!IsGrounded){if(allowAirControl)normalX=axis*moveSpeed;v.x=normalX;}
                else v.x=attack.LandStride ? axis*moveSpeed*Mathf.SmoothStep(.28f,1,attack.Frame(now)/8f) : attack.HorizontalSpeed(now,dt,Units);
                if(IsGrounded && v.x!=0f)v.x=attack.LimitApproach(v.x,dt,hurtbox.bounds);
            }
            else v.x=normalX;
            if(!IsGrounded && v.y<=0){
                float step=Physics2D.gravity.y*body.gravityScale*dt;
                v.y+=step*(fallSpeedMultiplier*fallSpeedMultiplier-1);
                v.y=Mathf.Max(v.y,-jumpSpeed*fallSpeedMultiplier-step);
            }
            Velocity=v;ClearKeyPresses();
        }
        Vector3 slamRest;
        bool shiftedSlam;
        void RestoreSlamPose(){
            if(shiftedSlam && art)art.transform.localPosition=slamRest;
            shiftedSlam=false;
        }
        bool landPending;
        int runSoundFrame;
        void LateUpdate()
        {
            runSoundFrame=-1;
            DrawPlayer();
            if(gallery)gallery.Steps(runSoundFrame,form==2);
        }
        void DrawPlayer()
        {
            RestoreSlamPose();
            if(view==null || !view.Ready)return;
            double now=Time.timeAsDouble;
            if(reacting && now<hitEnd){DrawReaction(now);return;}
            EndReaction();
            view.UpdateOrbit(now,prismOrbit && !GroundingActive && form==0 && !dead && !ChangingForm,IsAttacking,IsDashing,IsGrounded,Velocity.x,Velocity.y,Units,orbitDelay,orbitPeriod);
            view.Effects(now);
            if(ShowGrounding(now))return;
            if(ChangingForm){
                float frame=ChangeFrame(now);
                view.Show(transition,frame);
                if(runningChange && IsGrounded)runSoundFrame=(gaitStart+Mathf.Min(41,(int)frame))%42;
                return;
            }
            if(dead){view.Show("Death",view.Elapsed(now));return;}
            if(IsDashing){
                float f=(float)((now-dashStart)*60);
                if(air && form!=0 && f>=10){
                    view.Show(Weapon+"AirPose",(f-10)%60);
                }
                if(!air){
                    float transit=interrupted?14f:20f;
                    float u=interrupted?8+f*13/14:f*21/20;
                    if(f>transit)u=21+(f-transit)*(runExit?15:6)/6;
                    int i=Mathf.Max(0,(int)u);
                    if(runExit && i>=36) view.Show("Run",36+(i-36)%132);
                    else if(form!=0) view.Show(Weapon+(runExit?"DodgeRun":"Dodge"),i);
                    else view.Show(interrupted && i<16?"AirDodgeFX":runExit?"DodgeRun":"Dodge",i);
                }
                return;
            }
            if(IsAttacking){
                float frame=attack.DisplayFrame(now);
                view.Show(attack.Clip,frame);
                if(attack.SlamPose(frame,art.sprite,out Vector2 shift))
                    view.Show("HammerExit2",attack.CleanExitFrame(frame));
                else {
                    // Calculate anchoring with the original rig before switching to the matching clean pose.
                    if(gallery && attack.weapon==2 && attack.Step==3)
                        art.sprite=gallery.HammerPose(attack.Recovering,frame,art.sprite);
                    if(shift!=Vector2.zero && art.transform!=transform){
                        shiftedSlam=true;slamRest=art.transform.localPosition;
                        art.transform.position+=(Vector3)shift;
                    }
                }
                landPending=false;return;
            }
            view.Locomotion(now,IsGrounded,axis!=0,Velocity.y,second,landPending,RunRate);
            if(IsGrounded && axis!=0)runSoundFrame=(int)view.RunPhase(now);
            if(IsGrounded)second=false;
            landPending=false;
        }
        void OnDisable()
        {
            RestoreSlamPose();
            EndReaction();hitEnd=protectedUntil=0;
            InterruptGrounding();if(groundEffect)Object.Destroy(groundEffect.gameObject);
            targetForm=-1;if(view!=null && art)view.Clear();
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

        GUIStyle healthText;
        void DrawHealthBar()
        {
            int max=Mathf.Max(1,Cap), hp=dead?0:Mathf.Clamp(HP,0,max);
            float w=Mathf.Clamp(Screen.width*.24f,196,300);
            Rect safe=Screen.safeArea;
            float x=safe.xMin+16, y=Screen.height-safe.yMax+(showDebug?144:16);
            var old=GUI.color;
            void Fill(float left,float top,float width,float height,Color color)
            {
                if(width<=0)return;
                GUI.color=color;
                GUI.DrawTexture(new Rect(x+left,y+top,width,height),Texture2D.whiteTexture);
            }
            Color gold=new Color32(248,207,143,255);
            Fill(-2,-2,w+4,28,new Color32(15,10,33,220));
            Fill(0,0,w,24,gold);
            Fill(1,1,w-2,22,new Color32(34,20,52,255));
            float length=(w-6)*hp/max;
            Fill(3,3,length,18,new Color32(172,35,70,255));
            Fill(3,3,length,3,new Color32(255,113,109,255));
            for(int i=1;i<10;i++)Fill(3+(w-6)*i/10,16,1,5,gold);
            GUI.color=Color.white;
            if(healthText==null)healthText=new GUIStyle(GUI.skin.label){
                fontSize=13,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,
                normal={textColor=Color.white}
            };
            GUI.Label(new Rect(x,y-1,w,24),$"HP   {hp} / {max}",healthText);
            float remaining=GroundingCharges<2 ? Mathf.Max(0,(float)(refillAt-Time.timeAsDouble)) : 0;
            Fill(-2,29,w+4,29,new Color32(15,11,34,225));
            Fill(0,55,w*(1-remaining/RefillSeconds),2,new Color32(111,239,220,255));
            GUI.color=Color.white;
            string cooldown=GroundingCharges==2 ? "已充满" : $"下次 {Mathf.CeilToInt(remaining)}秒";
            GUI.Label(new Rect(x,y+29,w,24),$"U  感官着地   {GroundingCharges}/2   {cooldown}",healthText);
            GUI.color=old;
        }

        void OnGUI()
        {
            if(showHealthBar && Event.current.type==EventType.Repaint)DrawHealthBar();
            if (!showDebug || view==null) return;
            GUI.Box(new Rect(12,106,380,28),$"U   HP {HP}/{Cap}   Charges {GroundingCharges}/2   {(GroundingLocked ? "PRESS" : GroundingActive ? "PLANTED" : "")}");
            GUI.Box(new Rect(12, 12, 510, 68),
                $"Ground {IsGrounded}   Ground jump {(GroundJumpAvailable ? 1 : 0)}   Air jump {(AirJumpAvailable ? 1 : 0)}   Vertical {VerticalInput}\n" +
                $"Dash {IsDashing}   Invincible {IsInvulnerable}   Attack {IsAttacking}   Facing {Facing}\n2.7.1   {Forms[form]}   Orbit {view.OrbitInfo}   R switch");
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
            if (feet && soleHalfWidth > 0f)
            {
                Vector3 half = Vector3.right * soleHalfWidth;
                Gizmos.DrawLine(feet.position - half, feet.position + half);
            }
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
        public string Weapon="";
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
        // Local offsets are expressed in source pixels at 120 PPU.
        readonly System.Collections.Generic.Dictionary<string,Sprite[]> free =
            new System.Collections.Generic.Dictionary<string,Sprite[]>();
        SpriteRenderer satellite;
        Sprite[] cores;
        double since=-1,lastTime=-1,launch=-1,phase;
        float lagX,lagY,handSide;
        bool orbit;
        internal string OrbitInfo => cores==null?"missing Core":orbit?"orbit":since<0?"off":((float)(Time.timeAsDouble-since)).ToString("F1")+"s";
        public float RunPhase(double now)=>state=="Run"?Elapsed(now)%42:0;
        internal void Prepare(){
            LoadOrbit();
            Cache("HammerReverse");Cache("HammerReverseExit");
            foreach(string n in new[]{"PrismToBow","BowToHammer","HammerToPrism"})
                for(int k=0;k<42;k+=7)Cache("Run"+n+"_"+k);
            foreach(string key in new[]{"Bow","Hammer"}){
                foreach(string suffix in new[]{"Idle","Run","Dodge","DodgeRun","AirPose"})Cache(key+suffix);
                for(int i=1;i<=(key=="Bow"?5:2);i++){Cache(key+"A"+i);Cache(key+"Exit"+i);}
            }
            foreach(string n in new[]{"PrismToBow","BowToHammer","HammerToPrism","BowToPrism","HammerToBow","PrismToHammer"})Cache(n);
        }
        void Cache(string key){
            var frames=Resources.LoadAll<Sprite>("PrismCombat/"+key);ArraySort(frames);
            if(frames.Length==0){Debug.LogError("Missing PrismCombat/"+key);return;}
            bank[key]=frames;
        }
        internal void LoadOrbit(){
            cores=Resources.LoadAll<Sprite>("DreamOrbit/Core");ArraySort(cores);
            if(cores.Length==0){cores=null;Debug.LogWarning("DreamOrbit missing. Using original frames.");return;}
            foreach(var pair in bank){
                string key=pair.Key;
                bool stop=key.StartsWith("Stop_");
                if(!stop && key!="Idle" && key!="Jump" && key!="DoubleJump" && key!="FallToRun" && key!="SecondToRun")continue;
                var sprites=Resources.LoadAll<Sprite>("DreamOrbit/"+key);ArraySort(sprites);
                if(sprites.Length!=(stop?20:pair.Value.Length)){Debug.LogError("DreamOrbit missing frames for "+key);continue;}
                free[key]=sprites;
            }
        }
        internal void UpdateOrbit(double now,bool allowed,bool attacking,bool dash,bool ground,float vx,float vy,float units,float delay,float period){
            double dt=lastTime<0?0:System.Math.Max(0,System.Math.Min(.1,now-lastTime));
            lastTime=now;
            if(!allowed||attacking||cores==null){
                since=-1;launch=-1;orbit=false;
                if(satellite)satellite.enabled=false;
                return;
            }
            if(since<0)since=now;
            if(dash){
                orbit=false;launch=-1;
                if(satellite)satellite.enabled=false;
                return;
            }
            if(launch<0){
                if(now-since<delay)return;
                launch=now;phase=0;lagX=lagY=0;handSide=art.flipX?1:-1;
                if(!satellite)satellite=Copy("Dream Prism",true);
            }
            orbit=true;
            float t=Mathf.SmoothStep(0,1,(float)((now-launch)/.52));
            phase+=dt*6.283185307179586/Mathf.Max(.8f,period);
            float c=(float)System.Math.Cos(phase),s=(float)System.Math.Sin(phase);
            float k=(float)(1-System.Math.Exp(-dt*8));
            float px=Mathf.Max(.0001f,units);
            lagX+=(Mathf.Clamp(-vx*.086f/px,-76,76)-lagX)*k;
            lagY+=(Mathf.Clamp(-vy*.026f/px,-26,26)-lagY)*k;
            float x=handSide*74*(1-t)+(handSide*122*c+lagX)*t;
            float y=161*(1-t)+(157-49*s+19*c+15*s*c+lagY)*t;
            float scale=(.86f+.18f*s+.07f*c)*t+.82f*(1-t);
            satellite.enabled=true;satellite.flipX=satellite.flipY=false;
            satellite.transform.localPosition=new Vector3(x/120,y/120,0);
            satellite.transform.localScale=new Vector3(scale,scale,1);
            satellite.sortingOrder=art.sortingOrder+(s<0?-1:1);
            satellite.sprite=cores[(int)((now-launch)*60)%cores.Length];
        }
        public void Clear()
        {
            if(echo)Object.Destroy(echo.gameObject);
            if(fx)Object.Destroy(fx.gameObject);
            if(satellite)Object.Destroy(satellite.gameObject);
            satellite=null;orbit=false;since=lastTime=launch=-1;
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
            if(Weapon!=""){
                if(name=="Idle"||name=="Run")name=Weapon+name;
                else if(name=="Jump"||name=="DoubleJump"||name=="FallToRun"||name=="SecondToRun"){
                    name=Weapon+"AirPose";u=(float)((Time.timeAsDouble*60)%60);
                }
            }
            Sprite[] a;
            if(orbit && Weapon=="" && free.TryGetValue(name,out a)){
                int index=(int)u-(name.StartsWith("Stop_")?19:0);
                if(index>=0){art.sprite=a[Mathf.Clamp(index,0,a.Length-1)];return;}
            }
            if(!bank.TryGetValue(name,out a)){
                a=Resources.LoadAll<Sprite>("PrismCombat/"+name);ArraySort(a);
                if(a.Length==0){Debug.LogError("Missing PrismCombat/"+name);return;}
                bank[name]=a;
            }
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
                else if(Weapon!="")Play("Idle",now);else Play(second?"DoubleJump":"Jump",now,second?51:62);
            }
            if(moving){
                if(state!="Run")Play("Run",now,0,runRate);
                Show("Run",Elapsed(now)%168);return;
            }
            if(Weapon!="" && (state=="Run"||(state!=null&&state.StartsWith("Stop_")))){Play("Idle",now);}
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
