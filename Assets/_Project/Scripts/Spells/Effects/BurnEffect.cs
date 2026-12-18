using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    // Sets the target on fire: damage over time through a BurningStatus on the target.
    // Hitting a burning target again refreshes the burn instead of stacking it.
    [CreateAssetMenu(fileName = "BurnEffect", menuName = "Mage Tower/Spells/Effect: Burn", order = 22)]
    public sealed class BurnEffect : SpellEffect
    {
        [Tooltip("Damage per second while burning (before multipliers).")]
        [Min(0f)]
        [SerializeField] private float damagePerSecond = 6f;
        [Tooltip("Seconds the burn lasts after the last hit.")]
        [Min(0.1f)]
        [SerializeField] private float duration = 3f;
        [Tooltip("Seconds between two burn ticks.")]
        [Min(0.05f)]
        [SerializeField] private float tickInterval = 0.5f;

        public float DamagePerSecond => damagePerSecond;
        public float Duration => duration;

        public override void Apply(in SpellHitContext hit)
        {
            if (hit.Collider == null) return;

            var target = hit.Collider.GetComponentInParent<IDamageable>();
            if (!(target is Component component) || target.IsDead) return;
            if (ShouldSkip(hit.Cast, component.transform)) return;

            if (!component.TryGetComponent(out BurningStatus status))
            {
                status = component.gameObject.AddComponent<BurningStatus>();
            }
            DamageType type = hit.Spell != null ? hit.Spell.DamageType : DamageType.None;
            status.Ignite(damagePerSecond * hit.Stats.DamageMultiplier, duration, tickInterval, type);
        }
    }
}
