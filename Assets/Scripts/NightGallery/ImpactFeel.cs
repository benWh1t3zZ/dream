using System.Collections.Generic;
using UnityEngine;
using WNB.NuCombat;
namespace MoonTrial {
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(110)]
    public sealed class ImpactFeel : MonoBehaviour {
        // Per-stage total camera kick in world units at the standard orthographic size.
        static readonly float[] kick={.092f,.112f,.149f,.047f,.056f,.042f,.060f,.105f,.127f,.158f,.215f};
        static readonly int[] life={10,11,13,7,7,6,8,10,12,14,17};
        static readonly int[] count={14,16,21,7,9,6,8,14,16,19,23};
        [Range(0,1.5f)] public float shakeScale=1;
        public int MeleePause(int stage)=>isActiveAndEnabled && stop ? (stage==3?4:3) : 0;
        public int ArrowHold(int stage)=>isActiveAndEnabled && stop ? (stage==5?2:1) : 0;
        public int LastProfile {get;private set;}
        public float LastKick=>kick[LastProfile]*shakeScale;
        Vector2 impulse;
        #if UNITY_EDITOR
        bool showToggle;
        double toggleTime;
#endif
        public bool shake=true,stop=true,sparks=true,soundLayer=true,flash=true,push=true;
        public int Contacts {get;private set;}
        public int Pulses {get;private set;}
        public double LastHit {get;private set;}
        public Vector2 Point {get;private set;}
        Material silhouette;
        Mesh sparkMesh;
        MeshRenderer sparkBatch;
        Material sparkMaterial;
        const int Capacity=48;
        readonly Vector3[] verts=new Vector3[Capacity*4];
        readonly Color32[] colors=new Color32[Capacity*4];
        readonly int[] indices=new int[Capacity*6];
        Texture2D brush;
        GalleryFeedback feedback;
        Camera cam;
        Vector3 applied;
        int cursor;
        struct Chip {public Color32 tint;public Vector3 origin,velocity;public float life,size;public double born;}
        readonly Chip[] chips=new Chip[Capacity];
        sealed class Ghost {public SpriteRenderer source,copy;public double born;}
        readonly List<Ghost> ghosts=new List<Ghost>();
        internal static readonly float[] Push={2.24f,1.65f,1.18f,.84f,.57f,.34f,.18f};
        void Awake(){
            feedback=GetComponent<GalleryFeedback>();
            cam=Camera.main;
            var shader=Resources.Load<Shader>("Gallery/ImpactSilhouette");
            if(shader)silhouette=new Material(shader);
            brush=new Texture2D(13,5,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            for(int x=0;x<13;x++)for(int y=0;y<5;y++){
                float distance=Mathf.Abs(y-2)+Mathf.Abs(x-6)*.33f;
                brush.SetPixel(x,y,distance>2.1f?Color.clear:y==2?Color.white:new Color(.95f,.78f,1));
            }
            brush.Apply();
            sparkMaterial=new Material(Shader.Find("Sprites/Default")){mainTexture=brush};
            sparkMesh=new Mesh{name="Impact sparks"};
            sparkMesh.MarkDynamic();
            var uv=new Vector2[verts.Length];
            for(int i=0;i<Capacity;i++){
                int v=4*i,t=6*i;
                uv[v]=Vector2.zero;uv[v+1]=Vector2.up;uv[v+2]=Vector2.one;uv[v+3]=Vector2.right;
                indices[t]=v;indices[t+1]=v+1;indices[t+2]=v+2;
                indices[t+3]=v;indices[t+4]=v+2;indices[t+5]=v+3;
            }
            sparkMesh.vertices=verts;sparkMesh.uv=uv;
        }
        public void Hit(int form,int stage,Collider2D hit,Vector2 point,Vector2 dir,bool first,bool stagger){
            Contacts++;Point=point;
            int profile=(form==0?0:form==1?3:8)+stage-1;
            var nu=hit.GetComponentInParent<NuEnemy>();
            if(nu && push && stagger)nu.AccentPush=true;
            if(first){
                Pulses++;LastHit=Time.timeAsDouble;LastProfile=profile;
                float sign=Mathf.Sign(dir.x);
                if(form==0)impulse=new Vector2(sign,stage==1?.66f:stage==2?-.72f:.16f);
                else if(form==1)impulse=dir;
                else impulse=stage==3?new Vector2(.16f*sign,-1):new Vector2(sign,stage==1?-.44f:1.18f);
                impulse.Normalize();

            }
            if(!feedback.effects)return;
            var target=nu?nu.GetComponent<SpriteRenderer>():hit.GetComponentInParent<DummyTarget2D>()?.art;
            if(target && flash && silhouette){
                var g=ghosts.Find(z=>!z.copy || !z.copy.enabled);
                if(g==null){g=new Ghost();ghosts.Add(g);}
                if(!g.copy)g.copy=new GameObject("Impact silhouette").AddComponent<SpriteRenderer>();
                g.source=target;g.born=Time.timeAsDouble;
                var r=g.copy;
                r.transform.SetParent(target.transform,false);
                r.transform.localPosition=Vector3.zero;r.transform.localRotation=Quaternion.identity;r.transform.localScale=Vector3.one;
                r.gameObject.layer=target.gameObject.layer;r.sharedMaterial=silhouette;r.sortingLayerID=target.sortingLayerID;
                r.sortingOrder=target.sortingOrder+1;r.enabled=true;
            }
            if(!sparks)return;
            if(!sparkBatch){
                var art=GetComponent<PlayerController2D>().art;
                var batch=new GameObject("Impact sparks"){layer=art.gameObject.layer};
                batch.AddComponent<MeshFilter>().sharedMesh=sparkMesh;
                sparkBatch=batch.AddComponent<MeshRenderer>();
                sparkBatch.sharedMaterial=sparkMaterial;
                sparkBatch.sortingLayerID=art.sortingLayerID;sparkBatch.sortingOrder=art.sortingOrder+5;
            }
            for(int i=0;i<count[profile];i++){
                ref Chip q=ref chips[cursor++%chips.Length];
                float angle=(-.34f+(i*7%17)*.106f);
                q.velocity=new Vector3((i%5==0?-.65f:1)*dir.x*Mathf.Cos(angle),Mathf.Sin(angle),0)*(4.7f+i*13%9);
                if(form==1)q.velocity=Quaternion.Euler(0,0,Mathf.Atan2(dir.y,Mathf.Abs(dir.x))*Mathf.Rad2Deg*Mathf.Sign(dir.x))*q.velocity;
                if(form==2)q.velocity=new Vector3(q.velocity.x*.85f,Mathf.Abs(q.velocity.y)+2,0);
                q.origin=new Vector3(point.x,point.y,transform.position.z);
                q.born=Time.timeAsDouble;q.life=.14f+.012f*(i*5%12);q.size=1.1f+.24f*(i%5);
                q.tint=i%3==0?new Color(1,.79f,.37f):i%3==1?new Color(.79f,.54f,1):new Color(.83f,1,1);
                if(form==2 && i%3==1)q.tint=new Color(1,.41f,.13f);
                if(form==1)q.size*=.76f;
            }
        }
        void Update(){
            UndoShake();
#if UNITY_EDITOR
            if(showToggle && Time.unscaledTimeAsDouble>toggleTime)showToggle=false;
#endif
        }
#if UNITY_EDITOR
        public void ToggleNotice(){
            showToggle=true;toggleTime=Time.unscaledTimeAsDouble+2;
        }
        void OnGUI(){
            if(showToggle)GUI.Box(new Rect(12,Screen.height-42,215,28),"F7  六要素反馈 · 已开启");
        }
#endif
        void UndoShake(){
            if(cam && applied!=Vector3.zero)cam.transform.position-=applied;
            applied=Vector3.zero;
        }
        void LateUpdate(){
            double now=Time.timeAsDouble;
            float k=(float)(now-LastHit)*60;
            if(Pulses>0 && cam && shake && feedback.isActiveAndEnabled && feedback.effects && k>=0 && k<life[LastProfile]){
                float progress=k/life[LastProfile];
                float freq=LastProfile==10?.94f:LastProfile>=8?1.28f:LastProfile>=3?1.94f:1.63f;
                float damp=Mathf.Exp(-progress*2.85f)*(1-progress*progress);
                var side=Vector2.Perpendicular(impulse);
                applied=-(Vector3)(impulse*Mathf.Cos(k*freq)+side*(.19f*Mathf.Sin(k*freq*1.28f)))*LastKick*damp;
                cam.transform.position+=applied;
            }
            foreach(var g in ghosts){
                if(!g.copy || !g.copy.enabled)continue;
                float age=(float)(now-g.born)*60;
                if(!g.source || !g.source.enabled || !g.source.gameObject.activeInHierarchy || age>=3 || !feedback.effects){g.copy.enabled=false;continue;}
                g.copy.sprite=g.source.sprite;g.copy.flipX=g.source.flipX;g.copy.flipY=g.source.flipY;
                g.copy.color=new Color(1,1,1,age<1.5f?.86f:.36f);
            }
            if(!sparkBatch)return;
            if(!sparks || !feedback || !feedback.isActiveAndEnabled || !feedback.effects){ClearSparks();return;}
            int n=0;
            for(int i=0;i<chips.Length;i++){
                ref Chip q=ref chips[i];
                if(q.life<=0)continue;
                float age=(float)(now-q.born),u=age/q.life;
                if(u>=1){q.life=0;continue;}
                Vector3 center=q.origin+q.velocity*age*(1-.39f*u)+Vector3.down*(9*age*age);
                Vector3 axis=new Vector3(q.velocity.x,q.velocity.y-18*age,0).normalized;
                Vector3 dx=axis*(13f/240*q.size*(1-u*u));
                Vector3 dy=new Vector3(-axis.y,axis.x,0)*(5f/240*.94f*(1-u));
                int v=4*n++;
                verts[v]=center-dx-dy;verts[v+1]=center-dx+dy;
                verts[v+2]=center+dx+dy;verts[v+3]=center+dx-dy;
                colors[v]=colors[v+1]=colors[v+2]=colors[v+3]=q.tint;
            }
            if(n==0){ClearSparks();return;}
            sparkMesh.vertices=verts;sparkMesh.colors32=colors;
            sparkMesh.SetTriangles(indices,0,n*6,0,true);
        }
        void ClearSparks(){
            System.Array.Clear(chips,0,chips.Length);
            if(sparkBatch){sparkBatch.enabled=false;Destroy(sparkBatch.gameObject);sparkBatch=null;}
        }
        void OnDisable(){
            UndoShake();Pulses=0;
            foreach(var g in ghosts)if(g.copy)g.copy.enabled=false;
            ClearSparks();
        }
        void OnDestroy(){
            foreach(var g in ghosts)if(g.copy)Destroy(g.copy.gameObject);
            Destroy(sparkMesh);Destroy(sparkMaterial);
            if(silhouette)Destroy(silhouette);Destroy(brush);
        }
    }
}
