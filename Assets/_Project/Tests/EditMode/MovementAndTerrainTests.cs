using System.Collections.Generic;
using MageTower.Gameplay;
using MageTower.Spells;
using NUnit.Framework;
using UnityEngine;

namespace MageTower.Tests
{
    public class MovementAndTerrainTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in created)
            {
                if (o != null) Object.DestroyImmediate(o);
            }
            created.Clear();
        }

        private MovementStatus NewStatus()
        {
            var go = new GameObject("Status");
            created.Add(go);
            return go.AddComponent<MovementStatus>();
        }

        [Test]
        public void MovementStatus_StrongestSlowWins()
        {
            MovementStatus status = NewStatus();
            object weak = new object();
            object strong = new object();

            status.ApplySlow(weak, 0.3f, 5f, Color.red);
            status.ApplySlow(strong, 0.6f, 5f, Color.blue);

            Assert.That(status.SpeedMultiplier, Is.EqualTo(0.4f).Within(0.0001f));
            Assert.That(status.Tint, Is.EqualTo(Color.blue));
            Assert.That(status.IsSlowed, Is.True);
            Assert.That(status.IsRooted, Is.False);

            status.Clear(strong);
            Assert.That(status.SpeedMultiplier, Is.EqualTo(0.7f).Within(0.0001f));
        }

        [Test]
        public void MovementStatus_SameSourceRefreshesInsteadOfStacking()
        {
            MovementStatus status = NewStatus();
            object source = new object();

            status.ApplySlow(source, 0.5f, 5f, Color.white);
            status.ApplySlow(source, 0.5f, 5f, Color.white);

            Assert.That(status.SpeedMultiplier, Is.EqualTo(0.5f).Within(0.0001f));
        }

        [Test]
        public void MovementStatus_FullSlowRoots()
        {
            MovementStatus status = NewStatus();
            status.ApplySlow(new object(), 1f, 5f, Color.cyan);

            Assert.That(status.IsRooted, Is.True);
            status.ClearAll();
            Assert.That(status.SpeedMultiplier, Is.EqualTo(1f));
            Assert.That(status.Tint, Is.EqualTo(Color.clear));
        }

        [Test]
        public void TerrainDisc_ContainsPointsInsideItsRadiusOnly()
        {
            var disc = DifficultTerrainZone.Shape.Disc(Vector3.zero, 3f);

            Assert.That(disc.Contains(new Vector3(2f, 0f, 0f)), Is.True);
            Assert.That(disc.Contains(new Vector3(0f, 1f, 2.5f)), Is.True, "Standing on it counts, not only touching the ground.");
            Assert.That(disc.Contains(new Vector3(3.5f, 0f, 0f)), Is.False);
            Assert.That(disc.Contains(new Vector3(0f, 10f, 0f)), Is.False, "Far above the patch doesn't count.");
        }

        [Test]
        public void TerrainStrip_FollowsTheLineFromCasterToTarget()
        {
            var points = new[] { Vector3.zero, new Vector3(0f, 0f, 5f), new Vector3(0f, 0f, 10f) };
            var strip = DifficultTerrainZone.Shape.Strip(points, 0.9f);

            Assert.That(strip.Contains(new Vector3(0.5f, 0f, 7f)), Is.True);
            Assert.That(strip.Contains(new Vector3(1.5f, 0f, 7f)), Is.False, "Beside the strip.");
            Assert.That(strip.Contains(new Vector3(0f, 0f, 11.5f)), Is.False, "Past where the beam stopped.");
        }

        [Test]
        public void TerrainSector_IsAnImprintOfTheCone()
        {
            var sector = DifficultTerrainZone.Shape.Sector(Vector3.zero, Vector3.forward, 6f, 40f);

            Assert.That(sector.Contains(new Vector3(0f, 0f, 5f)), Is.True);
            Assert.That(sector.Contains(new Vector3(2f, 0f, 4f)), Is.True, "About 27° off center, inside 40°.");
            Assert.That(sector.Contains(new Vector3(4f, 0f, 2f)), Is.False, "About 63° off center.");
            Assert.That(sector.Contains(new Vector3(0f, 0f, -2f)), Is.False, "Behind the mage.");
            Assert.That(sector.Contains(new Vector3(0f, 0f, 7f)), Is.False, "Past the cone's range.");
        }
    }
}
