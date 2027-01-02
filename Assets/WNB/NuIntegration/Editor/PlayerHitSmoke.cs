using MoonTrial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class PlayerHitSmoke
{
    const string Key="MoonTrial.PlayerHitSmoke";
    static int phase;
    static float start,x;
    static PlayerHitSmoke(){
        if(Application.isBatchMode && SessionState.GetBool(Key,false))
            EditorApplication.update+=Check;
    }
    public static void Run(){
        if(!Application.isBatchMode)return;
        EditorSceneManager.OpenScene("Assets/Scenes/NightGallery/NightGallery.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.update-=Check;
        EditorApplication.update+=Check;
        EditorApplication.EnterPlaymode();
    }
    static void Require(bool ok,string step){
        if(!ok)throw new System.Exception(step);
    }
    static void WeaponChecks(PlayerController2D p){
        var a=p.GetComponent<PlayerAttack2D>();
        string[] seq={"PrismCut","PrismCross","PrismBreak","BowPierce","BowPierce","BowPierce",
                      "BowPierce","BowThrough","HammerSweep","HammerReverse","HammerCrush"};
        int[] frames={23,23,26,16,16,16,16,21,22,24,28};
        var dummy=new GameObject("Impact test");
        var box=dummy.AddComponent<BoxCollider2D>();
        box.size=new Vector2(.4f,2.4f);
        dummy.AddComponent<BoxCollider2D>().size=box.size;
        var target=dummy.AddComponent<DummyTarget2D>();
        var second=Object.Instantiate(dummy);
        second.SetActive(false);
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var begin=typeof(PlayerAttack2D).GetMethod("Begin",flags);
        var arrows=typeof(PlayerAttack2D).GetMethod("LateUpdate",flags);
        var feel=p.GetComponent<ImpactFeel>();
        Require(feel && feel.enabled && Resources.Load<Shader>("Gallery/ImpactSilhouette"),"feedback assets");
        foreach(var sound in new[]{"ImpactPrism","ImpactArrow","ImpactMaulSweep","ImpactMaulReverse","ImpactMaulSlam"})
            Require(Resources.Load<AudioClip>("Gallery/Sound/"+sound),sound);
        int i=0;
        for(int form=0;form<3;form++){
            a.Cancel();a.Configure(form);
            for(int stage=1;stage<=a.MaxStep;stage++,i++){
                var sprites=Resources.LoadAll<Sprite>("Gallery/WeaponHit/"+seq[i]);
                Require(sprites.Length==frames[i],seq[i]+" frame count");
                int dir=i%2==0?1:-1;
                dummy.transform.position=p.transform.position+new Vector3(dir*(form==1?.8f:1.6f),1.2f,0);
                second.SetActive(i==7);
                second.transform.position=p.transform.position+new Vector3(dir*1.35f,1.2f,0);
                Physics2D.SyncTransforms();
                foreach(var sr in Object.FindObjectsOfType<SpriteRenderer>())
                    if(sr.name=="Gallery impact")sr.enabled=false;
                int pulses=feel.Pulses,contacts=feel.Contacts;
                a.Cancel();a.TryStart(Time.timeAsDouble,dir);
                begin.Invoke(a,new object[]{Time.timeAsDouble,stage});
                a.Tick(Time.timeAsDouble+1,0,true,false);
                if(form==1)arrows.Invoke(a,null);
                int count=0;
                foreach(var sr in Object.FindObjectsOfType<SpriteRenderer>())
                    if(sr.enabled && sr.name=="Gallery impact" && System.Array.IndexOf(sprites,sr.sprite)>=0){
                        var fx=p.GetComponent<GalleryFeedback>();
                        float expected=Mathf.Abs(p.art.transform.lossyScale.x)*fx.weaponHits[i].scale*fx.confirmedHitScale;
                        Require(Mathf.Approximately(sr.transform.localScale.x,expected) &&
                                Mathf.Approximately(sr.transform.localScale.y,expected),seq[i]+" hit scale");
                        Vector2 pos=sr.transform.position;
                        float gap=Vector2.Distance(pos,box.ClosestPoint(pos));
                        if(second.activeSelf)gap=Mathf.Min(gap,Vector2.Distance(pos,second.GetComponent<BoxCollider2D>().ClosestPoint(pos)));
                        Require(gap<.001f,seq[i]+" outside hurtbox "+gap);
                        if(form==0){
                            var region=(Bounds)typeof(PlayerAttack2D).GetField("lastPrismHit",flags).GetValue(a);
                            Require(region.SqrDistance(new Vector3(pos.x,pos.y,region.center.z))<.000001f,"outside prism");
                        }else if(form==2){
                            var center=(Vector2)typeof(PlayerAttack2D).GetField("hammerCenter",flags).GetValue(a);
                            float radius=(float)typeof(PlayerAttack2D).GetField("hammerRange",flags).GetValue(a);
                            Require(Vector2.Distance(pos,center)<=radius+.001f,"outside hammer");
                        }
                        Debug.Log(seq[i]+" "+stage+" contact gap="+gap+" scale="+fx.confirmedHitScale);
                        count++;
                    }
                Require(feel.LastProfile==i && feel.Pulses==pulses+1 && feel.Contacts==contacts+count,seq[i]+" profile/count");
                Debug.Log("Feel PASS "+i+" kick="+feel.LastKick+" targets="+count);
                Require(count==(i==7?2:1),seq[i]+" stage "+stage+" impacts "+count);
            }
        }
        second.SetActive(false);
        a.Cancel();a.Configure(0);
        dummy.transform.position=p.transform.position+new Vector3(1.6f,1.2f,0);
        Physics2D.SyncTransforms();
        int confirmedCount=feel.Contacts;
        foreach(bool disabled in new[]{true,false}){
            target.enabled=!disabled;
            dummy.SetActive(disabled);
            foreach(var sr in Object.FindObjectsOfType<SpriteRenderer>())
                if(sr.name=="Gallery impact")sr.enabled=false;
            a.Cancel();a.TryStart(Time.timeAsDouble,1);a.Tick(Time.timeAsDouble+.24,0,true,false);
            foreach(var sr in Object.FindObjectsOfType<SpriteRenderer>())
                Require(sr.name!="Gallery impact" || !sr.enabled,"unconfirmed hit");
        }
        Require(confirmedCount==feel.Contacts,"miss caused feedback");
        a.Cancel();Object.Destroy(dummy);Object.Destroy(second);
        for(int form=0;form<3;form++){
            a.Cancel();a.Configure(form,true);
            double now=Time.timeAsDouble;
            a.TryStart(now,1);
            Require(a.InAir && a.IsAttacking,"air start "+form);
            a.Tick(now+.05,1,false,true);
            Require(a.IsAttacking && a.Step==1,"air hold "+form);
            a.Tick(now+.86,1,true,false);
            Require(a.IsAttacking && !a.InAir && a.Step==2,"land combo "+form);
        }
        a.Cancel();a.Configure(2);
        double t=Time.timeAsDouble;
        var slam=Resources.Load<Sprite>("PrismCombat/HammerA2/057");
        var gallery=p.GetComponent<GalleryFeedback>();
        var ringSprites=Resources.LoadAll<Sprite>("Gallery/HammerRing/Actor");
        Require(ringSprites.Length==60 && Resources.LoadAll<Sprite>("Gallery/HammerRing/Pit").Length==23 &&
            Resources.LoadAll<Sprite>("Gallery/HammerRing/Wave").Length==60,"ring resources");
        for(int n=0;n<60;n++){
            var actor=gallery.HammerPose(n>=52,n>=52?n-52:n+37,slam);
            Require(actor.name==n.ToString("D3") && actor.pixelsPerUnit==120,"hammer pose "+n);
        }
        Require(gallery.HammerPose(true,8,slam)==slam,"return to normal exit");
        var pose=typeof(PlayerAttack2D).GetMethod("SlamPose",flags);
        var display=typeof(PlayerAttack2D).GetMethod("DisplayFrame",flags);
        Vector3 origin=p.transform.position;
        float unit=Mathf.Abs(p.art.transform.lossyScale.x)/120f;
        foreach(int facing in new[]{1,-1}){
            a.Cancel();a.Configure(2);a.TryStart(t,facing);begin.Invoke(a,new object[]{t,3});
            Require((float)display.Invoke(a,new object[]{t+.95})<56,"early floor flash");
            a.Tick(t+56.1/60,0,true,false);
            var startClock=(double)typeof(PlayerAttack2D).GetField("start",flags).GetValue(a);
            for(int f=56;f<97;f++){
                double now=startClock+(f+.125)/60;
                if(f>=89)a.Tick(now,facing,true,false);
                float travel=305*Mathf.SmoothStep(0,1,Mathf.InverseLerp(57,89,f));
                if(f>89)travel+=(f-89)*5;
                p.transform.position=origin+new Vector3(facing*travel*unit,.025f*Mathf.Sin(f),0);
                string path=f<89?"HammerA2/"+(f+1).ToString("D3"):"HammerExit2/"+(f-88).ToString("D3");
                var sprite=Resources.Load<Sprite>("PrismCombat/"+path);
                object[] args={f<89?(float)f:f-89f,sprite,Vector2.zero};
                Require(!(bool)pose.Invoke(a,args),"slam visibility "+path);
                var corrected=p.transform.position+(Vector3)(Vector2)args[2];
                Require(Mathf.Abs(corrected.y-origin.y)<.001f,"vertical drift");
                Require(Mathf.Abs(corrected.x-origin.x-facing*unit*Mathf.Min(305,travel))<unit,"horizontal drift "+path);
            }
            p.transform.position=origin;
        }
        Debug.Log("Slam timeline PASS: 41 frames x 2 directions");
        a.Cancel();a.Configure(0);
        a.Configure(2,true);a.TryStart(t,1);begin.Invoke(a,new object[]{t,3});
        a.Tick(t+56.1/60,0,false,false);
        Require((bool)pose.Invoke(a,new object[]{56f,slam,Vector2.zero}),"air hammer clean exit");
        a.Cancel();a.Configure(0);
        var spawn=p.GetComponent<WNB.NuIntegration.NuSpawner>();
        spawn.Spawn(p);spawn.Spawn(p);
        var enemies=Object.FindObjectsOfType<WNB.NuCombat.NuEnemy>();
        Require(enemies.Length>=2,"spawn two");
        var one=enemies[0];var two=enemies[1];
        Require(one.TryTakeDamage(25,Vector2.right) && one.Brain.HP==one.Brain.MaxHP-25 &&
                two.Brain.HP==two.Brain.MaxHP,"independent health");
        foreach(var e in enemies)Object.Destroy(e.gameObject);
        Debug.Log("AirCombo + HammerAnchor + EnemyHP PASS");
        Debug.Log("WeaponChecks PASS");
    }
    static void Check(){
        if(!EditorApplication.isPlaying || Time.frameCount<3)return;
        try{
            var p=Object.FindObjectOfType<PlayerController2D>();
            Require(p && p.enabled,"player missing");
            if(phase==0){
                if(!p.IsGrounded && Time.time<5)return;
                Require(p.IsGrounded && p.testHP==100,"initial state");
                WeaponChecks(p);
                Require(GameObject.Find("Impact sparks")!=null,"missing spark batch");
                foreach(string weapon in new[]{"Prism","Bow","Hammer"}){
                    string path="PrismFollow/Hit/"+weapon+"/";
                    Require(Resources.LoadAll<Sprite>(path+"Light").Length==8 &&
                            Resources.LoadAll<Sprite>(path+"Heavy").Length==18 &&
                            Resources.LoadAll<Sprite>(path+"Air").Length==11,"frames "+weapon);
                }
                Require(Resources.LoadAll<Sprite>("Gallery/PlayerImpact").Length==18,"impact");
                foreach(string sound in new[]{"PlayerLight","PlayerHeavy","PlayerAir"})
                    Require(Resources.Load<AudioClip>("Gallery/Sound/"+sound),"audio "+sound);
                x=p.transform.position.x;
                Require(p.ReceiveHit(12,1,false) && p.testHP==88 && p.StunLeft>0,"light");
                Require(p.art.sprite==Resources.Load<Sprite>("PrismFollow/Hit/Prism/Light/000"),"light pose");
                Require(!p.ReceiveHit(12,1,false) && p.testHP==88,"protection");
                start=Time.time;phase++;
            }else if(phase==1 && Time.time-start>.45f){
                Require(GameObject.Find("Impact sparks")==null,"expired spark batch");
                Debug.Log("Spark cleanup PASS");
                Require(!p.IsInvulnerable && p.StunLeft==0 && p.transform.position.x>x+.1f,"recovery");
                Require(p.ReceiveHit(20,-1,true) && p.testHP==68 && p.StunLeft>.2f,"heavy");
                Require(p.art.sprite==Resources.Load<Sprite>("PrismFollow/Hit/Prism/Heavy/000"),"heavy pose");
                start=Time.time;phase++;
            }else if(phase==2 && Time.time-start>.55f){
                p.GetComponent<Rigidbody2D>().velocity=Vector2.up*10;
                start=Time.time;phase++;
            }else if(phase==3 && Time.time-start>.12f){
                Require(!p.IsGrounded && p.ReceiveHit(10,1,false) && p.testHP==58,"air");
                Require(p.art.sprite==Resources.Load<Sprite>("PrismFollow/Hit/Prism/Air/000"),"air pose");
                start=Time.time;phase++;
            }else if(phase==4 && Time.time-start>.5f){
                Require(p.ReceiveHit(100,1,true) && p.IsDead && p.testHP==0,"death");
                p.Revive();
                Require(!p.IsDead && p.testHP==100,"revive");
                Debug.Log("PlayerHitSmoke PASS");
                Finish(0);
            }
        }catch(System.Exception e){Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code){
        SessionState.EraseBool(Key);
        EditorApplication.update-=Check;
        EditorApplication.Exit(code);
    }
}
