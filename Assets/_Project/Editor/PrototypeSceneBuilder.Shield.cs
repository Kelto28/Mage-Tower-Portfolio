using System.Collections.Generic;
using MageTower.Abilities;
using MageTower.Feedback;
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
    // Shield side of the generator: the shield asset and dome material, the mage's SpellShield and
    // its HUD row, and a practice turret (with its own red shot) to block and parry against. Like
    // the rest of the generator it only creates what's missing.
    public static partial class PrototypeSceneBuilder
    {
        private const string ShieldDefinitionPath = SpellFolder + "/Shield.asset";
        private const string TurretSpellPath = EnemySpellFolder + "/PracticeTurret_Missile.asset";
        private const string TurretDeliveryPath = EnemySpellFolder + "/PracticeTurret_Missile_Delivery.asset";
        private const string TurretDamagePath = EnemySpellFolder + "/Effect_Damage15.asset";
        private const string TurretProjectilePrefabPath = SpellPrefabFolder + "/TurretProjectile.prefab";
        private const string PracticeTurretPrefabPath = PrefabFolder + "/PracticeTurret.prefab";

        private static readonly Color ShieldColor = new Color(0.55f, 0.75f, 1f);
        private static readonly Color TurretShotColor = new Color(1f, 0.28f, 0.22f);

        [MenuItem("Mage Tower/Add Shield to Prefabs", priority = 23)]
        public static void AddShieldToPrefabsMenu()
        {
            if (!EditorUtility.DisplayDialog("Mage Tower",
                    "Creates any missing shield assets (Spells/Shield, the ShieldDome material) and the " +
                    "practice turret (Prefabs/PracticeTurret, with its shot in Spells/Enemies).\n\n" +
                    "Also, if they don't have them yet:\n" +
                    "• The Mage prefab gets a SpellShield and its visuals.\n" +
                    "• The Interface prefab gets the shield bar.\n\n" +
                    "Nothing that already exists is deleted or changed.",
                    "Add", "Cancel"))
            {
                return;
            }

            Materials mats = EnsureAssets();
            EnsureSpellAssets(mats, overwrite: false);
            EnsureShieldAssets(mats);

            var changes = new List<string>();

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) != null)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
                try
                {
                    if (root.GetComponent<SpellShield>() == null)
                    {
                        AddSpellShield(root, mats);
                        PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                        changes.Add("shield on the Mage prefab");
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
                    if (hud != null && root.GetComponentInChildren<ShieldHud>(true) == null)
                    {
                        Transform panel = hud.transform.Find("Status");
                        CreateShieldHud(panel != null ? panel : hud.transform,
                            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                        PrefabUtility.SaveAsPrefabAsset(root, InterfacePrefabPath);
                        changes.Add("shield bar on the Interface prefab");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            CreatePrefabs(mats, overwrite: false);

            Debug.Log(changes.Count > 0
                ? $"[Mage Tower] Shield added: {string.Join(", ", changes)}. Drag Prefabs/PracticeTurret into the scene to test it."
                : "[Mage Tower] Prefabs already had the shield. Shield and turret assets checked.");
        }

        [MenuItem("GameObject/Mage Tower/Practice Turret", false, 41)]
        private static void AddPracticeTurret(MenuCommand command) => AddPrefabFromMenu(PracticeTurretPrefabPath, command);

        // Assets

        private static void EnsureShieldAssets(Materials mats)
        {
            EnsureFolder(SpellFolder);
            EnsureFolder(EnemySpellFolder);
            EnsureFolder(SpellPrefabFolder);

            GetOrCreateAsset<ShieldDefinition>(ShieldDefinitionPath, so =>
            {
                so.FindProperty("color").colorValue = ShieldColor;
            });
            GetOrCreateShieldMaterial();

            Material shotMaterial = GetOrCreateLit("TurretShot", TurretShotColor, 0.8f, TurretShotColor * 2.5f);
            SavePrefab(TurretProjectilePrefabPath, false, () =>
            {
                GameObject shot = CreateProjectileObject(shotMaterial, mats.Trail);
                shot.name = "Turret projectile";
                shot.transform.Find("Sphere").localScale = Vector3.one * 0.4f;
                var trail = shot.GetComponentInChildren<TrailRenderer>();
                trail.colorGradient = MakeGradient(new Color(1f, 0.6f, 0.5f), 0.9f, TurretShotColor, 0f);
                shot.GetComponentInChildren<Light>().color = TurretShotColor;
                return shot;
            });

            var damage = GetOrCreateAsset<DamageEffect>(TurretDamagePath, so =>
            {
                so.FindProperty("damage").floatValue = 15f;
            });

            // Slow and a bit bigger than the mage's missile, so it's readable and parryable.
            var delivery = GetOrCreateAsset<ProjectileDelivery>(TurretDeliveryPath, so =>
            {
                so.FindProperty("speed").floatValue = 11f;
                so.FindProperty("maxDistance").floatValue = 40f;
                so.FindProperty("gravityScale").floatValue = 0f;
                so.FindProperty("radius").floatValue = 0.2f;
                so.FindProperty("count").intValue = 1;
                so.FindProperty("projectilePrefab").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>(TurretProjectilePrefabPath);
                so.FindProperty("impactPrefab").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>(ImpactPrefabPath);
                so.FindProperty("impactLifetime").floatValue = 1.5f;
            });

            GetOrCreateAsset<SpellDefinition>(TurretSpellPath, so =>
            {
                so.FindProperty("displayName").stringValue = "Misil de torreta";
                so.FindProperty("description").stringValue = "Disparo lento de la torreta de práctica.";
                so.FindProperty("color").colorValue = TurretShotColor;
                so.FindProperty("manaCost").floatValue = 0f;
                so.FindProperty("cooldown").floatValue = 0f;
                so.FindProperty("repeatWhileHeld").boolValue = false;
                so.FindProperty("delivery").objectReferenceValue = delivery;
                SetObjectList(so.FindProperty("effects"), damage);
                SetStringList(so.FindProperty("tags"), "Proyectil", "Enemigo");
            });

            SavePrefab(PracticeTurretPrefabPath, false, CreatePracticeTurretObject);
            AssetDatabase.SaveAssets();
        }

        // Unlit, additive and double-sided, so the dome reads from inside and outside.
        private static Material GetOrCreateShieldMaterial()
        {
            bool isNew = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/ShieldDome.mat") == null;
            Material material = GetOrCreateTransparent("ShieldDome", "Universal Render Pipeline/Unlit",
                new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, 0.25f), additive: true);
            if (isNew)
            {
                material.SetFloat("_Cull", (float)CullMode.Off);
                EditorUtility.SetDirty(material);
            }
            return material;
        }

        // Mage and HUD

        private static void AddSpellShield(GameObject player, Materials mats)
        {
            if (player.GetComponent<SpellShield>() != null) return;

            var shield = player.AddComponent<SpellShield>();
            SetReference(shield, "definition", AssetDatabase.LoadAssetAtPath<ShieldDefinition>(ShieldDefinitionPath));

            var sparksObject = new GameObject("Shield sparks");
            sparksObject.transform.SetParent(player.transform, false);
            sparksObject.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            var sparks = sparksObject.AddComponent<ParticleSystem>();
            ConfigureBurstParticles(sparks, mats.Trail);
            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.25f;

            var feedback = player.AddComponent<ShieldFeedback>();
            SetReference(feedback, "domeMaterial", GetOrCreateShieldMaterial());
            SetReference(feedback, "hitParticles", sparks);
        }

        // "Escudo" label, bar and status text, under the blink charges.
        private static GameObject CreateShieldHud(Transform panel, Font font)
        {
            RectTransform row = CreateRect("Shield", panel);
            row.anchorMin = row.anchorMax = new Vector2(0f, 1f);
            row.pivot = new Vector2(0f, 1f);
            row.anchoredPosition = new Vector2(0f, -112f);
            row.sizeDelta = new Vector2(360f, 20f);

            Text label = CreateText("Label", row, font, 14, TextAnchor.MiddleLeft);
            label.text = "Escudo";
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0f, 1f);
            labelRect.pivot = new Vector2(0f, 0.5f);
            labelRect.sizeDelta = new Vector2(60f, 0f);

            RectTransform back = CreateRect("Bar", row);
            back.anchorMin = back.anchorMax = new Vector2(0f, 0.5f);
            back.pivot = new Vector2(0f, 0.5f);
            back.anchoredPosition = new Vector2(62f, 0f);
            back.sizeDelta = new Vector2(180f, 12f);
            var backImage = back.gameObject.AddComponent<Image>();
            backImage.color = new Color(0f, 0f, 0f, 0.55f);
            backImage.raycastTarget = false;

            RectTransform fill = CreateRect("Fill", back);
            Stretch(fill, 0f);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = ShieldColor;
            fillImage.raycastTarget = false;

            Text status = CreateText("Status", row, font, 14, TextAnchor.MiddleLeft);
            status.text = string.Empty;
            RectTransform statusRect = status.rectTransform;
            statusRect.anchorMin = new Vector2(0f, 0f);
            statusRect.anchorMax = new Vector2(0f, 1f);
            statusRect.pivot = new Vector2(0f, 0.5f);
            statusRect.anchoredPosition = new Vector2(250f, 0f);
            statusRect.sizeDelta = new Vector2(110f, 0f);

            // On the parent, so the row can be hidden when the mage has no shield.
            var shieldHud = panel.gameObject.AddComponent<ShieldHud>();
            SetReference(shieldHud, "row", row.gameObject);
            SetReference(shieldHud, "fill", fill);
            SetReference(shieldHud, "fillGraphic", fillImage);
            SetReference(shieldHud, "statusText", status);
            return row.gameObject;
        }

        // Turret

        private static GameObject CreatePracticeTurretObject()
        {
            Material bodyMaterial = GetOrCreateLit("TurretBody", new Color(0.32f, 0.3f, 0.36f), 0.35f);
            Material trimMaterial = GetOrCreateLit("TurretTrim", new Color(0.6f, 0.22f, 0.2f), 0.4f);
            Material glowMaterial = GetOrCreateTransparent("TurretGlow", "Universal Render Pipeline/Unlit",
                new Color(1f, 0.3f, 0.2f, 1f), additive: false);

            var root = new GameObject("Practice turret");

            var health = root.AddComponent<Health>();
            SetFloat(health, "maxValue", 60f);
            SetFloat(health, "startValue", -1f);
            SetFloat(health, "regenPerSecond", 10f);
            SetFloat(health, "regenDelay", 3f);
            SetFloat(health, "invulnerabilityTime", 0f);
            var dummy = root.AddComponent<TrainingDummy>();
            SetFloat(dummy, "reviveDelay", 4f);

            var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stand.name = "Base";
            stand.transform.SetParent(root.transform, false);
            stand.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            stand.transform.localScale = new Vector3(0.9f, 0.5f, 0.9f);
            stand.GetComponent<Renderer>().sharedMaterial = bodyMaterial;

            var head = new GameObject("Head").transform;
            head.SetParent(root.transform, false);
            head.localPosition = new Vector3(0f, 1.35f, 0f);

            var housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            housing.name = "Housing";
            housing.transform.SetParent(head, false);
            housing.transform.localScale = new Vector3(0.75f, 0.55f, 0.75f);
            housing.GetComponent<Renderer>().sharedMaterial = trimMaterial;

            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "Barrel";
            barrel.transform.SetParent(head, false);
            barrel.transform.localPosition = new Vector3(0f, 0f, 0.55f);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            barrel.transform.localScale = new Vector3(0.22f, 0.3f, 0.22f);
            barrel.GetComponent<Renderer>().sharedMaterial = bodyMaterial;
            RemoveCollider(barrel);

            var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.name = "Eye";
            eye.transform.SetParent(head, false);
            eye.transform.localPosition = new Vector3(0f, 0.12f, 0.38f);
            eye.transform.localScale = Vector3.one * 0.2f;
            var eyeRenderer = eye.GetComponent<Renderer>();
            eyeRenderer.sharedMaterial = glowMaterial;
            eyeRenderer.shadowCastingMode = ShadowCastingMode.Off;
            RemoveCollider(eye);

            // Clear of the housing collider, so shots don't hit their own turret on spawn.
            var muzzle = new GameObject("Mouth").transform;
            muzzle.SetParent(head, false);
            muzzle.localPosition = new Vector3(0f, 0f, 1.05f);

            var turret = root.AddComponent<PracticeTurret>();
            SetReference(turret, "spell", AssetDatabase.LoadAssetAtPath<SpellDefinition>(TurretSpellPath));
            SetReference(turret, "muzzle", muzzle);
            SetReference(turret, "head", head);
            SetReference(turret, "glowRenderer", eyeRenderer);
            SetFloat(turret, "range", 16f);
            return root;
        }

        // Away from the spawn point (out of range from it): one turret alone, then two in crossfire.
        private static void CreateShieldPractice(Transform level)
        {
            var area = new GameObject("Shield practice (turrets)").transform;
            area.SetParent(level, false);

            Vector3[] positions =
            {
                new Vector3(30f, 0f, -2f),
                new Vector3(36f, 0f, 8f),
                new Vector3(26f, 0f, 12f)
            };
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject turret = InstantiatePrefab(PracticeTurretPrefabPath, area);
                turret.name = $"Practice turret {i + 1}";
                turret.transform.localPosition = positions[i];
                turret.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            }
        }
    }
}
