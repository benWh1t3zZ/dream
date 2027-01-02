using UnityEngine;

namespace MoonTrial
{
    // 由可以受击的对象自行决定如何处理伤害。
    public interface IDamageable
    {
        void TakeDamage(int amount, Vector2 direction);
    }
    public interface IConfirmedDamageable : IDamageable
    {
        bool TryTakeDamage(int amount, Vector2 direction);
    }
}
