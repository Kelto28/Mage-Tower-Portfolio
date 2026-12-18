using MageTower.Arena;
using NUnit.Framework;

namespace MageTower.Tests
{
    public class WaveProgressTests
    {
        [Test]
        public void KillingEveryEnemy_ClearsTheWave()
        {
            var progress = new WaveProgress(3);
            progress.StartWave(0, 2);

            Assert.That(progress.EnemyKilled(), Is.False);
            Assert.That(progress.Remaining, Is.EqualTo(1));
            Assert.That(progress.EnemyKilled(), Is.True);
            Assert.That(progress.InWave, Is.False);
            Assert.That(progress.IsVictory, Is.False);
            Assert.That(progress.HasNextWave, Is.True);
        }

        [Test]
        public void ClearingTheLastWave_IsVictory()
        {
            var progress = new WaveProgress(2);
            progress.StartWave(0, 1);
            progress.EnemyKilled();
            progress.StartWave(1, 1);
            progress.EnemyKilled();

            Assert.That(progress.IsVictory, Is.True);
            Assert.That(progress.HasNextWave, Is.False);
        }

        [Test]
        public void AbortedWave_CanBeRetried()
        {
            var progress = new WaveProgress(2);
            progress.StartWave(1, 3);
            progress.EnemyKilled();
            progress.AbortWave();

            Assert.That(progress.InWave, Is.False);
            Assert.That(progress.EnemyKilled(), Is.False, "Kills after an abort don't count.");

            progress.StartWave(1, 3);
            Assert.That(progress.Remaining, Is.EqualTo(3));
            Assert.That(progress.WaveIndex, Is.EqualTo(1));
        }

        [Test]
        public void EmptyWave_ClearsAtOnce()
        {
            var progress = new WaveProgress(1);
            progress.StartWave(0, 0);
            Assert.That(progress.InWave, Is.False);
            Assert.That(progress.IsVictory, Is.True);
        }

        [Test]
        public void NothingHappens_AfterVictory()
        {
            var progress = new WaveProgress(1);
            progress.StartWave(0, 1);
            progress.EnemyKilled();
            progress.StartWave(0, 5);
            Assert.That(progress.Remaining, Is.Zero);
        }
    }
}
