using UnityEngine;

namespace MageTower.Spells
{
    // Placeholder chains: a few taut lines from the target down to the ground around it that
    // stay while the effect lasts. Visual only.
    public sealed class ChainsVisual : MonoBehaviour
    {
        private const int ChainCount = 4;
        private static Material fallbackMaterial;
        private static readonly System.Collections.Generic.Dictionary<Transform, ChainsVisual> Active =
            new System.Collections.Generic.Dictionary<Transform, ChainsVisual>();

        private LineRenderer[] lines;
        private Vector3[] anchors;
        private Transform target;
        private float endTime;
        private Bounds targetBounds;
        private Vector3 holdOffset;

        // One set of chains per target: a new hit extends it.
        public static void Attach(GameObject target, float duration, Color color, Material material)
        {
            if (Active.TryGetValue(target.transform, out ChainsVisual existing) && existing != null)
            {
                existing.endTime = Mathf.Max(existing.endTime, Time.time + duration);
                return;
            }

            var go = new GameObject("Chains");
            var visual = go.AddComponent<ChainsVisual>();
            visual.Build(target.transform, duration, color, material);
            Active[target.transform] = visual;
        }

        private void OnDestroy()
        {
            if (target != null && Active.TryGetValue(target, out ChainsVisual current) && current == this) Active.Remove(target);
        }

        private void Build(Transform owner, float duration, Color color, Material material)
        {
            target = owner;
            endTime = Time.time + duration;
            targetBounds = ComputeBounds(owner);
            holdOffset = targetBounds.center - owner.position;

            if (material == null)
            {
                if (fallbackMaterial == null)
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    if (shader == null) shader = Shader.Find("Sprites/Default");
                    if (shader != null) fallbackMaterial = new Material(shader);
                }
                material = fallbackMaterial;
            }

            float radius = Mathf.Max(targetBounds.extents.x, targetBounds.extents.z) + 0.6f;
            float groundY = targetBounds.min.y;
            lines = new LineRenderer[ChainCount];
            anchors = new Vector3[ChainCount];
            for (int i = 0; i < ChainCount; i++)
            {
                float angle = (i + 0.5f) / ChainCount * Mathf.PI * 2f;
                anchors[i] = new Vector3(targetBounds.center.x + Mathf.Cos(angle) * radius, groundY,
                    targetBounds.center.z + Mathf.Sin(angle) * radius);

                var child = new GameObject("Chain " + i);
                child.transform.SetParent(transform, false);
                var line = child.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.widthMultiplier = 0.07f;
                line.textureMode = LineTextureMode.Tile;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.startColor = Color.Lerp(color, Color.white, 0.4f);
                line.endColor = color;
                if (material != null) line.sharedMaterial = material;
                lines[i] = line;
            }
        }

        private static Bounds ComputeBounds(Transform owner)
        {
            Collider[] colliders = owner.GetComponentsInChildren<Collider>();
            if (colliders.Length == 0) return new Bounds(owner.position + Vector3.up, Vector3.one);
            Bounds bounds = colliders[0].bounds;
            for (int i = 1; i < colliders.Length; i++) bounds.Encapsulate(colliders[i].bounds);
            return bounds;
        }

        private void LateUpdate()
        {
            if (target == null || Time.time >= endTime)
            {
                Destroy(gameObject);
                return;
            }

            // Chains hold the middle of the target, with a little shiver.
            Vector3 hold = target.position + holdOffset;
            float fade = Mathf.Clamp01((endTime - Time.time) / 0.3f);
            for (int i = 0; i < lines.Length; i++)
            {
                Vector3 jitter = Random.insideUnitSphere * 0.02f;
                lines[i].SetPosition(0, hold + jitter);
                lines[i].SetPosition(1, anchors[i]);
                lines[i].widthMultiplier = 0.07f * fade;
            }
        }
    }
}
