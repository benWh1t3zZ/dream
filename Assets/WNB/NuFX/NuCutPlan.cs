using System;
namespace WNB.NuFX {
 public struct NuSlice {
    public float ax,ay,bx,by,phase,width;
    public NuSlice(float x,float y,float u,float v,float clock,float size){
        ax=x;ay=y;bx=u;by=v;phase=clock;width=size;
    }
 }
 public sealed class NuCutPlan {
    public readonly NuSlice[] cuts=new NuSlice[2];
    public int Count {get;private set;}
    float offsetX,offsetY;
    void Add(float x,float y,float u,float v,float phase,float scale){
        if(phase<36||phase>=99||Count>=2)return;
        cuts[Count++]=new NuSlice(x-offsetX,y-offsetY,u-offsetX,v-offsetY,phase,scale);
    }
    // Read each straight incision in its own time, anchored to the start of the action.
    void Pass(int f,int first,int contact,int end,float x,float y,float u,float v,float size){
        if(f<first||f>=end)return;
        float s=(float)(f-first)/(contact-first);
        float time=f<=contact?36+17*s:53+46f*(f-contact)/(end-contact);
        Add(x,y,u,v,time,size);
    }
    public void Sample(string id,int f,float x,float y,float gap){
        Count=0;offsetX=x;offsetY=y;
        switch(id){
         case "ATK_05":Add(224f/202,-208f/202,696f/202,208f/202,f,1);break;
         case "ATK_03":{
            // Travel determines the revealed path. Keep the incision behind the body.
            const float start=-.28125f, finish=1.90f, clearance=.44f;
            float tip=Math.Min(finish,x-clearance);
            if(f<41||f>=83||tip<=start+.001f)break;
            if(f<54){
                float t=(tip-start)/(finish-start);
                // Match the arrival function in NuSeam.cginc.
                float phase=36f+13.5f*(.61f*t+.39f*(float)(Math.Acos(1-2*t)/Math.PI));
                Add(start,-.03f,finish,-.048f,phase,.81f);
            }else{
                // The residual opening can widen, but cannot overtake a blocked dash.
                float phase=49.5f+49.5f*(f-53)/30f;
                Add(start,-.03f,tip,-.048f,phase,.81f);
            }
            break;
         }
         case "ATK_08":Pass(f,48,67,104,-.86f,.41f,3.08f,-.27f,1.17f);break;
         case "ATK_09":
            offsetX=offsetY=0;
            float time=f<59?36+(f-23)*.72f:f<78?62+(f-59)*7/19f:69+(f-78)*.84f;
            for(int d=-1;d<=1;d+=2){
                float a=1.08f+d*gap;
                Add(a,-1.16f*d,a,1.16f*d,time,.57f);
            }
            break;
         case "RAG_08":
            Pass(f,7,23,45,-.61f,-.16f,2.38f,.42f,.71f);
            Pass(f,33,49,68,2.36f,.51f,-1.57f,-.26f,.91f);
            Pass(f,58,75,90,-1.45f,-.18f,.99f,.16f,.64f);
            break;
         case "MOV_06":Pass(f,0,10,18,-.15f,0,3,.11f,.68f);break;
         case "MOV_10":
            Pass(f,10,21,37,.2f,-.1f,-1.91f,.39f,.62f);
            Pass(f,29,41,60,-1.84f,.42f,1.59f,-.26f,.81f);
            Pass(f,54,66,87,1.51f,-.29f,-1.04f,.05f,.72f);break;
         case "DIE_ALL":
            Pass(f,135,152,195,-.07f,.04f,-2.17f,-.88f,.72f);
            Pass(f,158,178,210,.04f,.08f,2.33f,1.13f,.98f);break;
        }
    }
 }
}
