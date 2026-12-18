namespace MageTower.Arena
{
    /// <summary>
    /// Wave bookkeeping as plain C#: which wave is running, how many enemies are left, and
    /// whether the arena is won. <see cref="WaveDirector"/> drives it; tests drive it directly.
    /// </summary>
    public sealed class WaveProgress
    {
        public WaveProgress(int waveCount)
        {
            WaveCount = waveCount < 0 ? 0 : waveCount;
            WaveIndex = -1;
        }

        public int WaveCount { get; }
        /// <summary>0-based. -1 before the first wave.</summary>
        public int WaveIndex { get; private set; }
        public int Remaining { get; private set; }
        public bool InWave { get; private set; }
        public bool IsVictory { get; private set; }
        public bool HasNextWave => WaveIndex + 1 < WaveCount;
        public bool IsLastWave => WaveIndex == WaveCount - 1;

        public void StartWave(int index, int enemyCount)
        {
            if (IsVictory || index < 0 || index >= WaveCount) return;
            WaveIndex = index;
            Remaining = enemyCount < 0 ? 0 : enemyCount;
            InWave = true;
            // An empty wave clears at once.
            if (Remaining == 0) CompleteWave();
        }

        /// <summary>Returns true when that kill cleared the wave.</summary>
        public bool EnemyKilled()
        {
            if (!InWave || Remaining <= 0) return false;
            Remaining--;
            if (Remaining > 0) return false;
            CompleteWave();
            return true;
        }

        /// <summary>Stops the current wave without clearing it (the player died); it can be started again.</summary>
        public void AbortWave()
        {
            InWave = false;
            Remaining = 0;
        }

        private void CompleteWave()
        {
            InWave = false;
            if (IsLastWave) IsVictory = true;
        }
    }
}
