using MageTower.Levels;
using NUnit.Framework;
using UnityEngine;

namespace MageTower.Tests
{
    public class LevelLoaderTests
    {
        private MageConfig config;

        [SetUp]
        public void SetUp() => config = ScriptableObject.CreateInstance<MageConfig>();

        [TearDown]
        public void TearDown()
        {
            LevelLoader.SetPendingConfig(null);
            Object.DestroyImmediate(config);
        }

        [Test]
        public void TryTakePendingConfig_ReturnsItOnce()
        {
            LevelLoader.SetPendingConfig(config);

            Assert.That(LevelLoader.TryTakePendingConfig(out MageConfig first), Is.True);
            Assert.That(first, Is.SameAs(config));
            Assert.That(LevelLoader.TryTakePendingConfig(out MageConfig second), Is.False);
            Assert.That(second, Is.Null);
        }
    }
}
