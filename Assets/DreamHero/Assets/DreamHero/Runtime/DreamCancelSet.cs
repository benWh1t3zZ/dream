using UnityEngine;

namespace DreamHero
{
    public sealed class DreamCancelSet : ScriptableObject
    {
        public Sprite[] interruptible, meteor, toIdle, toRun;
        public bool Allows(Sprite s)
        {
            return s && interruptible != null && System.Array.IndexOf(interruptible, s) >= 0;
        }
        public bool Ready => meteor != null && meteor.Length >= 16 && toIdle != null &&
            toIdle.Length == 48 && toRun != null && toRun.Length == 36;
    }
}
