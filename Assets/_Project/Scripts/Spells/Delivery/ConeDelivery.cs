using System.Collections.Generic;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    // A short-range cone in front of the mage (a flamethrower, a gust): every entity or loose
    // rigidbody inside it, with nothing in between, gets the spell's effects. Instant casts hit
    // once; channeled casts hit every tickInterval while the button is held.
    [CreateAssetMenu(fileName = "ConeDelivery", menuName = "Mage Tower/Spells/Delivery: Cone", order = 12)]
    public sealed class ConeDelivery : SpellDelivery
    {
        private static readonly Collider[] OverlapBuffer = new Collider[64];
        private static readonly RaycastHit[] RayBuffer = new RaycastHit[16];
        private static readonly HashSet<Object> AlreadyHit = new HashSet<Object>();

        [Header("Cone")]
        [Tooltip("Cone length (m), before the range multiplier.")]
        [Min(0.5f)]
        [SerializeField] private float range = 6f;
        [Tooltip("Half of the cone's opening (degrees), before the size multiplier.")]
        [Range(5f, 80f)]
        [SerializeField] private float halfAngle = 40f;
        [Tooltip("Layers the cone can hit. Triggers are always ignored.")]
        [SerializeField] private LayerMask hitMask = ~0;
        [Tooltip("Walls and other objects shield what's behind them.")]
        [SerializeField] private bool requireLineOfSight = true;

        [Header("Channel")]
        [Tooltip("When the spell is channeled: seconds between two applications of the effects.")]
        [Min(0.02f)]
        [SerializeField] private float tickInterval = 0.15f;

        [Header("Visual")]
        [Tooltip("Prefab with a ConeVisual. Empty = plain lines in the spell's color.")]
        [SerializeField] private GameObject conePrefab;
        [Tooltip("How long an instant cone stays visible (s).")]
        [Min(0.02f)]
        [SerializeField] private float flashDuration = 0.15f;

        public float Range => range;
        public float HalfAngle => halfAngle;

        // The aim point only gives the direction; the cone itself is short.
        public override float AimDistance => Mathf.Max(range, 30f);
        public override bool SupportsChannel => true;

        public override void Cast(in SpellCastContext context)
        {
            Sweep(context);
            ConeVisual visual = CreateVisual(context);
            visual.Show(context.Origin, context.Direction, ScaledRange(context), ScaledHalfAngle(context));
            visual.FadeOut(flashDuration);
        }

        public override SpellChannel BeginChannel(in SpellCastContext context) => new ConeChannel(this, context);

        private float ScaledRange(in SpellCastContext context) => range * context.Stats.RangeMultiplier;

        private float ScaledHalfAngle(in SpellCastContext context) =>
            Mathf.Clamp(halfAngle * context.Stats.SizeMultiplier, 1f, 85f);

        // Applies the effects to everything inside the cone. Returns how many objects were hit.
        public int Sweep(in SpellCastContext context)
        {
            float length = ScaledRange(context);
            float maxAngle = ScaledHalfAngle(context);
            Vector3 origin = context.Origin;
            Vector3 direction = context.Direction;
            Transform caster = context.CasterRoot;

            AlreadyHit.Clear();
            int hits = 0;
            ISpellBlocker shield = null;
            SpellBlockPoint shieldPoint = default;
            int count = Physics.OverlapSphereNonAlloc(origin, length, OverlapBuffer, hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = OverlapBuffer[i];
                if (other == null || (caster != null && other.transform.IsChildOf(caster))) continue;

                // Only things a spell can affect: entities and loose rigidbodies (not the floor).
                var entity = other.GetComponentInParent<IDamageable>() as Component;
                Rigidbody body = other.attachedRigidbody;
                if (entity == null && (body == null || body.isKinematic)) continue;

                Object key = entity != null ? entity : body;
                if (AlreadyHit.Contains(key)) continue;

                // Point of the collider closest to the cone's axis, at the collider's depth.
                Bounds bounds = other.bounds;
                float depth = Mathf.Clamp(Vector3.Dot(bounds.center - origin, direction), 0f, length);
                Vector3 point = bounds.ClosestPoint(origin + direction * depth);
                Vector3 toPoint = point - origin;
                float distance = toPoint.magnitude;
                if (distance > length) continue;
                Vector3 hitDirection = distance > 0.001f ? toPoint / distance : direction;
                if (distance > 0.001f && Vector3.Angle(direction, hitDirection) > maxAngle) continue;
                if (requireLineOfSight && IsBlocked(origin, hitDirection, distance, other, key, caster)) continue;

                // A shield between the caster and this target protects it.
                if (SpellBlockers.TryFind(origin, hitDirection, distance, 0f, caster, out ISpellBlocker blocker,
                        out SpellBlockPoint block))
                {
                    if (shield == null)
                    {
                        shield = blocker;
                        shieldPoint = block;
                    }
                    continue;
                }

                AlreadyHit.Add(key);
                hits++;
                var hit = new SpellHitContext(context, other, point, -hitDirection, hitDirection, 0f);
                if (context.Spell != null) context.Spell.ApplyEffects(hit);
            }
            // Once per sweep, so a shield isn't charged for every collider behind it.
            if (shield != null)
            {
                shield.Block(new SpellBlockEvent(context, shieldPoint.Point, shieldPoint.Normal, direction,
                    SpellBlockers.EstimateDamage(context), canReflect: false));
            }
            if (context.Spell != null) context.Spell.ApplyFootprint(context, SpellFootprint.Cone(origin, direction, length, maxAngle));
            return hits;
        }

        private bool IsBlocked(Vector3 origin, Vector3 direction, float distance, Collider target, Object targetKey,
            Transform caster)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, RayBuffer, Mathf.Max(0f, distance - 0.05f), hitMask,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = RayBuffer[i].collider;
                if (other == null || other == target) continue;
                if (caster != null && other.transform.IsChildOf(caster)) continue;

                // Another collider of the same object doesn't block it.
                var entity = other.GetComponentInParent<IDamageable>() as Component;
                if (entity != null && entity == targetKey) continue;
                if (other.attachedRigidbody != null && other.attachedRigidbody == targetKey) continue;
                return true;
            }
            return false;
        }

        private ConeVisual CreateVisual(in SpellCastContext context)
        {
            GameObject instance = conePrefab != null
                ? Instantiate(conePrefab, context.Origin, Quaternion.identity)
                : new GameObject();
            instance.name = $"Cone ({context.Spell.DisplayName})";

            if (!instance.TryGetComponent(out ConeVisual visual))
            {
                visual = instance.AddComponent<ConeVisual>();
            }
            visual.Initialize(context.Spell.Color);
            return visual;
        }

        private sealed class ConeChannel : SpellChannel
        {
            private readonly ConeDelivery delivery;
            private readonly ConeVisual visual;
            private float nextTick;

            public ConeChannel(ConeDelivery delivery, in SpellCastContext context)
            {
                this.delivery = delivery;
                visual = delivery.CreateVisual(context);
                nextTick = 0f; // The first tick lands on the press itself.
            }

            public override bool Tick(in SpellCastContext context, float deltaTime)
            {
                if (visual == null) return false;

                nextTick -= deltaTime;
                if (nextTick <= 0f)
                {
                    nextTick = Mathf.Max(0f, nextTick) + delivery.tickInterval;
                    delivery.Sweep(context);
                }

                visual.Show(context.Origin, context.Direction, delivery.ScaledRange(context), delivery.ScaledHalfAngle(context));
                return true;
            }

            public override void End()
            {
                if (visual != null) visual.FadeOut(0.12f);
            }
        }
    }
}
