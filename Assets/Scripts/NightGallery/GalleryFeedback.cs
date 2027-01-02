using UnityEngine;
using System.Collections.Generic;
namespace MoonTrial
{
    [DisallowMultipleComponent]
    public sealed class GalleryFeedback : MonoBehaviour
    {
        public bool effects=true, sound=true;
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        static readonly string[] names={"Shot","HammerRing/Wave","Return","PlayerImpact",
            "WeaponHit/PrismCut","WeaponHit/PrismCross","WeaponHit/PrismBreak",
            "WeaponHit/BowPierce","WeaponHit/BowThrough","WeaponHit/HammerSweep",
            "WeaponHit/HammerReverse","WeaponHit/HammerCrush",
            "HammerRing/Pit","HammerRing/Actor"};
        const int Wave=1,Pit=12,Actor=13;
        readonly Sprite[][] tracks=new Sprite[names.Length][];
        [System.Serializable]
        public class HitStyle {
            public string name;
            [Min(0)] public float scale;
            public float angle;
            public HitStyle(string label,float size){name=label;scale=size;}
        }
        [Header("命中特效 · 锚定受击框接触点")]
        [Tooltip("仅缩放确认命中后的特效，不改变伤害或攻击判定")]
        [Range(.5f,2f)] public float confirmedHitScale=1.2f;
        public HitStyle[] weaponHits={
            new HitStyle("棱镜 1",1),new HitStyle("棱镜 2",1.05f),new HitStyle("棱镜 3",1.2f),
            new HitStyle("弓 1",1),new HitStyle("弓 2",1),new HitStyle("弓 3",.85f),
            new HitStyle("弓 4",.9f),new HitStyle("弓 5",1.2f),
            new HitStyle("重锤 1",1),new HitStyle("重锤 2",1.1f),new HitStyle("重锤 3",1.3f)};
        public ImpactFeel Feel {get;private set;}
        AudioSource speaker;
        PlayerController2D hero;
        sealed class Burst {public SpriteRenderer image;public double start;public int track,hold;}
        readonly List<Burst> pool=new List<Burst>();
        int previousRunFrame=-1;
        public bool Enhanced=>isActiveAndEnabled && Feel && Feel.isActiveAndEnabled;
#if UNITY_EDITOR
        void Update(){
            if(!Input.GetKeyDown(KeyCode.F7) || !Feel)return;
            Feel.enabled=!Feel.enabled;
            if(Feel.enabled)Feel.ToggleNotice();
            else Debug.Log("六要素反馈已关闭，按 F7 恢复");
        }
#endif
        void Awake(){
            Feel=GetComponent<ImpactFeel>();
            if(!Feel)Feel=gameObject.AddComponent<ImpactFeel>();
            hero=GetComponent<PlayerController2D>();
            speaker=gameObject.AddComponent<AudioSource>();speaker.playOnAwake=false;speaker.spatialBlend=0;
            foreach(var c in Resources.LoadAll<AudioClip>("Gallery/Sound"))clips[c.name]=c;
            for(int j=0;j<names.Length;j++){
                tracks[j]=Resources.LoadAll<Sprite>("Gallery/"+names[j]);
                System.Array.Sort(tracks[j],(a,b)=>string.CompareOrdinal(a.name,b.name));
            }
        }
        public void Play(string key,float gain=1){
            if(Enhanced && Feel.soundLayer){
                if(key=="Facet1" || key=="Facet2" || key=="Facet3")gain*=.44f;
                else if(key=="Crush")gain*=.21f;
                else if(key=="Reverse")gain*=.32f;
                else if(key=="Sweep" || key.StartsWith("Bow",System.StringComparison.Ordinal))gain*=.56f;
            }
            if(sound && isActiveAndEnabled && speaker && clips.TryGetValue(key,out var clip))speaker.PlayOneShot(clip,gain);
        }
        public void PlayerImpact(Vector3 contact,int direction,bool heavy,bool airborne){
            Play(heavy?"PlayerHeavy":airborne?"PlayerAir":"PlayerLight",heavy?.85f:.72f);
            BurstAt(3,contact,direction,heavy?1.08f:airborne?.8f:.64f);
        }
        public void WeaponHit(int weapon,int step,Vector2 point,Vector2 dir,bool audio){
            int index=(weapon==0?0:weapon==1?3:8)+step-1;
            int track=weapon==0?3+step:weapon==1?(step==5?8:7):8+step;
            if(audio){
                if(Enhanced && Feel.soundLayer)
                {
                    if(weapon==2){
                        string hit=step==1?"ImpactMaulSweep":step==2?"ImpactMaulReverse":"ImpactMaulSlam";
                        Play(clips.ContainsKey(hit)?hit:"ImpactMaul",step==1?.82f:step==2?.86f:.94f);
                    }else Play(weapon==0?"ImpactPrism":"ImpactArrow",weapon==1?.89f:.86f);
                }
                else Play(weapon==0?"HitCrystal":weapon==1?"HitBolt":"HitHammer",.65f);
            }
            var style=weaponHits!=null && index<weaponHits.Length?weaponHits[index]:null;
            float angle=style?.angle??0;
            if(weapon==1)angle+=Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg;
            BurstAt(track,new Vector3(point.x,point.y,transform.position.z),
                weapon!=1 && dir.x<0?1:-1,(style?.scale??1f)*confirmedHitScale,angle,
                weapon==1 && Enhanced ? Feel.ArrowHold(step) : 0);
        }
        public void HammerLanding(Vector3 point,int direction){
            BurstAt(Pit,point,direction);
            BurstAt(Wave,point,direction);
        }
        public Sprite HammerPose(bool recovering,float frame,Sprite fallback){
            int index=recovering?52+(int)frame:(int)frame-37;
            if(index<0 || index>=tracks[Actor].Length)return fallback;
            return tracks[Actor][index];
        }
        // The crater is stationary from frame 5 through 42, so store that image once.
        static int TrackFrame(int track,int age){
            if(track!=Pit)return age;
            return age<6?age:age<43?5:age-37;
        }
        public void BurstAt(int track,Vector3 where,int direction,float size=1,float angle=0,int hold=0){
            if(!effects||!isActiveAndEnabled||tracks[track].Length==0||!hero||!hero.art)return;
            Burst b=null;
            foreach(var item in pool)if(!item.image.enabled){b=item;break;}
            if(b==null){
                b=new Burst{image=new GameObject("Gallery impact").AddComponent<SpriteRenderer>()};
                pool.Add(b);
            }
            b.start=Time.timeAsDouble;b.track=track;b.hold=hold;
            var r=b.image;
            r.gameObject.layer=hero.art.gameObject.layer;r.sharedMaterial=hero.art.sharedMaterial;
            r.sortingLayerID=hero.art.sortingLayerID;r.sortingOrder=hero.art.sortingOrder+(track==Pit?-1:track==Wave?1:4);
            r.transform.position=where;r.flipX=direction>0;
            r.transform.rotation=Quaternion.Euler(0,0,angle);
            float s=Mathf.Abs(hero.art.transform.lossyScale.x)*size;
            r.transform.localScale=new Vector3(s,s,1);r.sprite=tracks[track][0];r.enabled=true;
        }
        void LateUpdate(){
            foreach(var b in pool){
                if(!b.image.enabled)continue;
                int i=TrackFrame(b.track,(int)((Time.timeAsDouble-b.start)*60));
                // Hold the arrow contact flash locally, even if the player already changed weapons.
                if(b.hold>0 && i>2)i=Mathf.Max(2,i-b.hold);
                if(i>=tracks[b.track].Length)b.image.enabled=false;
                else b.image.sprite=tracks[b.track][Mathf.Max(0,i)];
            }
        }
        // Zero-based sole contacts in each 42-frame gait. Catch skipped frames once.
        internal void Steps(int frame,bool hammer){
            int last=previousRunFrame;
            previousRunFrame=frame;
            if(frame<0 || !isActiveAndEnabled)return;
            int advance=last<0 ? 1 : (frame-last+42)%42;
            if(advance==0 || advance>21)return;
            if((frame+1)%21>=advance)return;
            Play((frame+1)%42<21?"Boot1":"Boot2",.39f);
            if(hammer)Play("Drag",.07f);
        }
        void OnDisable(){previousRunFrame=-1;foreach(var b in pool)if(b.image)b.image.enabled=false;if(speaker)speaker.Stop();}
        void OnDestroy(){foreach(var b in pool)if(b.image)Destroy(b.image.gameObject);}
    }
}
