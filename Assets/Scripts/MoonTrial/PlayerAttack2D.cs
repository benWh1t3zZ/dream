using System.Collections.Generic;
using UnityEngine;

namespace MoonTrial
{
    [DisallowMultipleComponent]
    public sealed class PlayerAttack2D : MonoBehaviour
    {
        [Tooltip("重锤的基础定位点。棱镜使用各段独立的判定框。")]
        public Transform attackPoint;
        public LayerMask hitLayers = 1;
        [HideInInspector] public float radius = .78f; // 仅保留其他形态原有的调试圆。
        [Min(1)] public int damage = 25;
        [Min(0)] public float cooldown = .28f;
        [Min(0)] public float comboWindow = .22f;
        public bool showCombo = true;
        public int weapon {get; private set;}
        public int MaxStep => length.Length-1;
        public int bowDamage=14, hammerDamage=39;
        public float boltRange=10f, heavyRange=14f, boltSpeed=32f, heavySpeed=44f;
        static readonly int[] Length = {0,26,32,36}, Hit = {0,14,20,21}, Exit = {0,24,26,30};
        int[] length=Length, hitFrame=Hit;
        string prefix="";
        static readonly int[][] lengths={Length,new[]{0,30,24,32,26,46},new[]{0,42,46,89}};
        static readonly int[][] marks={Hit,new[]{0,15,11,16,12,28},new[]{0,24,26,56}};
        static readonly string[] keys={"","Bow","Hammer"};
        public bool InAir {get; private set;}
        public void Configure(int form,bool air=false){
            if(IsAttacking)return;
            InAir=air; weapon=Mathf.Clamp(form,0,2);
            int i=weapon; length=lengths[i];hitFrame=marks[i];prefix=keys[i];
        }
        int ExitFrames => prefix==""?Exit[Step]:weapon==2?36:20;
        // Kept so the original editor tools compile. No Animator parameter is required.
        public const string StepKey = "ComboStep";
        public int Step { get; private set; }
        public bool IsAttacking { get; private set; }
        public bool Recovering { get; private set; }
        public bool IntoRun { get; private set; }
        public int Direction { get; private set; }
        public string Clip { get; private set; }
        public int IdleResume => prefix!="" ? 0 : Step == 1 ? 50 : Step == 2 ? 84 : 124;
        static readonly float[] Reach = {0,50,68,122}, From = {0,4,2,12}, To = {0,15,23,25};
        int queued;
        readonly int[] turnAt = new int[6];
        public int RunStart {get; private set;}
        public bool LandStride => Recovering && weapon==2 && Step==3 && IntoRun;
        void Next(double now,int axis){
            int turn=axis!=0?axis:turnAt[Step+1];
            if(turn!=0)Direction=turn;
            Begin(now,Step+1);
        }
        [Min(0)] public int reversePause = 3;
        [Min(1)] public int reverseDamage = 48;
        // Keep 2.7 vault textures on disk and remap the logical third strike.
        string HammerClip(bool exit) {
            if(Step==2)return exit?"HammerReverseExit":"HammerReverse";
            return (exit?"HammerExit":"HammerA")+(Step==3?2:1);
        }
        bool polePlayed,vaultPlayed;
        bool pending;
        double start, ready, freezeUntil;
        [Min(0)] public int hammerSweepPause = 2;

        [Min(0)] public int vaultPause = 5;
        [Min(1)] public int vaultDamage = 64;
        [Min(.1f)] public float vaultRadius = 2.45f;

        [System.Serializable]
        public struct PrismHitbox
        {
            [Tooltip("以角色脚底为原点，X 向前、Y 向上，转身时自动镜像。")]
            public Vector2 center;
            [Tooltip("判定框的宽度和高度，单位与角色局部坐标一致。")]
            public Vector2 size;

            public PrismHitbox(float x, float y, float width, float height)
            {
                center = new Vector2(x, y);
                size = new Vector2(width, height);
            }
        }

        // 对齐 PrismFollow 的 A1/015、A2/021、A3/022。脚底为锚点，每单位 120 像素。
        [Header("棱镜 · 三段普攻判定")]
        public PrismHitbox prismA1 = new PrismHitbox(1.54f, 1.58f, 2.04f, 3.02f);
        public PrismHitbox prismA2 = new PrismHitbox(1.83f, 1.16f, 2.64f, 1.84f);
        public PrismHitbox prismA3 = new PrismHitbox(1.97f, 1.14f, 2.58f, 0.76f);
        Bounds lastPrismHit;

        Bounds PrismBounds(int step, int facing)
        {
            PrismHitbox box = step == 3 ? prismA3 : step == 2 ? prismA2 : prismA1;
            var player = GetComponent<PlayerController2D>();
            var visual = player && player.art ? player.art.transform : transform;
            var scale = visual.lossyScale;
            float sx = Mathf.Abs(scale.x), sy = Mathf.Abs(scale.y);
            var center = visual.position + new Vector3(facing * box.center.x * sx, box.center.y * sy, 0f);
            var size = new Vector3(Mathf.Abs(box.size.x) * sx, Mathf.Abs(box.size.y) * sy, 0f);
            return new Bounds(center, size);
        }

        float frozenFrame;
        static float Ramp(float frame,float first,float last) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(first,last,frame));
        readonly List<Collider2D> hits = new List<Collider2D>();
        readonly HashSet<IDamageable> victims = new HashSet<IDamageable>();
        public float Frame(double now) => now<freezeUntil?frozenFrame:Mathf.Max(0,(float)((now-start)*60));
        public void QueueNext(int axis=0)
        {
            if (IsAttacking && !Recovering && Step+queued<MaxStep){queued++;turnAt[Step+queued]=axis;}
        }
        void Begin(double now, int n)
        {
            polePlayed=vaultPlayed=false;Step=n; freezeUntil=0;start=now; pending=IsAttacking=true;RunStart=1;
            Recovering=IntoRun=false; Clip=weapon==2?HammerClip(false):prefix+"A"+n;
        }
        public void TryStart(double now,int facing)
        {
            if(InAir || IsAttacking || now<ready) return;
            Direction=facing; queued=0; Begin(now,1);
        }
        public void Cancel()
        {
            pending=IsAttacking=Recovering=IntoRun=false;
            queued=Step=0; ready=freezeUntil=0; Clip=null;
        }
        public void Tick(double now,int axis,bool grounded,bool pressed)
        {
            if(!IsAttacking) return;
            if(!grounded){Cancel();return;}
            if(pressed && !Recovering) QueueNext(axis);
            if(!Recovering)
            {
                if(weapon==2 && Step==3){
                    var cue=GetComponent<GalleryFeedback>();
                    if(cue && !polePlayed && Frame(now)>=9){polePlayed=true;cue.Play("Pole");}
                    if(cue && !vaultPlayed && Frame(now)>=21){vaultPlayed=true;cue.Play("Vault");}
                }
                if(pending && Frame(now)+.0001f>=hitFrame[Step]) {
                    pending=false; Strike();
                    // Freeze only this swing on contact. Never gate dodge or game time.
                    if(IsAttacking && weapon==2 && victims.Count>0){
                        int frames=Step==1?hammerSweepPause:Step==2?reversePause:vaultPause;
                        if(frames>0){
                            frozenFrame=Frame(now);freezeUntil=now+frames/60.0;
                            start+=frames/60.0;
                        }
                    }
                    if(!IsAttacking)return;
                }
                if(Frame(now)+.0001f<length[Step]) return;
                start+=length[Step]/60.0;
                if(queued>0 && Step<MaxStep) { queued--; Next(start,axis); return; }
                Recovering=true;
                IntoRun=grounded && axis==Direction;
                Clip=weapon==2?HammerClip(true):prefix!=""?prefix+"Exit"+Step:(IntoRun?"AttackToRun":"Exit")+Step;
                ready=start+cooldown;
            }
            if(pressed && Step<MaxStep && now<=start+comboWindow)
            {
                turnAt[Step+1]=axis;Next(now,axis);return;
            }
            if(weapon==2 && Step==3 && axis!=0){
                IntoRun=true;
                if(Frame(now)>=8){
                    RunStart=4;
                    IsAttacking=false; Recovering=false; return;
                }
            }
            if(Frame(now)+.0001f>=ExitFrames || (pressed && now>=ready))
            {
                IsAttacking=false; Recovering=false;
                if(pressed) TryStart(now,axis==0?Direction:axis);
            }
        }
        float Offset(float frame)
        {
            if(prefix!="") {
                if(Recovering)return 0;
                if(weapon==1) return -(Step==5?22:8)*Ramp(frame,hitFrame[Step],hitFrame[Step]+6);
                if(weapon==2 && Step==3)return 226*Ramp(frame,12,47)+305*Ramp(frame,57,89);
                if(weapon==2 && Step==2) return 96*Ramp(frame,10,31);
                if(weapon==2) return 68*Ramp(frame,6,25)+52*Ramp(frame,24,35);
                float reach=weapon==2?(Step==1?44:22):28;
                return reach*Mathf.SmoothStep(0,1,Mathf.InverseLerp(hitFrame[Step]-9,hitFrame[Step]+2,frame));
            }
            if(Recovering) {
                float k=Mathf.Clamp(frame-Exit[Step]+13,0,12);
                return IntoRun ? 39*k*k/144 : 0;
            }
            return Reach[Step]*Mathf.SmoothStep(0,1,Mathf.InverseLerp(From[Step],To[Step],frame));
        }
        public float HorizontalSpeed(double now,float dt,float unitsPerPixel)
        {
            if(!IsAttacking)return 0;
            float a=Frame(now);
            return Direction*(Offset(Frame(now+dt))-Offset(a))*unitsPerPixel/dt;
        }
        Vector2 Center(int facing)
        {
            Vector3 offset=attackPoint?attackPoint.localPosition:new Vector3(1.14f,.64f,0);
            offset.x=Mathf.Abs(offset.x)*facing;
            return transform.TransformPoint(offset);
        }
        void Strike()
        {
            var filter=new ContactFilter2D {useTriggers=true};
            filter.SetLayerMask(hitLayers);
            if(weapon==1){Shoot();return;}
            var fx=GetComponent<GalleryFeedback>();
            if(weapon==0){
                lastPrismHit = PrismBounds(Step, Direction);
#if UNITY_EDITOR
                WNB.NuIntegration.CombatOverlay.Record(lastPrismHit.center,lastPrismHit.size);
#endif
                if(fx)fx.Play("Facet"+Step);
                gameObject.scene.GetPhysicsScene2D().OverlapBox(
                    lastPrismHit.center, lastPrismHit.size, 0f, filter, hits);
            }
            else StrikeHammer(filter, fx);
            victims.Clear();
            foreach(var hit in hits)
            {
                if(!hit || hit.transform.IsChildOf(transform))continue;
                var target=hit.GetComponentInParent<IDamageable>();
                if(target!=null && victims.Add(target))
                    target.TakeDamage(weapon==2?(Step==3?vaultDamage:Step==2?reverseDamage:hammerDamage):damage,Vector2.right*Direction);
            }
        }
        void StrikeHammer(ContactFilter2D filter, GalleryFeedback fx)
        {
            float range=1.19f;
            Vector2 center=Center(Direction);
            if(Step==3){
                // Match the contact point, 250 source pixels in front of the foot pivot.
                var player=GetComponent<PlayerController2D>();
                float unit=player && player.art ? Mathf.Abs(player.art.transform.lossyScale.x)/120f : 1f/120f;
                center=(Vector2)transform.position+new Vector2(250*unit*Direction,30*unit);
                range=vaultRadius*120*unit;
            }
            else center+=new Vector2((Step==2?.81f:.67f)*Direction,Step==2?.31f:.43f);
            if(fx){
                if(Step==3){
                    fx.Play("Crush");
                    fx.BurstAt(1,new Vector3(center.x,transform.position.y,transform.position.z),Direction);
                }else fx.Play(Step==1?"Sweep":"Reverse");
            }
#if UNITY_EDITOR
            WNB.NuIntegration.CombatOverlay.Record(center,Vector2.one*(2*range),range);
#endif
            Physics2D.OverlapCircle(center,range,filter,hits);
        }
        // Arrows have a world-space lifetime independent of the attack clock.
        sealed class Bolt
        {
            public Vector2 origin, dir;
            public double start;
            public float speed, distance, range;
            public int wall, damage;
            public bool pierce;
            public ContactFilter2D filter;
            public SpriteRenderer image;
            public HashSet<IDamageable> volley;
        }
        readonly List<Bolt> live = new List<Bolt>();
        readonly List<RaycastHit2D> arrows = new List<RaycastHit2D>();
        Sprite normalArt, heavyArt;
        void Shoot()
        {
            var player=GetComponent<PlayerController2D>();
            int wall=player?player.groundLayer.value:0;
            var filter=new ContactFilter2D {useTriggers=true};
            filter.SetLayerMask(wall|hitLayers.value);
            float elevation=Step==3?.89f:Step==4?1.47f:Step==5?1.08f:1.19f;
            Vector2 origin=transform.TransformPoint(new Vector3(.40f*Direction,elevation,0));
            int count=(Step==3?3:Step==4?2:1);
            float pitch=
                (Step==1?0:Step==2?.14f:Step==3?-.14f:Step==4?.08f:-.035f);
            bool heavy=Step==5;
            var fx=GetComponent<GalleryFeedback>();
            if(fx){
                fx.Play("Bow"+Step);
                fx.BurstAt(0,transform.TransformPoint(new Vector3(Direction*.92f,elevation,0)),Direction,heavy?1.24f:1);
            }
            var volley=new HashSet<IDamageable>();
            if(!normalArt)normalArt=Resources.Load<Sprite>("PrismBolts/Light");
            if(!heavyArt)heavyArt=Resources.Load<Sprite>("PrismBolts/Heavy");
            for(int j=0;j<count;j++){
                double angle=pitch+(j-(count-1)*.5)*.16;
                var ray=new Vector2(Direction*(float)System.Math.Cos(angle),(float)System.Math.Sin(angle));
                var sr=new GameObject("Prism bolt").AddComponent<SpriteRenderer>();
                if(player && player.art){
                    sr.gameObject.layer=player.art.gameObject.layer;
                    sr.sharedMaterial=player.art.sharedMaterial;
                    sr.sortingLayerID=player.art.sortingLayerID;
                    sr.sortingOrder=player.art.sortingOrder+2;
                }
                sr.sprite=heavy?heavyArt:normalArt;
                sr.transform.position=origin;
                sr.transform.rotation=Quaternion.Euler(0,0,(float)(System.Math.Atan2(-ray.y,-ray.x)*180/System.Math.PI));
                sr.enabled=false;
                live.Add(new Bolt{origin=origin,dir=ray,wall=wall,filter=filter,volley=volley,image=sr,
                    speed=Mathf.Max(1,heavy?heavySpeed:boltSpeed),range=Mathf.Max(.1f,heavy?heavyRange:boltRange),
                    pierce=heavy,damage=heavy?bowDamage*2:bowDamage,start=Time.fixedTimeAsDouble});
            }
        }
        void LateUpdate()
        {
            for(int i=live.Count-1;i>=0;i--){
                Bolt b=live[i];
                float next=Mathf.Min(b.range,1.15f+b.speed*Mathf.Max(0,(float)(Time.timeAsDouble-b.start)));
                if(next<=b.distance)continue;
                bool done=next>=b.range;
                Physics2D.CircleCast(b.origin+b.dir*b.distance,.095f,b.dir,b.filter,arrows,next-b.distance);
#if UNITY_EDITOR
                float end=next;
                foreach(var h in arrows){
                    if(!h.collider || h.collider.transform.IsChildOf(transform))continue;
                    if((b.wall&(1<<h.collider.gameObject.layer))!=0 ||
                       (!b.pierce && h.collider.GetComponentInParent<IDamageable>()!=null)){
                        end=b.distance+h.distance;
                        break;
                    }
                }
                WNB.NuIntegration.CombatOverlay.Record(b.origin+b.dir*((b.distance+end)*.5f),
                    new Vector2(end-b.distance+.19f,.19f),.095f,Mathf.Atan2(b.dir.y,b.dir.x)*Mathf.Rad2Deg,life:.1f);
#endif
                foreach(var entry in arrows){
                    var col=entry.collider;
                    if(!col || col.transform.IsChildOf(transform))continue;
                    if((b.wall&(1<<col.gameObject.layer))!=0){done=true;break;}
                    var target=col.GetComponentInParent<IDamageable>();
                    if(target==null)continue;
                    if(b.volley.Add(target))target.TakeDamage(b.damage,b.dir);
                    if(!b.pierce){done=true;break;}
                }
                if(!isActiveAndEnabled)return;
                if(done || !b.image){
                    if(b.image)Destroy(b.image.gameObject);
                    live.RemoveAt(i);continue;
                }
                b.distance=next;
                b.image.enabled=true;
                b.image.transform.position=b.origin+b.dir*next;
                b.image.transform.localScale=new Vector3(Mathf.Clamp(next/3.16f,.08f,1),1,1);
            }
        }
        void OnDisable(){
            Cancel();
            foreach(var item in live)if(item.image)Destroy(item.image.gameObject);
            live.Clear();
        }
        void OnGUI()
        {
            var player=GetComponent<PlayerController2D>();
            if(showCombo && IsAttacking && player && player.showDebug)
                GUI.Box(new Rect(12,68,230,26),"Combo "+Step+" / "+MaxStep+"   "+Clip);
        }
        void OnDrawGizmos()
        {
            var player=GetComponent<PlayerController2D>();
            if(!player || !player.showDebug)return;
            if(IsAttacking ? weapon==0 : player.UsingPrism){
                if(Recovering)return;
                // 黄框预览，红框短暂保留判定瞬间的世界位置，不延长伤害时间。
                bool struck = IsAttacking && !pending;
                if(struck && Frame(Time.timeAsDouble) > Hit[Step] + 4f)return;
                Bounds box = struck ? lastPrismHit :
                    PrismBounds(IsAttacking ? Step : 1, IsAttacking ? Direction : player.Facing);
                Gizmos.color = struck ? Color.red : Color.yellow;
                Gizmos.DrawWireCube(box.center, box.size);
                return;
            }
            Gizmos.color=IsAttacking?Color.red:Color.yellow;
            Gizmos.DrawWireSphere(Center(IsAttacking?Direction:player.Facing),radius);
        }
    }
}
