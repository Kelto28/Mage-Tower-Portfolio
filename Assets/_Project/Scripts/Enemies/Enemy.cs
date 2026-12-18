using System;
using MageTower.Gameplay;
using MageTower.Player;
using MageTower.Stats;
using UnityEngine;
using UnityEngine.AI;

namespace MageTower.Enemies
{
    // An enemy that fights back: patrols, chases the mage when it sees it, keeps its distance and
    // fires spells with a visible warning first. Decisions live in EnemyBrain; this component
    // senses the world, moves (NavMeshAgent, optional) and fires through EnemySpellCaster.
    // Without a NavMeshAgent, or with Can Move off, it's a turret.
    [RequireComponent(typeof(Health), typeof(Allegiance), typeof(EnemySpellCaster))]
    public sealed class Enemy : MonoBehaviour
    {
        [Header("Behavior")]
        [SerializeField] private EnemyBrainSettings brain = EnemyBrainSettings.Default;

        [Header("Senses")]
        [Tooltip("Eye position for line of sight. Empty = 1.5 m above the pivot.")]
        [SerializeField] private Transform eyePoint;
        [Tooltip("Layers that block line of sight.")]
        [SerializeField] private LayerMask sightMask = ~0;

        [Header("Movement")]
        [Tooltip("Patrol points visited in order. Empty = stands still until it sees the target.")]
        [SerializeField] private Transform[] patrolPoints = Array.Empty<Transform>();
        [Tooltip("Seconds it waits at each patrol point.")]
        [Min(0f)]
        [SerializeField] private float patrolWait = 1.5f;
        [Tooltip("Walking speed while patrolling (m/s).")]
        [Min(0f)]
        [SerializeField] private float patrolSpeed = 2f;
        [Tooltip("Speed while chasing and repositioning (m/s).")]
        [Min(0f)]
        [SerializeField] private float chaseSpeed = 4f;
        [Tooltip("Distance it tries to keep from the target while attacking (m).")]
        [Min(0f)]
        [SerializeField] private float preferredDistance = 10f;
        [Tooltip("Sideways step while attacking, so it isn't a sitting duck (m). 0 = no strafing.")]
        [Min(0f)]
        [SerializeField] private float strafeDistance = 3f;
        [Tooltip("Seconds between strafe direction changes (random between x and y).")]
        [SerializeField] private Vector2 strafeInterval = new Vector2(1.5f, 3f);
        [Tooltip("Turn speed toward the target or the walking direction (degrees/s).")]
        [Min(0f)]
        [SerializeField] private float turnSpeed = 360f;
        [Tooltip("What turns to face the target. Empty = this object (turrets can turn only their head).")]
        [SerializeField] private Transform turnRoot;

        [Header("Hits and death")]
        [Tooltip("A single hit of at least this much damage staggers it. 0 = never staggers.")]
        [Min(0f)]
        [SerializeField] private float staggerDamage = 25f;
        [Tooltip("Seconds the body stays after dying before it's destroyed. 0 = never destroyed.")]
        [Min(0f)]
        [SerializeField] private float corpseLifetime = 2f;

        private const float RepathInterval = 0.25f;

        private EnemyBrain logic;
        private Health health;
        private EnemySpellCaster caster;
        private NavMeshAgent agent;
        private Collider[] colliders;
        private readonly RaycastHit[] sightHits = new RaycastHit[8];

        private Transform target;
        private CharacterController targetController;
        private IDamageable targetHealth;
        private EnemyPerception perception = EnemyPerception.None;
        private float speedMultiplier = 1f;
        private MovementStatus movementStatus;

        private int patrolIndex;
        private float patrolWaitRemaining;
        private float repathTimer;
        private float strafeTimer;
        private float strafeSign = 1f;
        // Set on every state change so the agent doesn't keep walking to the last state's destination.
        private bool needsRepath = true;

        public EnemyBrain Brain => logic;
        public EnemyState State => logic.State;
        public Health Health => health;
        public EnemySpellCaster Caster => caster;
        public bool IsDead => health.IsDead;
        public Transform Target => target;
        /// <summary>Current speed multiplier (slows and hastes). 1 = normal.</summary>
        public float SpeedMultiplier => speedMultiplier;

        public event Action<Enemy> Died;
        public event Action<Enemy> Fired;

        private void Awake()
        {
            health = GetComponent<Health>();
            caster = GetComponent<EnemySpellCaster>();
            agent = GetComponent<NavMeshAgent>();
            colliders = GetComponentsInChildren<Collider>();
            if (turnRoot == null) turnRoot = transform;

            // The serialized settings stay as authored; the brain gets what this body can actually do.
            EnemyBrainSettings settings = brain;
            bool canMove = settings.canMove && agent != null;
            settings.canMove = canMove;
            settings.hasPatrolRoute = canMove && patrolPoints.Length > 0;
            logic = new EnemyBrain(settings);
            logic.StateChanged += (_, _) => needsRepath = true;

            if (agent != null)
            {
                // Rotation is ours: it faces the target while it walks sideways.
                agent.updateRotation = false;
                agent.enabled = canMove;
            }
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
            logic.FireRequested += OnFireRequested;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            logic.FireRequested -= OnFireRequested;
        }

        /// <summary>Slows (below 1) or speeds up (above 1) movement, e.g. from a frost or earth spell.</summary>
        public void SetSpeedMultiplier(float value) => speedMultiplier = Mathf.Max(0f, value);

        // Slows and freezes from spells and difficult terrain.
        private float StatusSpeedMultiplier()
        {
            if (movementStatus == null) TryGetComponent(out movementStatus);
            return movementStatus != null ? movementStatus.SpeedMultiplier : 1f;
        }

        public void SetPatrolPoints(Transform[] points)
        {
            patrolPoints = points ?? Array.Empty<Transform>();
            patrolIndex = 0;
            EnemyBrainSettings settings = logic.Settings;
            settings.hasPatrolRoute = settings.canMove && patrolPoints.Length > 0;
            logic.SetSettings(settings);
        }

        private void Update()
        {
            if (logic.State == EnemyState.Dead) return;

            float dt = Time.deltaTime;
            perception = Sense();
            logic.Tick(dt, perception);
            Move(dt);
            Turn(dt);
        }

        private EnemyPerception Sense()
        {
            if (!ResolveTarget()) return EnemyPerception.None;

            Vector3 eye = EyePosition;
            Vector3 aim = TargetAimPoint;
            float distance = Vector3.Distance(eye, aim);
            if (distance > brain.detectionRange * 1.5f) return new EnemyPerception(true, false, distance);

            return new EnemyPerception(true, HasLineOfSight(eye, aim, distance), distance);
        }

        private bool ResolveTarget()
        {
            GameObject player = PlayerLocator.Current;
            if (player == null)
            {
                target = null;
                return false;
            }

            if (target != player.transform)
            {
                target = player.transform;
                targetController = player.GetComponent<CharacterController>();
                targetHealth = player.GetComponent<IDamageable>();
            }
            // A dead mage is no target: enemies go back to their patrol.
            return targetHealth == null || !targetHealth.IsDead;
        }

        private bool HasLineOfSight(Vector3 eye, Vector3 aim, float distance)
        {
            Vector3 direction = (aim - eye) / Mathf.Max(distance, 0.0001f);
            int count = Physics.RaycastNonAlloc(eye, direction, sightHits, distance, sightMask, QueryTriggerInteraction.Ignore);

            float closest = float.PositiveInfinity;
            Transform blocker = null;
            for (int i = 0; i < count; i++)
            {
                Transform hit = sightHits[i].collider.transform;
                if (hit.IsChildOf(transform)) continue;
                if (sightHits[i].distance < closest)
                {
                    closest = sightHits[i].distance;
                    blocker = hit;
                }
            }
            // Other enemies don't block the view: they're shot through anyway.
            return blocker == null || blocker.IsChildOf(target) || Allegiance.AreAllies(transform, blocker);
        }

        private Vector3 EyePosition => eyePoint != null ? eyePoint.position : transform.position + Vector3.up * 1.5f;

        /// <summary>The target's chest: the center of its CharacterController, or 1 m above its feet.</summary>
        public Vector3 TargetAimPoint
        {
            get
            {
                if (target == null) return transform.position + transform.forward;
                if (targetController != null) return target.TransformPoint(targetController.center);
                return target.position + Vector3.up;
            }
        }

        private Vector3 TargetVelocity => targetController != null ? targetController.velocity : Vector3.zero;

        // Movement

        private void Move(float dt)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;

            switch (logic.State)
            {
                case EnemyState.Patrol:
                    Patrol(dt);
                    break;
                case EnemyState.Chase:
                    MoveTo(target.position, chaseSpeed, dt);
                    break;
                case EnemyState.Attack:
                    Reposition(dt);
                    break;
                default:
                    Stop();
                    break;
            }
        }

        private void Patrol(float dt)
        {
            Transform point = patrolPoints[patrolIndex % patrolPoints.Length];
            if (point == null)
            {
                patrolIndex++;
                return;
            }

            if (agent.pathPending) return;
            bool arrived = !needsRepath && agent.hasPath
                ? agent.remainingDistance <= Mathf.Max(agent.stoppingDistance, 0.4f)
                : (agent.transform.position - point.position).sqrMagnitude < 0.25f;

            if (!arrived)
            {
                MoveTo(point.position, patrolSpeed, dt, repathNow: !agent.hasPath);
                return;
            }

            Stop();
            patrolWaitRemaining -= dt;
            if (patrolWaitRemaining > 0f) return;
            patrolWaitRemaining = patrolWait;
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
            MoveTo(patrolPoints[patrolIndex] != null ? patrolPoints[patrolIndex].position : transform.position,
                patrolSpeed, dt, repathNow: true);
        }

        // Keeps preferredDistance from the target and steps sideways every few seconds.
        private void Reposition(float dt)
        {
            strafeTimer -= dt;
            if (strafeTimer <= 0f)
            {
                strafeTimer = UnityEngine.Random.Range(strafeInterval.x, Mathf.Max(strafeInterval.x, strafeInterval.y));
                strafeSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            }

            Vector3 away = transform.position - target.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f) away = -transform.forward;
            away.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, away) * strafeSign;
            Vector3 desired = target.position + away * preferredDistance + side * strafeDistance;

            if (NavMesh.SamplePosition(desired, out NavMeshHit hit, 2f, agent.areaMask)) desired = hit.position;
            MoveTo(desired, chaseSpeed, dt);
        }

        private void MoveTo(Vector3 destination, float speed, float dt, bool repathNow = false)
        {
            agent.isStopped = false;
            agent.speed = speed * speedMultiplier * StatusSpeedMultiplier();

            repathTimer -= dt;
            if (!repathNow && !needsRepath && repathTimer > 0f && agent.hasPath) return;
            repathTimer = RepathInterval;
            needsRepath = false;
            agent.SetDestination(destination);
        }

        private void Stop()
        {
            if (!agent.isStopped) agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        private void Turn(float dt)
        {
            Vector3 look;
            if (logic.IsAware && target != null && logic.State != EnemyState.Stagger)
            {
                look = target.position - turnRoot.position;
            }
            else if (agent != null && agent.enabled && agent.velocity.sqrMagnitude > 0.05f)
            {
                look = agent.velocity;
            }
            else
            {
                return;
            }

            look.y = 0f;
            if (look.sqrMagnitude < 0.0001f) return;
            Quaternion wanted = Quaternion.LookRotation(look.normalized, Vector3.up);
            turnRoot.rotation = Quaternion.RotateTowards(turnRoot.rotation, wanted, turnSpeed * dt);
        }

        // Combat

        private void OnFireRequested()
        {
            if (target == null) return;
            if (caster.CastAt(TargetAimPoint, TargetVelocity)) Fired?.Invoke(this);
        }

        private void OnDamaged(float amount)
        {
            logic.Alert();
            if (staggerDamage > 0f && amount >= staggerDamage) logic.Stagger();
        }

        private void OnDied()
        {
            logic.Kill();
            if (agent != null && agent.enabled && agent.isOnNavMesh) Stop();
            if (agent != null) agent.enabled = false;
            // The body no longer blocks shots or the player.
            foreach (Collider c in colliders) c.enabled = false;

            Died?.Invoke(this);
            if (corpseLifetime > 0f) Destroy(gameObject, corpseLifetime);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 position = transform.position;
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(position, brain.detectionRange);
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(position, brain.attackRange);
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
            for (int i = 0; i < patrolPoints.Length; i++)
            {
                Transform a = patrolPoints[i];
                Transform b = patrolPoints[(i + 1) % patrolPoints.Length];
                if (a != null && b != null) Gizmos.DrawLine(a.position, b.position);
            }
        }
    }
}
