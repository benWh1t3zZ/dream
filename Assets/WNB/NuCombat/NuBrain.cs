using System;
namespace WNB.NuCombat
{
    public enum Mode { Idle, Alert, Chase, Attack, Recover, Stagger, Frenzy, Weak, Dying, Gone }
    public struct Sense {
        public float X,Y;
        public bool Alive,Clear;
        public Sense(float x,float y,bool alive=true,bool clear=true){X=x;Y=y;Alive=alive;Clear=clear;}
    }
    public struct Strike {
        public readonly int Damage;
        public readonly float Reach,Height;
        public readonly bool Radial,Heavy;
        public Strike(int d,float r,float h,bool radial,bool heavy){
            Damage=d;Reach=r;Height=h;Radial=radial;Heavy=heavy;
        }
    }
    public sealed class NuBrain
    {
        public static readonly int[] Length={0,72,60,84,90,108,120,144,108,132,120};
        static readonly int[][] Beats={new int[0],new[]{35},new[]{33},new[]{54},new[]{41},
            new[]{69},new[]{56},new[]{22,61,112},new[]{67},new[]{78},new[]{54}};
        static readonly int[] Power={0,12,14,17,10,18,11,7,22,20,13};
        static readonly float[] Range={0,1.25f,2.48f,1.1f,3.2f,2.8f,2.65f,1.35f,1.35f,2.55f,1.45f};
        static readonly string[] AttackNames={"","ATK_01","ATK_02","ATK_03","ATK_04","ATK_05","ATK_06","ATK_07","ATK_08","ATK_09","ATK_10"};
        public Mode State {get;private set;}
        public int HP {get;private set;}
        public readonly int MaxHP,HeavyThreshold;
        public int Anger {get;private set;}
        public int Memory {get;private set;}
        public int Face {get;private set;}
        public int Move {get;private set;}
        public int Frame {get;private set;}
        public int Skill {get;private set;}
        public int DamageStage {get {return Math.Min(8,(MaxHP-HP)*9/MaxHP);}}
        public bool Dead {get {return HP==0;}}
        public string Clip {get;private set;}
        public int LocalFrame {get;private set;}
        public Strike Impact {get;private set;}
        int time,turn,armor,hitType,knock,lockout,grudgeDir;
        bool lowTriggered;
        public NuBrain(int hp=180,int heavy=39) {
            MaxHP=HP=Math.Max(1,hp); HeavyThreshold=Math.Max(1,heavy);
            Face=1;Enter(Mode.Idle);
        }
        void Enter(Mode s){State=s;time=0;Move=0;Pose();}
        void Pose(){
            Frame=LocalFrame=time;
            switch(State){
                case Mode.Idle:Clip="IDL_01";LocalFrame=time%240;break;
                case Mode.Alert:Clip="TRN_01";break;
                case Mode.Chase:Clip=Memory>0?"MOV_09":"MOV_04";LocalFrame=time%(Memory>0?60:72);break;
                case Mode.Attack:Clip=AttackNames[Skill];break;
                case Mode.Recover:Clip="MOV_08";break;
                case Mode.Stagger:Clip=hitType==3?"HIT_03":hitType==2?"HIT_02":"HIT_01";break;
                case Mode.Frenzy:
                    if(time<90)Clip="RAG_07";
                    else if(time<180){Clip="RAG_08";LocalFrame-=90;}
                    else if(time<252){Clip="RAG_12";LocalFrame-=180;}
                    else {Clip="RAG_13";LocalFrame-=252;}
                    break;
                case Mode.Weak:Clip="RAG_14";break;
                default: Clip="DIE_ALL";LocalFrame=Math.Min(315,time);break;
            }
        }
        public void Damage(int n,int direction){
            if(n<=0||Dead)return;
            HP=Math.Max(0,HP-n);Memory=300;grudgeDir=direction==0?Face:-Math.Sign(direction);
            if(Dead){Impact=default(Strike);Enter(Mode.Dying);return;}
            if(State==Mode.Frenzy)return;
            Anger=Math.Min(100,Anger+Math.Min(60,n)+6);
            if(!lowTriggered && HP<=MaxHP/3){lowTriggered=true;Anger=100;}
            if(State==Mode.Weak)return;
            bool heavy=n>=HeavyThreshold;
            if((State==Mode.Attack&&!heavy)||armor>0)return;
            hitType=heavy?3:n>=25?2:1;knock=Math.Sign(direction);
            armor=heavy?48:24;Enter(Mode.Stagger);
        }
        // One call consumes exactly one simulation frame, including its damage event.
        public void Tick(Sense s){
            Impact=default(Strike);Move=0;
            if(State==Mode.Gone)return;
            if(armor>0)armor--;if(Memory>0)Memory--;if(lockout>0)lockout--;
            float dx=Math.Abs(s.X),dy=Math.Abs(s.Y);
            bool seen=s.Alive&&s.Clear&&dy<=2.5f&&dx<=(Memory>0?12:7);
            if(!s.Alive)Memory=0;
            if(State==Mode.Stagger&&time>=(hitType==3?36:hitType==2?18:12))Enter(Mode.Idle);
            if(State==Mode.Attack&&time>=Length[Skill])Enter(Mode.Recover);
            if(State==Mode.Recover&&time>=24)Enter(Mode.Chase);
            if(State==Mode.Frenzy&&time>=324)Enter(Mode.Weak);
            if(State==Mode.Weak&&time>=66){Anger=0;lockout=180;Enter(Mode.Idle);}
            if(State==Mode.Dying&&time>=316){Enter(Mode.Gone);return;}
            if(State==Mode.Idle||State==Mode.Chase||State==Mode.Alert){
                if(seen&&dx>.01f)grudgeDir=Face=Math.Sign(s.X);
                if(!seen&&Memory==0){if(State!=Mode.Idle)Enter(Mode.Idle);}
                else if(!seen){Face=grudgeDir;if(State!=Mode.Chase)Enter(Mode.Chase);}
                else if(Anger>=100&&lockout==0&&dx<=1.55f&&dy<=1f){Anger=0;Enter(Mode.Frenzy);}
                else if(State==Mode.Idle&&Memory==0){Enter(Mode.Alert);}
                else if(State!=Mode.Alert||time>=24){
                    float reach=Anger>=100&&lockout==0 ? 1.55f : 3.15f;
                    if(dx>reach||dy>1f){if(State!=Mode.Chase)Enter(Mode.Chase);}
                    else {
                        Skill=Choose(dx,turn++,HP*2<=MaxHP);
                        Enter(Mode.Attack);
                    }
                }
            }
            Pose();
            if(State==Mode.Chase&&seen&&dx>.35f)Move=Face;
            if(State==Mode.Stagger&&time<7)Move=knock*2;
            if(State==Mode.Attack){
                foreach(int f in Beats[Skill])if(time==f)
                    Impact=new Strike(Power[Skill],Range[Skill],Skill==2 ? .38f:.88f,Skill==9||Skill==10||Skill==8,Power[Skill]>=17);
            }
            if(State==Mode.Frenzy&&(time==42||time==111||time==137||time==284))
                Impact=new Strike(time==284?21:10,time==284?2.15f:1.4f,1,true,time==284);
            if(State==Mode.Dying&&time==182)Impact=new Strike(16,1.65f,.85f,false,true);
            if(!s.Alive||!s.Clear)Impact=default(Strike);
            if(State==Mode.Idle&&time%30==29&&Anger>0)Anger--;
            time++;
        }
        public static int Choose(float distance,int turn,bool low){
            if(distance<=1.15f)return turn%3==0?1:turn%3==1?7:10;
            if(distance<=2.35f)return turn%4==0&&distance<=2.2f?2:turn%4==1?6:turn%4==2?9:5;
            // Both lunges travel about 2.5 local units before their strike.
            if(turn%3==2 || (low && turn%2==0))return 8;
            return turn%2==0?3:4;
        }
    }
}
