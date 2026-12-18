using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>
    /// Something that stops spells in flight (the mage's shield, later enemy shields or barriers).
    /// Blockers aren't colliders: they register with <see cref="SpellBlockers"/> and projectiles and
    /// beams ask it before trusting their physics hit, so a blocker can cover only an arc and never
    /// pushes the character controller around.
    /// </summary>
    public interface ISpellBlocker
    {
        /// <summary>Root of whoever holds the blocker. Spells cast by this owner pass through.</summary>
        Transform Owner { get; }

        /// <summary>
        /// Sweeps a sphere of <paramref name="radius"/> from <paramref name="origin"/> along
        /// <paramref name="direction"/> (normalized) for <paramref name="distance"/> meters.
        /// Returns false while the blocker is down or the sweep misses it.
        /// </summary>
        bool TryIntersect(Vector3 origin, Vector3 direction, float distance, float radius, out SpellBlockPoint point);

        /// <summary>Called once per blocked projectile, or once per beam tick that applies effects.</summary>
        SpellBlockResult Block(in SpellBlockEvent blocked);
    }

    public readonly struct SpellBlockPoint
    {
        /// <summary>Distance along the sweep to the contact.</summary>
        public readonly float Distance;
        public readonly Vector3 Point;
        /// <summary>Points out of the blocker, toward the incoming spell.</summary>
        public readonly Vector3 Normal;

        public SpellBlockPoint(float distance, Vector3 point, Vector3 normal)
        {
            Distance = distance;
            Point = point;
            Normal = normal;
        }
    }

    public readonly struct SpellBlockEvent
    {
        public readonly SpellCastContext Cast;
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        /// <summary>Travel direction of the spell when it was stopped.</summary>
        public readonly Vector3 Direction;
        /// <summary>Damage the spell would have dealt (see <see cref="SpellBlockers.EstimateDamage"/>).</summary>
        public readonly float Damage;
        /// <summary>Only projectiles can be sent back; beams just stop.</summary>
        public readonly bool CanReflect;

        public SpellBlockEvent(SpellCastContext cast, Vector3 point, Vector3 normal, Vector3 direction, float damage,
            bool canReflect)
        {
            Cast = cast;
            Point = point;
            Normal = normal;
            Direction = direction;
            Damage = damage;
            CanReflect = canReflect;
        }
    }

    public enum SpellBlockOutcome
    {
        /// <summary>The spell is stopped and its effects don't apply.</summary>
        Absorbed,
        /// <summary>The projectile keeps flying with <see cref="SpellBlockResult.ReflectedCast"/>.</summary>
        Reflected
    }

    public readonly struct SpellBlockResult
    {
        public readonly SpellBlockOutcome Outcome;
        /// <summary>New owner, origin and direction for a reflected projectile.</summary>
        public readonly SpellCastContext ReflectedCast;
        /// <summary>Speed multiplier for the reflected projectile.</summary>
        public readonly float SpeedMultiplier;

        private SpellBlockResult(SpellBlockOutcome outcome, SpellCastContext reflectedCast, float speedMultiplier)
        {
            Outcome = outcome;
            ReflectedCast = reflectedCast;
            SpeedMultiplier = speedMultiplier;
        }

        public static SpellBlockResult Absorbed => new SpellBlockResult(SpellBlockOutcome.Absorbed, default, 1f);

        public static SpellBlockResult Reflect(in SpellCastContext cast, float speedMultiplier = 1f) =>
            new SpellBlockResult(SpellBlockOutcome.Reflected, cast, speedMultiplier);
    }
}
