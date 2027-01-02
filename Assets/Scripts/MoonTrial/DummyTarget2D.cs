using UnityEngine;

namespace MoonTrial
{
    public sealed class DummyTarget2D : MonoBehaviour, IConfirmedDamageable
    {
        public SpriteRenderer art;
        [Min(1)] public int maxHealth = 100;
        [Min(0)] public float flashSeconds = 0.12f;
        public bool logHits = true;
        int hp;
        Color original;
        float restoreAt;

        void Awake()
        {
            hp = maxHealth;
            if (!art) art = GetComponentInChildren<SpriteRenderer>();
            if (art) original = art.color;
        }

        public void TakeDamage(int amount, Vector2 direction)
            => TryTakeDamage(amount,direction);

        public bool TryTakeDamage(int amount, Vector2 direction)
        {
            if (!isActiveAndEnabled || amount<=0) return false;
            hp = Mathf.Max(0, hp - amount);
            if (art) art.color = Color.red;
            restoreAt = Time.time + flashSeconds;
            if (logHits) Debug.Log($"命中 {name}，方向 {direction.x}，剩余生命 {hp}", this);
            if (hp == 0) hp = maxHealth; // 归零后自动回满，便于连续测试。
            return true;
        }

        void Update()
        {
            if (art && Time.time >= restoreAt) art.color = original;
        }

        void OnDisable()
        {
            if (art) art.color = original;
        }
    }
}
