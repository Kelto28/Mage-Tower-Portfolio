namespace MageTower.Spells
{
    /// <summary>
    /// Multipliers applied to a spell at cast time. They start at 1 and are adjusted by
    /// <see cref="SpellCaster"/> (scene values) and every <see cref="ISpellModifier"/>
    /// (upgrades, items, status effects...). Deliveries and effects read these instead of
    /// the asset values.
    /// </summary>
    /// <remarks>
    /// To add a moddable property: add the field here, initialize it in <see cref="Default"/> and read it where it applies.
    /// </remarks>
    public struct SpellStats
    {
        public float ManaCostMultiplier;
        public float CooldownMultiplier;
        public float DamageMultiplier;
        public float SpeedMultiplier;
        /// <summary>Range (projectile max distance, beam length).</summary>
        public float RangeMultiplier;
        /// <summary>Size (projectile radius, beam thickness).</summary>
        public float SizeMultiplier;
        public float ForceMultiplier;
        /// <summary>Extra projectiles per cast (added to the asset's count).</summary>
        public int ExtraProjectiles;
        /// <summary>Extra targets a beam pierces (added to the asset's count).</summary>
        public int ExtraPierce;

        public static SpellStats Default => new SpellStats
        {
            ManaCostMultiplier = 1f,
            CooldownMultiplier = 1f,
            DamageMultiplier = 1f,
            SpeedMultiplier = 1f,
            RangeMultiplier = 1f,
            SizeMultiplier = 1f,
            ForceMultiplier = 1f,
            ExtraProjectiles = 0,
            ExtraPierce = 0
        };
    }

    /// <summary>
    /// Anything that modifies spells at cast time: an upgrade, an equipped item, a status...
    /// Any component on the mage implementing this is applied automatically; modifiers can
    /// also be registered at runtime with <see cref="SpellCaster.AddModifier"/>.
    /// </summary>
    public interface ISpellModifier
    {
        /// <summary>Adjusts <paramref name="spell"/> for this cast.</summary>
        void ModifySpell(SpellDefinition spell, ref SpellStats stats);
    }
}
