using System.Collections.Generic;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>
    /// Beam shape that bends towards the closest target (anything <see cref="IDamageable"/>)
    /// inside a cone around the aim direction. The beam leaves the hand along the aim direction
    /// and curves into the target (quadratic Bézier), then keeps going straight so it can still
    /// pierce what is behind. With no target in the cone it is a straight beam.
    /// </summary>
    [CreateAssetMenu(fileName = "HomingBeamPath", menuName = "Mage Tower/Spells/Beam Shape: Homing", order = 31)]
    public sealed class HomingBeamPath : BeamPathShaper
    {
        private static readonly Collider[] OverlapBuffer = new Collider[64];

        [Header("Targeting")]
        [Tooltip("Half-angle of the search cone around the aim direction (degrees).")]
        [Range(1f, 90f)]
        [SerializeField] private float searchAngle = 20f;
        [Tooltip("Layers searched for targets.")]
        [SerializeField] private LayerMask targetMask = ~0;

        [Header("Curve")]
        [Tooltip("How far along the aim direction the curve keeps going before bending (0-1 of the distance to the target). " +
                 "Higher = wider, lazier curve.")]
        [Range(0f, 1f)]
        [SerializeField] private float curveStrength = 0.5f;
        [Tooltip("Number of straight pieces used to draw and sweep the curve.")]
        [Range(2, 32)]
        [SerializeField] private int segments = 12;

        public override void BuildPath(in SpellCastContext context, float range, List<Vector3> points)
        {
            if (!TryFindTarget(context, range, out Vector3 target))
            {
                BuildStraight(context, range, points);
                return;
            }

            Vector3 start = context.Origin;
            float distance = Vector3.Distance(start, target);
            Vector3 control = start + context.Direction * (distance * curveStrength);

            points.Add(start);
            Vector3 previous = start;
            Vector3 last = start;
            float length = 0f;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 point = Bezier(start, control, target, t);
                length += Vector3.Distance(previous, point);
                points.Add(point);
                last = previous;
                previous = point;
            }

            // Keep going past the target in the direction the curve was heading.
            float remaining = range - length;
            if (remaining > 0.01f)
            {
                Vector3 tangent = (previous - last).normalized;
                if (tangent.sqrMagnitude < 0.0001f) tangent = context.Direction;
                points.Add(previous + tangent * remaining);
            }
        }

        private bool TryFindTarget(in SpellCastContext context, float range, out Vector3 target)
        {
            target = default;
            Transform caster = context.Caster != null ? context.Caster.transform : null;
            int count = Physics.OverlapSphereNonAlloc(context.Origin, range, OverlapBuffer, targetMask,
                QueryTriggerInteraction.Ignore);

            float cosLimit = Mathf.Cos(searchAngle * Mathf.Deg2Rad);
            float bestScore = float.NegativeInfinity;
            IDamageable best = null;
            for (int i = 0; i < count; i++)
            {
                Collider candidate = OverlapBuffer[i];
                if (candidate == null) continue;
                if (caster != null && candidate.transform.IsChildOf(caster)) continue;

                var damageable = candidate.GetComponentInParent<IDamageable>();
                if (damageable == null || damageable.IsDead || damageable == best) continue;

                Vector3 centre = candidate.bounds.center;
                Vector3 toTarget = centre - context.Origin;
                float distance = toTarget.magnitude;
                if (distance < 0.01f) continue;

                float cos = Vector3.Dot(toTarget / distance, context.Direction);
                if (cos < cosLimit) continue;

                // Prefer what is closest to the crosshair, then what is nearer.
                float score = cos - distance / range * 0.1f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = damageable;
                    target = centre;
                }
            }
            return best != null;
        }

        private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }
    }
}
