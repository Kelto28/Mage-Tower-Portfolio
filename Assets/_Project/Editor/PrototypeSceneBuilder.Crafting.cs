using System.Collections.Generic;
using MageTower.Levels;
using MageTower.Spells;
using MageTower.Stats;
using MageTower.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MageTower.EditorTools
{
    // Spell crafting side of the generator: the five components (Fuego, Viento, Arcano, Hielo, Tierra), the form
    // templates they use in slot 1, the special effects they add in slot 3, the cone visual, the
    // mage's SpellCrafter and the crafting HUD. Like the rest of the generator it only creates what's
    // missing; existing assets are left for hand editing.
    public static partial class PrototypeSceneBuilder
    {
        private const string CraftingFolder = SpellFolder + "/Crafting";
        private const string ConePrefabPath = SpellPrefabFolder + "/Cone.prefab";

        private const string FireComponentPath = CraftingFolder + "/Component_Fire.asset";
        private const string WindComponentPath = CraftingFolder + "/Component_Wind.asset";
        private const string ArcaneComponentPath = CraftingFolder + "/Component_Arcane.asset";
        private const string IceComponentPath = CraftingFolder + "/Component_Ice.asset";
        private const string EarthComponentPath = CraftingFolder + "/Component_Earth.asset";

        private const string ConeFormPath = CraftingFolder + "/Form_Cone.asset";
        private const string ConeDeliveryPath = CraftingFolder + "/Form_Cone_Delivery.asset";
        private const string FanFormPath = CraftingFolder + "/Form_Fan.asset";
        private const string FanDeliveryPath = CraftingFolder + "/Form_Fan_Delivery.asset";
        private const string BeamFormPath = CraftingFolder + "/Form_Beam.asset";
        private const string BeamFormDeliveryPath = CraftingFolder + "/Form_Beam_Delivery.asset";
        private const string IcicleFormPath = CraftingFolder + "/Form_IceLance.asset";
        private const string IcicleDeliveryPath = CraftingFolder + "/Form_IceLance_Delivery.asset";
        private const string BarrageFormPath = CraftingFolder + "/Form_Artillery.asset";
        private const string BarrageDeliveryPath = CraftingFolder + "/Form_Artillery_Delivery.asset";

        private const string BurnEffectPath = CraftingFolder + "/Effect_Burn.asset";
        private const string StrongKnockbackEffectPath = CraftingFolder + "/Effect_StrongKnockback.asset";
        private const string AreaBurstEffectPath = CraftingFolder + "/Effect_Burst.asset";
        private const string ChainsEffectPath = CraftingFolder + "/Effect_Chains.asset";
        private const string FreezeEffectPath = CraftingFolder + "/Effect_Freeze.asset";
        private const string DifficultTerrainEffectPath = CraftingFolder + "/Effect_DifficultTerrain.asset";

        // Generated values that later versions changed; an asset still holding them was never hand-edited.
        private const float OldConeHalfAngle = 28f;
        private const float OldIcicleSpeed = 22f;
        private const float OldBarrageSpeed = 24f;

        private static readonly Color FireColor = new Color(1f, 0.48f, 0.18f);
        private static readonly Color WindColor = new Color(0.55f, 1f, 0.72f);
        private static readonly Color ArcaneColor = new Color(0.72f, 0.48f, 1f);
        private static readonly Color IceColor = new Color(0.6f, 0.9f, 1f);
        private static readonly Color EarthColor = new Color(0.65f, 0.48f, 0.3f);

        // Key order: 1 Fuego, 2 Viento, 3 Arcano, 4 Hielo, 5 Tierra (d-pad left, up, right, down, Y).
        private static readonly string[] CraftingComponentPaths =
        {
            FireComponentPath, WindComponentPath, ArcaneComponentPath, IceComponentPath, EarthComponentPath
        };

        [MenuItem("Mage Tower/Add Spell Crafting", priority = 23)]
        public static void AddSpellCraftingMenu()
        {
            if (!EditorUtility.DisplayDialog("Mage Tower",
                    "Creates any missing assets for spell crafting (components Fuego, Viento, Arcano, Hielo and " +
                    "Tierra, their forms and effects, in Assets/_Project/Spells/Crafting, and Prefabs/Spells/Cone).\n\n" +
                    "Also, if they don't have them yet:\n" +
                    "• The Mage prefab gets a SpellCrafter with the components (missing ones are appended).\n" +
                    "• The Interface prefab gets the crafting HUD.\n" +
                    "• Settings/DefaultMageConfig turns crafting on (the mage starts with no spells and " +
                    "crafts them with Q) and gets any missing components. Untick its \"Apply Crafting\" to go " +
                    "back to the fixed spells.\n\n" +
                    "Updates from earlier versions, only where the generated value is still untouched:\n" +
                    "• Component_Arcane's slot 3 effect changes from Effect_Burst to Effect_Chains (slow).\n" +
                    "• Form_Cone_Delivery's half angle goes from 28° to 40°.\n" +
                    "• Form_IceLance_Delivery becomes a fast ice lance (48 m/s, no gravity).\n" +
                    "• Form_Artillery_Delivery becomes artillery (20 m/s, gravity, lands on the crosshair).\n\n" +
                    "Nothing that already exists is deleted.",
                    "Add", "Cancel"))
            {
                return;
            }

            Materials mats = EnsureAssets();
            EnsureSpellAssets(mats, overwrite: false);
            EnsureCraftingAssets(mats, overwrite: false);

            var changes = new List<string>();

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) != null)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
                try
                {
                    var crafter = root.GetComponent<SpellCrafter>();
                    if (crafter == null)
                    {
                        AddSpellCrafter(root);
                        PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                        changes.Add("spell crafter on the Mage prefab");
                    }
                    else if (AppendMissingComponents(crafter) > 0)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                        changes.Add("new components on the Mage prefab's crafter");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(InterfacePrefabPath) != null)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(InterfacePrefabPath);
                try
                {
                    var hud = root.GetComponentInChildren<PlayerHud>(true);
                    if (hud != null && root.GetComponentInChildren<CraftingHud>(true) == null)
                    {
                        CreateCraftingHud(hud.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                        PrefabUtility.SaveAsPrefabAsset(root, InterfacePrefabPath);
                        changes.Add("crafting HUD on the Interface prefab");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            MageConfig config = GetOrCreateDefaultMageConfig();
            if (!config.applyCrafting)
            {
                EnableCrafting(config);
                changes.Add("crafting turned on in DefaultMageConfig");
            }
            else if (AppendMissingComponents(config.craftingComponents ??= new List<SpellComponent>()) > 0)
            {
                EditorUtility.SetDirty(config);
                changes.Add("new components in DefaultMageConfig");
            }

            changes.AddRange(UpgradeOldCraftingAssets());

            // Prefabs that didn't exist are created with crafting already in.
            CreatePrefabs(mats, overwrite: false);
            AssetDatabase.SaveAssets();

            Debug.Log(changes.Count > 0
                ? $"[Mage Tower] Spell crafting added: {string.Join(", ", changes)}."
                : "[Mage Tower] Crafting was already set up. Crafting assets checked.");
        }

        private static void EnableCrafting(MageConfig config)
        {
            config.applyCrafting = true;
            config.craftingEnabled = true;
            config.craftingComponents = LoadCraftingComponents();
            EditorUtility.SetDirty(config);
        }

        // Appends the generated components the list doesn't have yet, keeping the user's order.
        private static int AppendMissingComponents(List<SpellComponent> list)
        {
            int added = 0;
            foreach (SpellComponent component in LoadCraftingComponents())
            {
                if (list.Contains(component)) continue;
                list.Add(component);
                added++;
            }
            return added;
        }

        private static int AppendMissingComponents(SpellCrafter crafter)
        {
            var so = new SerializedObject(crafter);
            SerializedProperty property = so.FindProperty("components");
            var current = new List<SpellComponent>();
            for (int i = 0; i < property.arraySize; i++)
            {
                current.Add(property.GetArrayElementAtIndex(i).objectReferenceValue as SpellComponent);
            }

            int added = AppendMissingComponents(current);
            if (added == 0) return 0;
            property.arraySize = current.Count;
            for (int i = 0; i < current.Count; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = current[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return added;
        }

        // Moves assets made by the first crafting version to the current design, unless they were edited.
        private static List<string> UpgradeOldCraftingAssets()
        {
            var changes = new List<string>();

            var coneDelivery = AssetDatabase.LoadAssetAtPath<ConeDelivery>(ConeDeliveryPath);
            if (coneDelivery != null)
            {
                var so = new SerializedObject(coneDelivery);
                SerializedProperty halfAngle = so.FindProperty("halfAngle");
                if (Mathf.Approximately(halfAngle.floatValue, OldConeHalfAngle))
                {
                    halfAngle.floatValue = 40f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(coneDelivery);
                    changes.Add("cone half angle 28° → 40°");
                }
            }

            var arcane = AssetDatabase.LoadAssetAtPath<SpellComponent>(ArcaneComponentPath);
            var areaBurst = AssetDatabase.LoadAssetAtPath<SpellEffect>(AreaBurstEffectPath);
            var chains = AssetDatabase.LoadAssetAtPath<SpellEffect>(ChainsEffectPath);
            if (arcane != null && areaBurst != null && chains != null)
            {
                var so = new SerializedObject(arcane);
                SerializedProperty effects = so.FindProperty("specialEffects");
                if (effects.arraySize == 1 && effects.GetArrayElementAtIndex(0).objectReferenceValue == areaBurst)
                {
                    SetObjectList(effects, chains);
                    so.FindProperty("effectName").stringValue = "encadenante";
                    so.FindProperty("effectDamageMultiplier").floatValue = 0.9f;
                    so.FindProperty("effectExtraManaCost").floatValue = 3f;
                    so.FindProperty("effectExtraCooldown").floatValue = 0f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(arcane);
                    changes.Add("Component_Arcane slot 3 → Effect_Chains");
                }
            }

            var icicle = AssetDatabase.LoadAssetAtPath<ProjectileDelivery>(IcicleDeliveryPath);
            if (icicle != null && Mathf.Approximately(icicle.Speed, OldIcicleSpeed) && icicle.GravityScale == 0f)
            {
                var so = new SerializedObject(icicle);
                SetupIceLance(so);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(icicle);
                changes.Add("Form_IceLance → fast ice lance");
            }

            var barrage = AssetDatabase.LoadAssetAtPath<ProjectileDelivery>(BarrageDeliveryPath);
            if (barrage != null && Mathf.Approximately(barrage.Speed, OldBarrageSpeed) && !barrage.BallisticAim)
            {
                var so = new SerializedObject(barrage);
                SetupEarthArtillery(so);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(barrage);
                changes.Add("Form_Artillery → aimed artillery");
            }

            if (changes.Count > 0) AssetDatabase.SaveAssets();
            return changes;
        }

        // Ice: fast, straight, thin spike with a short trail.
        private static void SetupIceLance(SerializedObject so)
        {
            so.FindProperty("speed").floatValue = 48f;
            so.FindProperty("maxDistance").floatValue = 60f;
            so.FindProperty("gravityScale").floatValue = 0f;
            so.FindProperty("radius").floatValue = 0.18f;
            so.FindProperty("fallbackShape").enumValueIndex = (int)ProjectileShape.Lance;
            so.FindProperty("lanceLength").floatValue = 4f;
            so.FindProperty("trailTime").floatValue = 0.15f;
            so.FindProperty("spinSpeed").floatValue = 0f;
        }

        // Earth: slower, dropping rocks whose launch angle is solved to land on the crosshair.
        private static void SetupEarthArtillery(SerializedObject so)
        {
            so.FindProperty("speed").floatValue = 20f;
            so.FindProperty("maxDistance").floatValue = 60f;
            so.FindProperty("gravityScale").floatValue = 1f;
            so.FindProperty("ballisticAim").boolValue = true;
            so.FindProperty("upwardJitter").floatValue = 1.5f;
            so.FindProperty("fallbackShape").enumValueIndex = (int)ProjectileShape.Rock;
            so.FindProperty("spinSpeed").floatValue = 360f;
        }

        private static List<SpellComponent> LoadCraftingComponents()
        {
            var list = new List<SpellComponent>();
            foreach (string path in CraftingComponentPaths)
            {
                var component = AssetDatabase.LoadAssetAtPath<SpellComponent>(path);
                if (component != null) list.Add(component);
            }
            return list;
        }

        // Crafting assets

        // Data assets are never overwritten; with overwrite only the cone prefab is rebuilt.
        private static void EnsureCraftingAssets(Materials mats, bool overwrite)
        {
            EnsureFolder(SpellFolder);
            EnsureFolder(SpellPrefabFolder);
            EnsureFolder(CraftingFolder);

            SavePrefab(ConePrefabPath, overwrite, () => CreateConeObject(mats.Trail));
            var conePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ConePrefabPath);
            var beamPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeamPrefabPath);
            var impactPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ImpactPrefabPath);

            // Slot 3 effects.
            var burn = GetOrCreateAsset<BurnEffect>(BurnEffectPath, so =>
            {
                so.FindProperty("damagePerSecond").floatValue = 6f;
                so.FindProperty("duration").floatValue = 3f;
                so.FindProperty("tickInterval").floatValue = 0.5f;
            });
            var strongKnockback = GetOrCreateAsset<KnockbackEffect>(StrongKnockbackEffectPath, so =>
            {
                so.FindProperty("impulse").floatValue = 14f;
                so.FindProperty("upwardBias").floatValue = 0.35f;
            });
            var chains = GetOrCreateAsset<SlowEffect>(ChainsEffectPath, so =>
            {
                so.FindProperty("rootDuration").floatValue = 0f;
                so.FindProperty("slowFraction").floatValue = 0.5f;
                so.FindProperty("slowDuration").floatValue = 2.5f;
                so.FindProperty("tint").colorValue = ArcaneColor;
                so.FindProperty("showChains").boolValue = true;
                so.FindProperty("chainMaterial").objectReferenceValue = mats.Trail;
            });
            var freeze = GetOrCreateAsset<SlowEffect>(FreezeEffectPath, so =>
            {
                so.FindProperty("rootDuration").floatValue = 1f;
                so.FindProperty("slowFraction").floatValue = 0.3f;
                so.FindProperty("slowDuration").floatValue = 2f;
                so.FindProperty("tint").colorValue = IceColor;
                so.FindProperty("showChains").boolValue = false;
            });
            var difficultTerrain = GetOrCreateAsset<DifficultTerrainEffect>(DifficultTerrainEffectPath, so =>
            {
                so.FindProperty("slowFraction").floatValue = 0.4f;
                so.FindProperty("duration").floatValue = 4f;
                so.FindProperty("impactRadius").floatValue = 3f;
                so.FindProperty("lineHalfWidth").floatValue = 0.9f;
                so.FindProperty("tint").colorValue = EarthColor;
            });

            // Slot 1 forms. No damage in them: it comes from the element.
            var coneDelivery = GetOrCreateAsset<ConeDelivery>(ConeDeliveryPath, so =>
            {
                so.FindProperty("range").floatValue = 6f;
                so.FindProperty("halfAngle").floatValue = 40f;
                so.FindProperty("tickInterval").floatValue = 0.15f;
                so.FindProperty("conePrefab").objectReferenceValue = conePrefab;
            });
            var coneForm = GetOrCreateAsset<SpellDefinition>(ConeFormPath, so =>
            {
                so.FindProperty("displayName").stringValue = "Cono";
                so.FindProperty("description").stringValue = "Forma de crafteo: cono canalizado a corta distancia.";
                so.FindProperty("color").colorValue = FireColor;
                so.FindProperty("manaCost").floatValue = 4f;
                so.FindProperty("cooldown").floatValue = 0.8f;
                so.FindProperty("repeatWhileHeld").boolValue = false;
                so.FindProperty("castMode").enumValueIndex = (int)SpellCastMode.Channeled;
                so.FindProperty("manaPerSecond").floatValue = 18f;
                so.FindProperty("maxChannelDuration").floatValue = 3f;
                so.FindProperty("delivery").objectReferenceValue = coneDelivery;
                SetStringList(so.FindProperty("tags"), "Cono", "Canalizado");
            });

            // The fan has no projectile prefab so each projectile takes its element's color.
            var fanDelivery = GetOrCreateAsset<ProjectileDelivery>(FanDeliveryPath, so =>
            {
                so.FindProperty("speed").floatValue = 30f;
                so.FindProperty("maxDistance").floatValue = 40f;
                so.FindProperty("radius").floatValue = 0.15f;
                so.FindProperty("count").intValue = 3;
                so.FindProperty("spreadAngle").floatValue = 20f;
                so.FindProperty("impactPrefab").objectReferenceValue = impactPrefab;
                so.FindProperty("impactLifetime").floatValue = 1.5f;
            });
            var fanForm = GetOrCreateAsset<SpellDefinition>(FanFormPath, so =>
            {
                so.FindProperty("displayName").stringValue = "Abanico";
                so.FindProperty("description").stringValue = "Forma de crafteo: abanico de 3 proyectiles rápidos.";
                so.FindProperty("color").colorValue = WindColor;
                so.FindProperty("manaCost").floatValue = 8f;
                so.FindProperty("cooldown").floatValue = 0.5f;
                so.FindProperty("repeatWhileHeld").boolValue = true;
                so.FindProperty("castMode").enumValueIndex = (int)SpellCastMode.Instant;
                so.FindProperty("delivery").objectReferenceValue = fanDelivery;
                SetStringList(so.FindProperty("tags"), "Proyectil");
            });

            var beamFormDelivery = GetOrCreateAsset<BeamDelivery>(BeamFormDeliveryPath, so =>
            {
                so.FindProperty("range").floatValue = 40f;
                so.FindProperty("radius").floatValue = 0.12f;
                so.FindProperty("pierceCount").intValue = 2;
                so.FindProperty("damageFalloffPerPierce").floatValue = 0.25f;
                so.FindProperty("beamPrefab").objectReferenceValue = beamPrefab;
                so.FindProperty("visualWidth").floatValue = 0.18f;
                so.FindProperty("flashDuration").floatValue = 0.12f;
                so.FindProperty("impactPrefab").objectReferenceValue = impactPrefab;
                so.FindProperty("impactLifetime").floatValue = 1.5f;
            });
            var beamForm = GetOrCreateAsset<SpellDefinition>(BeamFormPath, so =>
            {
                so.FindProperty("displayName").stringValue = "Rayo";
                so.FindProperty("description").stringValue = "Forma de crafteo: rayo instantáneo que atraviesa hasta dos enemigos.";
                so.FindProperty("color").colorValue = ArcaneColor;
                so.FindProperty("manaCost").floatValue = 12f;
                so.FindProperty("cooldown").floatValue = 0.7f;
                so.FindProperty("repeatWhileHeld").boolValue = true;
                so.FindProperty("castMode").enumValueIndex = (int)SpellCastMode.Instant;
                so.FindProperty("delivery").objectReferenceValue = beamFormDelivery;
                SetStringList(so.FindProperty("tags"), "Rayo");
            });

            // A single big, slower shard; no prefab so it takes the element's color.
            var icicleDelivery = GetOrCreateAsset<ProjectileDelivery>(IcicleDeliveryPath, so =>
            {
                SetupIceLance(so);
                so.FindProperty("count").intValue = 1;
                so.FindProperty("impactPrefab").objectReferenceValue = impactPrefab;
                so.FindProperty("impactLifetime").floatValue = 1.5f;
            });
            var icicleForm = GetOrCreateAsset<SpellDefinition>(IcicleFormPath, so =>
            {
                so.FindProperty("displayName").stringValue = "Carámbano";
                so.FindProperty("description").stringValue = "Forma de crafteo: una lanza helada rápida que vuela recta, sin caída.";
                so.FindProperty("color").colorValue = IceColor;
                so.FindProperty("manaCost").floatValue = 9f;
                so.FindProperty("cooldown").floatValue = 0.6f;
                so.FindProperty("repeatWhileHeld").boolValue = true;
                so.FindProperty("castMode").enumValueIndex = (int)SpellCastMode.Instant;
                so.FindProperty("delivery").objectReferenceValue = icicleDelivery;
                SetStringList(so.FindProperty("tags"), "Proyectil");
            });

            // Artillery: five heavy rocks lobbed so they land on the crosshair.
            var barrageDelivery = GetOrCreateAsset<ProjectileDelivery>(BarrageDeliveryPath, so =>
            {
                SetupEarthArtillery(so);
                so.FindProperty("upwardAngle").floatValue = 6f;
                so.FindProperty("radius").floatValue = 0.25f;
                so.FindProperty("count").intValue = 5;
                so.FindProperty("spreadAngle").floatValue = 14f;
                so.FindProperty("impactPrefab").objectReferenceValue = impactPrefab;
                so.FindProperty("impactLifetime").floatValue = 1.5f;
            });
            var barrageForm = GetOrCreateAsset<SpellDefinition>(BarrageFormPath, so =>
            {
                so.FindProperty("displayName").stringValue = "Alud";
                so.FindProperty("description").stringValue = "Forma de crafteo: artillería de 5 rocas pesadas, más lentas, que caen en arco sobre la mira.";
                so.FindProperty("color").colorValue = EarthColor;
                so.FindProperty("manaCost").floatValue = 12f;
                so.FindProperty("cooldown").floatValue = 1f;
                so.FindProperty("repeatWhileHeld").boolValue = true;
                so.FindProperty("castMode").enumValueIndex = (int)SpellCastMode.Instant;
                so.FindProperty("delivery").objectReferenceValue = barrageDelivery;
                SetStringList(so.FindProperty("tags"), "Proyectil", "Andanada");
            });

            GetOrCreateAsset<SpellComponent>(FireComponentPath, so => SetupComponent(so, "Fuego", FireColor,
                coneForm, "Cono", 0.25f,
                DamageType.Fire, 20f, "ígneo",
                burn, "abrasador", 0.8f, 2f, 0f));
            GetOrCreateAsset<SpellComponent>(WindComponentPath, so => SetupComponent(so, "Viento", WindColor,
                fanForm, "Abanico", 0.6f,
                DamageType.Wind, 16f, "eólico",
                strongKnockback, "huracanado", 0.9f, 2f, 0f));
            GetOrCreateAsset<SpellComponent>(ArcaneComponentPath, so => SetupComponent(so, "Arcano", ArcaneColor,
                beamForm, "Rayo", 1.2f,
                DamageType.Arcane, 18f, "arcano",
                chains, "encadenante", 0.9f, 3f, 0f));
            GetOrCreateAsset<SpellComponent>(IceComponentPath, so => SetupComponent(so, "Hielo", IceColor,
                icicleForm, "Carámbano", 1f,
                DamageType.Ice, 16f, "gélido",
                freeze, "congelante", 0.8f, 3f, 0.2f));
            GetOrCreateAsset<SpellComponent>(EarthComponentPath, so => SetupComponent(so, "Tierra", EarthColor,
                barrageForm, "Alud", 0.4f,
                DamageType.Earth, 16f, "pétreo",
                difficultTerrain, "cenagoso", 0.8f, 3f, 0.3f));

            AssetDatabase.SaveAssets();
        }

        private static void SetupComponent(SerializedObject so, string displayName, Color color,
            SpellDefinition form, string formName, float formDamageMultiplier,
            DamageType damageType, float baseDamage, string elementName,
            SpellEffect effect, string effectName, float effectDamageMultiplier, float extraMana, float extraCooldown)
        {
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("color").colorValue = color;
            so.FindProperty("formTemplate").objectReferenceValue = form;
            so.FindProperty("formName").stringValue = formName;
            so.FindProperty("formDamageMultiplier").floatValue = formDamageMultiplier;
            so.FindProperty("damageType").enumValueIndex = (int)damageType;
            so.FindProperty("baseDamage").floatValue = baseDamage;
            so.FindProperty("elementName").stringValue = elementName;
            SetObjectList(so.FindProperty("specialEffects"), effect);
            so.FindProperty("effectName").stringValue = effectName;
            so.FindProperty("effectDamageMultiplier").floatValue = effectDamageMultiplier;
            so.FindProperty("effectExtraManaCost").floatValue = extraMana;
            so.FindProperty("effectExtraCooldown").floatValue = extraCooldown;
        }

        private static GameObject CreateConeObject(Material lineMaterial)
        {
            var root = new GameObject("Cone");
            var visual = root.AddComponent<ConeVisual>();
            SetReference(visual, "lineMaterial", lineMaterial);
            return root;
        }

        // Mage and HUD

        // Adds the crafter with the components on keys 1-5 (if it has none).
        private static void AddSpellCrafter(GameObject player)
        {
            if (player.GetComponent<SpellCrafter>() != null) return;
            if (player.GetComponent<SpellCaster>() == null) player.AddComponent<SpellCaster>();

            var crafter = player.AddComponent<SpellCrafter>();
            List<SpellComponent> components = LoadCraftingComponents();
            if (components.Count == 0)
            {
                Debug.LogWarning($"[Mage Tower] No crafting components found in {CraftingFolder}: the crafter has none.");
            }
            SetReferenceArray(crafter, "components", components.ToArray());
        }

        // Three sockets under the crosshair (form, element, effect), the key legend and a message line.
        private static GameObject CreateCraftingHud(Transform canvas, Font font)
        {
            RectTransform root = CreateRect("Crafting", canvas);
            Stretch(root, 0f);

            Text message = CreateText("Message", root, font, 20, TextAnchor.MiddleCenter);
            RectTransform messageRect = message.rectTransform;
            messageRect.anchorMin = messageRect.anchorMax = new Vector2(0.5f, 0.5f);
            messageRect.pivot = new Vector2(0.5f, 0.5f);
            messageRect.anchoredPosition = new Vector2(0f, 46f);
            messageRect.sizeDelta = new Vector2(420f, 28f);
            message.text = string.Empty;

            RectTransform panel = CreateRect("Crafting panel", root);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 1f);
            panel.anchoredPosition = new Vector2(0f, -40f);
            panel.sizeDelta = new Vector2(300f, 110f);

            string[] captions = { "Forma", "Elemento", "Efecto" };
            string[] slotNames = { "form", "element", "effect" };
            var sockets = new Object[captions.Length];
            var labels = new Object[captions.Length];
            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            for (int i = 0; i < captions.Length; i++)
            {
                float x = (i - 1) * 80f;

                Text caption = CreateText("Title " + slotNames[i], panel, font, 12, TextAnchor.MiddleCenter);
                caption.text = captions[i];
                caption.color = new Color(1f, 1f, 1f, 0.7f);
                SetCenteredTop(caption.rectTransform, x, 0f, new Vector2(80f, 16f));

                RectTransform socketRect = CreateRect("Slot " + (i + 1), panel);
                SetCenteredTop(socketRect, x, -18f, new Vector2(34f, 34f));
                var socket = socketRect.gameObject.AddComponent<Image>();
                socket.sprite = knob;
                socket.color = new Color(1f, 1f, 1f, 0.18f);
                socket.raycastTarget = false;
                var outline = socketRect.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
                outline.effectDistance = new Vector2(1f, -1f);
                sockets[i] = socket;

                Text label = CreateText("Component " + (i + 1), panel, font, 13, TextAnchor.MiddleCenter);
                label.text = string.Empty;
                SetCenteredTop(label.rectTransform, x, -54f, new Vector2(80f, 18f));
                labels[i] = label;
            }

            Text legend = CreateText("Keys", panel, font, 13, TextAnchor.MiddleCenter);
            legend.text = "1 Fuego    2 Viento    3 Arcano    4 Hielo    5 Tierra    Q: cancelar";
            legend.horizontalOverflow = HorizontalWrapMode.Overflow;
            legend.color = new Color(1f, 1f, 1f, 0.8f);
            SetCenteredTop(legend.rectTransform, 0f, -80f, new Vector2(420f, 20f));

            panel.gameObject.SetActive(false);

            var hud = root.gameObject.AddComponent<CraftingHud>();
            SetReference(hud, "craftingPanel", panel.gameObject);
            SetReferenceArray(hud, "sockets", sockets);
            SetReferenceArray(hud, "socketLabels", labels);
            SetReference(hud, "legendText", legend);
            SetReference(hud, "messageText", message);
            return root.gameObject;
        }

        private static void SetCenteredTop(RectTransform rect, float x, float y, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = size;
        }
    }
}
