using MageTower.Spells;
using MageTower.Stats;
using NUnit.Framework;
using UnityEngine;

namespace MageTower.Tests
{
    public class SpellTests
    {
        private GameObject target;
        private Health targetHealth;
        private DamageEffect damage;

        [SetUp]
        public void SetUp()
        {
            target = new GameObject("Target", typeof(BoxCollider));
            targetHealth = target.AddComponent<Health>();
            targetHealth.SetMax(100f, keepRatio: false);
            targetHealth.SetCurrent(100f);
            damage = ScriptableObject.CreateInstance<DamageEffect>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(damage);
        }

        [Test]
        public void DefaultStats_ChangeNothing()
        {
            SpellStats stats = SpellStats.Default;

            Assert.That(stats.ManaCostMultiplier, Is.EqualTo(1f));
            Assert.That(stats.CooldownMultiplier, Is.EqualTo(1f));
            Assert.That(stats.DamageMultiplier, Is.EqualTo(1f));
            Assert.That(stats.SpeedMultiplier, Is.EqualTo(1f));
            Assert.That(stats.RangeMultiplier, Is.EqualTo(1f));
            Assert.That(stats.SizeMultiplier, Is.EqualTo(1f));
            Assert.That(stats.ForceMultiplier, Is.EqualTo(1f));
            Assert.That(stats.ExtraProjectiles, Is.Zero);
            Assert.That(stats.ExtraPierce, Is.Zero);
        }

        [Test]
        public void DamageEffect_UsesTheDamageMultiplier()
        {
            SpellStats stats = SpellStats.Default;
            stats.DamageMultiplier = 2f;

            damage.Apply(HitOn(target.GetComponent<Collider>(), caster: null, stats));

            Assert.That(targetHealth.Current, Is.EqualTo(100f - damage.Damage * 2f));
        }

        [Test]
        public void DamageEffect_FindsHealthOnAParent()
        {
            var child = new GameObject("Hitbox", typeof(SphereCollider));
            child.transform.SetParent(target.transform);

            damage.Apply(HitOn(child.GetComponent<Collider>(), caster: null, SpellStats.Default));

            Assert.That(targetHealth.Current, Is.EqualTo(100f - damage.Damage));
        }

        [Test]
        public void DamageEffect_NeverHurtsTheCaster()
        {
            SpellCaster caster = target.AddComponent<SpellCaster>();

            damage.Apply(HitOn(target.GetComponent<Collider>(), caster, SpellStats.Default));

            Assert.That(targetHealth.Current, Is.EqualTo(100f));
        }

        private static SpellHitContext HitOn(Collider collider, SpellCaster caster, SpellStats stats)
        {
            Vector3 point = collider.transform.position;
            var cast = new SpellCastContext(caster, null, Vector3.zero, Vector3.forward, point, stats);
            return new SpellHitContext(cast, collider, point, -Vector3.forward, Vector3.forward, 10f);
        }
    }
}
