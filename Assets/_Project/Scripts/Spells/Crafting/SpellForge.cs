using System.Collections.Generic;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>
    /// Builds a spell from three crafting components. Order matters: the first gives the form,
    /// the second the element and base damage, the third the special effect.
    /// Damage per hit = element base damage × form multiplier × effect multiplier.
    /// </summary>
    public static class SpellForge
    {
        public const int ComponentsPerSpell = 3;

        public static float ComputeDamage(SpellComponent form, SpellComponent element, SpellComponent effect)
        {
            if (form == null || element == null || effect == null) return 0f;
            return element.BaseDamage * form.FormDamageMultiplier * effect.EffectDamageMultiplier;
        }

        public static string ComposeName(SpellComponent form, SpellComponent element, SpellComponent effect)
        {
            return $"{form.FormName} {element.ElementName} {effect.EffectName}";
        }

        /// <summary>Returns null if a component is missing or the form has no template.</summary>
        public static SpellDefinition Craft(SpellComponent form, SpellComponent element, SpellComponent effect)
        {
            if (form == null || element == null || effect == null || form.FormTemplate == null) return null;

            float damage = ComputeDamage(form, element, effect);
            var extraEffects = new List<SpellEffect>(effect.SpecialEffects.Count + 1);
            // Damage first, so the special effects see the target before it dies. Channeled forms
            // hit many times a second, so their ticks can't be lost to the target's invulnerability.
            if (damage > 0f) extraEffects.Add(DamageEffect.CreateRuntime(damage, form.FormTemplate.IsChanneled));
            extraEffects.AddRange(effect.SpecialEffects);

            string description =
                $"Forma: {form.DisplayName}. Elemento: {element.DisplayName} ({damage:0.#} de daño). " +
                $"Efecto: {effect.DisplayName}.";

            return SpellDefinition.CreateVariant(form.FormTemplate, ComposeName(form, element, effect), description,
                element.Color, element.DamageType, extraEffects, effect.EffectExtraManaCost, effect.EffectExtraCooldown,
                new[] { "Crafteado", element.DisplayName });
        }

        public static SpellDefinition Craft(IReadOnlyList<SpellComponent> components)
        {
            if (components == null || components.Count < ComponentsPerSpell) return null;
            return Craft(components[0], components[1], components[2]);
        }
    }
}
