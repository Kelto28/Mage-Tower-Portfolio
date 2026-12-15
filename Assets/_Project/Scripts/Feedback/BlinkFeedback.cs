using System.Collections.Generic;
using MageTower.Abilities;
using UnityEngine;

namespace MageTower.Feedback
{
    // Blink effects (only listens to BlinkAbility events): afterimage at the origin, model
    // hidden during travel, trail, particles and a squash on arrival.
    [RequireComponent(typeof(BlinkAbility))]
    public sealed class BlinkFeedback : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Root of the visual model (hidden during the blink and squashed on arrival).")]
        [SerializeField] private Transform visualRoot;
        [Tooltip("Trail that only emits during the blink.")]
        [SerializeField] private TrailRenderer trail;
        [Tooltip("Particles emitted at the origin and the destination (optional).")]
        [SerializeField] private ParticleSystem burstParticles;
        [SerializeField] private int burstCount = 18;

        [Header("Afterimage")]
        [Tooltip("Transparent material for the afterimage. Empty = no afterimage.")]
        [SerializeField] private Material afterimageMaterial;
        [SerializeField] private Color afterimageColor = new Color(0.45f, 0.65f, 1f, 0.55f);
        [SerializeField] private float afterimageLifetime = 0.35f;
        [Tooltip("How much the afterimage grows while it fades.")]
        [SerializeField] private float afterimageExpand = 0.12f;

        [Header("Arrival")]
        [Tooltip("Scale on reappearing (stretched along the blink, then back to normal).")]
        [SerializeField] private Vector3 arrivalScale = new Vector3(0.85f, 1.12f, 0.85f);
        [SerializeField] private float arrivalRecoverTime = 0.16f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private BlinkAbility blink;
        private Renderer[] visualRenderers;
        private Vector3 visualBaseScale = Vector3.one;
        private float arrivalTimer = -1f;

        private readonly List<Afterimage> afterimages = new List<Afterimage>();
        private MaterialPropertyBlock propertyBlock;

        private struct Afterimage
        {
            public GameObject Root;
            public Renderer[] Renderers;
            public Mesh[] BakedMeshes;
            public Vector3 BaseScale;
            public float Age;
        }

        private void Awake()
        {
            blink = GetComponent<BlinkAbility>();
            propertyBlock = new MaterialPropertyBlock();

            if (visualRoot != null)
            {
                visualBaseScale = visualRoot.localScale;
                visualRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            }
            else
            {
                visualRenderers = new Renderer[0];
            }

            if (trail != null) trail.emitting = false;
        }

        private void OnEnable()
        {
            blink.BlinkStarted += OnBlinkStarted;
            blink.BlinkEnded += OnBlinkEnded;
        }

        private void OnDisable()
        {
            blink.BlinkStarted -= OnBlinkStarted;
            blink.BlinkEnded -= OnBlinkEnded;
        }

        private void OnBlinkStarted(BlinkInfo info)
        {
            SpawnAfterimage();
            EmitBurst(transform.position + Vector3.up);
            SetVisualsVisible(false);

            if (trail != null)
            {
                trail.Clear();
                trail.emitting = true;
            }
        }

        private void OnBlinkEnded(BlinkInfo info)
        {
            SetVisualsVisible(true);
            EmitBurst(transform.position + Vector3.up);

            if (trail != null) trail.emitting = false;

            arrivalTimer = 0f;
            if (visualRoot != null) visualRoot.localScale = Vector3.Scale(visualBaseScale, arrivalScale);
        }

        private void Update()
        {
            UpdateArrival(Time.deltaTime);
            UpdateAfterimages(Time.deltaTime);
        }

        private void UpdateArrival(float dt)
        {
            if (arrivalTimer < 0f || visualRoot == null) return;

            arrivalTimer += dt;
            float t = Mathf.Clamp01(arrivalTimer / arrivalRecoverTime);
            // Ease-out with a small overshoot.
            float eased = 1f - Mathf.Pow(1f - t, 3f) + Mathf.Sin(t * Mathf.PI) * 0.08f;
            Vector3 start = Vector3.Scale(visualBaseScale, arrivalScale);
            visualRoot.localScale = Vector3.LerpUnclamped(start, visualBaseScale, eased);

            if (t >= 1f)
            {
                visualRoot.localScale = visualBaseScale;
                arrivalTimer = -1f;
            }
        }

        private void SetVisualsVisible(bool visible)
        {
            foreach (Renderer r in visualRenderers)
            {
                if (r != null) r.enabled = visible;
            }
        }

        private void EmitBurst(Vector3 position)
        {
            if (burstParticles == null || burstCount <= 0) return;
            var emitParams = new ParticleSystem.EmitParams
            {
                position = position,
                applyShapeToPosition = true
            };
            burstParticles.Emit(emitParams, burstCount);
        }

        private void SpawnAfterimage()
        {
            if (afterimageMaterial == null || visualRenderers.Length == 0) return;

            var root = new GameObject("BlinkAfterimage");
            root.transform.SetPositionAndRotation(visualRoot.position, visualRoot.rotation);
            root.transform.localScale = visualRoot.lossyScale;

            var renderers = new List<Renderer>();
            var bakedMeshes = new List<Mesh>();
            foreach (Renderer source in visualRenderers)
            {
                if (source == null || !source.enabled) continue;

                Mesh mesh = null;
                Vector3 pieceScale;
                if (source is SkinnedMeshRenderer skinned)
                {
                    // Skinned meshes need the current pose baked into a new mesh.
                    if (skinned.sharedMesh == null) continue;
                    mesh = new Mesh { name = source.name + "_Afterimage" };
                    skinned.BakeMesh(mesh, true);
                    bakedMeshes.Add(mesh);
                    // BakeMesh with useScale already includes the object's scale.
                    pieceScale = DivideScale(Vector3.one, visualRoot.lossyScale);
                }
                else if (source is MeshRenderer)
                {
                    var filter = source.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) continue;
                    mesh = filter.sharedMesh;
                    pieceScale = DivideScale(source.transform.lossyScale, visualRoot.lossyScale);
                }
                else
                {
                    continue;
                }

                var piece = new GameObject(source.name);
                piece.transform.SetParent(root.transform, false);
                piece.transform.localPosition = visualRoot.InverseTransformPoint(source.transform.position);
                piece.transform.localRotation = Quaternion.Inverse(visualRoot.rotation) * source.transform.rotation;
                piece.transform.localScale = pieceScale;

                piece.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = piece.AddComponent<MeshRenderer>();
                // One per submesh: the model has one material per piece.
                var materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
                for (int m = 0; m < materials.Length; m++) materials[m] = afterimageMaterial;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderers.Add(renderer);
            }

            var afterimage = new Afterimage
            {
                Root = root,
                Renderers = renderers.ToArray(),
                BakedMeshes = bakedMeshes.ToArray(),
                BaseScale = root.transform.localScale,
                Age = 0f
            };
            ApplyAfterimageColor(afterimage, afterimageColor.a);
            afterimages.Add(afterimage);
        }

        private static void DestroyAfterimage(Afterimage a)
        {
            if (a.Root != null) Destroy(a.Root);
            if (a.BakedMeshes == null) return;
            foreach (Mesh m in a.BakedMeshes)
            {
                if (m != null) Destroy(m);
            }
        }

        private void UpdateAfterimages(float dt)
        {
            for (int i = afterimages.Count - 1; i >= 0; i--)
            {
                Afterimage a = afterimages[i];
                a.Age += dt;
                float t = Mathf.Clamp01(a.Age / afterimageLifetime);

                if (t >= 1f || a.Root == null)
                {
                    DestroyAfterimage(a);
                    afterimages.RemoveAt(i);
                    continue;
                }

                float alpha = afterimageColor.a * (1f - t) * (1f - t);
                ApplyAfterimageColor(a, alpha);
                a.Root.transform.localScale = a.BaseScale * (1f + afterimageExpand * t);
                afterimages[i] = a;
            }
        }

        private void ApplyAfterimageColor(Afterimage afterimage, float alpha)
        {
            Color c = afterimageColor;
            c.a = alpha;
            propertyBlock.SetColor(BaseColorId, c);
            foreach (Renderer r in afterimage.Renderers)
            {
                if (r != null) r.SetPropertyBlock(propertyBlock);
            }
        }

        private static Vector3 DivideScale(Vector3 a, Vector3 b)
        {
            return new Vector3(
                b.x != 0f ? a.x / b.x : 0f,
                b.y != 0f ? a.y / b.y : 0f,
                b.z != 0f ? a.z / b.z : 0f);
        }

        private void OnDestroy()
        {
            foreach (Afterimage a in afterimages)
            {
                DestroyAfterimage(a);
            }
            afterimages.Clear();
        }
    }
}
