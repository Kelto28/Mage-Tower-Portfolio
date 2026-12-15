using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    // Damages whatever was hit (if it's IDamageable). Never damages the caster.
    [CreateAssetMenu(fileName = "DamageEffect", menuName = "Mage Tower/Spells/Effect: Damage", order = 20)]
    public sealed class DamageEffect : SpellEffect
    {
        [Tooltip("Damage per hit (before multipliers).")]
        [Min(0f)]
        [SerializeField] private float damage = 20f;
        [Tooltip("Ignore the target's short invulnerability after being hit.")]
        [SerializeField] private bool ignoreInvulnerability;

        public float Damage => damage;

        public override void Apply(in SpellHitContext hit)
        {
            if (hit.Collider == null) return;

            var target = hit.Collider.GetComponentInParent<IDamageable>();
            if (target == null) return;
            GameObject caster = hit.Cast.CasterObject;
            if (caster != null && target is Component component && component.transform.IsChildOf(caster.transform)) return;

            target.TakeDamage(damage * hit.Stats.DamageMultiplier, ignoreInvulnerability);
        }
    }
}
