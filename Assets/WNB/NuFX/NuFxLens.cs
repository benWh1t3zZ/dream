using UnityEngine;
namespace WNB.NuFX {
 [RequireComponent(typeof(Camera))]
 public sealed class NuFxLens:MonoBehaviour {
    Material mat; Camera cam; int stamp=-1;
    Vector2 delta;Vector3 origin;float strength,zoom;NuFx source;
    void Awake(){cam=GetComponent<Camera>();mat=new Material(Resources.Load<Shader>("NuLens"));}
    public void Remove(NuFx owner){if(source==owner)stamp=-1;}
    public void Submit(NuFx owner,Vector3 p,Vector2 kick,float power,float punch){
        var uv=cam.WorldToViewportPoint(p);
        if(uv.z<=0||uv.x<-.1f||uv.x>1.1f||uv.y<-.1f||uv.y>1.1f)return;
        if(stamp==Time.frameCount&&strength+delta.magnitude>=power+kick.magnitude)return;
        stamp=Time.frameCount;delta=kick;strength=power;zoom=punch;origin=uv;source=owner;
    }
    void OnRenderImage(RenderTexture src,RenderTexture dst){
        if(stamp!=Time.frameCount||!mat||(strength==0&&zoom==0&&delta.sqrMagnitude==0)){Graphics.Blit(src,dst);return;}
        float h=2*cam.orthographicSize;
        mat.SetVector("_View",new Vector4(h*cam.aspect,h,delta.x,delta.y));
        mat.SetVector("_Pin",new Vector4(origin.x,origin.y,strength,zoom));
        Graphics.Blit(src,dst,mat);
    }
    void OnDestroy(){if(mat)Destroy(mat);}
 }
}
