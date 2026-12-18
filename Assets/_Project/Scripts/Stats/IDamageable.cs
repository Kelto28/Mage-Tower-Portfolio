namespace MageTower.Stats
{
    /// <summary>
    /// Anything that can take damage: the mage, training dummies, and later enemies, barrels or
    /// shields. Spells and hazards depend on this instead of on <see cref="Health"/>.
    /// </summary>
    public interface IDamageable
    {
        bool IsDead { get; }

        /// <summary>Returns the damage actually applied (0 if dead or invulnerable).</summary>
        float TakeDamage(float amount, bool ignoreInvulnerability = false, DamageType type = DamageType.None);
    }

    public interface IHealable
    {
        /// <summary>Returns the healing actually applied.</summary>
        float Heal(float amount);
    }
}
