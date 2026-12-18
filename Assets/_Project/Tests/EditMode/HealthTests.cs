using MageTower.Stats;
using NUnit.Framework;
using UnityEngine;

namespace MageTower.Tests
{
    public class HealthTests
    {
        private GameObject go;
        private Health health;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Health under test");
            health = go.AddComponent<Health>();
            // Awake doesn't run in Edit Mode, so set the starting value by hand.
            health.SetMax(100f, keepRatio: false);
            health.SetCurrent(100f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(go);

        [Test]
        public void ConfiguringBeforeAwake_StartsAlive()
        {
            // SetUp configures the pool before Awake (which never runs here): that must not count as a death.
            Assert.That(health.IsDead, Is.False);
            Assert.That(health.Current, Is.EqualTo(100f));
        }

        [Test]
        public void TakeDamage_ReturnsAmountApplied()
        {
            float applied = health.TakeDamage(30f);

            Assert.That(applied, Is.EqualTo(30f));
            Assert.That(health.Current, Is.EqualTo(70f));
        }

        [Test]
        public void TakeDamage_DuringInvulnerability_IsIgnored()
        {
            health.SetInvulnerabilityTime(10f);
            health.TakeDamage(10f);

            float second = health.TakeDamage(10f);

            Assert.That(second, Is.Zero);
            Assert.That(health.Current, Is.EqualTo(90f));
        }

        [Test]
        public void TakeDamage_IgnoringInvulnerability_StillApplies()
        {
            health.SetInvulnerabilityTime(10f);
            health.TakeDamage(10f);

            health.TakeDamage(10f, ignoreInvulnerability: true);

            Assert.That(health.Current, Is.EqualTo(80f));
        }

        [Test]
        public void LethalDamage_IsClampedAndRaisesDiedOnce()
        {
            int deaths = 0;
            health.Died += () => deaths++;

            float applied = health.TakeDamage(250f);
            health.TakeDamage(10f, ignoreInvulnerability: true);

            Assert.That(applied, Is.EqualTo(100f));
            Assert.That(health.IsDead, Is.True);
            Assert.That(deaths, Is.EqualTo(1));
        }

        [Test]
        public void Heal_WhileDead_DoesNothing()
        {
            health.Kill();

            Assert.That(health.Heal(50f), Is.Zero);
            Assert.That(health.Current, Is.Zero);
        }

        [Test]
        public void Revive_RestoresFractionOfMax()
        {
            bool revived = false;
            health.Revived += () => revived = true;
            health.Kill();

            health.Revive(0.5f);

            Assert.That(health.IsDead, Is.False);
            Assert.That(health.Current, Is.EqualTo(50f));
            Assert.That(revived, Is.True);
        }

        [Test]
        public void Heal_CannotExceedMax()
        {
            health.TakeDamage(10f);

            float healed = health.Heal(50f);

            Assert.That(healed, Is.EqualTo(10f));
            Assert.That(health.IsFull, Is.True);
        }
    }
}
