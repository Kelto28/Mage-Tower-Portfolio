using System;
using System.Collections;
using System.Collections.Generic;
using MageTower.Enemies;
using MageTower.Player;
using MageTower.Spells;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Arena
{
    public enum ArenaPhase
    {
        Waiting,
        Countdown,
        Fighting,
        BetweenWaves,
        PlayerDown,
        Victory
    }

    [Serializable]
    public sealed class WaveSpawn
    {
        [Tooltip("Enemy prefab (needs an Enemy component).")]
        public Enemy prefab;
        [Min(1)] public int count = 1;
    }

    [Serializable]
    public sealed class Wave
    {
        [Tooltip("Shown on screen when the wave starts. Empty = \"Oleada N\".")]
        public string title;
        public List<WaveSpawn> spawns = new List<WaveSpawn>();

        public int EnemyCount
        {
            get
            {
                int total = 0;
                foreach (WaveSpawn spawn in spawns)
                {
                    if (spawn != null && spawn.prefab != null) total += Mathf.Max(1, spawn.count);
                }
                return total;
            }
        }
    }

    // Runs the arena: spawns each wave around the edge, waits for it to be cleared, and declares
    // victory after the last one. If the mage dies, the current wave's enemies vanish and that
    // wave starts again once the mage is back.
    public sealed class WaveDirector : MonoBehaviour
    {
        [Header("Waves")]
        [SerializeField] private List<Wave> waves = new List<Wave>();

        [Header("Spawning")]
        [Tooltip("Where enemies appear. The ones farthest from the mage are used first.")]
        [SerializeField] private Transform[] spawnPoints = Array.Empty<Transform>();
        [Tooltip("Patrol route given to every spawned enemy (optional).")]
        [SerializeField] private Transform[] patrolPoints = Array.Empty<Transform>();
        [Tooltip("Spawned at each enemy's position as it appears (particles, sound...). Optional.")]
        [SerializeField] private GameObject spawnEffectPrefab;
        [Tooltip("Seconds between one enemy appearing and the next.")]
        [Min(0f)]
        [SerializeField] private float spawnInterval = 0.35f;

        [Header("Timing")]
        [Tooltip("Start the first wave on its own when the scene starts.")]
        [SerializeField] private bool autoStart = true;
        [Tooltip("Countdown before each wave (s).")]
        [Min(0f)]
        [SerializeField] private float countdown = 3f;
        [Tooltip("Pause after clearing a wave, before the next countdown (s).")]
        [Min(0f)]
        [SerializeField] private float timeBetweenWaves = 2f;

        private readonly List<Enemy> alive = new List<Enemy>();
        private WaveProgress progress;
        private Coroutine routine;
        private Health playerHealth;
        private float startTime = -1f;
        private float finishTime = -1f;
        // The wave being counted down, fought or waited for: the one retried if the mage dies.
        private int upcomingWave;

        public ArenaPhase Phase { get; private set; } = ArenaPhase.Waiting;
        /// <summary>1-based, for display. 0 before the first wave.</summary>
        public int CurrentWave => progress != null ? progress.WaveIndex + 1 : 0;
        public int WaveCount => waves.Count;
        /// <summary>1-based number of the wave being counted down, fought or waited for.</summary>
        public int UpcomingWave => upcomingWave + 1;
        public int Remaining => progress != null ? progress.Remaining : 0;
        /// <summary>Seconds left of the countdown or the pause between waves.</summary>
        public float PhaseTimeLeft { get; private set; }
        /// <summary>Seconds since the first wave started (frozen on victory).</summary>
        public float ElapsedTime => startTime < 0f ? 0f : (finishTime >= 0f ? finishTime : Time.time) - startTime;
        public IReadOnlyList<Wave> Waves => waves;

        public event Action<ArenaPhase> PhaseChanged;
        /// <summary>1-based wave number and total.</summary>
        public event Action<int, int> WaveStarted;
        public event Action<int> WaveCleared;
        public event Action<int> RemainingChanged;
        public event Action<float> Won;

        public string WaveTitle(int waveNumber)
        {
            if (waveNumber < 1 || waveNumber > waves.Count) return string.Empty;
            string title = waves[waveNumber - 1].title;
            return string.IsNullOrEmpty(title) ? $"Oleada {waveNumber}" : title;
        }

        private void Awake() => progress = new WaveProgress(waves.Count);

        private void Start()
        {
            if (PlayerLocator.TryGet(out playerHealth))
            {
                playerHealth.Died += OnPlayerDied;
                playerHealth.Revived += OnPlayerRevived;
            }
            if (autoStart) Begin();
        }

        private void OnDestroy()
        {
            if (playerHealth == null) return;
            playerHealth.Died -= OnPlayerDied;
            playerHealth.Revived -= OnPlayerRevived;
        }

        /// <summary>Starts the first wave (after the countdown). Does nothing once started.</summary>
        public void Begin()
        {
            if (Phase != ArenaPhase.Waiting || waves.Count == 0) return;
            routine = StartCoroutine(RunWave(0));
        }

        private IEnumerator RunWave(int index)
        {
            upcomingWave = index;
            SetPhase(ArenaPhase.Countdown);
            yield return Wait(countdown);

            if (startTime < 0f) startTime = Time.time;
            Wave wave = waves[index];
            progress.StartWave(index, wave.EnemyCount);
            SetPhase(ArenaPhase.Fighting);
            WaveStarted?.Invoke(index + 1, waves.Count);
            RemainingChanged?.Invoke(progress.Remaining);

            List<Transform> points = SpawnPointsFarthestFirst();
            int spawned = 0;
            foreach (WaveSpawn spawn in wave.spawns)
            {
                if (spawn == null || spawn.prefab == null) continue;
                for (int i = 0; i < Mathf.Max(1, spawn.count); i++)
                {
                    Transform point = points.Count > 0 ? points[spawned % points.Count] : transform;
                    Spawn(spawn.prefab, point);
                    spawned++;
                    if (spawnInterval > 0f) yield return new WaitForSeconds(spawnInterval);
                }
            }

            routine = null;
            // An empty wave counts as cleared straight away.
            if (!progress.InWave && Phase == ArenaPhase.Fighting) OnWaveCleared();
        }

        private IEnumerator NextWaveAfterPause(int index)
        {
            upcomingWave = index;
            SetPhase(ArenaPhase.BetweenWaves);
            yield return Wait(timeBetweenWaves);
            routine = StartCoroutine(RunWave(index));
        }

        private IEnumerator Wait(float seconds)
        {
            PhaseTimeLeft = seconds;
            while (PhaseTimeLeft > 0f)
            {
                yield return null;
                PhaseTimeLeft -= Time.deltaTime;
            }
            PhaseTimeLeft = 0f;
        }

        private void Spawn(Enemy prefab, Transform point)
        {
            // Face the middle of the arena.
            Vector3 toCenter = transform.position - point.position;
            toCenter.y = 0f;
            Quaternion rotation = toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter) : point.rotation;

            Enemy enemy = Instantiate(prefab, point.position, rotation);
            if (patrolPoints.Length > 0) enemy.SetPatrolPoints(patrolPoints);
            enemy.Died += OnEnemyDied;
            alive.Add(enemy);

            if (spawnEffectPrefab != null)
            {
                GameObject effect = Instantiate(spawnEffectPrefab, point.position, rotation);
                Destroy(effect, 3f);
            }
        }

        private List<Transform> SpawnPointsFarthestFirst()
        {
            var points = new List<Transform>();
            foreach (Transform point in spawnPoints)
            {
                if (point != null) points.Add(point);
            }

            GameObject player = PlayerLocator.Current;
            if (player != null)
            {
                Vector3 p = player.transform.position;
                points.Sort((a, b) => (b.position - p).sqrMagnitude.CompareTo((a.position - p).sqrMagnitude));
            }
            return points;
        }

        private void OnEnemyDied(Enemy enemy)
        {
            enemy.Died -= OnEnemyDied;
            alive.Remove(enemy);
            if (Phase != ArenaPhase.Fighting) return;

            bool cleared = progress.EnemyKilled();
            RemainingChanged?.Invoke(progress.Remaining);
            if (cleared) OnWaveCleared();
        }

        private void OnWaveCleared()
        {
            WaveCleared?.Invoke(progress.WaveIndex + 1);
            if (progress.IsVictory)
            {
                finishTime = Time.time;
                SetPhase(ArenaPhase.Victory);
                Won?.Invoke(ElapsedTime);
                return;
            }
            // The spawn routine may still be waiting out its last interval.
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(NextWaveAfterPause(progress.WaveIndex + 1));
        }

        private void OnPlayerDied()
        {
            if (Phase == ArenaPhase.Victory || Phase == ArenaPhase.Waiting) return;

            if (routine != null) StopCoroutine(routine);
            routine = null;
            progress.AbortWave();
            ClearEnemies();
            SetPhase(ArenaPhase.PlayerDown);
        }

        private void OnPlayerRevived()
        {
            if (Phase != ArenaPhase.PlayerDown) return;
            routine = StartCoroutine(RunWave(upcomingWave));
        }

        private void ClearEnemies()
        {
            foreach (Enemy enemy in alive)
            {
                if (enemy == null) continue;
                enemy.Died -= OnEnemyDied;
                Destroy(enemy.gameObject);
            }
            alive.Clear();

            // Their shots in flight too, so the mage doesn't respawn into a stray missile.
            foreach (SpellProjectile projectile in FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None))
            {
                Transform caster = projectile.CastContext.CasterRoot;
                // A destroyed caster was one of the enemies just cleared.
                if (caster == null || Allegiance.Of(caster) == Team.Enemy)
                {
                    Destroy(projectile.gameObject);
                }
            }
        }

        private void SetPhase(ArenaPhase phase)
        {
            if (Phase == phase) return;
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.35f, 0.25f, 0.8f);
            foreach (Transform point in spawnPoints)
            {
                if (point == null) continue;
                Gizmos.DrawWireSphere(point.position + Vector3.up * 0.5f, 0.5f);
                Gizmos.DrawLine(point.position, point.position + Vector3.up * 2f);
            }
        }
    }
}
