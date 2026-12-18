using System.Collections.Generic;
using MageTower.Gameplay;
using MageTower.Spells;
using MageTower.Stats;
using MageTower.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace MageTower.EditorTools
{
    // Spell side of the generator: assets for the default spells (Misil, Rayo and Rayo canalizado),
    // projectile, beam, impact and target prefabs, the mage's caster and the HUD crosshair. Like the
    // rest of the generator it only creates what's missing; existing assets are left for hand editing.
    public static partial class PrototypeSceneBuilder
    {
        private const string SpellFolder = RootFolder + "/Spells";
        private const string SpellPrefabFolder = PrefabFolder + "/Spells";
        private const string DefaultSpellPath = SpellFolder + "/SolidProjectile.asset";
        private const string DefaultDeliveryPath = SpellFolder + "/SolidProjectile_Delivery.asset";
        private const string DefaultDamageEffectPath = SpellFolder + "/Effect_Damage20.asset";
        private const string DefaultKnockbackEffectPath = SpellFolder + "/Effect_Knockback.asset";
        private const string ProjectilePrefabPath = SpellPrefabFolder + "/SolidProjectile.prefab";
        private const string ImpactPrefabPath = SpellPrefabFolder + "/ProjectileImpact.prefab";
        private const string DummyPrefabPath = PrefabFolder + "/TrainingDummy.prefab";

        // Beam (key 2) and channeled beam (key 3).
        private const string BeamSpellPath = SpellFolder + "/Beam.asset";
        private const string BeamDeliveryPath = SpellFolder + "/Beam_Delivery.asset";
        private const string ChannelSpellPath = SpellFolder + "/ChanneledBeam.asset";
        private const string ChannelDeliveryPath = SpellFolder + "/ChanneledBeam_Delivery.asset";
        private const string TickDamageEffectPath = SpellFolder + "/Effect_Damage4.asset";
        private const string SoftKnockbackEffectPath = SpellFolder + "/Effect_SoftKnockback.asset";
        private const string BeamPrefabPath = SpellPrefabFolder + "/Beam.prefab";
        private const string HomingShapePath = SpellFolder + "/BeamShape_Homing.asset";

        private static readonly Color SpellColor = new Color(1f, 0.62f, 0.25f);
        private static readonly Color BeamColor = new Color(0.45f, 0.8f, 1f);
        private static readonly Color ChannelColor = new Color(0.78f, 0.5f, 1f);

        // Spells the mage gets, in slot order (keys 1, 2, 3).
        private static readonly string[] DefaultSpellPaths = { DefaultSpellPath, BeamSpellPath, ChannelSpellPath };

        // Menus

        [MenuItem("Mage Tower/Add Spells to Prefabs", priority = 22)]
        public static void AddSpellsToPrefabsMenu()
        {
            if (!EditorUtility.DisplayDialog("Mage Tower",
                    "Creates any missing assets for the default spells (Misil, Rayo and Rayo canalizado, " +
                    "in Assets/_Project/Spells and Prefabs/Spells) and the training dummy (Prefabs/TrainingDummy).\n\n" +
                    "Also, if they don't have them yet:\n" +
                    "• The Mage prefab gets a SpellCaster; if it already has one, the default spells it's " +
                    "missing are appended to its list.\n" +
                    "• The Interface prefab gets the crosshair and the spell indicator.\n\n" +
                    "Nothing that already exists is deleted or changed.",
                    "Add", "Cancel"))
            {
                return;
            }

            Materials mats = EnsureAssets();
            EnsureSpellAssets(mats, overwrite: false);
            SavePrefab(DummyPrefabPath, false, CreateTrainingDummyObject);

            var changes = new List<string>();

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) != null)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
                try
                {
                    var existing = root.GetComponent<SpellCaster>();
                    if (existing == null)
                    {
                        AddSpellCaster(root);
                        PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                        changes.Add("spell caster on the Mage prefab");
                    }
                    else
                    {
                        int added = AppendMissingDefaultSpells(existing);
                        if (added > 0)
                        {
                            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                            changes.Add($"{added} new spell(s) on the Mage prefab's caster");
                        }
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
                    if (hud != null && root.GetComponentInChildren<SpellHud>(true) == null)
                    {
                        CreateSpellHud(hud.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                        PrefabUtility.SaveAsPrefabAsset(root, InterfacePrefabPath);
                        changes.Add("crosshair and spell indicator on the Interface prefab");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            // Prefabs that didn't exist are created with spells already in.
            CreatePrefabs(mats, overwrite: false);

            Debug.Log(changes.Count > 0
                ? $"[Mage Tower] Spells added: {string.Join(", ", changes)}."
                : "[Mage Tower] Prefabs already had the spells. Spell assets checked.");
        }


        [MenuItem("GameObject/Mage Tower/Training Dummy", false, 40)]
        private static void AddTrainingDummy(MenuCommand command) => AddPrefabFromMenu(DummyPrefabPath, command);

        // Default spell assets

        // Creates the missing solid projectile assets. With overwrite only the prefabs
        // (projectile and impact) are rebuilt; data assets are never overwritten.
        private static void EnsureSpellAssets(Materials mats, bool overwrite)
        {
            EnsureFolder(SpellFolder);
            EnsureFolder(SpellPrefabFolder);

            Material projectileMaterial = GetOrCreateLit("SpellProjectile", SpellColor, 0.8f, SpellColor * 2.5f);
            Material impactMaterial = GetOrCreateTransparent("SpellImpact", "Universal Render Pipeline/Particles/Unlit",
                new Color(1f, 0.75f, 0.4f, 1f), additive: true);

            SavePrefab(ProjectilePrefabPath, overwrite, () => CreateProjectileObject(projectileMaterial, mats.Trail));
            SavePrefab(ImpactPrefabPath, overwrite, () => CreateImpactObject(impactMaterial));

            var damage = GetOrCreateAsset<DamageEffect>(DefaultDamageEffectPath, so =>
            {
                so.FindProperty("damage").floatValue = 20f;
            });

            var knockback = GetOrCreateAsset<KnockbackEffect>(DefaultKnockbackEffectPath, so =>
            {
                so.FindProperty("impulse").floatValue = 6f;
                so.FindProperty("upwardBias").floatValue = 0.2f;
            });

            var delivery = GetOrCreateAsset<ProjectileDelivery>(DefaultDeliveryPath, so =>
            {
                so.FindProperty("speed").floatValue = 32f;
                so.FindProperty("maxDistance").floatValue = 60f;
                so.FindProperty("gravityScale").floatValue = 0f;
                so.FindProperty("radius").floatValue = 0.15f;
                so.FindProperty("count").intValue = 1;
                so.FindProperty("projectilePrefab").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePrefabPath);
                so.FindProperty("impactPrefab").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>(ImpactPrefabPath);
                so.FindProperty("impactLifetime").floatValue = 1.5f;
            });

            GetOrCreateAsset<SpellDefinition>(DefaultSpellPath, so =>
            {
                so.FindProperty("displayName").stringValue = "Misil";
                so.FindProperty("description").stringValue =
                    "Una esfera de energía sólida que sale disparada hacia la mira y golpea al primer objeto que toca.";
                so.FindProperty("color").colorValue = SpellColor;
                so.FindProperty("manaCost").floatValue = 5f;
                so.FindProperty("cooldown").floatValue = 0.35f;
                so.FindProperty("repeatWhileHeld").boolValue = true;
                so.FindProperty("delivery").objectReferenceValue = delivery;

                SerializedProperty effects = so.FindProperty("effects");
                effects.arraySize = 2;
                effects.GetArrayElementAtIndex(0).objectReferenceValue = damage;
                effects.GetArrayElementAtIndex(1).objectReferenceValue = knockback;

                SerializedProperty tags = so.FindProperty("tags");
                tags.arraySize = 1;
                tags.GetArrayElementAtIndex(0).stringValue = "Proyectil";
            });

            EnsureBeamAssets(mats, overwrite, damage, knockback, impactMaterial);
            // The shield's practice turret reuses the impact prefab made above.
            EnsureShieldAssets(mats);
            AssetDatabase.SaveAssets();
        }

        // Instant beam (pierces 2 targets) and channeled beam (damage every 0.1 s while held).
        // They share the visual prefab; each one is tinted with its spell's color.
        private static void EnsureBeamAssets(Materials mats, bool overwrite, DamageEffect damage,
            KnockbackEffect knockback, Material sparkMaterial)
        {
            SavePrefab(BeamPrefabPath, overwrite, () => CreateBeamObject(mats.Trail, sparkMaterial));
            var beamPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeamPrefabPath);
            var impactPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ImpactPrefabPath);

            // Example shape, unassigned: drag it into a beam delivery's "Path Shaper" to try it.
            GetOrCreateAsset<HomingBeamPath>(HomingShapePath, so => { });

            var tickDamage = GetOrCreateAsset<DamageEffect>(TickDamageEffectPath, so =>
            {
                so.FindProperty("damage").floatValue = 4f;
            });

            var softKnockback = GetOrCreateAsset<KnockbackEffect>(SoftKnockbackEffectPath, so =>
            {
                so.FindProperty("impulse").floatValue = 1.2f;
                so.FindProperty("upwardBias").floatValue = 0.1f;
            });

            var beamDelivery = GetOrCreateAsset<BeamDelivery>(BeamDeliveryPath, so =>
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

            var channelDelivery = GetOrCreateAsset<BeamDelivery>(ChannelDeliveryPath, so =>
            {
                so.FindProperty("range").floatValue = 25f;
                so.FindProperty("radius").floatValue = 0.2f;
                so.FindProperty("pierceCount").intValue = 0;
                so.FindProperty("damageFalloffPerPierce").floatValue = 0f;
                so.FindProperty("tickInterval").floatValue = 0.1f;
                so.FindProperty("beamPrefab").objectReferenceValue = beamPrefab;
                so.FindProperty("visualWidth").floatValue = 0.3f;
            });

            GetOrCreateAsset<SpellDefinition>(BeamSpellPath, so =>
            {
                so.FindProperty("displayName").stringValue = "Rayo";
                so.FindProperty("description").stringValue =
                    "Un rayo instantáneo que atraviesa hasta dos enemigos (cada uno recibe menos daño) y se detiene en las paredes.";
                so.FindProperty("color").colorValue = BeamColor;
                so.FindProperty("manaCost").floatValue = 12f;
                so.FindProperty("cooldown").floatValue = 0.6f;
                so.FindProperty("repeatWhileHeld").boolValue = true;
                so.FindProperty("castMode").enumValueIndex = (int)SpellCastMode.Instant;
                so.FindProperty("delivery").objectReferenceValue = beamDelivery;
                SetObjectList(so.FindProperty("effects"), damage, knockback);
                SetStringList(so.FindProperty("tags"), "Rayo");
            });

            GetOrCreateAsset<SpellDefinition>(ChannelSpellPath, so =>
            {
                so.FindProperty("displayName").stringValue = "Rayo canalizado";
                so.FindProperty("description").stringValue =
                    "Mantén el botón: un rayo continuo que hace daño 10 veces por segundo mientras gasta maná.";
                so.FindProperty("color").colorValue = ChannelColor;
                so.FindProperty("manaCost").floatValue = 4f;
                so.FindProperty("cooldown").floatValue = 0.6f;
                so.FindProperty("repeatWhileHeld").boolValue = false;
                so.FindProperty("castMode").enumValueIndex = (int)SpellCastMode.Channeled;
                so.FindProperty("manaPerSecond").floatValue = 25f;
                so.FindProperty("maxChannelDuration").floatValue = 3f;
                so.FindProperty("delivery").objectReferenceValue = channelDelivery;
                SetObjectList(so.FindProperty("effects"), tickDamage, softKnockback);
                SetStringList(so.FindProperty("tags"), "Rayo", "Canalizado");
            });
        }

        private static void SetObjectList(SerializedProperty list, params Object[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void SetStringList(SerializedProperty list, params string[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).stringValue = values[i];
        }

        // Loads an asset, or creates it and runs setup on it if missing.
        private static T GetOrCreateAsset<T>(string path, System.Action<SerializedObject> setup) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            var so = new SerializedObject(asset);
            setup(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static GameObject CreateProjectileObject(Material material, Material trailMaterial)
        {
            var root = new GameObject("Solid projectile");
            root.AddComponent<SpellProjectile>();

            // Visual only: SpellProjectile handles collision with the delivery's radius (0.15 m).
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Sphere";
            sphere.transform.SetParent(root.transform, false);
            sphere.transform.localScale = Vector3.one * 0.3f;
            RemoveCollider(sphere);
            var sphereRenderer = sphere.GetComponent<Renderer>();
            sphereRenderer.sharedMaterial = material;
            sphereRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var trailObject = new GameObject("Trail");
            trailObject.transform.SetParent(root.transform, false);
            var trail = trailObject.AddComponent<TrailRenderer>();
            trail.time = 0.12f;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.26f), new Keyframe(1f, 0f));
            trail.colorGradient = MakeGradient(new Color(1f, 0.8f, 0.5f), 0.9f, SpellColor, 0f);
            trail.sharedMaterial = trailMaterial;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;

            var lightObject = new GameObject("Light");
            lightObject.transform.SetParent(root.transform, false);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = SpellColor;
            light.range = 3f;
            light.intensity = 2f;
            light.shadows = LightShadows.None;

            return root;
        }

        // Beam line (tinted with the spell's color), sparks and a light at the end point.
        private static GameObject CreateBeamObject(Material lineMaterial, Material sparkMaterial)
        {
            var root = new GameObject("Beam");

            var line = root.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 0;
            line.numCapVertices = 4;
            line.numCornerVertices = 2;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.08f, 1f), new Keyframe(1f, 0.8f));
            line.sharedMaterial = lineMaterial;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;

            var sparksObject = new GameObject("Sparks");
            sparksObject.transform.SetParent(root.transform, false);
            var sparks = sparksObject.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.4f;
            main.maxParticles = 80;
            var emission = sparks.emission;
            emission.rateOverTime = 45f;
            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 60f;
            shape.radius = 0.05f;
            var sizeOverLifetime = sparks.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
            var sparksRenderer = sparks.GetComponent<ParticleSystemRenderer>();
            sparksRenderer.sharedMaterial = sparkMaterial;
            sparksRenderer.shadowCastingMode = ShadowCastingMode.Off;
            sparksRenderer.receiveShadows = false;

            var lightObject = new GameObject("Light");
            lightObject.transform.SetParent(root.transform, false);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = BeamColor;
            light.range = 2.5f;
            light.intensity = 2f;
            light.shadows = LightShadows.None;

            var visual = root.AddComponent<BeamVisual>();
            SetReference(visual, "line", line);
            SetReference(visual, "endParticles", sparks);
            SetReference(visual, "endLight", light);
            return root;
        }

        private static GameObject CreateImpactObject(Material material)
        {
            var root = new GameObject("Projectile impact");
            var particles = root.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.loop = false;
            main.playOnAwake = true;
            main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new Color(1f, 0.8f, 0.5f, 1f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.5f;
            main.maxParticles = 50;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

            // The cone points along local +Z: the impact is aligned with the surface normal.
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 70f;
            shape.radius = 0.05f;

            var colorOverLifetime = particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = MakeGradient(Color.white, 1f, SpellColor, 0f);

            var sizeOverLifetime = particles.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            return root;
        }

        // Mage, HUD and level

        // Adds the caster with Misil, Rayo and Rayo canalizado in slots 1-3 (if it has none).
        private static void AddSpellCaster(GameObject player)
        {
            if (player.GetComponent<SpellCaster>() != null) return;

            var caster = player.AddComponent<SpellCaster>();
            if (AppendMissingDefaultSpells(caster) == 0)
            {
                Debug.LogWarning($"[Mage Tower] No spells found in {SpellFolder}: the caster has no spells.");
            }
        }

        // Appends the default spells the caster is missing. Returns how many.
        private static int AppendMissingDefaultSpells(SpellCaster caster)
        {
            var so = new SerializedObject(caster);
            SerializedProperty list = so.FindProperty("spells");
            int added = 0;
            foreach (string path in DefaultSpellPaths)
            {
                var spell = AssetDatabase.LoadAssetAtPath<SpellDefinition>(path);
                if (spell == null) continue;

                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                {
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == spell)
                    {
                        present = true;
                        break;
                    }
                }
                if (present) continue;

                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = spell;
                added++;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return added;
        }

        // Crosshair in the middle and, below it, the active spell name with its cooldown.
        private static GameObject CreateSpellHud(Transform canvas, Font font)
        {
            RectTransform root = CreateRect("Spells", canvas);
            Stretch(root, 0f);

            // Crosshair.
            RectTransform crosshairRect = CreateRect("Crosshair", root);
            crosshairRect.anchorMin = crosshairRect.anchorMax = new Vector2(0.5f, 0.5f);
            crosshairRect.pivot = new Vector2(0.5f, 0.5f);
            crosshairRect.anchoredPosition = Vector2.zero;
            crosshairRect.sizeDelta = new Vector2(12f, 12f);
            var crosshair = crosshairRect.gameObject.AddComponent<Image>();
            crosshair.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            crosshair.color = new Color(1f, 1f, 1f, 0.9f);
            crosshair.raycastTarget = false;
            var crosshairOutline = crosshairRect.gameObject.AddComponent<Outline>();
            crosshairOutline.effectColor = new Color(0f, 0f, 0f, 0.6f);
            crosshairOutline.effectDistance = new Vector2(1f, -1f);

            // Active spell, bottom center.
            RectTransform panel = CreateRect("Active spell", root);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = new Vector2(0f, 48f);
            panel.sizeDelta = new Vector2(280f, 44f);

            Text nameText = CreateText("Name", panel, font, 18, TextAnchor.UpperCenter);
            nameText.text = "1. Misil";
            var nameRect = nameText.rectTransform;
            nameRect.anchorMin = new Vector2(0f, 1f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0.5f, 1f);
            nameRect.anchoredPosition = Vector2.zero;
            nameRect.sizeDelta = new Vector2(0f, 24f);

            RectTransform barBack = CreateRect("Cooldown", panel);
            barBack.anchorMin = new Vector2(0f, 0f);
            barBack.anchorMax = new Vector2(1f, 0f);
            barBack.pivot = new Vector2(0.5f, 0f);
            barBack.anchoredPosition = new Vector2(0f, 4f);
            barBack.sizeDelta = new Vector2(0f, 8f);
            var barImage = barBack.gameObject.AddComponent<Image>();
            barImage.color = new Color(0f, 0f, 0f, 0.55f);
            barImage.raycastTarget = false;

            RectTransform fill = CreateRect("Fill", barBack);
            Stretch(fill, 0f);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = SpellColor;
            fillImage.raycastTarget = false;

            var spellHud = root.gameObject.AddComponent<SpellHud>();
            SetReference(spellHud, "crosshair", crosshair);
            SetReference(spellHud, "spellPanel", panel.gameObject);
            SetReference(spellHud, "spellNameText", nameText);
            SetReference(spellHud, "cooldownFill", fill);
            SetReference(spellHud, "cooldownGraphic", fillImage);
            return root.gameObject;
        }

        private static GameObject CreateTrainingDummyObject()
        {
            Material bodyMaterial = GetOrCreateLit("Dummy", new Color(0.85f, 0.75f, 0.55f), 0.2f);
            Material baseMaterial = GetOrCreateLit("DummyBase", new Color(0.35f, 0.3f, 0.28f), 0.2f);

            var root = new GameObject("Training dummy");

            var health = root.AddComponent<Health>();
            SetFloat(health, "maxValue", 100f);
            SetFloat(health, "startValue", -1f);
            SetFloat(health, "regenPerSecond", 10f);
            SetFloat(health, "regenDelay", 3f);
            // No invulnerability: every projectile counts even when they arrive back to back.
            SetFloat(health, "invulnerabilityTime", 0f);
            root.AddComponent<TrainingDummy>();

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            body.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
            body.GetComponent<Renderer>().sharedMaterial = bodyMaterial;

            var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stand.name = "Base";
            stand.transform.SetParent(root.transform, false);
            stand.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            stand.transform.localScale = new Vector3(1f, 0.05f, 1f);
            stand.GetComponent<Renderer>().sharedMaterial = baseMaterial;
            RemoveCollider(stand);

            return root;
        }

        // Targets and physics cubes next to the measuring lane.
        private static void CreateShootingGallery(Transform level, Materials mats)
        {
            var gallery = new GameObject("Shooting gallery (spells)").transform;
            gallery.SetParent(level, false);

            Vector3[] dummyPositions =
            {
                new Vector3(7f, 0f, 9f),
                new Vector3(9.5f, 0f, 12f),
                new Vector3(8f, 0f, 24f)
            };
            for (int i = 0; i < dummyPositions.Length; i++)
            {
                GameObject dummy = InstantiatePrefab(DummyPrefabPath, gallery);
                dummy.transform.localPosition = dummyPositions[i];
                dummy.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            // Row of targets one behind the other: the beam (key 2) pierces several in one shot.
            for (int i = 0; i < 3; i++)
            {
                GameObject dummy = InstantiatePrefab(DummyPrefabPath, gallery);
                dummy.name = $"Row target {i + 1}";
                dummy.transform.localPosition = new Vector3(11f, 0f, 16f + i * 2.5f);
                dummy.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            // Stack of loose cubes: the projectile's knockback topples them.
            for (int i = 0; i < 3; i++)
            {
                GameObject cube = Block($"Loose cube {i + 1}", new Vector3(9f, 0.4f + i * 0.8f, 5f),
                    new Vector3(0.8f, 0.8f, 0.8f), mats.Accent, gallery);
                GameObjectUtility.SetStaticEditorFlags(cube, 0);
                var body = cube.AddComponent<Rigidbody>();
                body.mass = 1f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
            }

            CreateShieldPractice(level);
        }
    }
}
