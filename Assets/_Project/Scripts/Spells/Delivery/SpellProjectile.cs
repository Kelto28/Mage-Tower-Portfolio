using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    // Projectile in flight. Moves each frame with a SphereCast (so it can't tunnel through
    // walls at speed), ignores the caster, its allies and triggers, and applies the spell's effects on hit.
    // Spawned by ProjectileDelivery; the prefab needs no collider or Rigidbody.
    public class SpellProjectile : MonoBehaviour
    {
        private readonly RaycastHit[] hitBuffer = new RaycastHit[16];

        private SpellCastContext cast;
        private ProjectileDelivery delivery;
        private Transform casterRoot;
        private Vector3 velocity;
        private float radius;
        private float maxDistance;
        private float traveled;
        private Vector3 spinAxis;
        private float spinAngle;
        private bool launched;
        private bool finished;

        public event System.Action<SpellHitContext> Impacted;

        public Vector3 Velocity => velocity;
        public SpellCastContext CastContext => cast;

        public void Launch(in SpellCastContext context, ProjectileDelivery source, Vector3 direction)
        {
            cast = context;
            delivery = source;
            casterRoot = context.CasterRoot;
            velocity = direction.normalized * (source.Speed * context.Stats.SpeedMultiplier);
            radius = source.Radius * context.Stats.SizeMultiplier;
            maxDistance = source.MaxDistance * context.Stats.RangeMultiplier;
            traveled = 0f;
            spinAxis = Random.onUnitSphere;
            spinAngle = 0f;
            launched = true;
            finished = false;

            if (!Mathf.Approximately(context.Stats.SizeMultiplier, 1f))
            {
                transform.localScale *= context.Stats.SizeMultiplier;
            }
        }

        private void Update()
        {
            if (!launched || finished) return;

            float dt = Time.deltaTime;
            if (delivery.GravityScale != 0f)
            {
                velocity += Physics.gravity * (delivery.GravityScale * dt);
            }

            Vector3 position = transform.position;
            Vector3 step = velocity * dt;
            float length = step.magnitude;
            if (length <= 0.0001f) return;
            Vector3 direction = step / length;

            bool hitSomething = TryFindHit(position, direction, length, out RaycastHit hit, out bool startedInside);
            float reach = hitSomething ? (startedInside ? 0f : hit.distance) : length;
            if (SpellBlockers.TryFind(position, direction, reach, radius, casterRoot, out ISpellBlocker blocker,
                    out SpellBlockPoint block))
            {
                HitBlocker(blocker, block, direction);
                return;
            }

            if (hitSomething)
            {
                Vector3 point = startedInside ? position : hit.point;
                Vector3 normal = startedInside ? -direction : hit.normal;
                // Park the projectile where it hit (sphere center, not the contact point).
                transform.position = startedInside ? position : position + direction * hit.distance;
                Impact(hit.collider, point, normal, direction);
                return;
            }

            Quaternion facing = Quaternion.LookRotation(direction, Vector3.up);
            if (delivery.SpinSpeed > 0f)
            {
                spinAngle = Mathf.Repeat(spinAngle + delivery.SpinSpeed * dt, 360f);
                facing *= Quaternion.AngleAxis(spinAngle, spinAxis);
            }
            transform.SetPositionAndRotation(position + step, facing);
            traveled += length;
            if (traveled >= maxDistance) Finish();
        }

        private bool TryFindHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit closest,
            out bool startedInside)
        {
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, hitBuffer, distance,
                delivery.HitMask, QueryTriggerInteraction.Ignore);

            closest = default;
            startedInside = false;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = hitBuffer[i];
                Collider other = candidate.collider;
                if (other == null || IsIgnored(other)) continue;
                if (candidate.distance < best)
                {
                    best = candidate.distance;
                    closest = candidate;
                    // distance 0 with point (0,0,0): the sphere was already inside the collider.
                    startedInside = candidate.distance <= 0f && candidate.point == Vector3.zero;
                }
            }
            return best < float.PositiveInfinity;
        }

        private bool IsIgnored(Collider other)
        {
            Transform t = other.transform;
            if (t.IsChildOf(transform)) return true;
            if (casterRoot == null) return false;
            // Allies are flown through, so an enemy's shot isn't wasted on the enemy in front of it.
            return t.IsChildOf(casterRoot) || Allegiance.AreAllies(casterRoot, t);
        }

        private void Impact(Collider other, Vector3 point, Vector3 normal, Vector3 direction)
        {
            var hit = new SpellHitContext(cast, other, point, normal, direction, velocity.magnitude);
            if (cast.Spell != null)
            {
                cast.Spell.ApplyEffects(hit);
                cast.Spell.ApplyFootprint(cast, SpellFootprint.Point(point, direction));
            }

            if (delivery.ImpactPrefab != null)
            {
                Quaternion rotation = Quaternion.LookRotation(normal.sqrMagnitude > 0.0001f ? normal : -direction);
                GameObject impact = Instantiate(delivery.ImpactPrefab, point, rotation);
                Destroy(impact, delivery.ImpactLifetime);
            }

            Impacted?.Invoke(hit);
            Finish();
        }

        private void HitBlocker(ISpellBlocker blocker, in SpellBlockPoint block, Vector3 direction)
        {
            var blocked = new SpellBlockEvent(cast, block.Point, block.Normal, direction,
                SpellBlockers.EstimateDamage(cast), canReflect: true);
            SpellBlockResult result = blocker.Block(blocked);

            if (result.Outcome == SpellBlockOutcome.Reflected)
            {
                Redirect(result.ReflectedCast, result.SpeedMultiplier);
                return;
            }

            // Absorbed: the impact visual plays on the shield, but no effects apply.
            if (delivery.ImpactPrefab != null)
            {
                GameObject impact = Instantiate(delivery.ImpactPrefab, block.Point, Quaternion.LookRotation(block.Normal));
                Destroy(impact, delivery.ImpactLifetime);
            }
            Finish();
        }

        // Keeps flying from the new context's origin, owned by its caster, with a fresh range.
        public void Redirect(in SpellCastContext context, float speedMultiplier = 1f)
        {
            cast = context;
            casterRoot = context.CasterRoot;
            velocity = context.Direction.normalized * (velocity.magnitude * speedMultiplier);
            traveled = 0f;
            transform.SetPositionAndRotation(context.Origin, Quaternion.LookRotation(context.Direction, Vector3.up));
        }

        private void Finish()
        {
            finished = true;

            // Trails are detached so they fade out instead of cutting off.
            foreach (TrailRenderer trail in GetComponentsInChildren<TrailRenderer>())
            {
                if (trail.gameObject == gameObject) continue;
                trail.transform.SetParent(null, true);
                trail.emitting = false;
                Destroy(trail.gameObject, trail.time + 0.1f);
            }

            Destroy(gameObject);
        }
    }
}
