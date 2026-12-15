using System.Collections;
using MageTower.Abilities;
using MageTower.Player;
using MageTower.Stats;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MageTower.Tests
{
    public class BlinkTests
    {
        private const float Radius = 0.35f;

        private TestWorld world;
        private GameObject mage;
        private BlinkAbility blink;
        private Mana mana;
        private BlinkInfo? lastBlink;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            world = new TestWorld();
            world.Ground();
            mage = world.Mage();
            blink = mage.GetComponent<BlinkAbility>();
            mana = mage.GetComponent<Mana>();
            lastBlink = null;
            // The exit momentum keeps the mage moving after the blink, so assert on where it landed.
            blink.BlinkEnded += info => lastBlink = info;
            yield return LandOnGround();
        }

        [TearDown]
        public void TearDown() => world.Dispose();

        [UnityTest]
        public IEnumerator OpenGround_TravelsTheFullDistance()
        {
            Assert.That(blink.TryBlink(), Is.True);
            yield return WaitForBlinkToEnd();

            Assert.That(Landing.z, Is.EqualTo(blink.Distance).Within(0.3f));
        }

        [UnityTest]
        public IEnumerator Wall_StopsTheBlinkBeforeIt()
        {
            GameObject wall = world.Block(new Vector3(0f, 2f, 3f), new Vector3(4f, 4f, 0.5f));
            float wallFace = wall.transform.position.z - 0.25f;
            Physics.SyncTransforms();

            Assert.That(blink.TryBlink(), Is.True);
            yield return WaitForBlinkToEnd();

            float front = Landing.z + Radius;
            Assert.That(front, Is.LessThanOrEqualTo(wallFace + 0.01f), "The mage ended up inside or past the wall.");
            Assert.That(Landing.z, Is.GreaterThan(1.5f), "The mage barely moved.");
        }

        [UnityTest]
        public IEnumerator LowLedge_IsClimbed()
        {
            const float ledgeTop = 0.8f;
            world.Block(new Vector3(0f, ledgeTop * 0.5f, 5f), new Vector3(4f, ledgeTop, 8f));
            Physics.SyncTransforms();

            Assert.That(blink.TryBlink(), Is.True);
            yield return WaitForBlinkToEnd();

            Assert.That(Landing.y, Is.EqualTo(ledgeTop).Within(0.15f));
            Assert.That(Landing.z, Is.GreaterThan(2f));
        }

        [UnityTest]
        public IEnumerator WallRightAhead_FailsWithoutSpendingAnything()
        {
            world.Block(new Vector3(0f, 2f, 0.7f), new Vector3(4f, 4f, 0.5f));
            Physics.SyncTransforms();
            bool failed = false;
            blink.BlinkFailed += () => failed = true;
            float manaBefore = mana.Current;
            int chargesBefore = blink.Charges;

            Assert.That(blink.TryBlink(), Is.False);

            Assert.That(failed, Is.True);
            Assert.That(mana.Current, Is.EqualTo(manaBefore));
            Assert.That(blink.Charges, Is.EqualTo(chargesBefore));
            yield return null;
        }

        [UnityTest]
        public IEnumerator NotEnoughMana_KeepsTheCharge()
        {
            mana.SetCurrent(blink.ManaCost * 0.5f);
            int chargesBefore = blink.Charges;

            Assert.That(blink.TryBlink(), Is.False);

            Assert.That(blink.Charges, Is.EqualTo(chargesBefore));
            Assert.That(blink.IsBlinking, Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Blink_SpendsOneChargeAndItsManaCost()
        {
            float manaBefore = mana.Current;
            int chargesBefore = blink.Charges;

            Assert.That(blink.TryBlink(), Is.True);

            Assert.That(blink.Charges, Is.EqualTo(chargesBefore - 1));
            Assert.That(mana.Current, Is.EqualTo(manaBefore - blink.ManaCost).Within(0.001f));
            yield return WaitForBlinkToEnd();
        }

        private Vector3 Landing => lastBlink.HasValue ? lastBlink.Value.To : mage.transform.position;

        private IEnumerator LandOnGround()
        {
            var motor = mage.GetComponent<MageMotor>();
            for (float t = 0f; t < 1f && !motor.IsGrounded; t += Time.deltaTime) yield return null;
            Assert.That(motor.IsGrounded, Is.True, "The test mage never landed.");
        }

        private IEnumerator WaitForBlinkToEnd()
        {
            for (float t = 0f; t < 1f && blink.IsBlinking; t += Time.deltaTime) yield return null;
            Assert.That(blink.IsBlinking, Is.False, "The blink never finished.");
        }
    }
}
