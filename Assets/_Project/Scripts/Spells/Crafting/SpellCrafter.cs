using System;
using System.Collections.Generic;
using MageTower.Input;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>Why crafting couldn't start or finish.</summary>
    public enum CraftFailReason
    {
        Cooldown,
        NotEnoughMana,
        Blocked,
        InvalidCombination
    }

    // In-game spell crafting: the craft key opens it, the next three component picks (number keys
    // or d-pad) build a spell with SpellForge and the SpellCaster gets it in slot 1. While crafting
    // is open the number keys pick components instead of spell slots; everything else (moving,
    // blinking, casting the current spell) keeps working.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpellCaster))]
    // Before SpellCaster, so it takes the number keys first while crafting.
    [DefaultExecutionOrder(-10)]
    public sealed class SpellCrafter : MonoBehaviour
    {
        [Header("Components")]
        [Tooltip("Crafting components in key order: the first is key 1 / d-pad left, the second key 2 / " +
                 "d-pad up, the third key 3 / d-pad right, the fourth key 4 / d-pad down, the fifth key 5 / Y.")]
        [SerializeField] private List<SpellComponent> components = new List<SpellComponent>();

        [Header("Crafted spells")]
        [Tooltip("Crafted spells kept at once. The newest goes to slot 1 and the oldest beyond this drops off.")]
        [Range(1, 4)]
        [SerializeField] private int craftedSlots = 2;
        [Tooltip("Seconds after crafting a spell before crafting can be opened again.")]
        [Min(0f)]
        [SerializeField] private float craftCooldown = 1f;
        [Tooltip("Mana charged when a spell is crafted (0 = free).")]
        [Min(0f)]
        [SerializeField] private float craftManaCost;

        [Header("Input")]
        [Tooltip("A craft press slightly before the cooldown ends is remembered for this long.")]
        [Min(0f)]
        [SerializeField] private float inputBufferTime = 0.15f;

        private readonly List<SpellComponent> picked = new List<SpellComponent>(SpellForge.ComponentsPerSpell);
        // Same combination = same spell instance, so crafting it again keeps its cooldown.
        private readonly Dictionary<(SpellComponent, SpellComponent, SpellComponent), SpellDefinition> crafted =
            new Dictionary<(SpellComponent, SpellComponent, SpellComponent), SpellDefinition>();

        private IPlayerInput input;
        private SpellCaster caster;
        private Mana mana;
        private Health health;
        private float readyTime;

        public event Action CraftingStarted;
        // Passes the slot (0-2) the component went into and the component.
        public event Action<int, SpellComponent> ComponentAdded;
        public event Action CraftingCancelled;
        public event Action<SpellDefinition> SpellCrafted;
        public event Action<CraftFailReason> CraftFailed;

        public IReadOnlyList<SpellComponent> Components => components;
        public IReadOnlyList<SpellComponent> Picked => picked;
        public bool IsCrafting { get; private set; }
        public int CraftedSlots => craftedSlots;
        public float CraftCooldown => craftCooldown;
        public float CraftManaCost => craftManaCost;
        public bool IsReady => Time.time >= readyTime;

        private void Awake()
        {
            input = GetComponent<IPlayerInput>();
            caster = GetComponent<SpellCaster>();
            mana = GetComponent<Mana>();
            health = GetComponent<Health>();
        }

        private void OnDisable() => Cancel();

        private void Update()
        {
            if (input == null) return;

            // Always drained, so a d-pad press made before opening doesn't count later.
            bool dpadPick = input.TryConsumeComponentPick(out int dpadIndex);

            if (IsBlocked())
            {
                Cancel();
                return;
            }

            if (input.TryConsumeCraft(inputBufferTime))
            {
                if (IsCrafting) Cancel();
                else TryBegin();
            }

            if (!IsCrafting) return;

            // While crafting, the number keys and the d-pad belong to the components.
            input.ConsumeSpellCycle();
            if (input.TryConsumeSpellSlot(out int keyIndex)) AddComponent(keyIndex);
            if (IsCrafting && dpadPick) AddComponent(dpadIndex);
        }

        public bool TryBegin()
        {
            if (IsCrafting) return true;
            if (IsBlocked()) return Fail(CraftFailReason.Blocked);
            if (!IsReady) return Fail(CraftFailReason.Cooldown);
            // Checked here too, so the player isn't told after picking all three.
            if (craftManaCost > 0f && mana != null && !mana.Has(craftManaCost)) return Fail(CraftFailReason.NotEnoughMana);

            picked.Clear();
            IsCrafting = true;
            CraftingStarted?.Invoke();
            return true;
        }

        public void Cancel()
        {
            if (!IsCrafting) return;
            IsCrafting = false;
            picked.Clear();
            CraftingCancelled?.Invoke();
        }

        // index: position in the components list. Ignored if there's no component there.
        public void AddComponent(int index)
        {
            if (!IsCrafting || index < 0 || index >= components.Count || components[index] == null) return;

            picked.Add(components[index]);
            ComponentAdded?.Invoke(picked.Count - 1, components[index]);
            if (picked.Count >= SpellForge.ComponentsPerSpell) Finish();
        }

        private void Finish()
        {
            IsCrafting = false;
            var key = (picked[0], picked[1], picked[2]);
            picked.Clear();

            if (craftManaCost > 0f && mana != null && !mana.TryConsume(craftManaCost))
            {
                Fail(CraftFailReason.NotEnoughMana);
                return;
            }

            if (!crafted.TryGetValue(key, out SpellDefinition spell) || spell == null)
            {
                spell = SpellForge.Craft(key.Item1, key.Item2, key.Item3);
                if (spell == null)
                {
                    Fail(CraftFailReason.InvalidCombination);
                    return;
                }
                crafted[key] = spell;
            }

            readyTime = Time.time + craftCooldown;
            caster.AddCraftedSpell(spell, craftedSlots);
            SpellCrafted?.Invoke(spell);
        }

        private bool IsBlocked()
        {
            if (input != null && input.IsGameplayBlocked) return true;
            return health != null && health.IsDead;
        }

        private bool Fail(CraftFailReason reason)
        {
            CraftFailed?.Invoke(reason);
            return false;
        }

        // Configuration (scene)

        public void SetComponents(IEnumerable<SpellComponent> newComponents)
        {
            Cancel();
            components.Clear();
            if (newComponents != null)
            {
                foreach (SpellComponent component in newComponents)
                {
                    if (component != null) components.Add(component);
                }
            }
        }

        public void SetCraftedSlots(int slots) => craftedSlots = Mathf.Clamp(slots, 1, 4);

        public void SetCraftCooldown(float seconds) => craftCooldown = Mathf.Max(0f, seconds);

        public void SetCraftManaCost(float cost) => craftManaCost = Mathf.Max(0f, cost);
    }
}
