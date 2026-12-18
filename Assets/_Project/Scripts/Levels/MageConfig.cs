using MageTower.Abilities;
using MageTower.Gameplay;
using System.Collections.Generic;
using MageTower.Player;
using MageTower.Spells;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Levels
{
    // Mage values for one scene (tutorial, hard level...): health, mana, movement, blink,
    // spells and respawn. Passed between scenes with LevelLoader. Blocks without "Apply"
    // keep whatever the prefab already has.
    [CreateAssetMenu(fileName = "MageConfig", menuName = "Mage Tower/Mage Config")]
    public sealed class MageConfig : ScriptableObject
    {
        [Header("Health")]
        [Tooltip("Apply the health values.")]
        public bool applyHealth = true;
        [Tooltip("Max health.")]
        [Min(1f)] public float maxHealth = 100f;
        [Tooltip("Health when the scene starts. Negative = max health.")]
        public float currentHealth = -1f;
        [Tooltip("Health regained per second. 0 = no regeneration.")]
        [Min(0f)] public float healthRegenPerSecond = 2f;
        [Tooltip("Seconds without health regeneration after taking damage.")]
        [Min(0f)] public float healthRegenDelay = 4f;
        [Tooltip("Seconds of invulnerability after taking damage.")]
        [Min(0f)] public float invulnerabilityTime = 0.5f;

        [Header("Mana")]
        [Tooltip("Apply the mana values.")]
        public bool applyMana = true;
        [Tooltip("Max mana.")]
        [Min(1f)] public float maxMana = 100f;
        [Tooltip("Mana when the scene starts. Negative = max mana.")]
        public float currentMana = -1f;
        [Tooltip("Mana regained per second. 0 = no regeneration.")]
        [Min(0f)] public float manaRegenPerSecond = 12f;
        [Tooltip("Seconds without mana regeneration after spending it.")]
        [Min(0f)] public float manaRegenDelay = 0.8f;

        [Header("Movement")]
        [Tooltip("Apply the movement values.")]
        public bool applyMovement = true;
        [Tooltip("Top walking speed (m/s).")]
        [Min(0f)] public float moveSpeed = 6f;
        [Tooltip("Full jump height (m).")]
        [Min(0f)] public float jumpHeight = 1.6f;

        [Header("Blink")]
        [Tooltip("Apply the blink values.")]
        public bool applyBlink = true;
        [Tooltip("When off, the mage can't blink in this scene.")]
        public bool blinkEnabled = true;
        [Tooltip("Max blink distance (m).")]
        [Min(0.5f)] public float blinkDistance = 6f;
        [Tooltip("Blink charges (the HUD shows up to 4).")]
        [Range(1, 4)] public int blinkCharges = 2;
        [Tooltip("Seconds to recover one charge.")]
        [Min(0.01f)] public float blinkRechargeTime = 1.2f;
        [Tooltip("Mana cost per blink.")]
        [Min(0f)] public float blinkManaCost = 10f;

        [Header("Spells")]
        [Tooltip("Apply the spell values.")]
        public bool applySpells = true;
        [Tooltip("When off, the mage can't cast spells in this scene.")]
        public bool castingEnabled = true;
        [Tooltip("The mage's spells in this scene, one per slot (keys 1-4). " +
                 "Empty = keep the prefab's spells. With crafting on, the starting crafted spells.")]
        public List<SpellDefinition> spells = new List<SpellDefinition>();
        [Tooltip("Multiplies the mana cost of every spell.")]
        [Min(0f)] public float spellManaCostMultiplier = 1f;
        [Tooltip("Multiplies the cooldown of every spell.")]
        [Min(0f)] public float spellCooldownMultiplier = 1f;
        [Tooltip("Multiplies the damage of every spell.")]
        [Min(0f)] public float spellDamageMultiplier = 1f;

        [Header("Spell crafting")]
        [Tooltip("Apply the crafting values. Off = the prefab's crafting setup is kept.")]
        public bool applyCrafting;
        [Tooltip("When on, the mage crafts its spells in this scene (Q + three components) and the " +
                 "spell list above becomes the starting crafted spells: empty = starts with none.")]
        public bool craftingEnabled = true;
        [Tooltip("Components in key order (1, 2, 3...). Empty = keep the prefab's components.")]
        public List<SpellComponent> craftingComponents = new List<SpellComponent>();
        [Tooltip("Crafted spells kept at once.")]
        [Range(1, 4)] public int craftedSlots = 2;
        [Tooltip("Seconds after crafting before crafting again.")]
        [Min(0f)] public float craftCooldown = 1f;
        [Tooltip("Mana charged per crafted spell.")]
        [Min(0f)] public float craftManaCost;

        [Header("Respawn")]
        [Tooltip("Apply the respawn values.")]
        public bool applyRespawn = true;
        [Tooltip("Seconds between death and respawn.")]
        [Min(0f)] public float respawnDelay = 1.5f;
        [Tooltip("Below this height the mage dies (fell off the map).")]
        public float killHeight = -25f;

        public void ApplyTo(GameObject player)
        {
            if (player == null) return;

            if (applyHealth && player.TryGetComponent(out Health health))
            {
                health.SetMax(maxHealth, keepRatio: false);
                health.SetCurrent(currentHealth < 0f ? maxHealth : Mathf.Max(1f, currentHealth));
                health.SetRegeneration(healthRegenPerSecond, healthRegenDelay);
                health.SetInvulnerabilityTime(invulnerabilityTime);
            }

            if (applyMana && player.TryGetComponent(out Mana mana))
            {
                mana.SetMax(maxMana, keepRatio: false);
                mana.SetCurrent(currentMana < 0f ? maxMana : currentMana);
                mana.SetRegeneration(manaRegenPerSecond, manaRegenDelay);
            }

            if (applyMovement && player.TryGetComponent(out MageMotor motor))
            {
                motor.SetMoveSpeed(moveSpeed);
                motor.SetJumpHeight(jumpHeight);
            }

            if (applyBlink && player.TryGetComponent(out BlinkAbility blink))
            {
                blink.enabled = blinkEnabled;
                blink.SetDistance(blinkDistance);
                blink.SetMaxCharges(blinkCharges, refill: true);
                blink.SetRechargeTime(blinkRechargeTime);
                blink.SetManaCost(blinkManaCost);
            }

            if (applySpells)
            {
                // The prefab has no caster yet but the scene gives it spells: add one.
                bool hasSpells = spells != null && spells.Exists(s => s != null);
                if (!player.TryGetComponent(out SpellCaster caster) && hasSpells)
                {
                    caster = player.AddComponent<SpellCaster>();
                }
                if (caster != null)
                {
                    caster.enabled = castingEnabled;
                    if (hasSpells) caster.SetSpells(spells);
                    caster.SetMultipliers(spellManaCostMultiplier, spellCooldownMultiplier, spellDamageMultiplier);
                }
            }

            if (applyCrafting) ApplyCrafting(player);

            if (applyRespawn && player.TryGetComponent(out PlayerRespawn respawn))
            {
                respawn.SetRespawnDelay(respawnDelay);
                respawn.SetKillHeight(killHeight);
            }
        }

        private void ApplyCrafting(GameObject player)
        {
            bool hasComponents = craftingComponents != null && craftingComponents.Exists(c => c != null);
            if (!player.TryGetComponent(out SpellCrafter crafter))
            {
                // Only add crafting where the scene actually asks for it and says with what.
                if (!craftingEnabled || !hasComponents) return;
                if (!player.TryGetComponent(out SpellCaster _)) player.AddComponent<SpellCaster>();
                crafter = player.AddComponent<SpellCrafter>();
            }

            crafter.enabled = craftingEnabled;
            if (hasComponents) crafter.SetComponents(craftingComponents);
            crafter.SetCraftedSlots(craftedSlots);
            crafter.SetCraftCooldown(craftCooldown);
            crafter.SetCraftManaCost(craftManaCost);

            // Crafting mode: the slots hold crafted spells only, starting from this config's list.
            if (craftingEnabled && player.TryGetComponent(out SpellCaster caster))
            {
                caster.SetSpells(spells);
            }
        }

        // Temporary config (not an asset) with the current state, health and mana included.
        // It's what LoadKeepingState uses.
        public static MageConfig CaptureFrom(GameObject player)
        {
            var config = CreateInstance<MageConfig>();
            config.name = "Captured mage state";
            config.applyHealth = config.applyMana = config.applyMovement = config.applyBlink = config.applyRespawn = false;
            config.applySpells = false;
            config.applyCrafting = false;
            if (player == null) return config;

            if (player.TryGetComponent(out Health health))
            {
                config.applyHealth = true;
                config.maxHealth = health.Max;
                config.currentHealth = health.IsDead ? health.Max : health.Current;
                config.healthRegenPerSecond = health.RegenPerSecond;
                config.healthRegenDelay = health.RegenDelay;
                config.invulnerabilityTime = health.InvulnerabilityTime;
            }

            if (player.TryGetComponent(out Mana mana))
            {
                config.applyMana = true;
                config.maxMana = mana.Max;
                config.currentMana = mana.Current;
                config.manaRegenPerSecond = mana.RegenPerSecond;
                config.manaRegenDelay = mana.RegenDelay;
            }

            if (player.TryGetComponent(out MageMotor motor))
            {
                config.applyMovement = true;
                config.moveSpeed = motor.MoveSpeed;
                config.jumpHeight = motor.JumpHeight;
            }

            if (player.TryGetComponent(out BlinkAbility blink))
            {
                config.applyBlink = true;
                config.blinkEnabled = blink.enabled;
                config.blinkDistance = blink.Distance;
                config.blinkCharges = blink.MaxCharges;
                config.blinkRechargeTime = blink.RechargeTime;
                config.blinkManaCost = blink.ManaCost;
            }

            if (player.TryGetComponent(out SpellCaster caster))
            {
                config.applySpells = true;
                config.castingEnabled = caster.enabled;
                config.spells = new List<SpellDefinition>(caster.Spells);
                config.spellManaCostMultiplier = caster.ManaCostMultiplier;
                config.spellCooldownMultiplier = caster.CooldownMultiplier;
                config.spellDamageMultiplier = caster.DamageMultiplier;
            }

            if (player.TryGetComponent(out SpellCrafter crafter))
            {
                config.applyCrafting = true;
                config.craftingEnabled = crafter.enabled;
                config.craftingComponents = new List<SpellComponent>(crafter.Components);
                config.craftedSlots = crafter.CraftedSlots;
                config.craftCooldown = crafter.CraftCooldown;
                config.craftManaCost = crafter.CraftManaCost;
            }

            if (player.TryGetComponent(out PlayerRespawn respawn))
            {
                config.applyRespawn = true;
                config.respawnDelay = respawn.RespawnDelay;
                config.killHeight = respawn.KillHeight;
            }

            return config;
        }
    }
}
