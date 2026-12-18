using System;
using System.Collections;
using MageTower.Gameplay;
using MageTower.Input;
using MageTower.Player;
using MageTower.Spells;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Abilities
{
    // Held shield: a dome in front of the mage, facing where the camera aims. Costs mana to raise
    // and per second while up, soaks damage from what it blocks and breaks when that runs out.
    // Raising it just before a projectile lands (the parry window) sends the projectile back.
    // No casting while it's up (SpellCaster checks IsRaised).
    [DisallowMultipleComponent]
    public sealed class SpellShield : MonoBehaviour, ISpellBlocker
    {
        [Tooltip("Shield tuning. Empty = built-in defaults.")]
        [SerializeField] private ShieldDefinition definition;
        [Tooltip("Height of the dome center above the mage's feet (m).")]
        [SerializeField] private float centerHeight = 1.1f;
        [Tooltip("Turn the mage toward the shield while it's up, so it strafes behind it.")]
        [SerializeField] private bool faceShieldDirection = true;

        private IShieldInput input;
        private Mana mana;
        private Health health;
        private MageMotor motor;
        private BlinkAbility blink;
        private SpellCaster caster;
        private Transform cameraTransform;
        private ShieldDefinition runtimeDefault;

        private bool raised;
        private bool broken;
        private bool wasHeld;
        private float raisedTime = float.NegativeInfinity;
        private float readyTime;
        private float lastHitTime = float.NegativeInfinity;
        private float shieldHealth;
        private Vector3 facing = Vector3.forward;
        private Coroutine hitStop;
        private float timeScaleBeforeHitStop = 1f;

        public event Action Raised;
        public event Action Lowered;
        // Absorbed hit (projectile or beam tick).
        public event Action<SpellBlockEvent> Blocked;
        // Perfect parry: the projectile goes back.
        public event Action<SpellBlockEvent> Parried;
        public event Action Broken;
        // Ready again after breaking.
        public event Action Restored;

        public ShieldDefinition Definition => definition != null ? definition : GetDefault();
        public Transform Owner => transform;
        public bool IsRaised => raised;
        public bool IsBroken => broken;
        public float Health => shieldHealth;
        public float MaxHealth => Definition.MaxHealth;
        public float HealthNormalized => MaxHealth > 0f ? shieldHealth / MaxHealth : 0f;
        public Vector3 Facing => facing;
        public Vector3 Center => transform.position + Vector3.up * centerHeight;
        public float CooldownRemaining => Mathf.Max(0f, readyTime - Time.time);
        public bool InParryWindow => raised && Time.time - raisedTime <= Definition.ParryWindow;

        private void Awake()
        {
            input ??= GetComponent<IShieldInput>();
            mana = GetComponent<Mana>();
            health = GetComponent<Health>();
            motor = GetComponent<MageMotor>();
            blink = GetComponent<BlinkAbility>();
            caster = GetComponent<SpellCaster>();
            shieldHealth = Definition.MaxHealth;
            facing = FlatForward(transform.forward);
        }

        private void Start()
        {
            if (Camera.main != null) cameraTransform = Camera.main.transform;
        }

        private void OnDisable()
        {
            Lower(0f);
            EndHitStop();
        }

        private void OnDestroy()
        {
            SpellBlockers.Unregister(this);
            if (runtimeDefault != null) Destroy(runtimeDefault);
        }

        public void SetInput(IShieldInput source) => input = source;

        // Swapping the shield starts the new one at full health.
        public void SetDefinition(ShieldDefinition newDefinition)
        {
            definition = newDefinition;
            shieldHealth = Definition.MaxHealth;
            broken = false;
        }

        private void Update()
        {
            ShieldDefinition def = Definition;
            UpdateRecovery(def, Time.deltaTime);

            bool held = input != null && input.ShieldHeld && !IsBlocked();
            bool pressed = held && !wasHeld;
            wasHeld = held;

            if (raised)
            {
                if (!held)
                {
                    Lower(def.LowerCooldown);
                    return;
                }

                float drain = def.ManaPerSecond * Time.deltaTime;
                if (drain > 0f && mana != null && !mana.TryConsume(drain))
                {
                    Lower(def.LowerCooldown);
                    return;
                }

                UpdateFacing();
            }
            else if (held && !broken && Time.time >= readyTime)
            {
                // Only a fresh press warns about mana; holding just waits until there's enough.
                TryRaise(def, warnIfShort: pressed);
            }
        }

        private void LateUpdate()
        {
            // After the motor has turned toward the movement direction.
            if (raised && faceShieldDirection && motor != null) motor.FaceDirection(facing);
        }

        private bool IsBlocked()
        {
            if (health != null && health.IsDead) return true;
            if (blink != null && blink.IsBlinking) return true;
            return motor != null && motor.IsUnderExternalControl;
        }

        private void TryRaise(ShieldDefinition def, bool warnIfShort)
        {
            float cost = def.RaiseManaCost;
            if (cost > 0f && mana != null)
            {
                bool paid = warnIfShort ? mana.TryConsume(cost) : mana.TrySpend(cost);
                if (!paid) return;
            }

            raised = true;
            raisedTime = Time.time;
            UpdateFacing();
            SpellBlockers.Register(this);
            // Cleared on lowering; the long duration only stands in for "while raised".
            if (def.MoveSlow > 0f) MovementStatus.For(this).ApplySlow(this, def.MoveSlow, 3600f, Color.clear);
            if (caster != null && caster.IsChanneling) caster.EndChannel();
            Raised?.Invoke();
        }

        private void Lower(float cooldown)
        {
            if (!raised) return;
            raised = false;
            SpellBlockers.Unregister(this);
            if (TryGetComponent(out MovementStatus status)) status.Clear(this);
            readyTime = Mathf.Max(readyTime, Time.time + cooldown);
            Lowered?.Invoke();
        }

        private void UpdateRecovery(ShieldDefinition def, float dt)
        {
            if (broken)
            {
                if (Time.time < readyTime) return;
                broken = false;
                shieldHealth = Mathf.Max(shieldHealth, def.MaxHealth * def.HealthAfterBreak);
                Restored?.Invoke();
                return;
            }

            if (shieldHealth < def.MaxHealth && Time.time - lastHitTime >= def.RegenDelay)
            {
                shieldHealth = Mathf.Min(def.MaxHealth, shieldHealth + def.RegenPerSecond * dt);
            }
        }

        private void UpdateFacing()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            Vector3 forward = cameraTransform != null ? cameraTransform.forward : transform.forward;
            facing = FlatForward(forward);
        }

        private Vector3 FlatForward(Vector3 forward)
        {
            forward.y = 0f;
            return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
        }

        // ISpellBlocker

        public bool TryIntersect(Vector3 origin, Vector3 direction, float distance, float radius, out SpellBlockPoint point)
        {
            point = default;
            if (!raised) return false;
            ShieldDefinition def = Definition;
            return SpellBlockers.IntersectArc(Center, def.Radius, facing, def.ArcAngle, origin, direction, distance,
                radius, out point);
        }

        public SpellBlockResult Block(in SpellBlockEvent blocked)
        {
            ShieldDefinition def = Definition;

            if (blocked.CanReflect && InParryWindow)
            {
                Parried?.Invoke(blocked);
                StartHitStop(def);
                return SpellBlockResult.Reflect(BuildReflectedCast(blocked, def), def.ParrySpeedMultiplier);
            }

            shieldHealth -= blocked.Damage * def.DamageTakenMultiplier;
            lastHitTime = Time.time;
            Blocked?.Invoke(blocked);
            if (shieldHealth <= 0f) Break(def);
            return SpellBlockResult.Absorbed;
        }

        // Back toward where the shot came from, now cast by the mage.
        private SpellCastContext BuildReflectedCast(in SpellBlockEvent blocked, ShieldDefinition def)
        {
            Vector3 target = blocked.Cast.Origin;
            Vector3 toTarget = target - blocked.Point;
            Vector3 direction = toTarget.sqrMagnitude > 0.25f ? toTarget.normalized : -blocked.Direction;

            SpellStats stats = blocked.Cast.Stats;
            stats.DamageMultiplier *= def.ParryDamageMultiplier;
            Transform root = caster != null ? caster.transform : transform;
            return new SpellCastContext(caster, root, blocked.Cast.Spell, blocked.Point, direction, target, stats);
        }

        private void Break(ShieldDefinition def)
        {
            shieldHealth = 0f;
            broken = true;
            Lower(def.BreakCooldown);
            Broken?.Invoke();
        }

        // Parry slow motion. Leaves the time scale alone if something else (a menu) already changed it.
        private void StartHitStop(ShieldDefinition def)
        {
            if (def.ParryHitStopDuration <= 0f || hitStop != null || !Mathf.Approximately(Time.timeScale, 1f)) return;
            timeScaleBeforeHitStop = Time.timeScale;
            hitStop = StartCoroutine(HitStop(def.ParryHitStopDuration, def.ParryHitStopTimeScale));
        }

        private IEnumerator HitStop(float duration, float scale)
        {
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(duration);
            hitStop = null;
            if (Mathf.Approximately(Time.timeScale, scale)) Time.timeScale = timeScaleBeforeHitStop;
        }

        private void EndHitStop()
        {
            if (hitStop == null) return;
            StopCoroutine(hitStop);
            hitStop = null;
            Time.timeScale = timeScaleBeforeHitStop;
        }

        private ShieldDefinition GetDefault()
        {
            if (runtimeDefault == null)
            {
                runtimeDefault = ScriptableObject.CreateInstance<ShieldDefinition>();
                runtimeDefault.hideFlags = HideFlags.DontSave;
            }
            return runtimeDefault;
        }

        private void OnDrawGizmosSelected()
        {
            ShieldDefinition def = definition;
            float radius = def != null ? def.Radius : 1.3f;
            Gizmos.color = new Color(0.55f, 0.75f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * centerHeight, radius);
        }
    }
}
