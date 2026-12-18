using System.Collections.Generic;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    // Explodes at the impact point: damages and pushes everything around it, not only what was hit.
    [CreateAssetMenu(fileName = "AreaBurstEffect", menuName = "Mage Tower/Spells/Effect: Area Burst", order = 23)]
    public sealed class AreaBurstEffect : SpellEffect
    {
        private static readonly Collider[] OverlapBuffer = new Collider[64];
        private static readonly HashSet<Object> AlreadyHit = new HashSet<Object>();
        // Last burst time per caster, so channeled spells don't explode on every tick.
        private static readonly Dictionary<GameObject, float> LastBurstTime = new Dictionary<GameObject, float>();

        [Header("Area")]
        [Tooltip("Explosion radius (m), before the size multiplier.")]
        [Min(0.1f)]
        [SerializeField] private float radius = 3f;
        [Tooltip("Layers the explosion reaches. Triggers are ignored.")]
        [SerializeField] private LayerMask hitMask = ~0;
        [Tooltip("Also damage the object that was hit directly (it already took the spell's own damage).")]
        [SerializeField] private bool includeDirectTarget;

        [Header("Strength")]
        [Tooltip("Damage at the center (before multipliers). It fades to half at the edge.")]
        [Min(0f)]
        [SerializeField] private float damage = 10f;
        [Tooltip("Outward impulse on rigidbodies (N·s).")]
        [Min(0f)]
        [SerializeField] private float impulse = 4f;
        [Tooltip("Minimum seconds between two bursts from the same caster. Keeps channeled spells " +
                 "from exploding on every tick.")]
        [Min(0f)]
        [SerializeField] private float minInterval = 0.35f;

        [Header("Visual")]
        [Tooltip("Prefab spawned at the center (particles, sound...). Empty = a quick sphere in the spell's color.")]
        [SerializeField] private GameObject burstPrefab;
        [Tooltip("Seconds until the burst object is destroyed.")]
        [Min(0.1f)]
        [SerializeField] private float burstLifetime = 1f;

        public float Radius => radius;
        public float Damage => damage;

        public override void Apply(in SpellHitContext hit)
        {
            GameObject casterObject = hit.Cast.CasterObject;
            if (minInterval > 0f && casterObject != null)
            {
                if (LastBurstTime.TryGetValue(casterObject, out float last) && Time.time - last < minInterval) return;
                LastBurstTime[casterObject] = Time.time;
            }

            float size = radius * hit.Stats.SizeMultiplier;
            DamageType type = hit.Spell != null ? hit.Spell.DamageType : DamageType.None;

            AlreadyHit.Clear();
            if (!includeDirectTarget && hit.Collider != null)
            {
                var direct = hit.Collider.GetComponentInParent<IDamageable>() as Component;
                AlreadyHit.Add(direct != null ? direct : (Object)hit.Collider);
            }

            int count = Physics.OverlapSphereNonAlloc(hit.Point, size, OverlapBuffer, hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = OverlapBuffer[i];
                if (other == null || ShouldSkip(hit.Cast, other.transform)) continue;

                Vector3 closest = other.bounds.ClosestPoint(hit.Point);
                float falloff = 1f - 0.5f * Mathf.Clamp01(Vector3.Distance(hit.Point, closest) / size);

                var entity = other.GetComponentInParent<IDamageable>();
                if (entity is Component component && AlreadyHit.Add(component))
                {
                    entity.TakeDamage(damage * hit.Stats.DamageMultiplier * falloff, ignoreInvulnerability: false, type);
                }

                Rigidbody body = other.attachedRigidbody;
                if (body != null && !body.isKinematic && AlreadyHit.Add(body))
                {
                    Vector3 away = body.worldCenterOfMass - hit.Point;
                    away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.up;
                    body.AddForce((away + Vector3.up * 0.3f).normalized * (impulse * hit.Stats.ForceMultiplier * falloff),
                        ForceMode.Impulse);
                }
            }

            SpawnVisual(hit.Point, size, hit.Spell != null ? hit.Spell.Color : Color.white);
        }

        private void SpawnVisual(Vector3 center, float size, Color color)
        {
            if (burstPrefab != null)
            {
                Destroy(Instantiate(burstPrefab, center, Quaternion.identity), burstLifetime);
                return;
            }

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Burst";
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.position = center;
            var renderer = sphere.GetComponent<Renderer>();
            renderer.material.color = color;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sphere.AddComponent<BurstFlash>().Play(size * 2f, 0.18f);
        }
    }
}
