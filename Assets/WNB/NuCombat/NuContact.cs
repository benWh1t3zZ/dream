using System;
namespace WNB.NuCombat {
    public static class NuContact {
        public static bool Overlaps(Strike hit,int face,float x,float y,float halfX,float halfY){
            if(hit.Damage<=0)return false;
            // Distance from the vertical hurt capsule's spine to the attack rectangle.
            float radius=Math.Min(halfX,halfY);
            float forward=x*face;
            float left=hit.Radial ? -hit.Reach : 0;
            float dx=Math.Max(0,Math.Max(left-forward,forward-hit.Reach));
            float dy=Math.Max(0,Math.Abs(y)-(halfY-radius)-hit.Height);
            return dx*dx+dy*dy<=radius*radius;
        }
    }
}
