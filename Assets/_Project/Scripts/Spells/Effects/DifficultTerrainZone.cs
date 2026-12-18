using System.Collections.Generic;
using MageTower.Gameplay;
using MageTower.Player;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    // A patch of difficult terrain: slows everything standing on it (entities and the mage) while
    // it lasts, and draws itself as a flat mesh just above the ground.
    public sealed class DifficultTerrainZone : MonoBehaviour
    {
        private const float CheckInterval = 0.1f;
        private const float HeightAbove = 2.5f;
        private const float HeightBelow = 0.6f;
        private const float SurfaceOffset = 0.03f;
        private const float SinkDuration = 0.4f;

        private static readonly Collider[] OverlapBuffer = new Collider[64];
        private static readonly HashSet<Component> Seen = new HashSet<Component>();
        private static Material fallbackMaterial;

        public enum ShapeKind
        {
            Disc,
            Strip,
            Sector
        }

        public readonly struct Shape
        {
            public readonly ShapeKind Kind;
            // Disc: [center]. Strip: ground samples in order. Sector: [apex].
            public readonly IReadOnlyList<Vector3> Points;
            public readonly float Radius;
            public readonly Vector3 Direction;
            public readonly float HalfAngle;

            private Shape(ShapeKind kind, IReadOnlyList<Vector3> points, float radius, Vector3 direction, float halfAngle)
            {
                Kind = kind;
                Points = points;
                Radius = radius;
                Vector3 flat = new Vector3(direction.x, 0f, direction.z);
                Direction = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.forward;
                HalfAngle = halfAngle;
            }

            public static Shape Disc(Vector3 center, float radius) =>
                new Shape(ShapeKind.Disc, new[] { center }, radius, Vector3.forward, 0f);

            // radius = half the strip's width.
            public static Shape Strip(IReadOnlyList<Vector3> points, float halfWidth) =>
                new Shape(ShapeKind.Strip, points, halfWidth, Vector3.forward, 0f);

            // radius = the cone's length.
            public static Shape Sector(Vector3 apex, Vector3 direction, float range, float halfAngle) =>
                new Shape(ShapeKind.Sector, new[] { apex }, range, direction, halfAngle);

            /// <summary>Whether a position (feet) is on the terrain.</summary>
            public bool Contains(Vector3 position)
            {
                switch (Kind)
                {
                    case ShapeKind.Strip:
                        for (int i = 0; i < Points.Count - 1; i++)
                        {
                            Vector3 a = Points[i];
                            Vector3 b = Points[i + 1];
                            Vector2 a2 = new Vector2(a.x, a.z);
                            Vector2 ab = new Vector2(b.x, b.z) - a2;
                            float t = ab.sqrMagnitude > 0.0001f
                                ? Mathf.Clamp01(Vector2.Dot(new Vector2(position.x, position.z) - a2, ab) / ab.sqrMagnitude)
                                : 0f;
                            Vector3 closest = Vector3.Lerp(a, b, t);
                            if (InHeight(position, closest.y) && FlatDistance(position, closest) <= Radius) return true;
                        }
                        return false;

                    case ShapeKind.Sector:
                        Vector3 apex = Points[0];
                        if (!InHeight(position, apex.y)) return false;
                        Vector3 offset = new Vector3(position.x - apex.x, 0f, position.z - apex.z);
                        float distance = offset.magnitude;
                        if (distance > Radius) return false;
                        return distance < 0.3f || Vector3.Angle(Direction, offset) <= HalfAngle;

                    default:
                        Vector3 center = Points[0];
                        return InHeight(position, center.y) && FlatDistance(position, center) <= Radius;
                }
            }

            public Bounds GetBounds()
            {
                var bounds = new Bounds(Points[0], Vector3.zero);
                for (int i = 1; i < Points.Count; i++) bounds.Encapsulate(Points[i]);
                float grow = Kind == ShapeKind.Strip ? Radius : Kind == ShapeKind.Disc ? Radius : Radius;
                bounds.Expand(new Vector3(grow * 2f, HeightAbove * 2f, grow * 2f));
                return bounds;
            }

            private static bool InHeight(Vector3 position, float groundY) =>
                position.y <= groundY + HeightAbove && position.y >= groundY - HeightBelow;

            private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        private Shape shape;
        private float slowFraction;
        private float endTime;
        private float nextCheck;
        private Color tint;
        private Vector3 basePosition;
        private Transform caster;
        private bool affectsAllies;

        public Shape Area => shape;

        public static DifficultTerrainZone Create(in Shape shape, float slowFraction, float duration, Color tint,
            Material material, Transform caster = null, bool affectsAllies = false)
        {
            var go = new GameObject("Difficult terrain");
            var zone = go.AddComponent<DifficultTerrainZone>();
            zone.shape = shape;
            zone.slowFraction = slowFraction;
            zone.endTime = Time.time + duration;
            zone.tint = tint;
            zone.caster = caster;
            zone.affectsAllies = affectsAllies;
            zone.BuildVisual(material);
            return zone;
        }

        private void Update()
        {
            float remaining = endTime - Time.time;
            if (remaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            // Sinks into the ground at the end instead of popping out.
            if (remaining < SinkDuration) transform.position = basePosition + Vector3.down * (0.08f * (1f - remaining / SinkDuration));

            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckInterval;
            SlowOccupants();
        }

        private void SlowOccupants()
        {
            Bounds bounds = shape.GetBounds();
            int count = Physics.OverlapBoxNonAlloc(bounds.center, bounds.extents, OverlapBuffer, Quaternion.identity, ~0,
                QueryTriggerInteraction.Ignore);
            Seen.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider other = OverlapBuffer[i];
                if (other == null) continue;

                // Anything that moves by itself: the mage, or an entity (enemies later).
                Component owner = other.GetComponentInParent<MageMotor>();
                if (owner == null) owner = other.GetComponentInParent<IDamageable>() as Component;
                if (owner == null || !Seen.Add(owner)) continue;
                if (!shape.Contains(owner.transform.position)) continue;
                // The caster is slowed by its own terrain on purpose; its allies are not.
                if (!affectsAllies && caster != null && !owner.transform.IsChildOf(caster)
                    && Allegiance.AreAllies(caster, owner.transform)) continue;

                // A short refresh: leaving the zone ends the slow almost at once.
                MovementStatus.For(owner).ApplySlow(this, slowFraction, CheckInterval * 2.5f, tint);
            }
        }

        private void BuildVisual(Material material)
        {
            var mesh = new Mesh { name = "Difficult terrain" };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Vector3 origin = shape.Points[0];
            transform.position = origin;
            basePosition = origin;
            Vector3 up = Vector3.up * SurfaceOffset;

            switch (shape.Kind)
            {
                case ShapeKind.Strip:
                    for (int i = 0; i < shape.Points.Count; i++)
                    {
                        Vector3 a = shape.Points[Mathf.Max(0, i - 1)];
                        Vector3 b = shape.Points[Mathf.Min(shape.Points.Count - 1, i + 1)];
                        Vector3 along = new Vector3(b.x - a.x, 0f, b.z - a.z).normalized;
                        Vector3 side = new Vector3(-along.z, 0f, along.x) * shape.Radius;
                        vertices.Add(shape.Points[i] - origin + side + up);
                        vertices.Add(shape.Points[i] - origin - side + up);
                        if (i > 0)
                        {
                            int v = vertices.Count - 4;
                            triangles.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
                        }
                    }
                    break;

                case ShapeKind.Sector:
                {
                    const int segments = 16;
                    vertices.Add(up);
                    for (int i = 0; i <= segments; i++)
                    {
                        float angle = Mathf.Lerp(-shape.HalfAngle, shape.HalfAngle, i / (float)segments);
                        vertices.Add(Quaternion.AngleAxis(angle, Vector3.up) * shape.Direction * shape.Radius + up);
                        if (i > 0) triangles.AddRange(new[] { 0, i, i + 1 });
                    }
                    break;
                }

                default:
                {
                    const int segments = 24;
                    vertices.Add(up);
                    for (int i = 0; i <= segments; i++)
                    {
                        float angle = i / (float)segments * Mathf.PI * 2f;
                        vertices.Add(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * shape.Radius + up);
                        if (i > 0) triangles.AddRange(new[] { 0, i + 1, i });
                    }
                    break;
                }
            }

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }
            else
            {
                if (fallbackMaterial == null)
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (shader == null) shader = Shader.Find("Standard");
                    if (shader != null) fallbackMaterial = new Material(shader);
                }
                renderer.sharedMaterial = fallbackMaterial;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", tint);
                block.SetColor("_Color", tint);
                renderer.SetPropertyBlock(block);
            }
        }

        private void OnDestroy()
        {
            var filter = GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
        }
    }
}
