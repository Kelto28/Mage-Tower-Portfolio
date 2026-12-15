using System.Collections;
using MageTower.Spells;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MageTower.Tests
{
    public class SpellProjectileTests
    {
        private TestWorld world;
        private ProjectileDelivery delivery;

        [SetUp]
        public void SetUp()
        {
            world = new TestWorld();
            delivery = ScriptableObject.CreateInstance<ProjectileDelivery>();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            world.Dispose();
            Object.Destroy(delivery);
        }

        [UnityTest]
        public IEnumerator FastProjectile_DoesNotTunnelThroughAThinWall()
        {
            // 0.1 s frames: each step is ~3 m, thirty times the wall's thickness.
            Time.captureDeltaTime = 0.1f;
            GameObject wall = world.Block(new Vector3(0f, 1f, 5f), new Vector3(4f, 4f, 0.1f));
            Physics.SyncTransforms();

            SpellHitContext? hit = null;
            SpellProjectile projectile = Launch(new Vector3(0f, 1f, 0f), Vector3.forward);
            projectile.Impacted += h => hit = h;

            for (int frame = 0; frame < 30 && hit == null; frame++) yield return null;

            Assert.That(hit.HasValue, Is.True, "The projectile never hit anything.");
            Assert.That(hit.Value.Collider.gameObject, Is.SameAs(wall));
            Assert.That(hit.Value.Point.z, Is.LessThanOrEqualTo(5f));
        }

        [UnityTest]
        public IEnumerator Projectile_IsDestroyedAtMaxRange()
        {
            Time.captureDeltaTime = 0.1f;
            SpellProjectile projectile = Launch(Vector3.up * 100f, Vector3.forward);
            float flightTime = delivery.MaxDistance / delivery.Speed;

            yield return new WaitForSeconds(flightTime + 0.3f);

            Assert.That(projectile == null, Is.True, "The projectile outlived its range.");
        }

        private SpellProjectile Launch(Vector3 origin, Vector3 direction)
        {
            var go = new GameObject("Test projectile");
            go.transform.position = origin;
            world.Track(go);
            var projectile = go.AddComponent<SpellProjectile>();
            var cast = new SpellCastContext(null, null, origin, direction, origin + direction * 10f, SpellStats.Default);
            projectile.Launch(cast, delivery, direction);
            return projectile;
        }
    }
}
