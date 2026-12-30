using UnityEngine;
using System.Collections.Generic;
namespace MoonTrial
{
    [DisallowMultipleComponent]
    public sealed class GalleryFeedback : MonoBehaviour
    {
        public bool effects=true, sound=true;
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        readonly Sprite[][] tracks=new Sprite[3][];
        AudioSource speaker;
        PlayerController2D hero;
        sealed class Burst {public SpriteRenderer image;public double start;public int track;}
        readonly List<Burst> pool=new List<Burst>();
        float stepTime;
        bool alternate;
        void Awake(){
            hero=GetComponent<PlayerController2D>();
            speaker=gameObject.AddComponent<AudioSource>();speaker.playOnAwake=false;speaker.spatialBlend=0;
            foreach(var c in Resources.LoadAll<AudioClip>("Gallery/Sound"))clips[c.name]=c;
            string[] names={"Shot","Slam","Return"};
            for(int j=0;j<3;j++){
                tracks[j]=Resources.LoadAll<Sprite>("Gallery/"+names[j]);
                System.Array.Sort(tracks[j],(a,b)=>string.CompareOrdinal(a.name,b.name));
            }
        }
        public void Play(string key,float gain=1){
            if(sound && isActiveAndEnabled && speaker && clips.TryGetValue(key,out var clip))speaker.PlayOneShot(clip,gain);
        }
        public void BurstAt(int track,Vector3 where,int direction,float size=1){
            if(!effects||!isActiveAndEnabled||tracks[track].Length==0||!hero||!hero.art)return;
            Burst b=null;
            foreach(var item in pool)if(!item.image.enabled){b=item;break;}
            if(b==null){
                b=new Burst{image=new GameObject("Gallery impact").AddComponent<SpriteRenderer>()};
                pool.Add(b);
            }
            b.start=Time.timeAsDouble;b.track=track;
            var r=b.image;
            r.gameObject.layer=hero.art.gameObject.layer;r.sharedMaterial=hero.art.sharedMaterial;
            r.sortingLayerID=hero.art.sortingLayerID;r.sortingOrder=hero.art.sortingOrder+4;
            r.transform.position=where;r.flipX=direction>0;
            float s=Mathf.Abs(hero.art.transform.lossyScale.x)*size;
            r.transform.localScale=new Vector3(s,s,1);r.sprite=tracks[track][0];r.enabled=true;
        }
        void LateUpdate(){
            foreach(var b in pool){
                if(!b.image.enabled)continue;
                int i=(int)((Time.timeAsDouble-b.start)*60);
                if(i>=tracks[b.track].Length)b.image.enabled=false;
                else b.image.sprite=tracks[b.track][Mathf.Max(0,i)];
            }
        }
        public void Steps(float speed,bool hammer){
            if(speed<.3f){stepTime=0;return;}
            stepTime-=Time.fixedDeltaTime;
            if(stepTime>0)return;
            stepTime=2.05f/speed;
            alternate=!alternate;Play(alternate?"Boot1":"Boot2",.49f);
            if(hammer)Play("Drag",.58f);
        }
        void OnDisable(){foreach(var b in pool)if(b.image)b.image.enabled=false;if(speaker)speaker.Stop();}
        void OnDestroy(){foreach(var b in pool)if(b.image)Destroy(b.image.gameObject);}
    }
}
