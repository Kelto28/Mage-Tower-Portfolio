using MageTower.Gameplay;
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

        [Test]
        public void DamageEffect_NeverHurtsTheCastersAllies()
        {
            var enemy = new GameObject("Enemy caster");
            try
            {
                enemy.AddComponent<Allegiance>().SetTeam(Team.Enemy);
                target.AddComponent<Allegiance>().SetTeam(Team.Enemy);

                damage.Apply(HitFrom(enemy.transform, target.GetComponent<Collider>()));

                Assert.That(targetHealth.Current, Is.EqualTo(100f));
            }
            finally
            {
                Object.DestroyImmediate(enemy);
            }
        }

        [Test]
        public void DamageEffect_FromAnEnemy_HurtsThePlayer()
        {
            var enemy = new GameObject("Enemy caster");
            try
            {
                enemy.AddComponent<Allegiance>().SetTeam(Team.Enemy);
                target.AddComponent<Allegiance>().SetTeam(Team.Player);

                damage.Apply(HitFrom(enemy.transform, target.GetComponent<Collider>()));

                Assert.That(targetHealth.Current, Is.EqualTo(100f - damage.Damage));
            }
            finally
            {
                Object.DestroyImmediate(enemy);
            }
        }

        [Test]
        public void StatusEffects_SkipTheCastersAllies_UnlessTheyAffectAllies()
        {
            var enemy = new GameObject("Enemy caster");
            var slow = ScriptableObject.CreateInstance<SlowEffect>();
            try
            {
                enemy.AddComponent<Allegiance>().SetTeam(Team.Enemy);
                target.AddComponent<Allegiance>().SetTeam(Team.Enemy);

                slow.Apply(HitFrom(enemy.transform, target.GetComponent<Collider>()));
                Assert.That(target.GetComponent<MovementStatus>(), Is.Null, "An ally isn't slowed.");

                var so = new UnityEditor.SerializedObject(slow);
                so.FindProperty("affectsAllies").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                slow.Apply(HitFrom(enemy.transform, target.GetComponent<Collider>()));
                Assert.That(target.GetComponent<MovementStatus>().IsSlowed, Is.True, "With Affects Allies it is.");
            }
            finally
            {
                Object.DestroyImmediate(enemy);
                Object.DestroyImmediate(slow);
            }
        }

        [Test]
        public void NeutralObjects_AreNobodysAllies()
        {
            var other = new GameObject("Other");
            try
            {
                Assert.That(Allegiance.AreAllies(target.transform, other.transform), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        private static SpellHitContext HitFrom(Transform casterRoot, Collider collider)
        {
            Vector3 point = collider.transform.position;
            var cast = new SpellCastContext(null, casterRoot, null, Vector3.zero, Vector3.forward, point, SpellStats.Default);
            return new SpellHitContext(cast, collider, point, -Vector3.forward, Vector3.forward, 10f);
        }

        private static SpellHitContext HitOn(Collider collider, SpellCaster caster, SpellStats stats)
        {
            Vector3 point = collider.transform.position;
            var cast = new SpellCastContext(caster, null, Vector3.zero, Vector3.forward, point, stats);
            return new SpellHitContext(cast, collider, point, -Vector3.forward, Vector3.forward, 10f);
        }
    }
}
