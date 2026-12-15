using MageTower.Levels;
using MageTower.Stats;
using NUnit.Framework;
using UnityEngine;

namespace MageTower.Tests
{
    public class MageConfigTests
    {
        private GameObject player;
        private Health health;
        private Mana mana;
        private MageConfig config;

        [SetUp]
        public void SetUp()
        {
            player = new GameObject("Player under test");
            health = player.AddComponent<Health>();
            mana = player.AddComponent<Mana>();
            health.SetMax(100f, keepRatio: false);
            health.SetCurrent(100f);
            mana.SetMax(100f, keepRatio: false);
            mana.SetCurrent(100f);

            config = ScriptableObject.CreateInstance<MageConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(config);
        }

        [Test]
        public void ApplyTo_SetsHealthAndMana()
        {
            config.maxHealth = 150f;
            config.currentHealth = 80f;
            config.maxMana = 60f;
            config.currentMana = -1f;

            config.ApplyTo(player);

            Assert.That(health.Max, Is.EqualTo(150f));
            Assert.That(health.Current, Is.EqualTo(80f));
            Assert.That(mana.Max, Is.EqualTo(60f));
            Assert.That(mana.Current, Is.EqualTo(60f), "Negative current means start full.");
        }

        [Test]
        public void ApplyTo_SkipsBlocksThatAreNotApplied()
        {
            config.applyHealth = false;
            config.maxHealth = 999f;

            config.ApplyTo(player);

            Assert.That(health.Max, Is.EqualTo(100f));
        }

        [Test]
        public void ApplyTo_NeverStartsTheMageDead()
        {
            config.currentHealth = 0f;

            config.ApplyTo(player);

            Assert.That(health.IsDead, Is.False);
            Assert.That(health.Current, Is.GreaterThan(0f));
        }

        [Test]
        public void CaptureFrom_ThenApplyTo_RestoresTheState()
        {
            health.SetMax(120f, keepRatio: false);
            health.SetCurrent(120f);
            health.TakeDamage(45f);
            mana.Remove(30f);

            MageConfig captured = MageConfig.CaptureFrom(player);
            health.Refill();
            mana.Refill();
            captured.ApplyTo(player);

            Assert.That(health.Max, Is.EqualTo(120f));
            Assert.That(health.Current, Is.EqualTo(75f));
            Assert.That(mana.Current, Is.EqualTo(70f));
            Object.DestroyImmediate(captured);
        }

        [Test]
        public void CaptureFrom_DeadMage_ComesBackWithFullHealth()
        {
            health.Kill();

            MageConfig captured = MageConfig.CaptureFrom(player);

            Assert.That(captured.currentHealth, Is.EqualTo(health.Max));
            Object.DestroyImmediate(captured);
        }

        [Test]
        public void CaptureFrom_OnlyAppliesWhatThePlayerHas()
        {
            MageConfig captured = MageConfig.CaptureFrom(player);

            Assert.That(captured.applyHealth, Is.True);
            Assert.That(captured.applyMovement, Is.False);
            Assert.That(captured.applyBlink, Is.False);
            Assert.That(captured.applySpells, Is.False);
            Object.DestroyImmediate(captured);
        }
    }
}
