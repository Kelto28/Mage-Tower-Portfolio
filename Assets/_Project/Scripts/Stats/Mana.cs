using System;

namespace MageTower.Stats
{
    public sealed class Mana : ResourcePool
    {
        // Tried to spend more than available. Passes the requested amount.
        public event Action<float> NotEnoughMana;

        private void Reset()
        {
            maxValue = 100f;
            regenPerSecond = 12f;
            regenDelay = 0.8f;
        }

        // Same as TrySpend, but raises NotEnoughMana when short (the bar shakes).
        public bool TryConsume(float amount)
        {
            if (TrySpend(amount)) return true;
            NotEnoughMana?.Invoke(amount);
            return false;
        }
    }
}
