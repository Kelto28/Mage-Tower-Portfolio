using System;
using UnityEngine;

namespace MageTower.Stats
{
    // Health with a short invulnerability window after every hit.
    public sealed class Health : ResourcePool, IDamageable, IHealable
    {
        [Header("Damage")]
        [Tooltip("Seconds of invulnerability after taking damage.")]
        [SerializeField] private float invulnerabilityTime = 0.5f;

        private float invulnerableUntil = float.NegativeInfinity;

        public bool IsDead { get; private set; }
        public bool IsInvulnerable => Time.time < invulnerableUntil;
        // Type of the last hit that did damage.
        public DamageType LastDamageType { get; private set; }
        public float InvulnerabilityTime => invulnerabilityTime;

        public void SetInvulnerabilityTime(float seconds) => invulnerabilityTime = Mathf.Max(0f, seconds);

        // Damaged and Healed pass the amount actually applied, not the requested one.
        public event Action<float> Damaged;
        public event Action<float> Healed;
        public event Action Died;
        public event Action Revived;

        private void Reset()
        {
            maxValue = 100f;
            regenPerSecond = 0f;
            regenDelay = 4f;
        }

        protected override bool CanRegenerate() => !IsDead;

        // Returns 0 if already dead or invulnerable.
        public float TakeDamage(float amount, bool ignoreInvulnerability = false, DamageType type = DamageType.None)
        {
            if (IsDead || amount <= 0f) return 0f;
            if (!ignoreInvulnerability && IsInvulnerable) return 0f;

            float applied = Remove(amount);
            if (applied > 0f)
            {
                LastDamageType = type;
                invulnerableUntil = Time.time + invulnerabilityTime;
                Damaged?.Invoke(applied);
            }
            return applied;
        }

        public float Heal(float amount)
        {
            if (IsDead) return 0f;
            float applied = Add(amount);
            if (applied > 0f) Healed?.Invoke(applied);
            return applied;
        }

        public void Kill()
        {
            if (IsDead) return;
            Remove(Current + 1f);
        }

        // fraction: share of max health to come back with (1 = full).
        public void Revive(float fraction = 1f)
        {
            IsDead = false;
            invulnerableUntil = Time.time + invulnerabilityTime;
            SetValue(Max * Mathf.Clamp01(fraction));
            Revived?.Invoke();
        }

        protected override void OnValueChanged(float delta)
        {
            if (!IsDead && Current <= 0f)
            {
                IsDead = true;
                Died?.Invoke();
            }
        }
    }
}
