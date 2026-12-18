using MageTower.Enemies;
using NUnit.Framework;

namespace MageTower.Tests
{
    public class EnemyBrainTests
    {
        private const float Dt = 0.05f;

        private static EnemyBrainSettings Settings(bool canMove = true, bool patrol = true)
        {
            EnemyBrainSettings settings = EnemyBrainSettings.Default;
            settings.detectionRange = 20f;
            settings.attackRange = 10f;
            settings.attackRangeHysteresis = 1.2f;
            settings.memoryTime = 1f;
            settings.windupTime = 0.5f;
            settings.attackCooldown = 1f;
            settings.staggerTime = 0.5f;
            settings.canMove = canMove;
            settings.hasPatrolRoute = patrol;
            return settings;
        }

        private static EnemyPerception Seen(float distance) => new EnemyPerception(true, true, distance);
        private static EnemyPerception Hidden(float distance) => new EnemyPerception(true, false, distance);

        // Whole frames, so float drift can't add or drop one.
        private static void Run(EnemyBrain brain, EnemyPerception perception, int frames)
        {
            for (int i = 0; i < frames; i++) brain.Tick(Dt, perception);
        }

        [Test]
        public void StartsPatrolling_WhenItHasARoute()
        {
            Assert.That(new EnemyBrain(Settings()).State, Is.EqualTo(EnemyState.Patrol));
            Assert.That(new EnemyBrain(Settings(patrol: false)).State, Is.EqualTo(EnemyState.Idle));
            Assert.That(new EnemyBrain(Settings(canMove: false)).State, Is.EqualTo(EnemyState.Idle));
        }

        [Test]
        public void SeeingTheTarget_OutOfAttackRange_Chases()
        {
            var brain = new EnemyBrain(Settings());
            brain.Tick(Dt, Seen(15f));
            Assert.That(brain.State, Is.EqualTo(EnemyState.Chase));
        }

        [Test]
        public void TargetBeyondDetectionRange_IsIgnored()
        {
            var brain = new EnemyBrain(Settings());
            brain.Tick(Dt, Seen(25f));
            Assert.That(brain.State, Is.EqualTo(EnemyState.Patrol));
            Assert.That(brain.IsAware, Is.False);
        }

        [Test]
        public void InAttackRange_WarnsBeforeFiring()
        {
            var brain = new EnemyBrain(Settings());
            int windups = 0, shots = 0;
            brain.WindupStarted += () => windups++;
            brain.FireRequested += () => shots++;

            brain.Tick(Dt, Seen(8f));
            Assert.That(brain.State, Is.EqualTo(EnemyState.Attack));
            Assert.That(windups, Is.EqualTo(1));
            Assert.That(shots, Is.Zero, "It must not fire on the same frame it starts warning.");

            Run(brain, Seen(8f), 12);
            Assert.That(shots, Is.EqualTo(1));
        }

        [Test]
        public void WaitsForTheCooldown_BetweenShots()
        {
            var brain = new EnemyBrain(Settings());
            int shots = 0;
            brain.FireRequested += () => shots++;

            // Warning 0.5 s + cooldown 1 s + warning 0.5 s = second shot at ~2 s (frame ~40-43).
            Run(brain, Seen(8f), 36);
            Assert.That(shots, Is.EqualTo(1));
            Run(brain, Seen(8f), 12);
            Assert.That(shots, Is.EqualTo(2));
        }

        [Test]
        public void LosingSight_CancelsTheShotAndChases()
        {
            var brain = new EnemyBrain(Settings());
            int cancelled = 0, shots = 0;
            brain.WindupCancelled += () => cancelled++;
            brain.FireRequested += () => shots++;

            brain.Tick(Dt, Seen(8f));
            brain.Tick(Dt, Hidden(8f));

            Assert.That(brain.State, Is.EqualTo(EnemyState.Chase));
            Assert.That(cancelled, Is.EqualTo(1));
            Run(brain, Hidden(8f), 12);
            Assert.That(shots, Is.Zero);
        }

        [Test]
        public void Hysteresis_KeepsAttackingJustOutsideRange()
        {
            var brain = new EnemyBrain(Settings());
            brain.Tick(Dt, Seen(9f));
            brain.Tick(Dt, Seen(11f));
            Assert.That(brain.State, Is.EqualTo(EnemyState.Attack));
            brain.Tick(Dt, Seen(12.5f));
            Assert.That(brain.State, Is.EqualTo(EnemyState.Chase));
        }

        [Test]
        public void ForgetsTheTarget_AfterTheMemoryTime()
        {
            var brain = new EnemyBrain(Settings());
            brain.Tick(Dt, Seen(15f));
            Run(brain, Hidden(15f), 24);
            Assert.That(brain.IsAware, Is.False);
            Assert.That(brain.State, Is.EqualTo(EnemyState.Patrol));
        }

        [Test]
        public void Stagger_InterruptsTheShot_ThenResumes()
        {
            var brain = new EnemyBrain(Settings());
            int shots = 0;
            brain.FireRequested += () => shots++;

            brain.Tick(Dt, Seen(8f));
            brain.Stagger();
            Assert.That(brain.State, Is.EqualTo(EnemyState.Stagger));
            Assert.That(brain.IsWindingUp, Is.False);

            Run(brain, Seen(8f), 8);
            Assert.That(brain.State, Is.EqualTo(EnemyState.Stagger));
            Assert.That(shots, Is.Zero);

            Run(brain, Seen(8f), 4);
            Assert.That(brain.State, Is.EqualTo(EnemyState.Attack));
        }

        [Test]
        public void Turret_NeverChases()
        {
            var brain = new EnemyBrain(Settings(canMove: false));
            brain.Tick(Dt, Seen(15f));
            Assert.That(brain.State, Is.EqualTo(EnemyState.Idle));
            Assert.That(brain.IsAware, Is.True);
            brain.Tick(Dt, Seen(8f));
            Assert.That(brain.State, Is.EqualTo(EnemyState.Attack));
        }

        [Test]
        public void BeingHitFromBehind_MakesItAware()
        {
            var brain = new EnemyBrain(Settings());
            brain.Alert();
            brain.Tick(Dt, Hidden(15f));
            Assert.That(brain.State, Is.EqualTo(EnemyState.Chase));
        }

        [Test]
        public void Dead_StaysDead()
        {
            var brain = new EnemyBrain(Settings());
            int shots = 0;
            brain.FireRequested += () => shots++;
            brain.Kill();
            brain.Stagger();
            Run(brain, Seen(5f), 40);
            Assert.That(brain.State, Is.EqualTo(EnemyState.Dead));
            Assert.That(shots, Is.Zero);
        }
    }
}
