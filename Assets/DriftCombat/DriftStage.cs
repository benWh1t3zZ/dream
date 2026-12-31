using UnityEngine;
using UnityEngine.Rendering;

namespace DriftCombat {
    [ExecuteAlways,DefaultExecutionOrder(250),RequireComponent(typeof(Camera))]
    public sealed class DriftStage : MonoBehaviour {
        public Shader shader;
        public Texture2D[] planes;
        public BoxCollider2D floor;
        public Transform spawn;
        [Range(0,1.4f)] public float warp=1;
        [Range(0,1.3f)] public float shade=1;
        [Range(0,1)] public float activity=1;
        [Range(0,1)] public float parallax=1;
        [Range(0,12)] public float previewTime=3.55f;
        public bool freeze;
        static readonly float[] Weight={.025f,.12f,.33f,.56f,.89f,1f,.65f};
        Camera view;
        Mesh quad;
        Material[] layers;
        MaterialPropertyBlock props;
        double start;
        void OnEnable(){
            view=GetComponent<Camera>();
            if(!floor || !spawn || !shader || !shader.isSupported || planes==null || planes.Length!=7 ||
                System.Array.Exists(planes,t=>!t)){
                Debug.LogError("DriftStage: check Shader, Floor, Spawn and 7 textures.",this);return;
            }
            quad=new Mesh{name="Drift environment",hideFlags=HideFlags.HideAndDontSave};
            quad.vertices=new[]{new Vector3(-.5f,-.5f),new Vector3(.5f,-.5f),new Vector3(.5f,.5f),new Vector3(-.5f,.5f)};
            quad.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            quad.triangles=new[]{0,2,1,0,3,2};
            quad.RecalculateBounds();
            props=new MaterialPropertyBlock();
            layers=new Material[7];
            for(int i=0;i<7;i++){
                var m=layers[i]=new Material(shader){hideFlags=HideFlags.HideAndDontSave,renderQueue=2700+i};
                m.mainTexture=planes[i];m.SetFloat("_Index",i);m.SetFloat("_Weight",Weight[i]);
            }
            start=Time.timeAsDouble;
        }
        void LateUpdate(){
            if(!quad || !view || !floor || !spawn)return;
            float h=view.orthographicSize*2,w=h*view.aspect;
            Vector3 eye=transform.position;
            float floorY=.5f+(eye.y-floor.bounds.max.y)/h;
            float travel=eye.x-spawn.position.x;
            float pan=108f*travel/Mathf.Sqrt(travel*travel+20f);
            float seconds=Application.IsPlaying(gameObject)&&!freeze?(float)((Time.timeAsDouble-start)%12.0):previewTime;
            props.SetVector("_Stage",new Vector4(w*118.8f,h*118.8f,travel*118.8f,floorY));
            props.SetVector("_Motion",new Vector4(seconds,pan*parallax,warp,shade));
            props.SetFloat("_Activity",activity);
            var matrix=Matrix4x4.TRS(eye+transform.forward*15f,transform.rotation,new Vector3(w,h,1));
            for(int i=0;i<7;i++){
                if(i>=5 && floorY>1.01f) continue;
                Graphics.DrawMesh(quad,matrix,layers[i],gameObject.layer,view,0,props,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
            }
        }
        static void Free(Object o){
            if(!o)return;
            if(Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
        void OnDisable(){
            if(layers!=null)foreach(var m in layers)Free(m);
            Free(quad);quad=null;layers=null;
        }
    }
}
