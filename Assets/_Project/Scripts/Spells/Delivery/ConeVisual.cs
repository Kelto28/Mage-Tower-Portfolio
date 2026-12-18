using UnityEngine;

namespace MageTower.Spells
{
    public enum ConeVisualStyle
    {
        Particles,
        Lines,
        Blocks
    }

    // Draws a cone as a spray of tumbling blocks that grow to fill the cone (or soft puffs, or a fan
    // of flickering lines). Visual only: the hits are decided by ConeDelivery.
    public sealed class ConeVisual : MonoBehaviour
    {
        private static Material fallbackMaterial;
        private static Material blockMaterial;
        private static Mesh blockMesh;
        private static Texture2D softDot;

        [Header("Look")]
        [Tooltip("Blocks: tumbling cubes that grow to fill the cone. Particles: soft puffs. Lines: the old fan of flickering lines.")]
        [SerializeField] private ConeVisualStyle style = ConeVisualStyle.Blocks;
        [Tooltip("Material for the particles or lines (an additive particle material looks best). Empty = a plain unlit one. A material without a texture gets a soft round dot.")]
        [SerializeField] private Material lineMaterial;

        [Header("Particles")]
        [Tooltip("Particles per second while the cone is held.")]
        [Min(1f)]
        [SerializeField] private float particlesPerSecond = 420f;
        [Tooltip("Particles thrown at once by an instant cone.")]
        [Min(1)]
        [SerializeField] private int burstCount = 160;
        [Tooltip("Seconds a particle takes to reach the end of the cone.")]
        [Min(0.05f)]
        [SerializeField] private float particleLifetime = 0.35f;
        [Tooltip("Particle size at the mouth of the cone (it grows toward the end).")]
        [Min(0.01f)]
        [SerializeField] private float startSize = 0.6f;
        [Tooltip("How much larger a particle is at the end of its life.")]
        [Min(1f)]
        [SerializeField] private float endSizeMultiplier = 2.5f;

        [Tooltip("Thin fast streaks on top of the puffs, so the cone's direction and spread read at a glance. 0 = none.")]
        [Min(0f)]
        [SerializeField] private float streaksPerSecond = 140f;
        [Tooltip("Streak length relative to its speed (stretched billboards).")]
        [Min(0f)]
        [SerializeField] private float streakStretch = 0.12f;
        [Tooltip("Point light in the cone's color while it's shown, so it lights the ground and targets. 0 = no light.")]
        [Min(0f)]
        [SerializeField] private float lightIntensity = 3f;

        [Header("Blocks")]
        [Tooltip("Blocks per second while the cone is held.")]
        [Min(1f)]
        [SerializeField] private float blocksPerSecond = 80f;
        [Tooltip("Blocks thrown at once when the cone starts.")]
        [Min(1)]
        [SerializeField] private int blockBurst = 26;
        [Tooltip("Block size at the mouth of the cone (m).")]
        [Min(0.01f)]
        [SerializeField] private float blockStartSize = 0.18f;
        [Tooltip("Block size at the end of the cone, as a share of the cone's width there.")]
        [Range(0.05f, 1f)]
        [SerializeField] private float blockEndWidthShare = 0.2f;
        [Tooltip("Largest a block gets (m), for very wide cones.")]
        [Min(0.1f)]
        [SerializeField] private float blockMaxSize = 1.8f;
        [Tooltip("How fast the blocks tumble (degrees per second).")]
        [Min(0f)]
        [SerializeField] private float blockSpin = 300f;
        [Tooltip("Peak opacity of a block. Lower it if the blocks hide what's behind the cone.")]
        [Range(0.1f, 1f)]
        [SerializeField] private float blockOpacity = 0.85f;
        [Tooltip("Material for the blocks. Empty = a lit transparent one tinted with the spell's color.")]
        [SerializeField] private Material blockMaterialOverride;

        [Header("Lines")]
        [Tooltip("Lines in the fan.")]
        [Range(3, 16)]
        [SerializeField] private int lineCount = 7;
        [Tooltip("Line width at the far end, as a share of the cone's width there.")]
        [Range(0.05f, 1f)]
        [SerializeField] private float endWidthShare = 0.35f;
        [Tooltip("Random length and angle wobble per frame (0 = steady).")]
        [Range(0f, 0.5f)]
        [SerializeField] private float flicker = 0.18f;

        private LineRenderer[] lines;
        private ParticleSystem particles;
        private ParticleSystem streaks;
        private Light glow;
        private bool initialized;
        private bool shownOnce;
        private float fadeDuration;
        private float fadeTime;
        private bool fading;
        private float width;

        public void Initialize(Color color)
        {
            if (initialized) return;
            initialized = true;

            Material material = lineMaterial != null ? lineMaterial : GetFallbackMaterial();
            if (style == ConeVisualStyle.Lines) CreateLines(color, material);
            else CreateParticles(color, material);
        }

        public void Show(Vector3 origin, Vector3 direction, float range, float halfAngle)
        {
            if (particles != null) ShowParticles(origin, direction, range, halfAngle);
            else if (lines != null) ShowLines(origin, direction, range, halfAngle);
        }

        public void FadeOut(float duration)
        {
            if (fading) return;
            fading = true;
            fadeTime = 0f;

            if (particles != null)
            {
                // Let the particles already in the air finish their flight.
                particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (streaks != null) streaks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                fadeDuration = Mathf.Max(duration, particleLifetime * 1.6f);
            }
            else
            {
                fadeDuration = Mathf.Max(0.01f, duration);
            }
        }

        private void Update()
        {
            if (!fading) return;
            fadeTime += Time.deltaTime;
            float t = Mathf.Clamp01(fadeTime / fadeDuration);
            if (lines != null)
            {
                foreach (LineRenderer line in lines) line.widthMultiplier = width * (1f - t);
            }
            // The light goes out quicker than the last particles land.
            if (glow != null) glow.intensity = lightIntensity * Mathf.Clamp01(1f - t * 3f);
            if (t >= 1f) Destroy(gameObject);
        }

        private void CreateParticles(Color color, Material material)
        {
            var child = new GameObject("Particles");
            child.transform.SetParent(transform, false);
            particles = child.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(particleLifetime * 0.75f, particleLifetime);
            main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.6f, startSize * 1.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            if (Blocky)
            {
                // Real size is set in ShowParticles from the cone's width; the curve grows it from the mouth.
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            }
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(color, Color.white, 0.7f), Color.Lerp(color, Color.white, 0.2f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1200;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.15f;
            shape.angle = 30f;

            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f / endSizeMultiplier, 1f, 1f));

            if (Blocky && blockSpin > 0f)
            {
                ParticleSystem.RotationOverLifetimeModule spin = particles.rotationOverLifetime;
                spin.enabled = true;
                spin.separateAxes = true;
                float radians = blockSpin * Mathf.Deg2Rad;
                spin.x = new ParticleSystem.MinMaxCurve(-radians, radians);
                spin.y = new ParticleSystem.MinMaxCurve(-radians, radians);
                spin.z = new ParticleSystem.MinMaxCurve(-radians, radians);
            }

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.5f), new GradientColorKey(color * 0.6f, 1f) },
                Blocky
                    ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(blockOpacity, 0.08f), new GradientAlphaKey(blockOpacity * 0.7f, 0.6f), new GradientAlphaKey(0f, 1f) }
                    : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.75f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            ParticleSystem.NoiseModule noise = particles.noise;
            noise.enabled = true;
            noise.strength = Blocky ? 0.3f : 0.6f;
            noise.frequency = 1.5f;
            noise.scrollSpeed = 1f;

            var renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (Blocky)
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = GetBlockMesh();
                renderer.alignment = ParticleSystemRenderSpace.World;
                Material blocks = blockMaterialOverride != null ? blockMaterialOverride : GetBlockMaterial();
                if (blocks != null) renderer.sharedMaterial = blocks;
            }
            else
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                if (material != null) renderer.sharedMaterial = WithSoftDot(material);
            }

            if (streaksPerSecond > 0f) CreateStreaks(color, material);
            if (lightIntensity > 0f)
            {
                var lightObject = new GameObject("Light");
                lightObject.transform.SetParent(transform, false);
                glow = lightObject.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = color;
                glow.intensity = 0f;
                glow.shadows = LightShadows.None;
            }
        }

        private void CreateStreaks(Color color, Material material)
        {
            var child = new GameObject("Streaks");
            child.transform.SetParent(transform, false);
            streaks = child.AddComponent<ParticleSystem>();
            streaks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = streaks.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(particleLifetime * 0.5f, particleLifetime * 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.15f, startSize * 0.25f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, Color.Lerp(color, Color.white, 0.5f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;

            ParticleSystem.EmissionModule emission = streaks.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = streaks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.1f;
            shape.angle = 30f;

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = streaks.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            var renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = streakStretch;
            renderer.lengthScale = 1f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (material != null) renderer.sharedMaterial = WithSoftDot(material);
        }

        private void ShowParticles(Vector3 origin, Vector3 direction, float range, float halfAngle)
        {
            Transform emitter = particles.transform;
            emitter.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.angle = Mathf.Clamp(halfAngle, 1f, 89f);

            ParticleSystem.MainModule main = particles.main;
            float speed = range / particleLifetime;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.8f, speed);

            if (Blocky)
            {
                // Each block grows from blockStartSize to a share of the cone's width at its end,
                // so the spray fills the cone as it travels.
                float endWidth = 2f * range * Mathf.Tan(Mathf.Clamp(halfAngle, 1f, 89f) * Mathf.Deg2Rad);
                float endSize = Mathf.Clamp(endWidth * blockEndWidthShare, blockStartSize, blockMaxSize);
                main.startSize = new ParticleSystem.MinMaxCurve(endSize * 0.75f, endSize);
                ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
                var grow = new AnimationCurve(new Keyframe(0f, blockStartSize / endSize, 0f, 2f), new Keyframe(1f, 1f));
                size.size = new ParticleSystem.MinMaxCurve(1f, grow);
            }

            if (!shownOnce)
            {
                shownOnce = true;
                particles.Play(true);
                particles.Emit(Blocky ? blockBurst : burstCount);
            }

            // An instant cone fades right after the first Show, so only a held cone keeps emitting.
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = Blocky ? blocksPerSecond : particlesPerSecond;

            if (streaks != null)
            {
                streaks.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
                ParticleSystem.ShapeModule streakShape = streaks.shape;
                streakShape.angle = Mathf.Clamp(halfAngle * 0.9f, 1f, 89f);
                ParticleSystem.MainModule streakMain = streaks.main;
                streakMain.startSpeed = new ParticleSystem.MinMaxCurve(speed * 1.1f, speed * 1.4f);
                if (!streaks.isPlaying)
                {
                    streaks.Play(true);
                    streaks.Emit(Mathf.RoundToInt(burstCount * 0.4f));
                }
                ParticleSystem.EmissionModule streakEmission = streaks.emission;
                streakEmission.rateOverTime = streaksPerSecond;
            }

            if (glow != null)
            {
                glow.transform.position = origin + direction * (range * 0.35f);
                glow.range = range * 1.2f;
                glow.intensity = lightIntensity * Random.Range(0.85f, 1.15f);
            }
        }

        private void CreateLines(Color color, Material material)
        {
            lines = new LineRenderer[lineCount];
            for (int i = 0; i < lineCount; i++)
            {
                var child = new GameObject("Line " + i);
                child.transform.SetParent(transform, false);
                var line = child.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.numCapVertices = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.widthCurve = AnimationCurve.Linear(0f, 0.08f, 1f, 1f);
                line.startColor = Color.Lerp(color, Color.white, 0.5f);
                line.endColor = new Color(color.r, color.g, color.b, 0f);
                if (material != null) line.sharedMaterial = material;
                lines[i] = line;
            }
        }

        private void ShowLines(Vector3 origin, Vector3 direction, float range, float halfAngle)
        {
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(direction, right);

            float endWidth = 2f * range * Mathf.Tan(halfAngle * Mathf.Deg2Rad) * endWidthShare;
            for (int i = 0; i < lines.Length; i++)
            {
                // Spread the lines around the cone, alternating sides, with a little noise.
                float t = lines.Length > 1 ? i / (lines.Length - 1f) : 0.5f;
                float yaw = Mathf.Lerp(-halfAngle, halfAngle, t) * 0.8f + Random.Range(-1f, 1f) * flicker * halfAngle;
                float pitch = (i % 2 == 0 ? 0.35f : -0.35f) * halfAngle + Random.Range(-1f, 1f) * flicker * halfAngle;
                Vector3 lineDirection = Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(pitch, right) * direction;
                float length = range * (1f - Random.Range(0f, flicker));

                LineRenderer line = lines[i];
                line.SetPosition(0, origin);
                line.SetPosition(1, origin + lineDirection * length);
                line.widthMultiplier = endWidth;
            }
            width = endWidth;
        }

        private bool Blocky => style == ConeVisualStyle.Blocks;

        // Unit cube for the mesh particles, built once (no dependency on built-in resources).
        private static Mesh GetBlockMesh()
        {
            if (blockMesh != null) return blockMesh;

            var vertices = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            Vector3[] faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 normal in faces)
            {
                Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up);
                Vector3 v = Vector3.Cross(normal, u);
                int start = vertices.Count;
                vertices.Add((normal - u - v) * 0.5f);
                vertices.Add((normal + u - v) * 0.5f);
                vertices.Add((normal + u + v) * 0.5f);
                vertices.Add((normal - u + v) * 0.5f);
                for (int i = 0; i < 4; i++) normals.Add(normal);
                triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }

            blockMesh = new Mesh { name = "ConeBlock" };
            blockMesh.SetVertices(vertices);
            blockMesh.SetNormals(normals);
            blockMesh.SetTriangles(triangles, 0);
            blockMesh.RecalculateBounds();
            return blockMesh;
        }

        // Lit (so each face shades differently and the blocks read as cubes), alpha-blended and tinted
        // by the particle color, so they fade out at the end of the cone.
        private static Material GetBlockMaterial()
        {
            if (blockMaterial != null) return blockMaterial;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Simple Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return GetFallbackMaterial();

            blockMaterial = new Material(shader) { name = "ConeBlocks" };
            blockMaterial.SetFloat("_Surface", 1f);
            blockMaterial.SetFloat("_Blend", 0f);
            blockMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            blockMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            blockMaterial.SetFloat("_ZWrite", 0f);
            blockMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            blockMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return blockMaterial;
        }

        private static Material GetFallbackMaterial()
        {
            if (fallbackMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                if (shader != null) fallbackMaterial = new Material(shader);
            }
            return fallbackMaterial;
        }

        // Untextured quads read as squares; a soft dot makes them read as embers or gusts.
        private static Material WithSoftDot(Material material)
        {
            string property = material.HasProperty("_BaseMap") ? "_BaseMap" : material.HasProperty("_MainTex") ? "_MainTex" : null;
            if (property == null || material.GetTexture(property) != null) return material;

            var instance = new Material(material);
            instance.SetTexture(property, GetSoftDot());
            return instance;
        }

        private static Texture2D GetSoftDot()
        {
            if (softDot != null) return softDot;

            const int size = 32;
            softDot = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                name = "ConeSoftDot"
            };
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                    float alpha = Mathf.Clamp01(1f - distance);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * alpha * 255f));
                }
            }
            softDot.SetPixels32(pixels);
            softDot.Apply();
            return softDot;
        }
    }
}
