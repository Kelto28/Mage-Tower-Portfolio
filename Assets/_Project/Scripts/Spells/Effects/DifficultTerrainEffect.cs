using System.Collections.Generic;
using UnityEngine;

namespace MageTower.Spells
{
    // Turns the ground the spell covered into difficult terrain for a while: a circle under a
    // projectile's impact, a strip along a beam from the mage to where it stopped, and an imprint
    // of a cone. Everything standing on it is slowed, the caster included (by design), but not
    // the caster's allies unless the effect affects allies.
    [CreateAssetMenu(fileName = "DifficultTerrainEffect", menuName = "Mage Tower/Spells/Effect: Difficult Terrain", order = 25)]
    public sealed class DifficultTerrainEffect : SpellEffect
    {
        private static readonly RaycastHit[] GroundHits = new RaycastHit[8];
        // Last zone per caster, so channeled spells don't stack a new zone on every tick.
        private static readonly Dictionary<GameObject, float> LastZoneTime = new Dictionary<GameObject, float>();

        [Header("Slow")]
        [Tooltip("Share of speed lost while standing on it (0.4 = 40 % slower).")]
        [Range(0f, 1f)]
        [SerializeField] private float slowFraction = 0.4f;
        [Tooltip("Seconds the terrain lasts.")]
        [Min(0.1f)]
        [SerializeField] private float duration = 4f;

        [Header("Shape")]
        [Tooltip("Radius of the circle a projectile leaves (m), before the size multiplier.")]
        [Min(0.1f)]
        [SerializeField] private float impactRadius = 3f;
        [Tooltip("Half the width of the strip a beam leaves (m), before the size multiplier.")]
        [Min(0.1f)]
        [SerializeField] private float lineHalfWidth = 0.9f;
        [Tooltip("Spacing of the ground samples along a beam (m). Smaller follows slopes better.")]
        [Min(0.25f)]
        [SerializeField] private float lineSampleSpacing = 1f;
        [Tooltip("Layers that count as ground. Triggers are ignored.")]
        [SerializeField] private LayerMask groundMask = ~0;
        [Tooltip("How far below the spell to look for ground (m). Parts of a beam higher than this leave nothing.")]
        [Min(0.5f)]
        [SerializeField] private float maxGroundDistance = 6f;
        [Tooltip("Minimum seconds between two zones from the same caster (channeled spells).")]
        [Min(0f)]
        [SerializeField] private float minInterval = 0.75f;

        [Header("Look")]
        [SerializeField] private Color tint = new Color(0.55f, 0.4f, 0.25f);
        [Tooltip("Material for the ground patch. Empty = a plain lit one in the tint color.")]
        [SerializeField] private Material terrainMaterial;

        public float SlowFraction => slowFraction;
        public float Duration => duration;

        // The terrain comes from the footprint; per-hit there's nothing extra to do.
        public override void Apply(in SpellHitContext hit) { }

        public override void ApplyFootprint(in SpellCastContext cast, in SpellFootprint footprint)
        {
            GameObject caster = cast.CasterObject;
            if (caster != null && minInterval > 0f)
            {
                if (LastZoneTime.TryGetValue(caster, out float last) && Time.time - last < minInterval) return;
            }

            Transform casterTransform = caster != null ? caster.transform : null;
            float size = cast.Stats.SizeMultiplier;
            DifficultTerrainZone.Shape shape;
            switch (footprint.Shape)
            {
                case FootprintShape.Line:
                    var points = new List<Vector3>();
                    float length = footprint.Length;
                    int samples = Mathf.Max(1, Mathf.CeilToInt(length / lineSampleSpacing));
                    for (int i = 0; i <= samples; i++)
                    {
                        Vector3 along = Vector3.Lerp(footprint.Start, footprint.End, i / (float)samples);
                        if (TryFindGround(along, casterTransform, out Vector3 ground)) points.Add(ground);
                        // Stop at the first gap: the strip only covers ground the beam actually passed over.
                        else if (points.Count > 0) break;
                    }
                    if (points.Count < 2) return;
                    shape = DifficultTerrainZone.Shape.Strip(points, lineHalfWidth * size);
                    break;

                case FootprintShape.Cone:
                    if (!TryFindGround(footprint.Start, casterTransform, out Vector3 apex)) return;
                    shape = DifficultTerrainZone.Shape.Sector(apex, footprint.Direction, footprint.Length, footprint.HalfAngle);
                    break;

                default:
                    if (!TryFindGround(footprint.Start, casterTransform, out Vector3 center)) return;
                    shape = DifficultTerrainZone.Shape.Disc(center, impactRadius * size);
                    break;
            }

            if (caster != null) LastZoneTime[caster] = Time.time;
            DifficultTerrainZone.Create(shape, slowFraction, duration, tint, terrainMaterial, casterTransform, AffectsAllies);
        }

        private bool TryFindGround(Vector3 point, Transform ignore, out Vector3 ground)
        {
            Vector3 start = point + Vector3.up * 0.5f;
            int count = Physics.RaycastNonAlloc(start, Vector3.down, GroundHits, maxGroundDistance + 0.5f, groundMask,
                QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            ground = point;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = GroundHits[i];
                if (hit.collider == null || (ignore != null && hit.collider.transform.IsChildOf(ignore))) continue;
                // Loose physics objects aren't ground.
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic) continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    ground = hit.point;
                }
            }
            return best < float.PositiveInfinity;
        }
    }
}
