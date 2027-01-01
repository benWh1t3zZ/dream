using System.Collections.Generic;
using UnityEngine;
using WNB.NuCombat;

namespace WNB.NuFX {
 [RequireComponent(typeof(NuEnemy))]
 [DefaultExecutionOrder(500)]
 public sealed class NuFx:MonoBehaviour {
    [Range(0,1.5f)]public float shake=1;
    [Range(0,1.2f)]public float squeeze=1;
    public Camera view;
    [Range(0,1.5f)]public float refraction=1;
    Mesh field; Material backdrop; MeshRenderer behind;
    SpriteRenderer body; Sprite[] poses;
    int lastCrush=-1;
    readonly NuCutPlan plan=new NuCutPlan();
    string lastPose;
    Vector3 anchor;
    int lastFrame=-1;
    void SetCut(int index,string key,string options){
        if(index>=plan.Count){
            backdrop.SetVector(options,Vector4.zero);return;
        }
        var a=plan.cuts[index];
        backdrop.SetVector(key,new Vector4(a.ax,a.ay,a.bx,a.by));
        backdrop.SetVector(options,new Vector4(a.phase,a.width,0,0));
    }
    NuEnemy enemy;
    Mesh mesh;
    Material ink;
    MeshRenderer draw;
    NuFxLens lens;
    readonly NuFxScore score=new NuFxScore();
    readonly List<Vector3> verts=new List<Vector3>(3200);
    readonly List<int> faces=new List<int>(4800);
    readonly List<Color32> colors=new List<Color32>(3200);
    int age=99,level,travel=1;
    bool landed;
    float lastX,elapsed;
    string clip;
    void Awake(){
        enemy=GetComponent<NuEnemy>();lastX=transform.position.x;
        var go=new GameObject("Nu_Fissures");go.transform.SetParent(transform,false);
        draw=go.AddComponent<MeshRenderer>();
        var art=GetComponent<SpriteRenderer>();body=art;
        var plane=new GameObject("Nu_Backdrop");
        plane.transform.SetParent(transform,false);
        behind=plane.AddComponent<MeshRenderer>();behind.enabled=false;
        behind.sortingLayerID=art.sortingLayerID;behind.sortingOrder=art.sortingOrder-1;
        field=new Mesh{name="Nu distortion region"};
        field.vertices=new[]{new Vector3(-4.7f,-3.3f,0),new Vector3(-4.7f,3.3f,0),
            new Vector3(4.7f,3.3f,0),new Vector3(4.7f,-3.3f,0)};
        field.triangles=new[]{0,1,2,0,2,3};
        plane.AddComponent<MeshFilter>().sharedMesh=field;
        plane.layer=go.layer=gameObject.layer;
        backdrop=new Material(Resources.Load<Shader>("NuBackdrop"));behind.sharedMaterial=backdrop;
        draw.sortingLayerID=art.sortingLayerID;draw.sortingOrder=art.sortingOrder+1;
        mesh=new Mesh{name="Nu strokes"};mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        ink=new Material(Resources.Load<Shader>("NuInk"));draw.sharedMaterial=ink;
    }
    void OnEnable(){enemy.StrikeResolved+=Resolve;enemy.Broken+=Break;}
    void OnDisable(){enemy.StrikeResolved-=Resolve;enemy.Broken-=Break;if(draw)draw.enabled=false;if(behind)behind.enabled=false;lastCrush=-1;lastFrame=-1;if(lens)lens.Remove(this);}
    void OnDestroy(){if(mesh)Destroy(mesh);if(ink)Destroy(ink);if(field)Destroy(field);if(backdrop)Destroy(backdrop);}
    void Resolve(Strike strike,bool hit){landed=hit;clip=enemy.Brain.Clip;}
    void Break(int n){age=0;level=n;elapsed=0;}
    void LateUpdate(){
        if(enemy.Brain==null||!enemy.enabled){draw.enabled=false;behind.enabled=false;return;}
        var b=enemy.Brain;
        if(clip!=b.Clip){clip=b.Clip;landed=false;}
        float dx=(transform.position.x-lastX)*b.Face;lastX=transform.position.x;
        if(Mathf.Abs(dx)>.025f)travel=dx<0?-1:1;
        score.Draw(clip,b.LocalFrame,landed,travel);
        if(clip=="ATK_09"){
            if(poses==null&&enemy.tracks!=null)foreach(var t in enemy.tracks)if(t.id==clip)poses=t.images;
            if(poses!=null&&score.Pose<poses.Length)body.sprite=poses[score.Pose];
            // Preserve one contact peak when a render frame crosses the hit tick.
            if(lastCrush>=0&&lastCrush<78&&b.LocalFrame>78&&b.LocalFrame<=82)score.Draw(clip,78,landed,travel);
            lastCrush=b.LocalFrame;
        }else lastCrush=-1;
        if(age<29){
            score.Burst(age,0,0,.34f+level*.06f,level*113);
            elapsed+=Time.deltaTime;age=(int)(elapsed*60);
        }
        verts.Clear();faces.Clear();colors.Clear();
        foreach(var s in score.Lines){
            Vector3 a=new Vector3(b.Face*s.x,s.y,0),z=new Vector3(b.Face*s.u,s.v,0);
            Vector3 axis=(z-a).normalized;
            Vector3 side=new Vector3(-axis.y,axis.x,0)*(.5f*s.width);
            Vector3 extra=axis*Mathf.Min(.003f,s.width*.22f);
            int i=verts.Count;
            verts.Add(a-side-extra);verts.Add(a+side-extra);verts.Add(z+side+extra);verts.Add(z-side+extra);
            faces.Add(i);faces.Add(i+1);faces.Add(i+2);faces.Add(i);faces.Add(i+2);faces.Add(i+3);
            var color=new Color32((byte)(s.rgb>>16),(byte)(s.rgb>>8),(byte)s.rgb,(byte)(s.alpha*255));
            for(int j=0;j<4;j++)colors.Add(color);
        }
        mesh.Clear();draw.enabled=verts.Count>0;
        if(draw.enabled){mesh.SetVertices(verts);mesh.SetColors(colors);mesh.SetTriangles(faces,0);}
        if(!view)view=Camera.main;
        bool active=view&&view.orthographic&&UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline==null;
        if(lastFrame<0||lastPose!=clip||b.LocalFrame<lastFrame){
            anchor=transform.position;
            if(b.LocalFrame>0&&enemy.tracks!=null)foreach(var tr in enemy.tracks){
                if(tr.id!=clip||tr.offsets==null||tr.offsets.Length<=b.LocalFrame)continue;
                var o=tr.offsets[b.LocalFrame];
                anchor-=transform.TransformVector(new Vector3(b.Face*o.x,o.y,0));break;
            }
        }
        lastPose=clip;lastFrame=b.LocalFrame;
        var movement=transform.InverseTransformVector(transform.position-anchor);
        plan.Sample(clip,b.LocalFrame,movement.x*b.Face,movement.y,score.Gap);
        behind.enabled=active&&(refraction>0||score.WaveTick>=0||plan.Count>0)&&!score.Silent;
        if(!active)return;
        SetCut(0,"_A","_ATime");SetCut(1,"_B","_BTime");
        backdrop.SetFloat("_WaveTick",score.WaveTick);
        backdrop.SetFloat("_Warp",refraction);
        backdrop.SetVector("_Motion",new Vector4(b.LocalFrame,score.Drift*refraction,score.Trail*refraction,score.Slant*refraction));
        backdrop.SetVector("_Bend",new Vector4(score.Collapse*refraction,score.Pressure*squeeze*refraction,score.Gap,b.Face));
        if(!lens||lens.gameObject!=view.gameObject){
            lens=view.GetComponent<NuFxLens>();
            if(!lens)lens=view.gameObject.AddComponent<NuFxLens>();
        }
        var p=transform.TransformPoint(Vector3.right*(b.Face*score.Center));
        lens.Submit(this,p,new Vector2(b.Face*score.ShakeX,score.ShakeY)*shake,score.Pressure*squeeze,score.Punch*shake);
    }
 }
}
