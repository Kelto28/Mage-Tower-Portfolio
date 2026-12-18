using System.Collections.Generic;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>
    /// Active spell blockers. Projectiles and beams call <see cref="TryFind"/> for every step of
    /// their travel; a blocker closer than the physics hit wins.
    /// </summary>
    public static class SpellBlockers
    {
        private static readonly List<ISpellBlocker> Active = new List<ISpellBlocker>();

        // With domain reload off, the list would survive between play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Active.Clear();

        public static int Count => Active.Count;

        public static void Register(ISpellBlocker blocker)
        {
            if (blocker != null && !Active.Contains(blocker)) Active.Add(blocker);
        }

        public static void Unregister(ISpellBlocker blocker) => Active.Remove(blocker);

        /// <summary>
        /// Closest blocker along the sweep, skipping those held by <paramref name="caster"/> (so
        /// your own spells leave through your shield).
        /// </summary>
        public static bool TryFind(Vector3 origin, Vector3 direction, float distance, float radius, Transform caster,
            out ISpellBlocker blocker, out SpellBlockPoint point)
        {
            blocker = null;
            point = default;
            float best = float.PositiveInfinity;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                ISpellBlocker candidate = Active[i];
                // A destroyed MonoBehaviour that forgot to unregister.
                if (candidate == null || (candidate is Object unityObject && unityObject == null))
                {
                    Active.RemoveAt(i);
                    continue;
                }

                Transform owner = candidate.Owner;
                if (caster != null && owner != null && (caster == owner || caster.IsChildOf(owner))) continue;

                if (candidate.TryIntersect(origin, direction, distance, radius, out SpellBlockPoint hit) &&
                    hit.Distance < best)
                {
                    best = hit.Distance;
                    blocker = candidate;
                    point = hit;
                }
            }
            return blocker != null;
        }

        /// <summary>Damage a hit from this cast would deal: the sum of its damage effects.</summary>
        public static float EstimateDamage(in SpellCastContext cast)
        {
            if (cast.Spell == null) return 0f;
            float total = 0f;
            IReadOnlyList<SpellEffect> effects = cast.Spell.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i] is DamageEffect damage) total += damage.Damage;
            }
            return total * cast.Stats.DamageMultiplier;
        }

        /// <summary>
        /// Sphere sweep against a spherical cap: a sphere of <paramref name="shieldRadius"/> around
        /// <paramref name="center"/>, kept only within <paramref name="arcAngle"/> degrees of
        /// <paramref name="facing"/>. A sweep that starts inside the sphere is never blocked: that's
        /// the owner's own side of the shield.
        /// </summary>
        public static bool IntersectArc(Vector3 center, float shieldRadius, Vector3 facing, float arcAngle,
            Vector3 origin, Vector3 direction, float distance, float sweepRadius, out SpellBlockPoint point)
        {
            point = default;
            float r = shieldRadius + Mathf.Max(0f, sweepRadius);
            Vector3 toOrigin = origin - center;
            float c = toOrigin.sqrMagnitude - r * r;
            if (c <= 0f) return false;

            float b = Vector3.Dot(toOrigin, direction);
            if (b >= 0f) return false; // Moving away from the sphere.

            float discriminant = b * b - c;
            if (discriminant < 0f) return false;

            float t = -b - Mathf.Sqrt(discriminant);
            if (t < 0f || t > distance) return false;

            Vector3 sweepCenter = origin + direction * t;
            Vector3 normal = (sweepCenter - center) / r;
            if (facing.sqrMagnitude > 0.0001f && Vector3.Angle(facing, normal) > arcAngle * 0.5f) return false;

            point = new SpellBlockPoint(t, center + normal * shieldRadius, normal);
            return true;
        }
    }
}
