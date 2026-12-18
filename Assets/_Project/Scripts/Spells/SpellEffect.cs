using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>
    /// What a spell does on impact: damage, knockback, healing, status effects...
    /// Each effect is an asset made once (e.g. "Damage 20") and reusable across spells.
    /// To add one, inherit from this and give it a CreateAssetMenu.
    /// </summary>
    public abstract class SpellEffect : ScriptableObject
    {
        [Header("Targets")]
        [Tooltip("Also affect allies of the caster (same team). Off: allies are left alone. The caster itself is never hit.")]
        [SerializeField] private bool affectsAllies;

        public bool AffectsAllies => affectsAllies;

        public abstract void Apply(in SpellHitContext hit);

        /// <summary>
        /// True when this effect must leave the target alone: it's the caster, or an ally of the caster
        /// and the effect doesn't affect allies. Effects call it before touching anything.
        /// </summary>
        protected bool ShouldSkip(in SpellCastContext cast, Transform target)
        {
            if (target == null) return true;
            Transform caster = cast.CasterRoot;
            if (caster == null) return false;
            if (target.IsChildOf(caster)) return true;
            return !affectsAllies && Allegiance.AreAllies(caster, target);
        }

        /// <summary>
        /// Called once per cast (or per channel tick) with the area the delivery covered, hits or not.
        /// Override it for effects that depend on the spell's form, like terrain or walls.
        /// </summary>
        public virtual void ApplyFootprint(in SpellCastContext cast, in SpellFootprint footprint) { }
    }
}
