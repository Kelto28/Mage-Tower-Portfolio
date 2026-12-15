using MageTower.Player;
using MageTower.Stats;
using NUnit.Framework;
using UnityEngine;

namespace MageTower.Tests
{
    public class PlayerLocatorTests
    {
        private GameObject player;

        [SetUp]
        public void SetUp()
        {
            player = new GameObject("Registered player");
            player.AddComponent<Health>();
            PlayerLocator.Register(player);
        }

        [TearDown]
        public void TearDown()
        {
            PlayerLocator.Unregister(player);
            Object.DestroyImmediate(player);
        }

        [Test]
        public void Current_IsTheRegisteredPlayer()
        {
            Assert.That(PlayerLocator.Current, Is.SameAs(player));
        }

        [Test]
        public void TryGet_FindsComponentsOnThePlayer()
        {
            Assert.That(PlayerLocator.TryGet(out Health health), Is.True);
            Assert.That(health.gameObject, Is.SameAs(player));
            Assert.That(PlayerLocator.TryGet(out Mana _), Is.False);
        }

        [Test]
        public void Unregister_IgnoresOtherObjects()
        {
            var other = new GameObject("Someone else");

            PlayerLocator.Unregister(other);

            Assert.That(PlayerLocator.Current, Is.SameAs(player));
            Object.DestroyImmediate(other);
        }
    }
}
