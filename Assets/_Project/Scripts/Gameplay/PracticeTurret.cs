using MageTower.Player;
using MageTower.Spells;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Gameplay
{
    // Stationary target that shoots a spell at the player on a fixed rhythm, for practicing the
    // shield and the parry. Placeholder until the real enemies arrive: it fires any SpellDefinition,
    // so swapping it for an enemy later doesn't touch the spell side.
    public sealed class PracticeTurret : MonoBehaviour
    {
        [Header("Spell")]
        [Tooltip("Spell it fires (its delivery and effects are used as is; no mana or cooldown).")]
        [SerializeField] private SpellDefinition spell;
        [Tooltip("Where shots come out. Keep it outside the turret's colliders.")]
        [SerializeField] private Transform muzzle;

        [Header("Rhythm")]
        [Tooltip("Seconds between shots.")]
        [Min(0.2f)]
        [SerializeField] private float fireInterval = 2.5f;
        [Tooltip("Warning glow before each shot (s).")]
        [Min(0f)]
        [SerializeField] private float telegraphTime = 0.5f;
        [Tooltip("Random offset on the first shot, so several turrets don't fire in sync.")]
        [Min(0f)]
        [SerializeField] private float startDelayJitter = 1f;

        [Header("Aim")]
        [Tooltip("Only fires when the player is this close (m).")]
        [Min(1f)]
        [SerializeField] private float range = 30f;
        [Tooltip("Aim this high above the player's feet (chest).")]
        [SerializeField] private float aimHeight = 1.1f;
        [Tooltip("Part that turns to face the player (yaw only). Empty = nothing turns.")]
        [SerializeField] private Transform head;
        [Tooltip("Degrees per second.")]
        [Min(0f)]
        [SerializeField] private float turnSpeed = 240f;

        [Header("Warning glow")]
        [Tooltip("Renderer that lights up before a shot.")]
        [SerializeField] private Renderer glowRenderer;
        [SerializeField] private Color idleGlow = new Color(0.4f, 0.1f, 0.1f);
        [SerializeField] private Color chargedGlow = new Color(1f, 0.3f, 0.2f);
        [Tooltip("Glow scale at the moment of firing.")]
        [Min(1f)]
        [SerializeField] private float chargedScale = 1.6f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Health health;
        private Transform player;
        private MaterialPropertyBlock block;
        private Vector3 glowBaseScale = Vector3.one;
        private float nextShotTime;

        public SpellDefinition Spell => spell;

        private void Awake()
        {
            health = GetComponent<Health>();
            block = new MaterialPropertyBlock();
            if (glowRenderer != null) glowBaseScale = glowRenderer.transform.localScale;
        }

        private void OnEnable() => nextShotTime = Time.time + fireInterval + Random.Range(0f, startDelayJitter);

        private void Update()
        {
            if (player == null)
            {
                GameObject found = PlayerLocator.Current;
                if (found != null) player = found.transform;
            }

            bool alive = health == null || !health.IsDead;
            bool inRange = alive && player != null &&
                           (player.position - transform.position).sqrMagnitude <= range * range;

            if (!inRange)
            {
                // Out of range or dead: the countdown restarts, so it never fires the moment you step in.
                nextShotTime = Mathf.Max(nextShotTime, Time.time + telegraphTime);
                SetGlow(0f);
                return;
            }

            Vector3 target = player.position + Vector3.up * aimHeight;
            TurnHead(target);

            float charge = telegraphTime > 0f ? 1f - Mathf.Clamp01((nextShotTime - Time.time) / telegraphTime) : 0f;
            SetGlow(charge);

            if (Time.time >= nextShotTime)
            {
                Fire(target);
                nextShotTime = Time.time + fireInterval;
            }
        }

        private void TurnHead(Vector3 target)
        {
            if (head == null) return;
            Vector3 flat = target - head.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.0001f) return;
            head.rotation = Quaternion.RotateTowards(head.rotation, Quaternion.LookRotation(flat), turnSpeed * Time.deltaTime);
        }

        public void Fire(Vector3 target)
        {
            if (spell == null || spell.Delivery == null) return;
            Vector3 origin = muzzle != null ? muzzle.position : transform.position + Vector3.up * aimHeight;
            Vector3 toTarget = target - origin;
            if (toTarget.sqrMagnitude < 0.0001f) return;

            // No SpellCaster: the shot has no owner, and the shield reflects it back to this muzzle.
            var context = new SpellCastContext(null, transform, spell, origin, toTarget.normalized, target, SpellStats.Default);
            if (spell.Delivery.CanCast(context)) spell.Delivery.Cast(context);
        }

        private void SetGlow(float charge)
        {
            if (glowRenderer == null) return;
            glowRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, Color.Lerp(idleGlow, chargedGlow, charge));
            glowRenderer.SetPropertyBlock(block);
            glowRenderer.transform.localScale = glowBaseScale * Mathf.Lerp(1f, chargedScale, charge * charge);
        }
    }
}
