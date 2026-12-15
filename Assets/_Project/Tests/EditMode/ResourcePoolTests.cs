using MageTower.Stats;
using NUnit.Framework;
using UnityEngine;

namespace MageTower.Tests
{
    // Mana adds nothing to ResourcePool except TryConsume, so it stands in for the base class.
    public class ResourcePoolTests
    {
        private GameObject go;
        private Mana mana;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Mana under test");
            mana = go.AddComponent<Mana>();
            mana.SetMax(100f, keepRatio: false);
            mana.SetCurrent(100f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(go);

        [Test]
        public void TrySpend_WithEnough_Spends()
        {
            Assert.That(mana.TrySpend(40f), Is.True);
            Assert.That(mana.Current, Is.EqualTo(60f));
        }

        [Test]
        public void TrySpend_WithoutEnough_LeavesValueUntouched()
        {
            mana.SetCurrent(5f);

            Assert.That(mana.TrySpend(10f), Is.False);
            Assert.That(mana.Current, Is.EqualTo(5f));
        }

        [Test]
        public void TryConsume_WithoutEnough_RaisesNotEnoughMana()
        {
            mana.SetCurrent(5f);
            float requested = 0f;
            mana.NotEnoughMana += amount => requested = amount;

            bool spent = mana.TryConsume(10f);

            Assert.That(spent, Is.False);
            Assert.That(requested, Is.EqualTo(10f));
        }

        [Test]
        public void SetMax_KeepingRatio_ScalesCurrent()
        {
            mana.SetCurrent(50f);

            mana.SetMax(200f, keepRatio: true);

            Assert.That(mana.Current, Is.EqualTo(100f));
            Assert.That(mana.Normalized, Is.EqualTo(0.5f));
        }

        [Test]
        public void SetMax_WithoutRatio_ClampsCurrent()
        {
            mana.SetMax(40f, keepRatio: false);

            Assert.That(mana.Current, Is.EqualTo(40f));
        }

        [Test]
        public void Changed_PassesTheDelta()
        {
            float delta = 0f;
            mana.Changed += (current, max, d) => delta = d;

            mana.Remove(25f);

            Assert.That(delta, Is.EqualTo(-25f));
        }

        [Test]
        public void AddAndRemove_IgnoreNonPositiveAmounts()
        {
            Assert.That(mana.Add(-5f), Is.Zero);
            Assert.That(mana.Remove(0f), Is.Zero);
            Assert.That(mana.Current, Is.EqualTo(100f));
        }
    }
}
