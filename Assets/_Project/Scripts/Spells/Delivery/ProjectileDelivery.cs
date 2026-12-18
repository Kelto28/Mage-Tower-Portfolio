using UnityEngine;

namespace MageTower.Spells
{
    // Fires one or more solid projectiles that fly straight (or drop) and apply the spell's
    // effects to the first thing they touch.
    public enum ProjectileShape
    {
        Sphere,
        Lance,
        Rock,
    }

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
        [Tooltip("With gravity, pick each launch angle so the projectile lands on the crosshair (artillery). " +
                 "Out of reach it launches at 45°, the longest throw. Off = Upward Angle is used.")]
        [SerializeField] private bool ballisticAim;
        [Tooltip("Degrees the launch is tilted above the aim, so dropping projectiles arc onto the crosshair. " +
                 "Ignored while Ballistic Aim solves the angle.")]
        [Range(0f, 45f)]
        [SerializeField] private float upwardAngle;
        [Tooltip("Random extra tilt per projectile (+/- degrees), so a volley doesn't land in one line.")]
        [Range(0f, 15f)]
        [SerializeField] private float upwardJitter;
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
                 "Empty = a built-in shape in the spell's color.")]
        [SerializeField] private GameObject projectilePrefab;
        [Tooltip("Built-in shape when there's no prefab: Sphere, Lance (an ice spike pointing where it flies) " +
                 "or Rock (a rough block, best with Spin).")]
        [SerializeField] private ProjectileShape fallbackShape = ProjectileShape.Sphere;
        [Tooltip("Lance length as a multiple of the projectile's diameter.")]
        [Min(1f)]
        [SerializeField] private float lanceLength = 4f;
        [Tooltip("Seconds the built-in shape's trail lasts. 0 = no trail.")]
        [Min(0f)]
        [SerializeField] private float trailTime;
        [Tooltip("Tumble speed in flight (degrees per second) around a random axis. 0 = no spin.")]
        [Min(0f)]
        [SerializeField] private float spinSpeed;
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
        public bool BallisticAim => ballisticAim;
        public float SpinSpeed => spinSpeed;
        public GameObject ImpactPrefab => impactPrefab;
        public float ImpactLifetime => impactLifetime;

        public override float AimDistance => maxDistance;

        public override void Cast(in SpellCastContext context)
        {
            int total = Mathf.Max(1, count + context.Stats.ExtraProjectiles);
            Vector3 aim = context.Direction;
            float baseTilt = upwardAngle;
            if (TryBallisticAim(context, out Vector3 flatAim, out float launchAngle))
            {
                aim = flatAim;
                baseTilt = launchAngle;
            }

            Vector3 up = Mathf.Abs(Vector3.Dot(aim, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(up, aim).normalized;

            for (int i = 0; i < total; i++)
            {
                // Horizontal fan centered on the aim direction.
                float angle = total > 1 ? Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, i / (total - 1f)) : 0f;
                Vector3 direction = Quaternion.AngleAxis(angle, up) * aim;
                float tilt = baseTilt + (upwardJitter > 0f ? Random.Range(-upwardJitter, upwardJitter) : 0f);
                // Rotating around the right axis by a negative angle lifts the direction.
                if (tilt != 0f) direction = Quaternion.AngleAxis(-tilt, right) * direction;
                SpawnProjectile(context, direction);
            }
        }

        // Flat direction toward the aim point plus the launch angle that lands on it.
        private bool TryBallisticAim(in SpellCastContext context, out Vector3 flatAim, out float launchAngle)
        {
            flatAim = default;
            launchAngle = 0f;
            float gravity = Physics.gravity.magnitude * gravityScale;
            if (!ballisticAim || gravity <= 0f) return false;

            Vector3 toTarget = context.AimPoint - context.Origin;
            Vector3 flat = Vector3.ProjectOnPlane(toTarget, Vector3.up);
            // Aiming almost straight down or at the feet: the plain aim reads better than a lob.
            if (flat.magnitude < 0.5f) return false;

            flatAim = flat.normalized;
            float launchSpeed = speed * context.Stats.SpeedMultiplier;
            if (!TrySolveLaunchAngle(flat.magnitude, toTarget.y, launchSpeed, gravity, out launchAngle))
            {
                launchAngle = 45f;
            }
            return true;
        }

        // Lowest launch angle (degrees above horizontal) that hits a point `distance` away horizontally and
        // `height` above the launch point. False when the point is out of reach at that speed.
        public static bool TrySolveLaunchAngle(float distance, float height, float launchSpeed, float gravity,
            out float angleDegrees)
        {
            angleDegrees = 0f;
            if (distance <= 0f || launchSpeed <= 0f || gravity <= 0f) return false;

            float v2 = launchSpeed * launchSpeed;
            float discriminant = v2 * v2 - gravity * (gravity * distance * distance + 2f * height * v2);
            if (discriminant < 0f) return false;

            angleDegrees = Mathf.Atan((v2 - Mathf.Sqrt(discriminant)) / (gravity * distance)) * Mathf.Rad2Deg;
            return true;
        }

        private void SpawnProjectile(in SpellCastContext context, Vector3 direction)
        {
            Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up);
            GameObject instance = projectilePrefab != null
                ? Instantiate(projectilePrefab, context.Origin, rotation)
                : CreateFallbackVisual(context.Origin, rotation, context.Spell.Color);

            instance.name = $"Projectile ({context.Spell.DisplayName})";
            if (!instance.TryGetComponent(out SpellProjectile projectile))
            {
                projectile = instance.AddComponent<SpellProjectile>();
            }
            projectile.Launch(context, this, direction);
        }

        private GameObject CreateFallbackVisual(Vector3 position, Quaternion rotation, Color color)
        {
            GameObject visual = GameObject.CreatePrimitive(fallbackShape == ProjectileShape.Sphere
                ? PrimitiveType.Sphere
                : PrimitiveType.Cube);
            // SpellProjectile handles collision with a SphereCast, so the collider is redundant.
            DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetPositionAndRotation(position, rotation);

            float diameter = radius * 2f;
            switch (fallbackShape)
            {
                case ProjectileShape.Lance:
                    visual.GetComponent<MeshFilter>().sharedMesh = GetLanceMesh();
                    visual.transform.localScale = new Vector3(diameter, diameter, diameter * lanceLength);
                    break;
                case ProjectileShape.Rock:
                    // A little uneven per rock, so a volley doesn't look stamped.
                    visual.transform.localScale = diameter * new Vector3(
                        Random.Range(0.8f, 1.15f), Random.Range(0.75f, 1.05f), Random.Range(0.85f, 1.2f));
                    break;
                default:
                    visual.transform.localScale = Vector3.one * diameter;
                    break;
            }

            var renderer = visual.GetComponent<Renderer>();
            renderer.material.color = color;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (trailTime > 0f) AddTrail(visual.transform, color, diameter);
            return visual;
        }

        // On a child, so SpellProjectile.Finish can detach it and let it fade.
        private void AddTrail(Transform parent, Color color, float width)
        {
            var holder = new GameObject("Trail");
            holder.transform.SetParent(parent, false);
            var trail = holder.AddComponent<TrailRenderer>();
            trail.time = trailTime;
            trail.minVertexDistance = 0.1f;
            trail.widthCurve = AnimationCurve.Linear(0f, width * 0.8f, 1f, 0f);
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;

            if (trailMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                if (shader != null) trailMaterial = new Material(shader) { name = "ProjectileTrail" };
            }
            if (trailMaterial != null) trail.sharedMaterial = trailMaterial;
        }

        private static Material trailMaterial;
        private static Mesh lanceMesh;

        // Faceted ice spike along +Z in a unit box: sharp tip in front, wide collar behind it, short butt.
        private static Mesh GetLanceMesh()
        {
            if (lanceMesh != null) return lanceMesh;

            const int sides = 6;
            var tip = new Vector3(0f, 0f, 0.5f);
            var butt = new Vector3(0f, 0f, -0.5f);
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                ring[i] = new Vector3(Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f, -0.3f);
            }

            // Unshared vertices so every facet is flat-shaded.
            var vertices = new Vector3[sides * 6];
            var triangles = new int[sides * 6];
            int v = 0;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = ring[i];
                Vector3 b = ring[(i + 1) % sides];
                vertices[v] = tip; vertices[v + 1] = a; vertices[v + 2] = b;
                vertices[v + 3] = butt; vertices[v + 4] = b; vertices[v + 5] = a;
                v += 6;
            }
            for (int i = 0; i < triangles.Length; i++) triangles[i] = i;

            lanceMesh = new Mesh { name = "Lance", vertices = vertices, triangles = triangles };
            lanceMesh.RecalculateNormals();
            lanceMesh.RecalculateBounds();
            return lanceMesh;
        }

        private void OnValidate()
        {
            count = Mathf.Max(1, count);
        }
    }
}
