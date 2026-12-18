using System.Collections.Generic;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>
    /// A beam that hits instantly along its whole length: a sphere is swept along the beam's
    /// centre line (straight, or the shape given by a <see cref="BeamPathShaper"/>) and the
    /// spell's effects are applied to everything it touches, in order.
    ///
    /// - Entities (anything <see cref="IDamageable"/>) are pierced, up to <c>pierceCount</c>
    ///   of them, with less damage for each one pierced.
    /// - Anything else (walls, crates) stops the beam, but still gets the effects (knockback).
    /// - Instant spells flash the beam once. Channelled spells keep it on while the button is held
    ///   and apply the effects every <c>tickInterval</c> seconds.
    ///
    /// The beam's width uses the size multiplier, its range the range multiplier and its piercing
    /// adds <see cref="SpellStats.ExtraPierce"/>, so upgrades work without touching this class.
    /// </summary>
    [CreateAssetMenu(fileName = "BeamDelivery", menuName = "Mage Tower/Spells/Delivery: Beam", order = 11)]
    public sealed class BeamDelivery : SpellDelivery
    {
        private static readonly RaycastHit[] CastBuffer = new RaycastHit[32];
        private static readonly List<RaycastHit> SortedHits = new List<RaycastHit>(32);
        private static readonly List<Vector3> RawPath = new List<Vector3>(34);
        private static readonly HashSet<Object> AlreadyHit = new HashSet<Object>();
        private static readonly System.Comparison<RaycastHit> ByDistance = (a, b) => a.distance.CompareTo(b.distance);

        [Header("Beam")]
        [Tooltip("Maximum length of the beam (m).")]
        [Min(0.5f)]
        [SerializeField] private float range = 40f;
        [Tooltip("Collision radius of the beam (m). Thicker beams are easier to land.")]
        [Min(0.01f)]
        [SerializeField] private float radius = 0.12f;
        [Tooltip("Layers the beam can hit. Triggers are always ignored.")]
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Piercing")]
        [Tooltip("How many entities (damageable objects) the beam goes through before stopping. " +
                 "0 = stops at the first one. Walls and other objects always stop it.")]
        [Min(0)]
        [SerializeField] private int pierceCount = 2;
        [Tooltip("Damage lost for each entity already pierced (0.25 = the second target takes 75 %, the third 56 %...).")]
        [Range(0f, 1f)]
        [SerializeField] private float damageFalloffPerPierce = 0.25f;

        [Header("Shape")]
        [Tooltip("Optional shape of the beam (e.g. homing). Empty = straight line.")]
        [SerializeField] private BeamPathShaper pathShaper;

        [Header("Channel")]
        [Tooltip("When the spell is channelled: seconds between two applications of the effects.")]
        [Min(0.02f)]
        [SerializeField] private float tickInterval = 0.1f;

        [Header("Visual")]
        [Tooltip("Beam prefab with a BeamVisual (LineRenderer + optional end particles). " +
                 "Empty = a plain line in the spell's colour.")]
        [SerializeField] private GameObject beamPrefab;
        [Tooltip("Visible width of the beam (m), before the size multiplier.")]
        [Min(0.005f)]
        [SerializeField] private float visualWidth = 0.18f;
        [Tooltip("How long an instant beam stays visible (s).")]
        [Min(0.02f)]
        [SerializeField] private float flashDuration = 0.12f;
        [Tooltip("Prefab spawned at every hit of an instant beam (particles, sound...). Optional.")]
        [SerializeField] private GameObject impactPrefab;
        [Tooltip("Seconds until the impact object is destroyed.")]
        [Min(0.1f)]
        [SerializeField] private float impactLifetime = 1.5f;

        public float Range => range;
        public float Radius => radius;
        public int PierceCount => pierceCount;
        public BeamPathShaper PathShaper => pathShaper;

        public override float AimDistance => range;
        public override bool SupportsChannel => true;

        public override void Cast(in SpellCastContext context)
        {
            var path = new List<Vector3>(RawPath.Capacity);
            BeamTrace trace = Trace(context, path, applyEffects: true, spawnImpacts: true);
            if (context.Spell != null) context.Spell.ApplyFootprint(context, SpellFootprint.Line(context.Origin, trace.EndPoint));

            BeamVisual visual = CreateVisual(context);
            visual.Show(path, trace, visualWidth * context.Stats.SizeMultiplier);
            visual.FadeOut(flashDuration);
        }

        public override SpellChannel BeginChannel(in SpellCastContext context) => new BeamChannel(this, context);

        // Trace

        /// <summary>Where a beam ended this frame.</summary>
        public readonly struct BeamTrace
        {
            public readonly Vector3 EndPoint;
            public readonly Vector3 EndNormal;
            /// <summary>True if something stopped the beam before its full range.</summary>
            public readonly bool Blocked;
            /// <summary>Number of objects hit (pierced or blocking).</summary>
            public readonly int HitCount;

            public BeamTrace(Vector3 endPoint, Vector3 endNormal, bool blocked, int hitCount)
            {
                EndPoint = endPoint;
                EndNormal = endNormal;
                Blocked = blocked;
                HitCount = hitCount;
            }
        }

        /// <summary>
        /// Sweeps the beam and, if <paramref name="applyEffects"/>, applies the spell's effects to what
        /// it touches. <paramref name="visiblePath"/> receives the centre line cut where the beam stopped.
        /// </summary>
        public BeamTrace Trace(in SpellCastContext context, List<Vector3> visiblePath, bool applyEffects, bool spawnImpacts)
        {
            float length = range * context.Stats.RangeMultiplier;
            float sweepRadius = radius * context.Stats.SizeMultiplier;
            int maxPierce = Mathf.Max(0, pierceCount + context.Stats.ExtraPierce);
            Transform caster = context.CasterRoot;

            RawPath.Clear();
            if (pathShaper != null) pathShaper.BuildPath(context, length, RawPath);
            if (RawPath.Count < 2)
            {
                RawPath.Clear();
                BeamPathShaper.BuildStraight(context, length, RawPath);
            }

            visiblePath.Clear();
            visiblePath.Add(RawPath[0]);
            AlreadyHit.Clear();
            int hitCount = 0;
            int pierced = 0;
            Vector3 lastDirection = context.Direction;

            for (int s = 0; s < RawPath.Count - 1; s++)
            {
                Vector3 a = RawPath[s];
                Vector3 toB = RawPath[s + 1] - a;
                float segmentLength = toB.magnitude;
                if (segmentLength < 0.0001f) continue;
                Vector3 direction = toB / segmentLength;
                lastDirection = direction;

                // A shield on this segment cuts the beam there; only what's in front of it gets hit.
                bool shielded = SpellBlockers.TryFind(a, direction, segmentLength, sweepRadius, caster,
                    out ISpellBlocker blocker, out SpellBlockPoint block);

                int count = Physics.SphereCastNonAlloc(a, sweepRadius, direction, CastBuffer, segmentLength,
                    hitMask, QueryTriggerInteraction.Ignore);
                SortedHits.Clear();
                for (int i = 0; i < count; i++) SortedHits.Add(CastBuffer[i]);
                SortedHits.Sort(ByDistance);

                for (int i = 0; i < SortedHits.Count; i++)
                {
                    RaycastHit hit = SortedHits[i];
                    if (shielded && hit.distance >= block.Distance) break;
                    Collider other = hit.collider;
                    if (other == null) continue;
                    if (caster != null && other.transform.IsChildOf(caster)) continue;

                    // One application per object per trace, even if it has several colliders or
                    // spans two segments of a curved beam.
                    var entity = other.GetComponentInParent<IDamageable>() as Component;
                    Object key = entity != null ? entity : other.attachedRigidbody != null ? other.attachedRigidbody : (Object)other;
                    if (!AlreadyHit.Add(key)) continue;

                    // Distance 0 with point (0,0,0): the sweep started inside this collider.
                    bool startedInside = hit.distance <= 0f && hit.point == Vector3.zero;
                    Vector3 point = startedInside ? a : hit.point;
                    Vector3 normal = startedInside ? -direction : hit.normal;

                    if (applyEffects) ApplyHit(context, other, point, normal, direction, hitCount, spawnImpacts);
                    hitCount++;

                    if (entity == null || pierced >= maxPierce)
                    {
                        Vector3 end = a + direction * hit.distance;
                        visiblePath.Add(end);
                        return new BeamTrace(end, normal, true, hitCount);
                    }
                    pierced++;
                }

                if (shielded)
                {
                    if (applyEffects)
                    {
                        blocker.Block(new SpellBlockEvent(context, block.Point, block.Normal, direction,
                            SpellBlockers.EstimateDamage(context), canReflect: false));
                    }
                    Vector3 end = a + direction * block.Distance;
                    visiblePath.Add(end);
                    return new BeamTrace(end, block.Normal, true, hitCount);
                }

                visiblePath.Add(RawPath[s + 1]);
            }

            return new BeamTrace(visiblePath[visiblePath.Count - 1], -lastDirection, false, hitCount);
        }

        private void ApplyHit(in SpellCastContext context, Collider other, Vector3 point, Vector3 normal,
            Vector3 direction, int hitIndex, bool spawnImpact)
        {
            SpellCastContext hitCast = context;
            if (hitIndex > 0 && damageFalloffPerPierce > 0f)
            {
                SpellStats stats = context.Stats;
                stats.DamageMultiplier *= Mathf.Pow(1f - damageFalloffPerPierce, hitIndex);
                hitCast = context.WithStats(stats);
            }

            var hit = new SpellHitContext(hitCast, other, point, normal, direction, 0f);
            if (context.Spell != null) context.Spell.ApplyEffects(hit);

            if (spawnImpact && impactPrefab != null)
            {
                GameObject impact = Instantiate(impactPrefab, point, Quaternion.LookRotation(normal));
                Destroy(impact, impactLifetime);
            }
        }

        // Visual

        private BeamVisual CreateVisual(in SpellCastContext context)
        {
            GameObject instance = beamPrefab != null
                ? Instantiate(beamPrefab, context.Origin, Quaternion.identity)
                : new GameObject();
            instance.name = $"Beam ({context.Spell.DisplayName})";

            if (!instance.TryGetComponent(out BeamVisual visual))
            {
                visual = instance.AddComponent<BeamVisual>();
            }
            visual.Initialize(context.Spell.Color);
            return visual;
        }

        /// <summary>A beam held on while the cast button is pressed.</summary>
        private sealed class BeamChannel : SpellChannel
        {
            private readonly BeamDelivery delivery;
            private readonly BeamVisual visual;
            private readonly List<Vector3> path = new List<Vector3>(34);
            private float nextTick;

            public BeamChannel(BeamDelivery delivery, in SpellCastContext context)
            {
                this.delivery = delivery;
                visual = delivery.CreateVisual(context);
                nextTick = 0f; // The first tick lands on the press itself.
            }

            public override bool Tick(in SpellCastContext context, float deltaTime)
            {
                if (visual == null) return false;

                nextTick -= deltaTime;
                bool apply = nextTick <= 0f;
                if (apply) nextTick = Mathf.Max(0f, nextTick) + delivery.tickInterval;

                BeamTrace trace = delivery.Trace(context, path, apply, spawnImpacts: false);
                if (apply && context.Spell != null)
                {
                    context.Spell.ApplyFootprint(context, SpellFootprint.Line(context.Origin, trace.EndPoint));
                }
                visual.Show(path, trace, delivery.visualWidth * context.Stats.SizeMultiplier);
                return true;
            }

            public override void End()
            {
                if (visual != null) visual.FadeOut(0.08f);
            }
        }
    }
}
