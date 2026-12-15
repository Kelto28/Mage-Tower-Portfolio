using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>
    /// How a spell reaches its target: projectile, beam, area around the mage...
    /// Either instant (<see cref="Cast"/>) or channeled (<see cref="BeginChannel"/>).
    /// The delivery spawns what it needs and calls <see cref="SpellDefinition.ApplyEffects"/>
    /// on every impact. To add a type, inherit from this and give it a CreateAssetMenu.
    /// </summary>
    public abstract class SpellDelivery : ScriptableObject
    {
        /// <summary>
        /// How far the camera should look for the aim point (m).
        /// </summary>
        public virtual float AimDistance => 100f;

        /// <summary>
        /// Check before mana is charged (e.g. "no target"). Returning false cancels the cast
        /// at no cost.
        /// </summary>
        public virtual bool CanCast(in SpellCastContext context) => true;

        /// <summary>Runs the cast. Cost and cooldown have already been applied.</summary>
        public abstract void Cast(in SpellCastContext context);

        /// <summary>Whether this delivery can be channeled (kept active while the button is held).</summary>
        public virtual bool SupportsChannel => false;

        /// <summary>
        /// Starts a channeled cast. Only called when <see cref="SupportsChannel"/> is true and the
        /// spell is in <see cref="SpellCastMode.Channeled"/> mode. Returning null falls back to
        /// an instant <see cref="Cast"/>.
        /// </summary>
        public virtual SpellChannel BeginChannel(in SpellCastContext context) => null;
    }
}
