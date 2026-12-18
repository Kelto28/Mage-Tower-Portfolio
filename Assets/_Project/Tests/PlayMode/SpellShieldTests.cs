using System.Collections;
using MageTower.Abilities;
using MageTower.Gameplay;
using MageTower.Input;
using MageTower.Spells;
using MageTower.Stats;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MageTower.Tests
{
    public class SpellShieldTests
    {
        private sealed class FakeShieldInput : IShieldInput
        {
            public bool ShieldHeld { get; set; }
        }

        private TestWorld world;
        private ProjectileDelivery delivery;
        private FakeShieldInput input;
        private GameObject mage;
        private SpellShield shield;
        private Mana mana;

        [SetUp]
        public void SetUp()
        {
            world = new TestWorld();
            delivery = ScriptableObject.CreateInstance<ProjectileDelivery>();
            world.Ground();
            mage = world.Mage();
            mana = mage.GetComponent<Mana>();
            shield = mage.AddComponent<SpellShield>();
            input = new FakeShieldInput();
            shield.SetInput(input);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            world.Dispose();
            Object.Destroy(delivery);
        }

        [UnityTest]
        public IEnumerator Holding_RaisesTheShieldAndSpendsMana()
        {
            float before = mana.Current;
            input.ShieldHeld = true;
            yield return null;

            Assert.That(shield.IsRaised, Is.True);
            Assert.That(mana.Current, Is.LessThanOrEqualTo(before - shield.Definition.RaiseManaCost + 0.001f));

            input.ShieldHeld = false;
            yield return null;
            Assert.That(shield.IsRaised, Is.False);
        }

        [UnityTest]
        public IEnumerator WhileRaised_TheMageIsSlowed()
        {
            input.ShieldHeld = true;
            yield return null;

            var status = mage.GetComponent<MovementStatus>();
            Assert.That(status, Is.Not.Null);
            Assert.That(status.SpeedMultiplier, Is.EqualTo(1f - shield.Definition.MoveSlow).Within(0.001f));

            input.ShieldHeld = false;
            yield return null;
            Assert.That(status.SpeedMultiplier, Is.EqualTo(1f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator AfterLowering_ItCantGoUpUntilTheCooldownEnds()
        {
            input.ShieldHeld = true;
            yield return null;
            input.ShieldHeld = false;
            yield return null;
            input.ShieldHeld = true;
            yield return null;

            Assert.That(shield.IsRaised, Is.False);
        }

        [UnityTest]
        public IEnumerator ProjectileFromTheFront_IsAbsorbed()
        {
            Time.captureDeltaTime = 0.02f;
            input.ShieldHeld = true;
            // Past the parry window, so the shot is absorbed instead of reflected.
            yield return new WaitForSeconds(shield.Definition.ParryWindow + 0.1f);

            int blocks = 0;
            shield.Blocked += _ => blocks++;
            bool hitSomething = false;
            SpellProjectile projectile = Launch(new Vector3(0f, 1.1f, 6f), Vector3.back);
            projectile.Impacted += _ => hitSomething = true;

            for (int frame = 0; frame < 30 && projectile != null; frame++) yield return null;

            Assert.That(blocks, Is.EqualTo(1));
            Assert.That(hitSomething, Is.False, "The projectile reached something behind the shield.");
            Assert.That(projectile == null, Is.True);
        }

        [UnityTest]
        public IEnumerator ProjectileFromBehind_HitsTheMage()
        {
            Time.captureDeltaTime = 0.02f;
            input.ShieldHeld = true;
            yield return new WaitForSeconds(shield.Definition.ParryWindow + 0.1f);

            int blocks = 0;
            shield.Blocked += _ => blocks++;
            Collider hit = null;
            SpellProjectile projectile = Launch(new Vector3(0f, 1.1f, -6f), Vector3.forward);
            projectile.Impacted += h => hit = h.Collider;

            for (int frame = 0; frame < 30 && hit == null; frame++) yield return null;

            Assert.That(blocks, Is.Zero);
            Assert.That(hit, Is.Not.Null);
            Assert.That(hit.gameObject, Is.SameAs(mage));
        }

        [UnityTest]
        public IEnumerator RaisingJustBeforeTheHit_ReflectsTheProjectile()
        {
            Time.captureDeltaTime = 0.02f;
            int parries = 0;
            shield.Parried += _ => parries++;

            // 32 m/s from 4.3 m away reaches the dome in about 0.1 s, inside the 0.2 s window.
            SpellProjectile projectile = Launch(new Vector3(0f, 1.1f, 5.6f), Vector3.back);
            input.ShieldHeld = true;

            for (int frame = 0; frame < 15 && parries == 0; frame++) yield return null;

            Assert.That(parries, Is.EqualTo(1));
            Assert.That(projectile != null, Is.True, "A parried projectile keeps flying.");
            Assert.That(projectile.Velocity.z, Is.GreaterThan(0f), "It should fly back where it came from.");
        }

        [UnityTest]
        public IEnumerator EnoughDamage_BreaksTheShield()
        {
            input.ShieldHeld = true;
            yield return null;

            bool broken = false;
            shield.Broken += () => broken = true;
            var cast = new SpellCastContext(null, null, Vector3.forward * 5f, Vector3.back, Vector3.zero, SpellStats.Default);
            shield.Block(new SpellBlockEvent(cast, shield.Center + Vector3.forward, Vector3.forward, Vector3.back,
                shield.MaxHealth + 1f, canReflect: false));

            Assert.That(broken, Is.True);
            Assert.That(shield.IsRaised, Is.False);
            Assert.That(shield.IsBroken, Is.True);

            // Still held: stays down while broken.
            yield return null;
            Assert.That(shield.IsRaised, Is.False);
        }

        [UnityTest]
        public IEnumerator OwnProjectiles_LeaveThroughTheShield()
        {
            Time.captureDeltaTime = 0.02f;
            var caster = mage.AddComponent<SpellCaster>();
            input.ShieldHeld = true;
            yield return new WaitForSeconds(shield.Definition.ParryWindow + 0.1f);

            int blocks = 0;
            shield.Blocked += _ => blocks++;
            SpellProjectile projectile = Launch(new Vector3(0f, 1.1f, 0.5f), Vector3.forward, caster);

            for (int frame = 0; frame < 10; frame++) yield return null;

            Assert.That(blocks, Is.Zero);
            Assert.That(projectile != null && projectile.transform.position.z > 2f, Is.True);
        }

        private SpellProjectile Launch(Vector3 origin, Vector3 direction, SpellCaster caster = null)
        {
            var go = new GameObject("Test projectile");
            go.transform.position = origin;
            world.Track(go);
            var projectile = go.AddComponent<SpellProjectile>();
            var cast = new SpellCastContext(caster, null, origin, direction, origin + direction * 10f, SpellStats.Default);
            projectile.Launch(cast, delivery, direction);
            return projectile;
        }
    }
}
