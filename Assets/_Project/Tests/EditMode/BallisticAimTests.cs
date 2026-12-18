using MageTower.Spells;
using NUnit.Framework;
using UnityEngine;

namespace MageTower.Tests
{
    public class BallisticAimTests
    {
        private const float Gravity = 9.81f;

        [TestCase(20f, 0f, 20f)]
        [TestCase(30f, 3f, 20f)]
        [TestCase(15f, -4f, 20f)]
        public void SolvedAngleLandsOnTarget(float distance, float height, float speed)
        {
            Assert.IsTrue(ProjectileDelivery.TrySolveLaunchAngle(distance, height, speed, Gravity, out float angle));

            // Height of the arc when it has covered the horizontal distance.
            float radians = angle * Mathf.Deg2Rad;
            float time = distance / (speed * Mathf.Cos(radians));
            float landed = speed * Mathf.Sin(radians) * time - 0.5f * Gravity * time * time;
            Assert.AreEqual(height, landed, 0.01f);
        }

        [Test]
        public void PicksTheLowArc()
        {
            ProjectileDelivery.TrySolveLaunchAngle(20f, 0f, 20f, Gravity, out float angle);
            Assert.Less(angle, 45f);
        }

        [Test]
        public void OutOfReachFails()
        {
            // Flat-ground reach at 20 m/s is v² / g ≈ 40.8 m.
            Assert.IsFalse(ProjectileDelivery.TrySolveLaunchAngle(45f, 0f, 20f, Gravity, out _));
        }
    }
}
