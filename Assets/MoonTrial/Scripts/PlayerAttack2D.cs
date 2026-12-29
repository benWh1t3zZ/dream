using System.Collections.Generic;
using UnityEngine;

namespace MoonTrial
{
    [DisallowMultipleComponent]
    public sealed class PlayerAttack2D : MonoBehaviour
    {
        public Transform attackPoint;
        public LayerMask hitLayers = 1;
        [Min(.01f)] public float radius = .78f;
        [Min(1)] public int damage = 25;
        [Min(0)] public float cooldown = .28f;
        [Min(0)] public float comboWindow = .22f;
        public bool showCombo = true;
        // Kept so the original editor tools compile. No Animator parameter is required.
        public const string StepKey = "ComboStep";
        public int Step { get; private set; }
        public bool IsAttacking { get; private set; }
        public bool Recovering { get; private set; }
        public bool IntoRun { get; private set; }
        public int Direction { get; private set; }
        public string Clip { get; private set; }
        public int IdleResume => Step == 1 ? 50 : Step == 2 ? 84 : 124;
        static readonly int[] Length = {0,26,32,36}, Hit = {0,14,20,21}, Exit = {0,24,26,30};
        static readonly float[] Reach = {0,50,68,122}, From = {0,4,2,12}, To = {0,15,23,25};
        int queued;
        bool pending;
        double start, ready;
        readonly List<Collider2D> hits = new List<Collider2D>();
        readonly HashSet<IDamageable> victims = new HashSet<IDamageable>();
        public float Frame(double now) => Mathf.Max(0,(float)((now-start)*60));
        public void QueueNext()
        {
            if (IsAttacking && !Recovering && Step+queued<3) queued++;
        }
        void Begin(double now, int n)
        {
            Step=n; start=now; pending=IsAttacking=true;
            Recovering=IntoRun=false; Clip="A"+n;
        }
        public void TryStart(double now,int facing)
        {
            if(IsAttacking || now<ready) return;
            Direction=facing; queued=0; Begin(now,1);
        }
        public void Cancel()
        {
            pending=IsAttacking=Recovering=IntoRun=false;
            queued=Step=0; ready=0; Clip=null;
        }
        public void Tick(double now,int axis,bool grounded,bool pressed)
        {
            if(!IsAttacking) return;
            if(pressed && !Recovering) QueueNext();
            if(!Recovering)
            {
                if(pending && Frame(now)+.0001f>=Hit[Step]) {
                    pending=false; Strike();
                    if(!IsAttacking)return;
                }
                if(Frame(now)+.0001f<Length[Step]) return;
                start+=Length[Step]/60.0;
                if(queued>0 && Step<3) { queued--; Begin(start,Step+1); return; }
                Recovering=true;
                IntoRun=grounded && axis==Direction;
                Clip=(IntoRun?"AttackToRun":"Exit")+Step;
                ready=start+cooldown;
            }
            if(pressed && Step<3 && now<=start+comboWindow)
            {
                Begin(now,Step+1);return;
            }
            if(Frame(now)+.0001f>=Exit[Step] || (pressed && now>=ready))
            {
                IsAttacking=false; Recovering=false;
                if(pressed) TryStart(now,axis==0?Direction:axis);
            }
        }
        float Offset(float frame)
        {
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
            return Direction*(Offset(a+dt*60)-Offset(a))*unitsPerPixel/dt;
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
            Physics2D.OverlapCircle(Center(Direction),radius,filter,hits);
            victims.Clear();
            foreach(var hit in hits)
            {
                if(!hit || hit.transform.IsChildOf(transform))continue;
                var target=hit.GetComponentInParent<IDamageable>();
                if(target!=null && victims.Add(target))
                    target.TakeDamage(damage,Vector2.right*Direction);
            }
        }
        void OnDisable(){ Cancel(); }
        void OnGUI()
        {
            var player=GetComponent<PlayerController2D>();
            if(showCombo && IsAttacking && player && player.showDebug)
                GUI.Box(new Rect(12,68,230,26),"Combo "+Step+" / 3   "+Clip);
        }
        void OnDrawGizmos()
        {
            var player=GetComponent<PlayerController2D>();
            if(!player || !player.showDebug)return;
            Gizmos.color=IsAttacking?Color.red:Color.yellow;
            Gizmos.DrawWireSphere(Center(IsAttacking?Direction:player.Facing),radius);
        }
    }
}
