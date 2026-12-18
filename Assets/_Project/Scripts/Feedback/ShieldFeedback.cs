using MageTower.Abilities;
using MageTower.Spells;
using UnityEngine;

namespace MageTower.Feedback
{
    // Shield visuals, driven by SpellShield's state and events: a translucent dome built at
    // runtime to match the shield's arc, a pop on raise, a flash on each block, a gold flash on a
    // parry and a burst when it breaks.
    [RequireComponent(typeof(SpellShield))]
    public sealed class ShieldFeedback : MonoBehaviour
    {
        [Header("Dome")]
        [Tooltip("Transparent material for the dome (double-sided works best). Empty = no dome.")]
        [SerializeField] private Material domeMaterial;
        [Tooltip("Dome opacity while up and unhurt.")]
        [Range(0f, 1f)]
        [SerializeField] private float idleAlpha = 0.22f;
        [Tooltip("Color the dome drifts to as the shield loses health.")]
        [SerializeField] private Color damagedColor = new Color(1f, 0.45f, 0.3f);
        [Tooltip("Seconds to fade in and out.")]
        [Min(0.01f)]
        [SerializeField] private float fadeTime = 0.08f;
        [Tooltip("Scale the dome starts at when raised (it grows to 1).")]
        [Range(0.3f, 1f)]
        [SerializeField] private float raiseStartScale = 0.8f;
        [Tooltip("Segments around the dome's axis and along its arc.")]
        [Min(4)]
        [SerializeField] private int segments = 32;

        [Header("Hits")]
        [Tooltip("Extra opacity right after a block (fades out).")]
        [Range(0f, 1f)]
        [SerializeField] private float hitFlashAlpha = 0.5f;
        [Min(0.01f)]
        [SerializeField] private float hitFlashTime = 0.18f;
        [SerializeField] private Color parryColor = new Color(1f, 0.85f, 0.35f);
        [Tooltip("Scale punch on a parry.")]
        [Min(1f)]
        [SerializeField] private float parryPunchScale = 1.15f;
        [Tooltip("Particles emitted where a spell hits the shield (optional).")]
        [SerializeField] private ParticleSystem hitParticles;
        [SerializeField] private int hitParticleCount = 12;
        [SerializeField] private int breakParticleCount = 60;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private SpellShield shield;
        private Transform dome;
        private MeshRenderer domeRenderer;
        private Mesh domeMesh;
        private MaterialPropertyBlock propertyBlock;
        private float builtRadius;
        private float builtArc;

        private float visibility;
        private float scale = 1f;
        private float flash;
        private Color flashColor = Color.white;

        private void Awake()
        {
            shield = GetComponent<SpellShield>();
            propertyBlock = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            shield.Raised += OnRaised;
            shield.Blocked += OnBlocked;
            shield.Parried += OnParried;
            shield.Broken += OnBroken;
        }

        private void OnDisable()
        {
            shield.Raised -= OnRaised;
            shield.Blocked -= OnBlocked;
            shield.Parried -= OnParried;
            shield.Broken -= OnBroken;
            if (domeRenderer != null) domeRenderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (domeMesh != null) Destroy(domeMesh);
            if (dome != null) Destroy(dome.gameObject);
        }

        private void OnRaised() => scale = raiseStartScale;

        private void OnBlocked(SpellBlockEvent blocked)
        {
            Flash(Color.white);
            Emit(blocked.Point, blocked.Normal, hitParticleCount);
        }

        private void OnParried(SpellBlockEvent blocked)
        {
            Flash(parryColor);
            scale = parryPunchScale;
            Emit(blocked.Point, blocked.Normal, hitParticleCount * 2);
        }

        private void OnBroken()
        {
            Flash(damagedColor);
            scale = 1.25f;
            Emit(shield.Center + shield.Facing * shield.Definition.Radius, shield.Facing, breakParticleCount);
        }

        private void Flash(Color color)
        {
            flash = 1f;
            flashColor = color;
        }

        private void Emit(Vector3 point, Vector3 normal, int count)
        {
            if (hitParticles == null || count <= 0) return;
            hitParticles.transform.SetPositionAndRotation(point,
                Quaternion.LookRotation(normal.sqrMagnitude > 0.0001f ? normal : Vector3.forward));
            hitParticles.Emit(count);
        }

        // Unscaled time so the parry slow motion doesn't freeze the flash.
        private void LateUpdate()
        {
            if (domeMaterial == null) return;
            EnsureDome();

            float dt = Time.unscaledDeltaTime;
            // A broken shield keeps showing for a moment so the burst reads.
            float target = shield.IsRaised ? 1f : 0f;
            visibility = Mathf.MoveTowards(visibility, target, dt / fadeTime);
            scale = Mathf.MoveTowards(scale, 1f, dt * 2.5f);
            flash = Mathf.MoveTowards(flash, 0f, dt / hitFlashTime);

            bool visible = visibility > 0.001f || flash > 0.001f;
            domeRenderer.enabled = visible;
            if (!visible) return;

            dome.SetPositionAndRotation(shield.Center, Quaternion.LookRotation(shield.Facing, Vector3.up));
            dome.localScale = Vector3.one * scale;

            Color baseColor = Color.Lerp(damagedColor, shield.Definition.Color, Mathf.Clamp01(shield.HealthNormalized * 1.5f));
            Color color = Color.Lerp(baseColor, flashColor, flash);
            color.a = idleAlpha * visibility + hitFlashAlpha * flash;
            propertyBlock.SetColor(BaseColorId, color);
            domeRenderer.SetPropertyBlock(propertyBlock);
        }

        private void EnsureDome()
        {
            ShieldDefinition def = shield.Definition;
            if (dome == null)
            {
                // Not parented to the mage: its position and rotation are set every frame anyway.
                var go = new GameObject("Shield (visual)");
                dome = go.transform;
                go.AddComponent<MeshFilter>();
                domeRenderer = go.AddComponent<MeshRenderer>();
                domeRenderer.sharedMaterial = domeMaterial;
                domeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                domeRenderer.receiveShadows = false;
                domeMesh = new Mesh { name = "Shield dome" };
                go.GetComponent<MeshFilter>().sharedMesh = domeMesh;
            }

            if (!Mathf.Approximately(builtRadius, def.Radius) || !Mathf.Approximately(builtArc, def.ArcAngle))
            {
                BuildCap(domeMesh, def.Radius, def.ArcAngle, segments);
                builtRadius = def.Radius;
                builtArc = def.ArcAngle;
            }
        }

        // Spherical cap around +Z: rings from the tip out to half the arc angle.
        private static void BuildCap(Mesh mesh, float radius, float arcAngle, int segments)
        {
            int rings = Mathf.Max(2, segments / 4);
            int around = Mathf.Max(4, segments);
            float halfArc = Mathf.Min(arcAngle, 359f) * 0.5f * Mathf.Deg2Rad;

            var vertices = new Vector3[(rings + 1) * (around + 1)];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            for (int r = 0; r <= rings; r++)
            {
                float polar = halfArc * r / rings;
                for (int a = 0; a <= around; a++)
                {
                    float azimuth = 2f * Mathf.PI * a / around;
                    var n = new Vector3(Mathf.Sin(polar) * Mathf.Cos(azimuth), Mathf.Sin(polar) * Mathf.Sin(azimuth),
                        Mathf.Cos(polar));
                    int i = r * (around + 1) + a;
                    vertices[i] = n * radius;
                    normals[i] = n;
                    uvs[i] = new Vector2((float)a / around, (float)r / rings);
                }
            }

            var triangles = new int[rings * around * 6];
            int t = 0;
            for (int r = 0; r < rings; r++)
            {
                for (int a = 0; a < around; a++)
                {
                    int i0 = r * (around + 1) + a;
                    int i1 = i0 + 1;
                    int i2 = i0 + around + 1;
                    int i3 = i2 + 1;
                    triangles[t++] = i0;
                    triangles[t++] = i2;
                    triangles[t++] = i1;
                    triangles[t++] = i1;
                    triangles[t++] = i2;
                    triangles[t++] = i3;
                }
            }

            mesh.Clear();
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }
    }
}
