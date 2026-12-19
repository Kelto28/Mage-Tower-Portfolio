using System.Collections.Generic;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>
    /// A crafting component (Fire, Wind, Arcane...). It has one trait per crafting slot, and the
    /// slot it's placed in decides which one is used: slot 1 gives the spell its form, slot 2 its
    /// element and base damage, slot 3 its special effect. See <see cref="SpellForge"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "SpellComponent", menuName = "Mage Tower/Spells/Crafting Component", order = 40)]
    public sealed class SpellComponent : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Name the player sees (crafting HUD).")]
        [SerializeField] private string displayName = "Component";
        [Tooltip("Color in the crafting HUD. Spells whose element is this component take this color.")]
        [SerializeField] private Color color = Color.white;
        [Tooltip("UI icon (optional).")]
        [SerializeField] private Sprite icon;

        [Header("Slot 1: form")]
        [Tooltip("Spell used as the base when this component is first: delivery, cast mode, mana cost, " +
                 "cooldown and any effects every spell of this form has. Its own damage effects are kept, " +
                 "so leave damage out of it.")]
        [SerializeField] private SpellDefinition formTemplate;
        [Tooltip("Noun that ends the spell's name (\"Cone\", \"Beam\"...).")]
        [SerializeField] private string formName = "Form";
        [Tooltip("Multiplies the element's base damage. Low for forms that hit many times (channeled, several projectiles).")]
        [Min(0f)]
        [SerializeField] private float formDamageMultiplier = 1f;

        [Header("Slot 2: element")]
        [Tooltip("Damage type of the spell when this component is second.")]
        [SerializeField] private DamageType damageType = DamageType.None;
        [Tooltip("Damage per hit before the form and effect multipliers.")]
        [Min(0f)]
        [SerializeField] private float baseDamage = 20f;
        [Tooltip("Word before the form in the spell's name (\"Fire\", \"Arcane\"...).")]
        [SerializeField] private string elementName = "Elemental";

        [Header("Slot 3: special effect")]
        [Tooltip("Effects added to the spell when this component is third (burn, knockback, area burst...).")]
        [SerializeField] private List<SpellEffect> specialEffects = new List<SpellEffect>();
        [Tooltip("Adjective that starts the spell's name (\"Searing\", \"Freezing\"...).")]
        [SerializeField] private string effectName = "Special";
        [Tooltip("Multiplies the element's base damage.")]
        [Min(0f)]
        [SerializeField] private float effectDamageMultiplier = 1f;
        [Tooltip("Mana added to the form's cost.")]
        [SerializeField] private float effectExtraManaCost;
        [Tooltip("Seconds added to the form's cooldown.")]
        [SerializeField] private float effectExtraCooldown;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public Color Color => color;
        public Sprite Icon => icon;

        public SpellDefinition FormTemplate => formTemplate;
        public string FormName => formName;
        public float FormDamageMultiplier => formDamageMultiplier;

        public DamageType DamageType => damageType;
        public float BaseDamage => baseDamage;
        public string ElementName => elementName;

        public IReadOnlyList<SpellEffect> SpecialEffects => specialEffects;
        public string EffectName => effectName;
        public float EffectDamageMultiplier => effectDamageMultiplier;
        public float EffectExtraManaCost => effectExtraManaCost;
        public float EffectExtraCooldown => effectExtraCooldown;
    }
}
