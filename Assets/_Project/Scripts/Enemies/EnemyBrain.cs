using System;
using UnityEngine;

namespace MageTower.Enemies
{
    public enum EnemyState
    {
        Idle,
        Patrol,
        Chase,
        Attack,
        Stagger,
        Dead
    }

    /// <summary>What the enemy knows about its target this frame.</summary>
    public readonly struct EnemyPerception
    {
        public readonly bool HasTarget;
        public readonly bool CanSeeTarget;
        public readonly float Distance;

        public EnemyPerception(bool hasTarget, bool canSeeTarget, float distance)
        {
            HasTarget = hasTarget;
            CanSeeTarget = canSeeTarget;
            Distance = distance;
        }

        public static EnemyPerception None => new EnemyPerception(false, false, float.PositiveInfinity);
    }

    [Serializable]
    public struct EnemyBrainSettings
    {
        [Tooltip("Sees the target within this distance, if nothing blocks the line of sight (m).")]
        [Min(0f)] public float detectionRange;
        [Tooltip("Seconds it keeps chasing after losing sight of the target.")]
        [Min(0f)] public float memoryTime;
        [Tooltip("Starts attacking within this distance (m).")]
        [Min(0f)] public float attackRange;
        [Tooltip("Keeps attacking until the target is this much farther than the attack range (x attack range). " +
                 "Stops it flickering between chase and attack at the edge.")]
        [Min(1f)] public float attackRangeHysteresis;
        [Tooltip("Warning time before every shot (s): the staff glows so the player can react.")]
        [Min(0f)] public float windupTime;
        [Tooltip("Seconds between the end of one shot and the start of the next warning.")]
        [Min(0f)] public float attackCooldown;
        [Tooltip("Seconds it stays stunned after a heavy hit.")]
        [Min(0f)] public float staggerTime;
        [Tooltip("Off for turrets: they never patrol or chase, they only turn and shoot.")]
        public bool canMove;
        [Tooltip("Walks its patrol route when it has no target (needs canMove).")]
        public bool hasPatrolRoute;

        public static EnemyBrainSettings Default => new EnemyBrainSettings
        {
            detectionRange = 22f,
            memoryTime = 3f,
            attackRange = 14f,
            attackRangeHysteresis = 1.2f,
            windupTime = 0.5f,
            attackCooldown = 1.4f,
            staggerTime = 0.6f,
            canMove = true,
            hasPatrolRoute = true
        };
    }

    /// <summary>
    /// Enemy decisions as plain C#: which state it's in and when it fires. It knows nothing about
    /// Unity objects; <see cref="Enemy"/> feeds it a perception every frame and acts on its
    /// state and events, which keeps it easy to test.
    /// </summary>
    public sealed class EnemyBrain
    {
        private EnemyBrainSettings settings;
        private float memory;
        private float staggerRemaining;
        private float windupRemaining;
        private float cooldownRemaining;

        public EnemyBrain(EnemyBrainSettings settings)
        {
            this.settings = settings;
            State = InitialState;
        }

        public EnemyState State { get; private set; }
        public float StateTime { get; private set; }
        public bool IsWindingUp { get; private set; }
        /// <summary>0 to 1 while the warning before a shot plays.</summary>
        public float WindupProgress => IsWindingUp && settings.windupTime > 0f
            ? 1f - windupRemaining / settings.windupTime
            : 0f;
        /// <summary>Has seen the target recently (chasing, attacking or a turret tracking it).</summary>
        public bool IsAware => memory > 0f;
        public EnemyBrainSettings Settings => settings;

        public event Action<EnemyState, EnemyState> StateChanged;
        public event Action WindupStarted;
        public event Action WindupCancelled;
        public event Action FireRequested;

        private EnemyState InitialState =>
            settings.canMove && settings.hasPatrolRoute ? EnemyState.Patrol : EnemyState.Idle;

        public void SetSettings(EnemyBrainSettings value) => settings = value;

        public void Tick(float deltaTime, in EnemyPerception perception)
        {
            if (State == EnemyState.Dead) return;
            StateTime += deltaTime;
            cooldownRemaining = Mathf.Max(0f, cooldownRemaining - deltaTime);

            if (perception.HasTarget && perception.CanSeeTarget && perception.Distance <= settings.detectionRange)
            {
                memory = Mathf.Max(settings.memoryTime, 0.0001f);
            }
            else
            {
                memory = perception.HasTarget ? Mathf.Max(0f, memory - deltaTime) : 0f;
            }

            if (State == EnemyState.Stagger)
            {
                staggerRemaining -= deltaTime;
                if (staggerRemaining > 0f) return;
            }

            SetState(ChooseState(perception));
            if (State == EnemyState.Attack) TickAttack(deltaTime);
        }

        private EnemyState ChooseState(in EnemyPerception perception)
        {
            if (!IsAware) return InitialState;

            float range = settings.attackRange;
            // Already attacking: a little more range before giving up.
            if (State == EnemyState.Attack) range *= Mathf.Max(1f, settings.attackRangeHysteresis);
            if (perception.CanSeeTarget && perception.Distance <= range) return EnemyState.Attack;

            return settings.canMove ? EnemyState.Chase : EnemyState.Idle;
        }

        private void TickAttack(float deltaTime)
        {
            if (!IsWindingUp)
            {
                if (cooldownRemaining > 0f) return;
                IsWindingUp = true;
                windupRemaining = settings.windupTime;
                WindupStarted?.Invoke();
            }

            windupRemaining -= deltaTime;
            if (windupRemaining > 0f) return;

            IsWindingUp = false;
            cooldownRemaining = settings.attackCooldown;
            FireRequested?.Invoke();
        }

        /// <summary>Interrupts whatever it was doing (including a shot about to fire).</summary>
        public void Stagger()
        {
            if (State == EnemyState.Dead || settings.staggerTime <= 0f) return;
            staggerRemaining = settings.staggerTime;
            SetState(EnemyState.Stagger);
        }

        /// <summary>Being hit reveals where the attacker is, even from behind.</summary>
        public void Alert()
        {
            if (State == EnemyState.Dead) return;
            memory = Mathf.Max(memory, Mathf.Max(settings.memoryTime, 0.0001f));
        }

        public void Kill() => SetState(EnemyState.Dead);

        public void Reset()
        {
            memory = 0f;
            staggerRemaining = 0f;
            cooldownRemaining = 0f;
            CancelWindup();
            State = InitialState;
            StateTime = 0f;
        }

        private void SetState(EnemyState next)
        {
            if (next == State) return;
            // Leaving Attack (or being staggered or killed) drops the shot that was being prepared.
            if (State == EnemyState.Attack) CancelWindup();

            EnemyState previous = State;
            State = next;
            StateTime = 0f;
            StateChanged?.Invoke(previous, next);
        }

        private void CancelWindup()
        {
            if (!IsWindingUp) return;
            IsWindingUp = false;
            windupRemaining = 0f;
            WindupCancelled?.Invoke();
        }
    }
}
