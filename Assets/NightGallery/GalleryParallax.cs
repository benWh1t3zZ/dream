using UnityEngine;
namespace MoonTrial
{
    [DefaultExecutionOrder(120)]
    public sealed class GalleryParallax : MonoBehaviour
    {
        public Transform moon,ridges;
        public Transform[] arches;
        Camera cam;
        void Awake(){cam=GetComponent<Camera>();}
        void LateUpdate()
        {
            if(!cam || !moon || !ridges)return;
            Vector3 p=transform.position;
            float w=cam.orthographicSize*cam.aspect;
            float zoom=Mathf.Max(1,w/(640f/120));
            moon.position=new Vector3(p.x,p.y,0);
            moon.localScale=new Vector3(zoom,zoom,1);
            ridges.position=new Vector3(.8f*p.x,p.y,0);
            ridges.localScale=new Vector3(Mathf.Max(1,(w+3.6f)/13.33f),1,1);
            float h=565f/240+(p.y-1.55f)*.98f;
            for(int i=0;i<arches.Length;i++){
                if(!arches[i])continue;
                arches[i].position=new Vector3(.37f*p.x+(i-6)*410f/120,h,0);
                arches[i].localScale=new Vector3(1,1,1);
            }
        }
    }
}
