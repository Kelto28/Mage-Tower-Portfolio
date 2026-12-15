namespace MageTower.Spells
{
    /// <summary>
    /// A spell that stays active while the cast button is held (a channelled beam, a flamethrower...).
    /// Created by <see cref="SpellDelivery.BeginChannel"/> and driven by the <see cref="SpellCaster"/>,
    /// which recomputes the aim every frame, drains mana and decides when the channel ends
    /// (button released, out of mana, max duration, caster blocked or slot changed).
    /// </summary>
    public abstract class SpellChannel
    {
        /// <summary>
        /// Called every frame while channelling, with the cast data aimed for this frame.
        /// Return false to end the channel from the delivery side.
        /// </summary>
        public abstract bool Tick(in SpellCastContext context, float deltaTime);

        /// <summary>Called once when the channel ends, for any reason. Clean up visuals here.</summary>
        public abstract void End();
    }
}
