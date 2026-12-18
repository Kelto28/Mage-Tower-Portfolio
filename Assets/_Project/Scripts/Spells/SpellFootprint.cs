using UnityEngine;

namespace MageTower.Spells
{
    public enum FootprintShape
    {
        /// <summary>A single impact point (projectiles).</summary>
        Point,
        /// <summary>A segment from the caster to where the spell stopped (beams).</summary>
        Line,
        /// <summary>A sector in front of the caster (cones).</summary>
        Cone
    }

    /// <summary>
    /// The area a cast covered, reported once per cast (or per channel tick) by the delivery through
    /// <see cref="SpellEffect.ApplyFootprint"/>. Lets an effect change with the spell's form: difficult
    /// terrain is a circle under a projectile, a strip along a beam and an imprint of a cone.
    /// </summary>
    public readonly struct SpellFootprint
    {
        public readonly FootprintShape Shape;
        /// <summary>Impact point, line start or cone apex.</summary>
        public readonly Vector3 Start;
        /// <summary>Line end; for a point, the point again; for a cone, the center of its far edge.</summary>
        public readonly Vector3 End;
        /// <summary>Normalized travel direction.</summary>
        public readonly Vector3 Direction;
        /// <summary>Cone half angle in degrees (0 for other shapes).</summary>
        public readonly float HalfAngle;

        private SpellFootprint(FootprintShape shape, Vector3 start, Vector3 end, Vector3 direction, float halfAngle)
        {
            Shape = shape;
            Start = start;
            End = end;
            Direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            HalfAngle = halfAngle;
        }

        public float Length => Vector3.Distance(Start, End);

        public static SpellFootprint Point(Vector3 point, Vector3 direction) =>
            new SpellFootprint(FootprintShape.Point, point, point, direction, 0f);

        public static SpellFootprint Line(Vector3 start, Vector3 end) =>
            new SpellFootprint(FootprintShape.Line, start, end, end - start, 0f);

        public static SpellFootprint Cone(Vector3 apex, Vector3 direction, float range, float halfAngle) =>
            new SpellFootprint(FootprintShape.Cone, apex, apex + direction.normalized * range, direction, halfAngle);
    }
}
