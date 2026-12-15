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
        public abstract void Apply(in SpellHitContext hit);
    }
}
