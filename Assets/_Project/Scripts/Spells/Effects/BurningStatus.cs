using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    // Damage over time added by BurnEffect. Removes itself when the burn runs out.
    [DisallowMultipleComponent]
    public sealed class BurningStatus : MonoBehaviour
    {
        private IDamageable target;
        private float damagePerSecond;
        private float tickInterval = 0.5f;
        private float remaining;
        private float nextTick;
        private DamageType damageType;

        public bool IsBurning => remaining > 0f;
        public float DamagePerSecond => damagePerSecond;
        public float Remaining => remaining;

        // A refresh keeps the strongest burn and the longest time left.
        public void Ignite(float dps, float duration, float interval, DamageType type)
        {
            if (target == null) target = GetComponent<IDamageable>();
            if (!IsBurning) nextTick = interval;
            damagePerSecond = IsBurning ? Mathf.Max(damagePerSecond, dps) : dps;
            remaining = Mathf.Max(remaining, duration);
            tickInterval = Mathf.Max(0.05f, interval);
            damageType = type;
        }

        public void Extinguish()
        {
            remaining = 0f;
            Destroy(this);
        }

        private void Update()
        {
            if (target == null || target.IsDead)
            {
                Extinguish();
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, remaining);
            remaining -= Time.deltaTime;
            nextTick -= dt;
            if (nextTick <= 0f)
            {
                nextTick += tickInterval;
                // Burn ticks ignore the short invulnerability after a hit, or most of them would be lost.
                target.TakeDamage(damagePerSecond * tickInterval, ignoreInvulnerability: true, damageType);
            }

            if (remaining <= 0f) Extinguish();
        }
    }
}
