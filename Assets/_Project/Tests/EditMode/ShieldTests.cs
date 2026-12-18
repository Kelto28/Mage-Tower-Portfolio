using MageTower.Spells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MageTower.Tests
{
    public class ShieldTests
    {
        // Shield of radius 1 at the origin facing +Z, 120 degrees wide.
        private static bool Sweep(Vector3 origin, Vector3 direction, float distance, out SpellBlockPoint point,
            float sweepRadius = 0f) =>
            SpellBlockers.IntersectArc(Vector3.zero, 1f, Vector3.forward, 120f, origin, direction.normalized, distance,
                sweepRadius, out point);

        [Test]
        public void Arc_BlocksAShotFromTheFront()
        {
            bool hit = Sweep(new Vector3(0f, 0f, 5f), Vector3.back, 10f, out SpellBlockPoint point);

            Assert.That(hit, Is.True);
            Assert.That(point.Distance, Is.EqualTo(4f).Within(0.001f));
            Assert.That(point.Point.z, Is.EqualTo(1f).Within(0.001f));
            Assert.That(Vector3.Dot(point.Normal, Vector3.forward), Is.GreaterThan(0.99f));
        }

        [Test]
        public void Arc_CountsTheProjectileRadius()
        {
            bool hit = Sweep(new Vector3(0f, 0f, 5f), Vector3.back, 10f, out SpellBlockPoint point, sweepRadius: 0.5f);

            Assert.That(hit, Is.True);
            Assert.That(point.Distance, Is.EqualTo(3.5f).Within(0.001f));
            // The contact point stays on the dome's surface.
            Assert.That(point.Point.z, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void Arc_LetsShotsFromBehindThrough()
        {
            Assert.That(Sweep(new Vector3(0f, 0f, -5f), Vector3.forward, 10f, out _), Is.False);
        }

        [Test]
        public void Arc_LetsShotsFromTheSideOutsideTheArcThrough()
        {
            // Enters at 90 degrees from the facing: outside a 120 degree arc.
            Assert.That(Sweep(new Vector3(5f, 0f, 0f), Vector3.left, 10f, out _), Is.False);
        }

        [Test]
        public void Arc_IgnoresShotsThatStartInside()
        {
            Assert.That(Sweep(new Vector3(0f, 0f, 0.5f), Vector3.forward, 10f, out _), Is.False);
        }

        [Test]
        public void Arc_IgnoresShotsThatStopShort()
        {
            Assert.That(Sweep(new Vector3(0f, 0f, 5f), Vector3.back, 3f, out _), Is.False);
        }

        [Test]
        public void EstimateDamage_AddsDamageEffectsTimesTheMultiplier()
        {
            var spell = ScriptableObject.CreateInstance<SpellDefinition>();
            var damage = ScriptableObject.CreateInstance<DamageEffect>();
            var knockback = ScriptableObject.CreateInstance<KnockbackEffect>();
            try
            {
                var so = new SerializedObject(spell);
                SerializedProperty effects = so.FindProperty("effects");
                effects.arraySize = 3;
                effects.GetArrayElementAtIndex(0).objectReferenceValue = damage;
                effects.GetArrayElementAtIndex(1).objectReferenceValue = knockback;
                effects.GetArrayElementAtIndex(2).objectReferenceValue = damage;
                so.ApplyModifiedPropertiesWithoutUndo();

                SpellStats stats = SpellStats.Default;
                stats.DamageMultiplier = 1.5f;
                var cast = new SpellCastContext(null, spell, Vector3.zero, Vector3.forward, Vector3.forward, stats);

                Assert.That(SpellBlockers.EstimateDamage(cast), Is.EqualTo(damage.Damage * 2f * 1.5f).Within(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(spell);
                Object.DestroyImmediate(damage);
                Object.DestroyImmediate(knockback);
            }
        }
    }
}
