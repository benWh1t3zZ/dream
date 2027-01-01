using System;
using System.Collections.Generic;
using System.Globalization;
namespace WNB.NuSound {
 public sealed class NuCueClock {
    public struct Cue { public string name; public int frame; public float gain,pitch; }
    readonly Dictionary<string,List<Cue>> tracks=new Dictionary<string,List<Cue>>();
    string last;
    int chaseFrame=-1,chaseTime;
    int previous=-1;
    public NuCueClock(string csv,Predicate<string> exists){
        var inv=CultureInfo.InvariantCulture;
        foreach(string row in csv.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            var a=row.Trim().Split(',');
            if(a.Length!=5||!exists(a[2]))throw new FormatException(row);
            var c=new Cue{name=a[2],frame=int.Parse(a[1],inv),gain=float.Parse(a[3],inv),pitch=float.Parse(a[4],inv)};
            if(c.frame<0||!(c.gain>=0&&c.gain<=1&&c.pitch>0&&c.pitch<=3))throw new FormatException(row);
            List<Cue> list;
            if(!tracks.TryGetValue(a[0],out list))tracks.Add(a[0],list=new List<Cue>());
            list.Add(c);
        }
    }
    public void Reset(){chaseFrame=-1;last=null;previous=-1;}
    public void Step(string id,int frame,Action stop,Action<Cue> play){
        if(string.IsNullOrEmpty(id)||frame<0)return;
        bool chase=id=="MOV_04";
        if(chase){
            // Chase loops every 72 frames. Keep the 240-frame idle sound cycle.
            chaseTime=chaseFrame<0?frame:(chaseTime+(frame-chaseFrame+72)%72)%240;
            chaseFrame=frame;
            frame=chaseTime;
        }else chaseFrame=-1;
        bool changed=last!=id||frame<previous;
        int from=changed?-1:previous;
        bool death=id=="DIE_ALL";
        if((changed&&last!=null)||(death&&from<210&&frame>=210))stop();
        last=id;previous=frame;
        if(death&&frame>=210)from=Math.Max(from,263);
        List<Cue> cues;
        if(frame<=from||!tracks.TryGetValue(chase?"IDL_01":id,out cues))return;
        foreach(var c in cues)if(c.frame>from&&c.frame<=frame)play(c);
    }
 }
}
