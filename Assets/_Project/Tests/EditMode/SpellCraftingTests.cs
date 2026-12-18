using System.Collections.Generic;
using MageTower.Levels;
using MageTower.Spells;
using MageTower.Stats;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MageTower.Tests
{
    public class SpellCraftingTests
    {
        private readonly List<Object> created = new List<Object>();
        private SpellComponent fire;
        private SpellComponent wind;
        private SpellComponent arcane;
        private SpellDefinition coneForm;
        private SpellDefinition beamForm;
        private SpellEffect burn;
        private SpellEffect burst;

        [SetUp]
        public void SetUp()
        {
            coneForm = Form("Cono", Make<ConeDelivery>(), manaCost: 4f, cooldown: 0.8f);
            SpellDefinition fanForm = Form("Abanico", Make<ProjectileDelivery>(), manaCost: 8f, cooldown: 0.5f);
            beamForm = Form("Rayo", Make<BeamDelivery>(), manaCost: 12f, cooldown: 0.7f);
            burn = Make<BurnEffect>();
            burst = Make<AreaBurstEffect>();

            fire = Component("Fuego", coneForm, "Cono", 0.25f, DamageType.Fire, 20f, "ígneo", burn, "abrasador", 0.8f, 2f, 0f);
            wind = Component("Viento", fanForm, "Abanico", 0.6f, DamageType.Wind, 16f, "eólico",
                Make<KnockbackEffect>(), "huracanado", 0.9f, 2f, 0f);
            arcane = Component("Arcano", beamForm, "Rayo", 1.2f, DamageType.Arcane, 18f, "arcano", burst, "explosivo", 0.7f, 4f, 0.2f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in created)
            {
                if (o != null) Object.DestroyImmediate(o);
            }
            created.Clear();
        }

        [Test]
        public void Order_DecidesWhichTraitEachComponentGives()
        {
            SpellDefinition a = Track(SpellForge.Craft(fire, wind, arcane));
            SpellDefinition b = Track(SpellForge.Craft(arcane, wind, fire));

            Assert.That(a.Delivery, Is.InstanceOf<ConeDelivery>(), "First component gives the form.");
            Assert.That(a.DamageType, Is.EqualTo(DamageType.Wind), "Second component gives the element.");
            Assert.That(a.Effects, Has.Member(burst), "Third component gives the special effect.");

            Assert.That(b.Delivery, Is.InstanceOf<BeamDelivery>());
            Assert.That(b.DamageType, Is.EqualTo(DamageType.Wind));
            Assert.That(b.Effects, Has.Member(burn));
            Assert.That(b.Effects, Has.No.Member(burst));
        }

        [Test]
        public void Damage_IsElementBaseTimesFormAndEffectMultipliers()
        {
            float expected = wind.BaseDamage * fire.FormDamageMultiplier * arcane.EffectDamageMultiplier;
            SpellDefinition spell = Track(SpellForge.Craft(fire, wind, arcane));

            Assert.That(SpellForge.ComputeDamage(fire, wind, arcane), Is.EqualTo(expected).Within(0.0001f));
            var damage = spell.Effects[0] as DamageEffect;
            Assert.That(damage, Is.Not.Null, "The element's damage is the first effect.");
            Assert.That(damage.Damage, Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void Element_SetsColorAndName()
        {
            SpellDefinition spell = Track(SpellForge.Craft(arcane, fire, wind));

            Assert.That(spell.Color, Is.EqualTo(fire.Color));
            Assert.That(spell.DisplayName, Is.EqualTo("Rayo ígneo huracanado"));
        }

        [Test]
        public void Effect_AddsManaAndCooldownToTheForm()
        {
            SpellDefinition spell = Track(SpellForge.Craft(arcane, fire, arcane));

            Assert.That(spell.ManaCost, Is.EqualTo(beamForm.ManaCost + arcane.EffectExtraManaCost).Within(0.0001f));
            Assert.That(spell.Cooldown, Is.EqualTo(beamForm.Cooldown + arcane.EffectExtraCooldown).Within(0.0001f));
        }

        [Test]
        public void Crafting_LeavesTheTemplateUntouched()
        {
            int effectsBefore = coneForm.Effects.Count;

            Track(SpellForge.Craft(fire, arcane, fire));

            Assert.That(coneForm.Effects.Count, Is.EqualTo(effectsBefore));
            Assert.That(coneForm.DisplayName, Is.EqualTo("Cono"));
            Assert.That(coneForm.DamageType, Is.EqualTo(DamageType.None));
        }

        [Test]
        public void Craft_WithoutAFormTemplate_ReturnsNull()
        {
            SpellComponent empty = Make<SpellComponent>();

            Assert.That(SpellForge.Craft(empty, fire, fire), Is.Null);
            Assert.That(SpellForge.Craft(fire, null, fire), Is.Null);
        }

        [Test]
        public void AddCraftedSpell_PutsTheNewestFirstAndDropsTheOldest()
        {
            var player = new GameObject("Caster under test");
            created.Add(player);
            SpellCaster caster = player.AddComponent<SpellCaster>();
            SpellDefinition first = Track(SpellForge.Craft(fire, fire, fire));
            SpellDefinition second = Track(SpellForge.Craft(wind, wind, wind));
            SpellDefinition third = Track(SpellForge.Craft(arcane, arcane, arcane));

            caster.AddCraftedSpell(first, 2);
            caster.AddCraftedSpell(second, 2);
            Assert.That(caster.Spells, Is.EqualTo(new[] { second, first }));

            caster.AddCraftedSpell(third, 2);
            Assert.That(caster.Spells, Is.EqualTo(new[] { third, second }));
            Assert.That(caster.ActiveSlot, Is.Zero);

            caster.AddCraftedSpell(second, 2);
            Assert.That(caster.Spells, Is.EqualTo(new[] { second, third }), "Crafting a kept spell again moves it up.");
        }

        [Test]
        public void IceAndEarth_GiveTheirOwnTraitsInEverySlot()
        {
            SpellEffect freeze = Make<SlowEffect>();
            SpellEffect terrain = Make<DifficultTerrainEffect>();
            SpellComponent ice = Component("Hielo", Form("Carámbano", Make<ProjectileDelivery>(), 9f, 0.6f), "Carámbano", 1f,
                DamageType.Ice, 16f, "gélido", freeze, "congelante", 0.8f, 3f, 0.2f);
            SpellComponent earth = Component("Tierra", Form("Alud", Make<ProjectileDelivery>(), 12f, 1f), "Alud", 0.4f,
                DamageType.Earth, 16f, "pétreo", terrain, "cenagoso", 0.8f, 3f, 0.3f);

            SpellDefinition spell = Track(SpellForge.Craft(earth, ice, arcane));
            Assert.That(spell.Delivery, Is.InstanceOf<ProjectileDelivery>());
            Assert.That(spell.DamageType, Is.EqualTo(DamageType.Ice));
            Assert.That(spell.Effects, Has.Member(burst));
            Assert.That(SpellForge.ComputeDamage(earth, ice, arcane), Is.EqualTo(16f * 0.4f * 0.7f).Within(0.0001f));

            SpellDefinition other = Track(SpellForge.Craft(arcane, earth, ice));
            Assert.That(other.DamageType, Is.EqualTo(DamageType.Earth));
            Assert.That(other.Effects, Has.Member(freeze));
            Assert.That(other.DisplayName, Is.EqualTo("Rayo pétreo congelante"));
        }

        [Test]
        public void MageConfig_WithCrafting_AddsACrafterAndStartsWithItsSpellList()
        {
            var player = new GameObject("Player under test");
            created.Add(player);
            SpellCaster caster = player.AddComponent<SpellCaster>();
            caster.SetSpells(new[] { coneForm, beamForm });
            var config = Make<MageConfig>();
            config.applySpells = false;
            config.applyCrafting = true;
            config.craftingEnabled = true;
            config.craftingComponents = new List<SpellComponent> { fire, wind, arcane };
            config.craftedSlots = 3;

            config.ApplyTo(player);

            var crafter = player.GetComponent<SpellCrafter>();
            Assert.That(crafter, Is.Not.Null);
            Assert.That(crafter.Components, Is.EqualTo(new[] { fire, wind, arcane }));
            Assert.That(crafter.CraftedSlots, Is.EqualTo(3));
            Assert.That(caster.SlotCount, Is.Zero, "Crafting mode starts from the config's (empty) spell list.");
        }

        private SpellDefinition Form(string displayName, SpellDelivery delivery, float manaCost, float cooldown)
        {
            var form = Make<SpellDefinition>();
            var so = new SerializedObject(form);
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("manaCost").floatValue = manaCost;
            so.FindProperty("cooldown").floatValue = cooldown;
            so.FindProperty("delivery").objectReferenceValue = delivery;
            so.ApplyModifiedPropertiesWithoutUndo();
            return form;
        }

        private SpellComponent Component(string displayName, SpellDefinition form, string formName, float formMultiplier,
            DamageType type, float baseDamage, string elementName, SpellEffect effect, string effectName,
            float effectMultiplier, float extraMana, float extraCooldown)
        {
            var component = Make<SpellComponent>();
            var so = new SerializedObject(component);
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("color").colorValue = Random.ColorHSV();
            so.FindProperty("formTemplate").objectReferenceValue = form;
            so.FindProperty("formName").stringValue = formName;
            so.FindProperty("formDamageMultiplier").floatValue = formMultiplier;
            so.FindProperty("damageType").enumValueIndex = (int)type;
            so.FindProperty("baseDamage").floatValue = baseDamage;
            so.FindProperty("elementName").stringValue = elementName;
            SerializedProperty effects = so.FindProperty("specialEffects");
            effects.arraySize = 1;
            effects.GetArrayElementAtIndex(0).objectReferenceValue = effect;
            so.FindProperty("effectName").stringValue = effectName;
            so.FindProperty("effectDamageMultiplier").floatValue = effectMultiplier;
            so.FindProperty("effectExtraManaCost").floatValue = extraMana;
            so.FindProperty("effectExtraCooldown").floatValue = extraCooldown;
            so.ApplyModifiedPropertiesWithoutUndo();
            return component;
        }

        private T Make<T>() where T : ScriptableObject => Track(ScriptableObject.CreateInstance<T>());

        private T Track<T>(T obj) where T : Object
        {
            if (obj != null) created.Add(obj);
            return obj;
        }
    }
}
