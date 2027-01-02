using System;
using System.Collections.Generic;
using UnityEngine;
using MoonTrial;

namespace WNB.NuCombat
{
    [RequireComponent(typeof(SpriteRenderer),typeof(CapsuleCollider2D))]
    public sealed class NuEnemy : MonoBehaviour, IConfirmedDamageable
    {
        [Serializable] public sealed class Track {
            public string id;
            public Sprite[] images;
            public Vector2[] offsets;
        }
        [HideInInspector] public Track[] tracks;
        public PlayerController2D player;
        public LayerMask walls;
        [Min(1)] public int hp=180, heavyThreshold=39;
        public float pursuitSpeed=2.9f;
        public bool logHits;
        public NuBrain Brain {get;private set;}
        public event Action<Strike,bool> StrikeResolved;
        public event Action<int> Broken;
        readonly Dictionary<string,Track> bank=new Dictionary<string,Track>();
        SpriteRenderer art;
        CapsuleCollider2D hurt;
        float clock;
        int previous=-1;
        string last;
        Vector2 lastKnown;
        void Awake(){
            Brain=new NuBrain(hp,heavyThreshold);
            art=GetComponent<SpriteRenderer>();hurt=GetComponent<CapsuleCollider2D>();
            hurt.isTrigger=true;
            if(tracks!=null)foreach(var t in tracks)bank[t.id]=t;
            if(bank.Count==0){Debug.LogError("NuEnemy 需要由 Build combat prefab 生成的动作绑定。",this);enabled=false;return;}
            Bind();
        }
        void Bind(){
            if(!player)player=FindObjectOfType<PlayerController2D>();
            if(!player)return;
            if(walls.value==0)walls=player.groundLayer;
            var attacks=player.GetComponent<PlayerAttack2D>();
            if(attacks&&(attacks.hitLayers.value&(1<<gameObject.layer))==0)
                Debug.LogWarning("玩家 hitLayers 未包含怒所在层。",this);
        }
        public void TakeDamage(int amount,Vector2 dir)=>TryTakeDamage(amount,dir);
        // Total world distance over seven stagger ticks, before terrain clipping.
        static readonly float[][] PushDistance={
            new[]{.60f,.65f,.78f},
            new[]{.55f,.56f,.55f,.58f,.68f},
            new[]{.70f,.78f,.94f}
        };
        float pushDistance=.532f;
        public bool TryTakeDamage(int amount,Vector2 dir)=>TryTakeDamage(amount,dir,-1,0);
        internal bool TryTakeDamage(int amount,Vector2 dir,int form,int stage){
            if(!isActiveAndEnabled||Brain==null||Brain.Dead||amount<=0)return false;
            int before=Brain.DamageStage;
            if(player)lastKnown=Target();
            bool wasStaggered=Brain.State==Mode.Stagger;
            Brain.Damage(amount,Math.Sign(dir.x));
            if(!wasStaggered && Brain.State==Mode.Stagger){
                pushDistance=form>=0 && form<PushDistance.Length && stage>=1 && stage<=PushDistance[form].Length
                    ? PushDistance[form][stage-1] : .532f;
            }
            if(Brain.Dead)hurt.enabled=false;
            for(int i=before+1;i<=Brain.DamageStage;i++)Broken?.Invoke(i);
            return true;
        }
        Vector2 Target(){return player.hurtbox?(Vector2)player.hurtbox.bounds.center:(Vector2)player.transform.position+Vector2.up;}
        bool Visible(Vector2 p){
            return !Physics2D.Linecast(transform.position,p,walls).collider;
        }
        void Update(){
            if(!player&&Time.frameCount%60==0)Bind();
            clock+=Time.deltaTime;
            while(clock>=1f/60){
                clock-=1f/60;
                Step();
                if(!gameObject.activeSelf)return;
            }
        }
        internal bool AccentPush;
        void Step(){
            bool alive=player&&player.isActiveAndEnabled&&!player.IsDead;
            Vector2 here=transform.position,target=alive?Target():here;
            bool clear=alive&&Visible(target);
            float scale = transform.lossyScale.x;
            Vector2 size = hurt.size * scale;
            // Match feet instead of pulling the taller enemy into the floor.
            if (alive && player.hurtbox)
                target.y = player.hurtbox.bounds.min.y + size.y * .5f + .025f - hurt.offset.y * scale;
            if(clear)lastKnown=target;
            Vector2 d=(target-here)/scale;
            Brain.Tick(new Sense(d.x,d.y,alive,clear));
            if(Brain.State==Mode.Gone){gameObject.SetActive(false);return;}
            var t=bank[Brain.Clip];
            int i=Brain.LocalFrame;
            art.sprite=t.images[i];art.flipX=Brain.Face<0;
            Vector2 step=Vector2.zero;
            if(Brain.State==Mode.Chase){
                Vector2 toward=lastKnown-here;
                if(toward.magnitude>.1f)step=Vector2.ClampMagnitude(toward,pursuitSpeed/60);
            }
            else if(Brain.State==Mode.Stagger)step=Vector2.right*(Brain.Move*pushDistance/14f);
            else if(Brain.State==Mode.Attack||Brain.State==Mode.Frenzy||Brain.State==Mode.Dying){
                if(last==t.id&&previous==i-1&&i>0){
                    step=(t.offsets[i]-t.offsets[i-1])*scale;step.x*=Brain.Face;
                    if (Brain.Skill==8 && Brain.State==Mode.Attack)
                        step.y += (Leap(i)-Leap(i-1))*scale;
                }
            }
            // Redistribute the same seven push steps before the existing terrain sweep.
            if(AccentPush){
                if(Brain.State!=Mode.Stagger || i>=ImpactFeel.Push.Length)AccentPush=false;
                else step.x*=ImpactFeel.Push[i];
            }
            previous=i;last=t.id;
            if(step.sqrMagnitude>0){
                // A floor contact must not consume the horizontal part of a lunge.
                Vector2 center=here+hurt.offset*scale;
                step.x=Sweep(center,size,Vector2.right,step.x);
                center.x+=step.x;
                step.y=Sweep(center,size,Vector2.up,step.y);
                transform.position+=(Vector3)step;
            }
            if(Brain.Impact.Damage>0){
                Strike hit=Brain.Impact;
                bool landed=Apply(hit);
#if UNITY_EDITOR
                WNB.NuIntegration.CombatOverlay.StrikeAt(this,hit,landed);
#endif
                StrikeResolved?.Invoke(hit,landed);
                if(logHits)Debug.Log(Brain.Clip+" #"+i+" 命中="+landed,this);
            }
        }
        GUIStyle hpStyle;
        int lastHP=-1;
        readonly GUIContent hpLabel=new GUIContent();
        void OnGUI(){
#if UNITY_EDITOR
            WNB.NuIntegration.CombatOverlay.DrawEnemy(hurt);
#endif
            if(Event.current.type!=EventType.Repaint || Brain==null || Brain.Dead || !hurt.enabled)return;
            var cam=Camera.main;
            if(!cam)return;
            var b=hurt.bounds;
            var point=cam.WorldToScreenPoint(new Vector3(b.center.x,b.max.y+.16f,b.center.z));
            if(point.z<=0 || !cam.pixelRect.Contains(point))return;
            int font=Mathf.Clamp(Mathf.RoundToInt(Screen.height/65f),13,21);
            if(hpStyle==null)hpStyle=new GUIStyle(GUI.skin.label){
                alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,padding=new RectOffset()};
            hpStyle.fontSize=font;
            if(lastHP!=Brain.HP){
                lastHP=Brain.HP;
                hpLabel.text=lastHP+" / "+Brain.MaxHP;
            }
            float width=Mathf.Max(92,hpStyle.CalcSize(hpLabel).x+18);
            var rect=new Rect(Mathf.Round(point.x-width*.5f),Mathf.Round(Screen.height-point.y-font-8),width,font+8);
            var saved=GUI.color;
            GUI.color=new Color(.065f,.035f,.09f,.94f);
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=new Color(.69f,.115f,.19f);
            GUI.DrawTexture(new Rect(rect.x+2,rect.y+2,(width-4)*lastHP/Brain.MaxHP,rect.height-4),Texture2D.whiteTexture);
            GUI.color=Color.white;
            hpStyle.normal.textColor=Color.white;
            GUI.Label(rect,hpLabel,hpStyle);
            GUI.color=saved;
        }
        static float Leap(int frame){
            float t=Mathf.InverseLerp(29,67,frame);
            return .55f*4*t*(1-t);
        }
        float Sweep(Vector2 center, Vector2 size, Vector2 axis, float delta){
            if(Mathf.Abs(delta)<.000001f)return 0;
            float sign=Mathf.Sign(delta);
            var hit=Physics2D.CapsuleCast(center,size,hurt.direction,0,axis*sign,Mathf.Abs(delta)+.01f,walls);
            return hit.collider ? sign*Mathf.Max(0,hit.distance-.01f) : delta;
        }
        bool Apply(Strike hit){
            if(!player||player.IsInvulnerable||player.IsDead||!player.hurtbox||
                !player.hurtbox.enabled||!player.hurtbox.gameObject.activeInHierarchy||!Visible(Target()))return false;
            var bounds=player.hurtbox.bounds;
            float scale=transform.lossyScale.x;
            Vector2 relative=(bounds.center-transform.position)/scale;
            if(!NuContact.Overlaps(hit,Brain.Face,relative.x,relative.y,bounds.extents.x/scale,bounds.extents.y/scale))return false;
            return player.ReceiveHit(hit.Damage,relative.x>=0?1:-1,hit.Heavy);
        }
    }
}
