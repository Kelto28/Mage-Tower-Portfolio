using UnityEngine;

namespace MageTower.Spells
{
    // Fires one or more solid projectiles that fly straight (or drop) and apply the spell's
    // effects to the first thing they touch.
    [CreateAssetMenu(fileName = "ProjectileDelivery", menuName = "Mage Tower/Spells/Delivery: Projectile", order = 10)]
    public sealed class ProjectileDelivery : SpellDelivery
    {
        [Header("Flight")]
        [Tooltip("Initial speed (m/s).")]
        [Min(0.1f)]
        [SerializeField] private float speed = 32f;
        [Tooltip("Max distance before it disappears (m).")]
        [Min(0.5f)]
        [SerializeField] private float maxDistance = 60f;
        [Tooltip("World gravity multiplier. 0 = flies straight.")]
        [SerializeField] private float gravityScale;
        [Tooltip("Projectile collision radius (m).")]
        [Min(0.01f)]
        [SerializeField] private float radius = 0.15f;
        [Tooltip("Layers the projectile hits. Triggers are always ignored.")]
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Count")]
        [Tooltip("Projectiles per cast.")]
        [Min(1)]
        [SerializeField] private int count = 1;
        [Tooltip("Total fan spread when there are several projectiles (degrees).")]
        [Range(0f, 90f)]
        [SerializeField] private float spreadAngle = 12f;

        [Header("Visual")]
        [Tooltip("Projectile prefab (visual only: the script handles collision). " +
                 "Empty = a sphere in the spell's color.")]
        [SerializeField] private GameObject projectilePrefab;
        [Tooltip("Prefab spawned at the impact point (particles, sound...). Optional.")]
        [SerializeField] private GameObject impactPrefab;
        [Tooltip("Seconds until the impact object is destroyed.")]
        [Min(0.1f)]
        [SerializeField] private float impactLifetime = 1.5f;

        public float Speed => speed;
        public float MaxDistance => maxDistance;
        public float GravityScale => gravityScale;
        public float Radius => radius;
        public LayerMask HitMask => hitMask;
        public GameObject ImpactPrefab => impactPrefab;
        public float ImpactLifetime => impactLifetime;

        public override float AimDistance => maxDistance;

        public override void Cast(in SpellCastContext context)
        {
            int total = Mathf.Max(1, count + context.Stats.ExtraProjectiles);
            Vector3 up = Mathf.Abs(Vector3.Dot(context.Direction, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;

            for (int i = 0; i < total; i++)
            {
                // Horizontal fan centered on the aim direction.
                float angle = total > 1 ? Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, i / (total - 1f)) : 0f;
                Vector3 direction = Quaternion.AngleAxis(angle, up) * context.Direction;
                SpawnProjectile(context, direction);
            }
        }

        private void SpawnProjectile(in SpellCastContext context, Vector3 direction)
        {
            Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up);
            GameObject instance = projectilePrefab != null
                ? Instantiate(projectilePrefab, context.Origin, rotation)
                : CreateFallbackVisual(context.Origin, rotation, context.Spell.Color);

            instance.name = $"Proyectil ({context.Spell.DisplayName})";
            if (!instance.TryGetComponent(out SpellProjectile projectile))
            {
                projectile = instance.AddComponent<SpellProjectile>();
            }
            projectile.Launch(context, this, direction);
        }

        private GameObject CreateFallbackVisual(Vector3 position, Quaternion rotation, Color color)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            // SpellProjectile handles collision with a SphereCast, so the collider is redundant.
            DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.transform.SetPositionAndRotation(position, rotation);
            sphere.transform.localScale = Vector3.one * (radius * 2f);
            var renderer = sphere.GetComponent<Renderer>();
            renderer.material.color = color;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return sphere;
        }

        private void OnValidate()
        {
            count = Mathf.Max(1, count);
        }
    }
}
