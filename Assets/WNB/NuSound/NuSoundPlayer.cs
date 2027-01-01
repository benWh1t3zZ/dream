using UnityEngine;
using System.Collections.Generic;
using WNB.NuCombat;
namespace WNB.NuSound {
 [DefaultExecutionOrder(550),DisallowMultipleComponent,RequireComponent(typeof(NuEnemy))]
 public sealed class NuSoundPlayer : MonoBehaviour {
    public TextAsset cueTable;
    public AudioClip[] library;
    [Range(0,1)] public float volume=.8f;
    readonly Dictionary<string,AudioClip> bank=new Dictionary<string,AudioClip>();
    readonly AudioSource[] voices=new AudioSource[8];
    NuEnemy enemy;
    NuCueClock clock;
    System.Action stop;
    System.Action<NuCueClock.Cue> play;
    void Awake(){
        enemy=GetComponent<NuEnemy>();
        if(!cueTable||library==null){Debug.LogError("请执行 Build sound prefab",this);enabled=false;return;}
        foreach(var clip in library)if(clip&&clip.name.StartsWith("Nu_"))bank.Add(clip.name.Substring(3),clip);
        clock=new NuCueClock(cueTable.text,bank.ContainsKey);
        stop=StopVoices;play=Play;
        for(int i=0;i<voices.Length;i++){
            var v=voices[i]=gameObject.AddComponent<AudioSource>();
            v.playOnAwake=false;v.spatialBlend=0;v.dopplerLevel=0;
        }
    }
    void Play(NuCueClock.Cue c){
        float d=enemy.player?Vector2.Distance(transform.position,enemy.player.transform.position):0f;
        float far=c.name=="Rub"?5f:c.name=="Tick"?15f:20f;
        float gain=volume*c.gain*(1f-Mathf.InverseLerp(2f,far,d));
        if(gain<=0)return;
        var v=voices[0];
        foreach(var s in voices){
            if(!s.isPlaying){v=s;break;}
            if(s.volume<v.volume)v=s;
        }
        v.Stop();v.clip=bank[c.name];v.pitch=c.pitch;v.volume=gain;v.Play();
    }
    void StopVoices(){foreach(var v in voices)if(v)v.Stop();}
    void OnDisable(){StopVoices();if(clock!=null)clock.Reset();}
    void LateUpdate(){
        if(!enemy||!enemy.isActiveAndEnabled||enemy.Brain==null){StopVoices();return;}
        clock.Step(enemy.Brain.Clip,enemy.Brain.LocalFrame,stop,play);
    }
 }
}
