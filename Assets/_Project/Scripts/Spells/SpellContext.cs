using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>Data for one cast: who, which spell, from where and toward where.</summary>
    public readonly struct SpellCastContext
    {
        /// <summary>The player's caster. Null for casters that aren't the player (enemies, turrets).</summary>
        public readonly SpellCaster Caster;
        /// <summary>
        /// Root of whoever cast the spell (the mage, an enemy). Its colliders are never hit by the
        /// spell, and its <c>Allegiance</c> decides who counts as an ally.
        /// </summary>
        public readonly Transform CasterRoot;
        public readonly SpellDefinition Spell;
        /// <summary>Where the spell comes out (the mage's hand or staff).</summary>
        public readonly Vector3 Origin;
        /// <summary>Normalized direction from the origin to the aim point.</summary>
        public readonly Vector3 Direction;
        /// <summary>Point the camera is aiming at.</summary>
        public readonly Vector3 AimPoint;
        public readonly SpellStats Stats;

        public SpellCastContext(SpellCaster caster, SpellDefinition spell, Vector3 origin, Vector3 direction,
            Vector3 aimPoint, SpellStats stats)
            : this(caster, caster != null ? caster.transform : null, spell, origin, direction, aimPoint, stats)
        {
        }

        public SpellCastContext(SpellCaster caster, Transform casterRoot, SpellDefinition spell, Vector3 origin,
            Vector3 direction, Vector3 aimPoint, SpellStats stats)
        {
            Caster = caster;
            CasterRoot = casterRoot;
            Spell = spell;
            Origin = origin;
            Direction = direction;
            AimPoint = aimPoint;
            Stats = stats;
        }

        /// <summary>The caster's root object. Null if the caster was destroyed.</summary>
        public GameObject CasterObject => CasterRoot != null ? CasterRoot.gameObject : null;

        public SpellCastContext WithStats(SpellStats stats) =>
            new SpellCastContext(Caster, CasterRoot, Spell, Origin, Direction, AimPoint, stats);
    }

    /// <summary>Data for one impact: where the spell hit and what.</summary>
    public readonly struct SpellHitContext
    {
        public readonly SpellCastContext Cast;
        /// <summary>Collider hit (null if the spell ended without hitting anything).</summary>
        public readonly Collider Collider;
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        /// <summary>Spell travel direction at the moment of impact.</summary>
        public readonly Vector3 Direction;
        /// <summary>Projectile speed on impact (m/s). 0 if it isn't a projectile.</summary>
        public readonly float Speed;

        public SpellHitContext(SpellCastContext cast, Collider collider, Vector3 point, Vector3 normal,
            Vector3 direction, float speed)
        {
            Cast = cast;
            Collider = collider;
            Point = point;
            Normal = normal;
            Direction = direction;
            Speed = speed;
        }

        public SpellDefinition Spell => Cast.Spell;
        public SpellStats Stats => Cast.Stats;

        public Rigidbody Body => Collider != null ? Collider.attachedRigidbody : null;
    }
}
