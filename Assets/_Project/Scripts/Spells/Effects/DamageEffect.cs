using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    // Damages whatever was hit (if it's IDamageable). Never damages the caster or its allies.
    [CreateAssetMenu(fileName = "DamageEffect", menuName = "Mage Tower/Spells/Effect: Damage", order = 20)]
    public sealed class DamageEffect : SpellEffect
    {
        [Tooltip("Damage per hit (before multipliers).")]
        [Min(0f)]
        [SerializeField] private float damage = 20f;
        [Tooltip("Ignore the target's short invulnerability after being hit.")]
        [SerializeField] private bool ignoreInvulnerability;

        public float Damage => damage;

        // For effects built in code (crafted spells). Not saved as an asset.
        public static DamageEffect CreateRuntime(float damage, bool ignoreInvulnerability = false)
        {
            var effect = CreateInstance<DamageEffect>();
            effect.name = $"Damage {damage:0.#}";
            effect.damage = Mathf.Max(0f, damage);
            effect.ignoreInvulnerability = ignoreInvulnerability;
            return effect;
        }

        public override void Apply(in SpellHitContext hit)
        {
            if (hit.Collider == null) return;

            var target = hit.Collider.GetComponentInParent<IDamageable>();
            if (target == null) return;
            if (target is Component component && ShouldSkip(hit.Cast, component.transform)) return;

            DamageType type = hit.Spell != null ? hit.Spell.DamageType : DamageType.None;
            target.TakeDamage(damage * hit.Stats.DamageMultiplier, ignoreInvulnerability, type);
        }
    }
}
