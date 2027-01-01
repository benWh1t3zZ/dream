using System;
using System.Collections.Generic;
using UnityEngine;
using MoonTrial;

namespace WNB.NuCombat
{
    [RequireComponent(typeof(SpriteRenderer),typeof(CapsuleCollider2D))]
    public sealed class NuEnemy : MonoBehaviour, IDamageable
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
        bool warned;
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
        public void TakeDamage(int amount,Vector2 dir){
            if(!enabled||Brain==null||Brain.Dead||amount<=0)return;
            int before=Brain.DamageStage;
            if(player)lastKnown=Target();
            Brain.Damage(amount,Math.Sign(dir.x));
            if(Brain.Dead)hurt.enabled=false;
            for(int i=before+1;i<=Brain.DamageStage;i++)Broken?.Invoke(i);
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
            else if(Brain.State==Mode.Stagger)step=Vector2.right*(Brain.Move*.038f);
            else if(Brain.State==Mode.Attack||Brain.State==Mode.Frenzy||Brain.State==Mode.Dying){
                if(last==t.id&&previous==i-1&&i>0){
                    step=(t.offsets[i]-t.offsets[i-1])*scale;step.x*=Brain.Face;
                    if (Brain.Skill==8 && Brain.State==Mode.Attack)
                        step.y += (Leap(i)-Leap(i-1))*scale;
                }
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
#if UNITY_EDITOR
        void OnGUI(){WNB.NuIntegration.CombatOverlay.DrawEnemy(hurt);}
#endif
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
            if(player.groundingHealth){
                var receiver=player.groundingHealth as IDamageable;
                if(receiver==null){if(!warned)Debug.LogWarning("自定义 groundingHealth 需实现 MoonTrial.IDamageable。",this);warned=true;return false;}
                receiver.TakeDamage(hit.Damage,Vector2.right*(relative.x>=0?1:-1));
            }
            else if(player.useTestHealth){
                player.testHP=Mathf.Max(0,player.testHP-hit.Damage);
                if(player.testHP==0)player.Die();
            } else return false;
            if(hit.Heavy&&player.GroundingLocked)player.InterruptGrounding();
            return true;
        }
    }
}
