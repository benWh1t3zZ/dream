using System;
using System.Collections.Generic;
namespace WNB.NuFX {
 public struct Stroke {
    public float x,y,u,v,width,alpha;
    public int rgb;
    public Stroke(float x,float y,float u,float v,float w,int c,float a){
        this.x=x;this.y=y;this.u=u;this.v=v;width=w;rgb=c;alpha=a;
    }
 }
 // Coordinates in world units, +X forward. Re-evaluate from the current 60 Hz pose.
 public sealed class NuFxScore {
    public readonly List<Stroke> Lines=new List<Stroke>(1400);
    public float ShakeX,ShakeY,Pressure,Center;
    public bool Silent;
    bool opening;
    public float Drift,Trail,Slant,Collapse,Punch,Gap;
    public int Pose;
    public int WaveTick=-1;
    public static int CrushPose(int f){
        if(f<42||f>=102)return f;
        if(f<=73)return 42+(f-42)*17/31;
        if(f<=78)return 59+(f-73)*19/5;
        if(f<=81)return 78;
        if(f<=87)return 78+(f-81)*15/6;
        return 93+(f-87)*9/15;
    }
    const int Dark=0x100812, Blood=0x8e101c, Red=0xf83229, Fire=0xffac76;
    static float S(float v){return (float)Math.Sin(v);}
    static float C(float v){return (float)Math.Cos(v);}
    static float H(int n){double r=Math.Sin(n*42.13+91)*14376.19;return (float)(r-Math.Floor(r));}
    static float Sat(float v){return Math.Max(0,Math.Min(1,v));}
    static float R(float f,float a,float b){float x=Sat((f-a)/(b-a));return x*x*(3-2*x);}
    void L(float x,float y,float u,float v,float w,int c,float a){
        if(a>.006f&&w>.0001f)Lines.Add(new Stroke(x,y,u,v,w,c,Sat(a)));
    }
    void Kick(int dt,float power,float angle,int duration){
        if(dt<0||dt>=duration)return;
        float k=1f-(float)dt/duration;
        float p=k*k*power*C(dt*1.25f),q=k*k*power*.42f*S(dt*1.71f);
        ShakeX+=p*C(angle)-q*S(angle);ShakeY+=p*S(angle)+q*C(angle);
    }
    public void Burst(int age,float x,float y,float force,int seed){
        if(Silent||age<0||age>=29)return;
        force*=1.29f;
        for(int i=0;i<58;i++){
            float an=H(seed+i)*6.283f,k=H(i+seed*9),t=age/(12+17*k);
            if(t>=1)continue;
            float r=force*(.04f+(.4f+k)*(2*t-t*t)),l=force*(1-t)*(.037f+.31f*k);
            float u=x+r*C(an),v=y+r*S(an)-.27f*t*t;
            L(u,v,u+l*C(an),v+l*S(an),(.004f+.026f*H(i*9+4))*(1-t),i%5==0?Fire:i%3==0?Dark:Red,1-t*t);
        }
    }
    void Crush(int f){
        float a=R(f,10,54)*(1-R(f,86,115));
        float k=.15f*R(f,28,65)+.85f*R(f,73,78);
        float rebound=R(f,81,87)*(1-R(f,87,99));
        Punch=R(f,74,78)*(1-R(f,81,93));
        Gap=1.36f-1.335f*k+.59f*rebound+.64f*R(f,93,115);
        Pose=CrushPose(f);
        Center=1.08f;Pressure=a*(.27f+.73f*k+.79f*Punch-.68f*rebound);
        if(a<.01f)return;
        Kick(f-75,.042f,-.86f,3);
        Kick(f-78,.287f,1.24f,29);Kick(f-86,.098f,-.25f,16);
    }
    void Beat(int dt,float p,float angle,float x,bool landed){
        Kick(dt,p*1.53f*(landed?1:.32f),angle,p>.05f?21:12);
        if(dt>=0&&dt<14){
                float e=1-dt/14f;
                Punch=Math.Max(Punch,Math.Min(.86f,p*8f)*e*e*(landed?1:.36f));
                if(!opening)for(int i=0;i<23;i++){
                    float q=H(i+13)*6.283f,r=(.18f+p*11)*(1-e*e),l=(.18f+H(41+i)*.65f)*e;
                    L(x+r*C(q),r*S(q),x+(r+l)*C(q),(r+l)*S(q),.006f+.009f*e,i%4==1?Fire:Blood,e*.88f);
                }
            }
            if(!opening)Burst(dt,x,0,p*10+(landed ? .32f:.07f),39);
    }
    public void Draw(string clip,int f,bool landed,int travel=1){
        opening=clip=="ATK_05"||clip=="ATK_03"||clip=="ATK_08"||clip=="RAG_08";Lines.Clear();ShakeX=ShakeY=Pressure=Center=0;
        Drift=Trail=Slant=Collapse=Punch=Gap=0;Pose=f;WaveTick=clip=="ATK_10"&&f>=45&&f<115?f:-1;
        Silent=clip=="DIE_ALL"&&f>=210;
        if(Silent)return;
        Drift=clip.StartsWith("MOV_") ? 1.34f:clip=="IDL_01" ? .79f:.9f;
        if(clip=="ATK_03"||clip=="ATK_08"){
            int t=f-(clip=="ATK_03"?36:48);Trail=R(t,0,9)*(1-R(t,22,40));
        }
        if(clip=="RAG_08")Trail=travel*R(f,2,14)*(1-R(f,69,88));
        if(clip=="ATK_05")Slant=R(f,32,67)*(1-R(f,71,95));
        if(clip=="DIE_ALL"){
            Collapse=1.38f*(.34f*R(f,28,57)*(1-R(f,60,78))+R(f,127,164)*(1-R(f,183,210)));
            Drift*=1-R(f,192,210);
        }
        switch(clip){
        case "ATK_01":Beat(f-35,.026f,.22f,.68f,landed);break;
        case "ATK_02":
            for(int i=-2;i<=2;i++){
                float a=R(f,25,32)*(1-R(f,34,49));
                L(.14f,i*.04f,2.96f*a,i*.109f,.009f+.01f*a,i==0?Fire:Red,a);
            }
            Beat(f-33,.037f,.03f,2.1f,landed);break;
        case "ATK_03":case "ATK_08":{
            bool big=clip=="ATK_08";int t=f-(big?48:36);
            int impact=t-(big?19:18);
            Burst(impact,0,-.65f,big ? .85f : .55f,83);
            Beat(t-(big?19:18),big ? .091f:.056f,-.3f,.5f,landed);break;}
        case "ATK_04":
            for(int i=0;i<29;i++){
                float q=1.78f*(H(i)-.5f),t=R(f,26+i%6,56+i%11);
                float r=t*(1.74f+H(29+i)*2.25f);
                L(r*C(q),r*S(q),(r+.31f)*C(q),(r+.31f)*S(q),.006f+H(i)*.016f,i%4==0?Fire:Red,4*t*(1-t));
            }
            Beat(f-41,.022f,-.4f,.55f,landed);break;
        case "ATK_05":Beat(f-69,.059f,.82f,1.5f,landed);break;
        case "ATK_06":
            for(int i=0;i<14;i++)for(int j=0;j<28;j++){
                float t=j/28f,u=(j+1)/28f,b=R(f,18,49)*(1-R(f,73,104)),q=f*.11f+i*.73f;
                L(2.27f*t*b,.44f*S(t*10+q),2.27f*u*b,.44f*S(u*10+q),.008f,i%3==0?Red:Blood,b*.8f);
            }
            Beat(f-56,.021f,.1f,1.8f,landed);break;
        case "ATK_07":Beat(f-22,.017f,.1f,.7f,landed);Beat(f-61,.029f,-.2f,.7f,landed);Beat(f-112,.049f,.4f,.7f,landed);break;
        case "ATK_09":Crush(f);break;
        case "ATK_10":case "RAG_13":{
            int d=f-(clip=="ATK_10"?54:32);
            if(clip=="RAG_13"&&d>=0&&d<31)for(int i=0;i<100;i++){
                float q=i*.06283f,r=.16f+2.36f*R(d,0,31)+.065f*H(i);
                L(r*C(q),r*S(q),r*C(q+.06283f),r*S(q+.06283f),.026f,Red,1-d/31f);
            }
            if(clip=="ATK_10"){Kick(f-45,.019f,.35f,10);Kick(f-56,.028f,-.47f,10);Kick(f-67,.057f,1.16f,17);}
            Beat(d,clip=="ATK_10" ? .031f:.078f,1,0,landed);break;}
        case "RAG_07":
            // The three blade sweeps are cosmetic. Damage stays in NuBrain.
            for(int i=0;i<3;i++){
                int dt=f-(i==0?21:i==1?50:78);
                float dir=i==1?-1:1,reach=R(dt,-17,-7)*(1-R(dt,1,10));
                Kick(dt,.028f+.012f*i,dir<0?2.98f:.16f,12);
                if(reach<=0)continue;
                for(int side=-1;side<=1;side+=2)for(int k=0;k<2;k++){
                    float angle=side*(.50f-1.33f*R(dt,-6,0)+.17f*k);
                    float len=reach*(k==0?.88f:.58f),y=side*(k==0?.43f:.25f);
                    for(int j=0;j<26;j++){
                        float t=j/26f,u=(j+1)/26f;
                        float x0=dir*(.06f+len*C(angle)*t),x1=dir*(.06f+len*C(angle)*u);
                        float y0=y+len*S(angle)*t,y1=y+len*S(angle)*u;
                        float w=reach*(1-t)*(.04f+.055f*S(3.14f*t));
                        L(x0,y0,x1,y1,w,Dark,reach);
                        L(x0,y0+w*.21f,x1,y1+w*.21f,w*.48f,Red,reach);
                        L(x0,y0+w*.45f,x1,y1+w*.45f,.006f,Fire,.7f*reach);
                    }
                }
            }
            break;
        case "RAG_08":
            Beat(f-21,.043f,.2f,0,landed);Beat(f-47,.05f,-.2f,0,landed);break;
        case "HIT_01":case "HIT_02":case "HIT_03":
            Kick(f,clip=="HIT_03" ? .062f:clip=="HIT_02" ? .031f:.013f,.31f,13);
            Burst(f,0,0,clip=="HIT_03" ? .86f:.43f,19);break;
        case "DIE_ALL":
            Kick(f-164,.081f,.62f,16);Kick(f-182,.165f,-.42f,23);
            Punch=.83f*R(f,158,181)*(1-R(f,182,202));
            for(int i=0;i<56;i++){
                float m=R(f,125+i%18,182),q=6.283f*H(i+37)+m*.52f;
                float r=(1-m)*(1.45f+H(i)*1.1f);
                L(r*C(q),r*S(q),(r+.26f)*C(q+.055f),(r+.26f)*S(q+.055f),.006f+.008f*H(i),i%4==0?Red:Dark,4*m*(1-m));
            }
            Burst(f-182,.36f,0,1.4f,73);Burst(f-196,0,0,1,40);break;
        }
    }
 }
}
