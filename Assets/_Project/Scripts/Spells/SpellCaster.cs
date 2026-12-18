using System;
using System.Collections.Generic;
using MageTower.Abilities;
using MageTower.Input;
using MageTower.Player;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>Why a spell couldn't be cast.</summary>
    public enum CastFailReason
    {
        NoSpell,
        Disabled,
        Cooldown,
        NotEnoughMana,
        Blocked,
        InvalidTarget
    }

    /// <summary>
    /// The mage's spell caster: holds the spell slots, their cooldowns and mana cost, aims with
    /// the camera and hands the actual cast to the <see cref="SpellDefinition"/>.
    /// </summary>
    /// <remarks>
    /// Aiming finds what's under the screen center and fires from the mage's hand toward it,
    /// so whatever is under the crosshair is what gets hit.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class SpellCaster : MonoBehaviour
    {
        [Header("Spells")]
        [Tooltip("Available spells, one per slot (keys 1-4 / d-pad to pick).")]
        [SerializeField] private List<SpellDefinition> spells = new List<SpellDefinition>();
        [Tooltip("Active slot at start (zero-based).")]
        [Min(0)]
        [SerializeField] private int startingSlot;

        [Header("Origin and aiming")]
        [Tooltip("Fixed spawn point. Empty = the best SpellFocus in the mage's children (the staff gem), or the offset if there's none.")]
        [SerializeField] private Transform castOrigin;
        [Tooltip("Spawn point relative to the mage (x = right, y = up, z = forward) when there's no origin or SpellFocus.")]
        [SerializeField] private Vector3 castOriginOffset = new Vector3(0.3f, 1.35f, 0.55f);
        [Tooltip("Layers considered when finding the aim point from the camera.")]
        [SerializeField] private LayerMask aimMask = ~0;
        [Tooltip("If the aim point is closer than this to the origin, fire straight along the camera's forward.")]
        [Min(0f)]
        [SerializeField] private float minimumAimDistance = 1.5f;
        [Tooltip("Turn the mage toward where it fires.")]
        [SerializeField] private bool faceCastDirection = true;

        [Header("Timing")]
        [Tooltip("A cast press slightly before the cooldown ends is remembered for this long.")]
        [Min(0f)]
        [SerializeField] private float inputBufferTime = 0.15f;
        [Tooltip("Minimum time between any two spells (s).")]
        [Min(0f)]
        [SerializeField] private float globalCooldown = 0.1f;
        [Tooltip("Allow casting during blink travel.")]
        [SerializeField] private bool castWhileBlinking;

        [Header("Scene multipliers")]
        [Tooltip("Multiplies the mana cost of every spell.")]
        [Min(0f)]
        [SerializeField] private float manaCostMultiplier = 1f;
        [Tooltip("Multiplies the cooldown of every spell.")]
        [Min(0f)]
        [SerializeField] private float cooldownMultiplier = 1f;
        [Tooltip("Multiplies the damage of every spell.")]
        [Min(0f)]
        [SerializeField] private float damageMultiplier = 1f;

        private readonly List<ISpellModifier> runtimeModifiers = new List<ISpellModifier>();
        private readonly List<ISpellModifier> componentModifiers = new List<ISpellModifier>();
        private readonly List<float> readyTimes = new List<float>();
        private readonly List<float> cooldownDurations = new List<float>();
        private readonly RaycastHit[] aimHits = new RaycastHit[16];
        private readonly List<SpellFocus> foci = new List<SpellFocus>();
        private int fociVersion = -1;
        private SpellFocus activeFocus;

        private IPlayerInput input;
        private Mana mana;
        private Health health;
        private MageMotor motor;
        private BlinkAbility blink;
        private SpellShield shield;
        private Transform cameraTransform;

        private int activeSlot;
        private float globalReadyTime;

        // Channel in progress (null = none).
        private SpellChannel activeChannel;
        private int channelSlot = -1;
        private float channelStartTime;
        private float channelCooldown;

        public event Action<SpellCastContext> SpellCast;
        // Spell may be null.
        public event Action<SpellDefinition, CastFailReason> CastFailed;
        // Passes the active slot.
        public event Action<int> ActiveSlotChanged;
        // Passes the first frame's cast data.
        public event Action<SpellCastContext> ChannelStarted;
        // Raised however the channel ends.
        public event Action<SpellDefinition> ChannelEnded;

        public IReadOnlyList<SpellDefinition> Spells => spells;
        public int SlotCount => spells.Count;
        public int ActiveSlot => activeSlot;
        public SpellDefinition ActiveSpell => GetSpell(activeSlot);
        public float ManaCostMultiplier => manaCostMultiplier;
        public float CooldownMultiplier => cooldownMultiplier;
        public float DamageMultiplier => damageMultiplier;
        public bool IsChanneling => activeChannel != null;
        // -1 when nothing is channeling.
        public int ChannelSlot => activeChannel != null ? channelSlot : -1;

        private void Awake()
        {
            input = GetComponent<IPlayerInput>();
            mana = GetComponent<Mana>();
            health = GetComponent<Health>();
            motor = GetComponent<MageMotor>();
            blink = GetComponent<BlinkAbility>();
            shield = GetComponent<SpellShield>();
            GetComponents(componentModifiers);
            SyncCooldownSlots();
            activeSlot = Mathf.Clamp(startingSlot, 0, Mathf.Max(0, spells.Count - 1));
        }

        private void Start()
        {
            if (Camera.main != null) cameraTransform = Camera.main.transform;
        }

        private void Update()
        {
            if (input == null) return;

            HandleSlotInput();

            if (activeChannel != null)
            {
                UpdateChannel();
                return;
            }

            SpellDefinition spell = ActiveSpell;
            // While casting isn't possible the press stays buffered.
            if (spell == null || !IsReady(activeSlot) || IsBlocked()) return;

            // A press always tries (with no mana, the bar warns). Holding repeats the spell only
            // while there's enough mana, so it doesn't warn every frame.
            bool pressed = input.TryConsumeCast(inputBufferTime);
            bool held = spell.RepeatWhileHeld && input.CastHeld && HasManaFor(activeSlot);
            if (pressed || held) TryCast(activeSlot);
        }

        private void HandleSlotInput()
        {
            // Consumed even with no spells, so an old press isn't left waiting for something else to read it.
            bool picked = input.TryConsumeSpellSlot(out int slot);
            int steps = input.ConsumeSpellCycle();
            if (spells.Count == 0) return;

            if (picked && slot < spells.Count)
            {
                SetActiveSlot(slot);
            }

            if (steps != 0 && spells.Count > 1)
            {
                int count = spells.Count;
                SetActiveSlot(((activeSlot + steps) % count + count) % count);
            }
        }

        // Casting

        public bool TryCast(int slot)
        {
            SpellDefinition spell = GetSpell(slot);
            if (spell == null || spell.Delivery == null) return Fail(spell, CastFailReason.NoSpell);
            if (!enabled) return Fail(spell, CastFailReason.Disabled);
            if (IsBlocked()) return Fail(spell, CastFailReason.Blocked);
            if (!IsReady(slot)) return Fail(spell, CastFailReason.Cooldown);

            SpellCastContext context = BuildContext(spell);
            SpellStats stats = context.Stats;

            // Validate first, charge after: a cancelled cast costs no mana.
            if (!spell.Delivery.CanCast(context)) return Fail(spell, CastFailReason.InvalidTarget);

            float cost = spell.ManaCost * stats.ManaCostMultiplier;
            if (cost > 0f && mana != null && !mana.TryConsume(cost)) return Fail(spell, CastFailReason.NotEnoughMana);

            float cooldown = spell.Cooldown * stats.CooldownMultiplier;
            readyTimes[slot] = Time.time + cooldown;
            cooldownDurations[slot] = cooldown;
            globalReadyTime = Time.time + globalCooldown;

            if (faceCastDirection && motor != null) motor.FaceDirection(context.Direction);

            if (spell.IsChanneled && TryBeginChannel(slot, context, cooldown)) return true;

            spell.Delivery.Cast(context);
            SpellCast?.Invoke(context);
            return true;
        }

        // This frame's cast data: multipliers, origin and aim.
        private SpellCastContext BuildContext(SpellDefinition spell)
        {
            SpellStats stats = ComputeStats(spell);
            Vector3 origin = ResolveOrigin();
            Vector3 aimPoint = ResolveAimPoint(spell.Delivery.AimDistance * stats.RangeMultiplier, origin, out Vector3 direction);
            return new SpellCastContext(this, spell, origin, direction, aimPoint, stats);
        }

        // Channeling

        private bool TryBeginChannel(int slot, in SpellCastContext context, float cooldown)
        {
            SpellChannel channel = context.Spell.Delivery.BeginChannel(context);
            if (channel == null) return false;

            activeChannel = channel;
            channelSlot = slot;
            channelStartTime = Time.time;
            channelCooldown = cooldown;
            // The cooldown starts once channeling ends.
            readyTimes[slot] = float.PositiveInfinity;
            cooldownDurations[slot] = 0f;

            ChannelStarted?.Invoke(context);
            SpellCast?.Invoke(context);

            // First tick on the same press, for an immediate response.
            if (!channel.Tick(context, 0f)) EndChannel();
            return true;
        }

        // Ends on release, out of mana, at max duration, or when something blocks.
        private void UpdateChannel()
        {
            SpellDefinition spell = GetSpell(channelSlot);
            if (spell == null || spell.Delivery == null || channelSlot != activeSlot || !input.CastHeld || IsBlocked())
            {
                EndChannel();
                return;
            }

            float maxDuration = spell.MaxChannelDuration;
            if (maxDuration > 0f && Time.time - channelStartTime >= maxDuration)
            {
                EndChannel();
                return;
            }

            SpellCastContext context = BuildContext(spell);
            float drain = spell.ManaPerSecond * context.Stats.ManaCostMultiplier * Time.deltaTime;
            if (drain > 0f && mana != null && !mana.TryConsume(drain))
            {
                EndChannel();
                Fail(spell, CastFailReason.NotEnoughMana);
                return;
            }

            if (faceCastDirection && motor != null) motor.FaceDirection(context.Direction);
            if (!activeChannel.Tick(context, Time.deltaTime)) EndChannel();
        }

        // Also starts its cooldown.
        public void EndChannel()
        {
            if (activeChannel == null) return;

            SpellChannel channel = activeChannel;
            int slot = channelSlot;
            activeChannel = null;
            channelSlot = -1;
            channel.End();

            if (slot >= 0 && slot < readyTimes.Count)
            {
                readyTimes[slot] = Time.time + channelCooldown;
                cooldownDurations[slot] = channelCooldown;
            }
            globalReadyTime = Time.time + globalCooldown;
            ChannelEnded?.Invoke(GetSpell(slot));
        }

        // 0-1 of the channel used. 0 with no channel or no limit.
        public float GetChannelProgress()
        {
            SpellDefinition spell = activeChannel != null ? GetSpell(channelSlot) : null;
            if (spell == null || spell.MaxChannelDuration <= 0f) return 0f;
            return Mathf.Clamp01((Time.time - channelStartTime) / spell.MaxChannelDuration);
        }

        private void OnDisable() => EndChannel();

        private bool Fail(SpellDefinition spell, CastFailReason reason)
        {
            CastFailed?.Invoke(spell, reason);
            return false;
        }

        private bool IsBlocked()
        {
            if (input != null && input.IsGameplayBlocked) return true;
            if (health != null && health.IsDead) return true;
            if (!castWhileBlinking && blink != null && blink.IsBlinking) return true;
            if (shield != null && shield.IsRaised) return true;
            return motor != null && motor.IsUnderExternalControl && (blink == null || !blink.IsBlinking);
        }

        // Scene multipliers plus every modifier's.
        public SpellStats ComputeStats(SpellDefinition spell)
        {
            SpellStats stats = SpellStats.Default;
            stats.ManaCostMultiplier *= manaCostMultiplier;
            stats.CooldownMultiplier *= cooldownMultiplier;
            stats.DamageMultiplier *= damageMultiplier;

            for (int i = 0; i < componentModifiers.Count; i++)
            {
                // A disabled component doesn't modify anything.
                if (componentModifiers[i] is Behaviour behaviour && !behaviour.isActiveAndEnabled) continue;
                componentModifiers[i].ModifySpell(spell, ref stats);
            }
            for (int i = 0; i < runtimeModifiers.Count; i++)
            {
                runtimeModifiers[i].ModifySpell(spell, ref stats);
            }
            return stats;
        }

        // Spawn point, pulled back if the mage is pressed against a wall.
        private Vector3 ResolveOrigin()
        {
            Vector3 desired = GetUnclampedOrigin();
            Vector3 chest = transform.position + Vector3.up * Mathf.Max(0.1f, castOriginOffset.y);
            Vector3 toDesired = desired - chest;
            float length = toDesired.magnitude;
            if (length < 0.001f) return desired;

            if (TryRaycastIgnoringSelf(chest, toDesired / length, length, out RaycastHit hit))
            {
                return chest + toDesired / length * Mathf.Max(0f, hit.distance - 0.05f);
            }
            return desired;
        }

        private Vector3 GetUnclampedOrigin()
        {
            if (castOrigin != null) return castOrigin.position;
            SpellFocus focus = ActiveFocus;
            return focus != null ? focus.Position : transform.TransformPoint(castOriginOffset);
        }

        public SpellFocus ActiveFocus
        {
            get
            {
                if (fociVersion != SpellFocus.Version)
                {
                    fociVersion = SpellFocus.Version;
                    GetComponentsInChildren(false, foci);
                    activeFocus = SpellFocus.PickBest(foci);
                }
                return activeFocus;
            }
        }

        // Point under the screen center and the direction from the origin to it.
        private Vector3 ResolveAimPoint(float maxDistance, Vector3 origin, out Vector3 direction)
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            if (cameraTransform == null)
            {
                direction = transform.forward;
                return origin + direction * maxDistance;
            }

            Vector3 cameraForward = cameraTransform.forward;
            // Start the ray at the mage's depth so nothing between the camera and the mage blocks it.
            float skip = Mathf.Max(0f, Vector3.Dot(origin - cameraTransform.position, cameraForward));
            Vector3 rayStart = cameraTransform.position + cameraForward * skip;

            Vector3 aimPoint = TryRaycastIgnoringSelf(rayStart, cameraForward, maxDistance, out RaycastHit hit)
                ? hit.point
                : rayStart + cameraForward * maxDistance;

            Vector3 toAim = aimPoint - origin;
            direction = toAim.sqrMagnitude > minimumAimDistance * minimumAimDistance && Vector3.Dot(toAim, cameraForward) > 0f
                ? toAim.normalized
                : cameraForward;
            return aimPoint;
        }

        private bool TryRaycastIgnoringSelf(Vector3 origin, Vector3 direction, float distance, out RaycastHit closest)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, aimHits, distance, aimMask, QueryTriggerInteraction.Ignore);
            closest = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = aimHits[i];
                if (candidate.collider == null || candidate.collider.transform.IsChildOf(transform)) continue;
                if (candidate.distance < best)
                {
                    best = candidate.distance;
                    closest = candidate;
                }
            }
            return best < float.PositiveInfinity;
        }

        // State (for the UI)

        public SpellDefinition GetSpell(int slot) => slot >= 0 && slot < spells.Count ? spells[slot] : null;

        // Ready = own cooldown done and the global minimum interval passed.
        public bool IsReady(int slot)
        {
            if (slot < 0 || slot >= readyTimes.Count) return false;
            return Time.time >= readyTimes[slot] && Time.time >= globalReadyTime;
        }

        public float GetCooldownRemaining(int slot)
        {
            if (slot < 0 || slot >= readyTimes.Count) return 0f;
            return Mathf.Max(0f, readyTimes[slot] - Time.time);
        }

        // 0 = just cast, 1 = ready.
        public float GetCooldownProgress(int slot)
        {
            if (slot < 0 || slot >= readyTimes.Count || cooldownDurations[slot] <= 0f) return 1f;
            return 1f - Mathf.Clamp01(GetCooldownRemaining(slot) / cooldownDurations[slot]);
        }

        public bool HasManaFor(int slot)
        {
            SpellDefinition spell = GetSpell(slot);
            if (spell == null || mana == null) return true;
            return mana.Has(spell.ManaCost * ComputeStats(spell).ManaCostMultiplier);
        }

        // Configuration (scene, upgrades)

        public void SetActiveSlot(int slot)
        {
            if (spells.Count == 0) return;
            slot = Mathf.Clamp(slot, 0, spells.Count - 1);
            if (slot == activeSlot) return;
            if (activeChannel != null) EndChannel();
            activeSlot = slot;
            ActiveSlotChanged?.Invoke(activeSlot);
        }

        // Cooldowns start ready.
        public void SetSpells(IEnumerable<SpellDefinition> newSpells)
        {
            EndChannel();
            spells.Clear();
            if (newSpells != null)
            {
                foreach (SpellDefinition spell in newSpells)
                {
                    if (spell != null) spells.Add(spell);
                }
            }
            readyTimes.Clear();
            cooldownDurations.Clear();
            SyncCooldownSlots();
            activeSlot = Mathf.Clamp(activeSlot, 0, Mathf.Max(0, spells.Count - 1));
            ActiveSlotChanged?.Invoke(activeSlot);
        }

        // Puts a crafted spell in slot 0 and makes it active; the others move down one slot and the
        // oldest beyond maxSlots is dropped. A spell already in a slot moves up, keeping its cooldown.
        public void AddCraftedSpell(SpellDefinition spell, int maxSlots)
        {
            if (spell == null) return;
            EndChannel();
            SyncCooldownSlots();

            float readyTime = 0f;
            float duration = 0f;
            int existing = spells.IndexOf(spell);
            if (existing >= 0)
            {
                readyTime = readyTimes[existing];
                duration = cooldownDurations[existing];
                spells.RemoveAt(existing);
                readyTimes.RemoveAt(existing);
                cooldownDurations.RemoveAt(existing);
            }

            spells.Insert(0, spell);
            readyTimes.Insert(0, readyTime);
            cooldownDurations.Insert(0, duration);

            int keep = Mathf.Max(1, maxSlots);
            while (spells.Count > keep)
            {
                int last = spells.Count - 1;
                spells.RemoveAt(last);
                readyTimes.RemoveAt(last);
                cooldownDurations.RemoveAt(last);
            }

            activeSlot = 0;
            ActiveSlotChanged?.Invoke(activeSlot);
        }

        public void SetMultipliers(float manaCost, float cooldown, float damage)
        {
            manaCostMultiplier = Mathf.Max(0f, manaCost);
            cooldownMultiplier = Mathf.Max(0f, cooldown);
            damageMultiplier = Mathf.Max(0f, damage);
        }

        // Runtime modifier (temporary buff, item...).
        public void AddModifier(ISpellModifier modifier)
        {
            if (modifier != null && !runtimeModifiers.Contains(modifier)) runtimeModifiers.Add(modifier);
        }

        public void RemoveModifier(ISpellModifier modifier) => runtimeModifiers.Remove(modifier);

        public void ResetCooldowns()
        {
            EndChannel();
            for (int i = 0; i < readyTimes.Count; i++)
            {
                readyTimes[i] = 0f;
                cooldownDurations[i] = 0f;
            }
            globalReadyTime = 0f;
        }

        private void SyncCooldownSlots()
        {
            while (readyTimes.Count < spells.Count)
            {
                readyTimes.Add(0f);
                cooldownDurations.Add(0f);
            }
        }

        private void OnValidate()
        {
            // Inspector edits during play: keep one cooldown per slot.
            if (Application.isPlaying) SyncCooldownSlots();
        }

        private void OnDrawGizmosSelected()
        {
            fociVersion = -1;
            Vector3 origin = GetUnclampedOrigin();
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(origin, 0.08f);
            Gizmos.DrawLine(origin, origin + transform.forward * 1.5f);
        }
    }
}
