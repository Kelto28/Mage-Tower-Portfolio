using System.Collections;
using MageTower.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MageTower.Tests
{
    public class MageMotorTests
    {
        private TestWorld world;
        private FakePlayerInput input;
        private MageMotor motor;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            world = new TestWorld();
            world.Ground();
            input = new FakePlayerInput();
            motor = world.Mage(input).GetComponent<MageMotor>();
            for (float t = 0f; t < 1f && !motor.IsGrounded; t += Time.deltaTime) yield return null;
        }

        [TearDown]
        public void TearDown() => world.Dispose();

        [UnityTest]
        public IEnumerator ForwardInput_MovesTheMageForward()
        {
            input.Move = Vector2.up;

            yield return new WaitForSeconds(0.5f);

            Assert.That(motor.transform.position.z, Is.GreaterThan(1f));
            Assert.That(Mathf.Abs(motor.transform.position.x), Is.LessThan(0.05f));
        }

        [UnityTest]
        public IEnumerator Jump_LeavesTheGroundAndLandsAgain()
        {
            input.JumpPressed = true;
            input.JumpHeld = true;

            float peak = 0f;
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                peak = Mathf.Max(peak, motor.transform.position.y);
                if (t > 0.2f && motor.IsGrounded) break;
                yield return null;
            }

            Assert.That(peak, Is.GreaterThan(motor.JumpHeight * 0.8f));
            Assert.That(motor.IsGrounded, Is.True, "The mage never landed.");
        }

        [UnityTest]
        public IEnumerator ExternalMotion_IgnoresInput()
        {
            Vector3 start = motor.transform.position;
            motor.BeginExternalMotion();
            input.Move = Vector2.up;

            yield return new WaitForSeconds(0.2f);

            Assert.That(motor.transform.position, Is.EqualTo(start));
            motor.EndExternalMotion(Vector3.zero, 0f);
        }
    }
}
