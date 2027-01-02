#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using MoonTrial;
using WNB.NuCombat;

namespace WNB.NuIntegration
{
    internal static class CombatOverlay
    {
        struct Mark
        {
            public Vector2 center, size;
            public float radius, angle, time, life;
            public bool hostile;
        }
        static readonly List<Mark> marks = new List<Mark>();
        static readonly Color hero = new Color32(78,240,255,255), enemy = new Color32(255,117,201,255);
        static readonly Color friendly = new Color32(255,220,87,255), danger = new Color32(255,82,66,255);
        static bool visible;
        static string result;
        static string lastWeapon;
        public static void WeaponContact(int form,int step,Vector2 point,string target)
        {
            if(!visible)return;
            lastWeapon=$"{(form==0?"棱镜":form==1?"弓":"重锤")} {step}  →  {target}";
            Record(point,new Vector2(.32f,.025f));
            Record(point,new Vector2(.025f,.32f));
        }
        static GUIStyle label;

        public static void Reset(bool enabled)
        {
            marks.Clear();
            visible=enabled;
            lastWeapon=null;
            result="等待出招";
        }
        public static void Toggle()
        {
            visible=!visible;
            lastWeapon=null;
            marks.Clear();
            result="等待出招";
        }
        public static void Record(Vector2 center,Vector2 size,float radius=0,float angle=0,
                                  bool hostile=false,float life=.36f)
        {
            if(!visible)return;
            marks.Add(new Mark{center=center,size=size,radius=radius,angle=angle,
                hostile=hostile,time=Time.time,life=life});
        }
        public static void StrikeAt(NuEnemy source,Strike hit,bool landed)
        {
            if(!visible)return;
            var brain=source.Brain;
            float scale=source.transform.lossyScale.x;
            Vector2 center=source.transform.position;
            if(!hit.Radial)center.x+=brain.Face*hit.Reach*scale*.5f;
            Record(center,new Vector2(hit.Reach*(hit.Radial?2:1),2*hit.Height)*scale,hostile:true);
            result=$"怒  {brain.Clip}  第{brain.LocalFrame}帧  {(landed?"命中":"未命中")}";
        }
        static void Shape(Camera cam,Vector2 center,Vector2 size,float radius,Color color,float angle=0)
        {
            Vector3 p=cam.WorldToScreenPoint(center);
            float unit=cam.pixelHeight/(2*cam.orthographicSize);
            Vector2 pivot=new Vector2(p.x,Screen.height-p.y);
            Rect rect=new Rect(pivot-size*(unit*.5f),size*unit);
            Matrix4x4 old=GUI.matrix;
            if(angle!=0)GUIUtility.RotateAroundPivot(-angle,pivot);
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                new Color(color.r,color.g,color.b,color.a*.1f),0,radius*unit);
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,2,radius*unit);
            GUI.matrix=old;
        }
        public static void Hurt(Camera cam,CapsuleCollider2D box,Color color)
        {
            if(!visible||!cam||!box||!box.isActiveAndEnabled)return;
            Bounds b=box.bounds;
            Shape(cam,b.center,b.size,b.extents.x,color);
        }
        public static void DrawEnemy(CapsuleCollider2D box)
        {
            if(visible && Event.current.type==EventType.Repaint)Hurt(Camera.main,box,enemy);
        }
        public static void Draw(PlayerController2D player)
        {
            if(Event.current.type!=EventType.Repaint||!player)return;
            var old=GUI.color;
            GUI.color=Color.white;
            var cam=Camera.main;
            if(visible&&cam){
                Hurt(cam,player.hurtbox,player.IsInvulnerable?Color.gray:hero);
                for(int i=marks.Count-1;i>=0;i--){
                    Mark m=marks[i];
                    float age=(Time.time-m.time)/m.life;
                    if(age>=1){marks.RemoveAt(i);continue;}
                    Color c=m.hostile?danger:friendly;
                    c.a=Mathf.Clamp01((1-age)*1.5f);
                    Shape(cam,m.center,m.size,m.radius,c,m.angle);
                }
            }
            if(label==null)label=new GUIStyle(GUI.skin.label){richText=true,fontSize=15,
                alignment=TextAnchor.MiddleLeft,normal={textColor=Color.white}};
            float x=Screen.safeArea.xMin+16,y=Screen.height-Screen.safeArea.yMax+
                (player.showDebug?210:player.showHealthBar?82:16);
            GUI.color=new Color32(15,11,34,218);
            GUI.DrawTexture(new Rect(x,y,visible?292:174,visible?148:30),Texture2D.whiteTexture);
            GUI.color=Color.white;
            GUI.Label(new Rect(x+10,y+3,240,24),visible?
                "<b>F2  判定框   <color=#72FFC0>开启</color></b>":
                "<b>F2  判定框   <color=#D4CDE4>关闭</color></b>",label);
            if(visible){
                GUI.Label(new Rect(x+10,y+26,245,23),"<color=#4EF0FF>主角受击</color>      <color=#FF75C9>怒受击</color>",label);
                GUI.Label(new Rect(x+10,y+49,245,23),"<color=#FFDC57>主角攻击</color>      <color=#FF5242>怒攻击</color>",label);
                GUI.Label(new Rect(x+10,y+72,245,23),result,label);
                GUI.Label(new Rect(x+10,y+120,275,23),lastWeapon??"等待武器命中",label);
                GUI.Label(new Rect(x+10,y+96,275,23),
                    $"{player.LastHit}  硬直 {player.StunLeft:F2}  保护 {player.ProtectionLeft:F2}",label);
            }
            GUI.color=old;
        }
    }
}
#endif
