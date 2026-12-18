using MageTower.Enemies;
using MageTower.Feedback;
using MageTower.Spells;
using MageTower.Stats;
using MageTower.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace MageTower.EditorTools
{
    // Enemy side of the generator: the enemies' missile spells and the Acólito, Acólito élite and
    // Turret prefabs. Only creates what's missing, like the rest of the generator.
    public static partial class PrototypeSceneBuilder
    {
        private const string EnemySpellFolder = SpellFolder + "/Enemies";
        private const string EnemyPrefabFolder = PrefabFolder + "/Enemies";
        private const string EnemyMissilePath = EnemySpellFolder + "/EnemyMissile.asset";
        private const string EnemyMissileDeliveryPath = EnemySpellFolder + "/EnemyMissile_Delivery.asset";
        private const string EnemyMissileDamagePath = EnemySpellFolder + "/Effect_Damage12.asset";
        private const string EliteVolleyPath = EnemySpellFolder + "/EliteBurst.asset";
        private const string EliteVolleyDeliveryPath = EnemySpellFolder + "/EliteBurst_Delivery.asset";
        private const string EliteVolleyDamagePath = EnemySpellFolder + "/Effect_Damage9.asset";
        private const string EnemyProjectilePrefabPath = EnemyPrefabFolder + "/EnemyProjectile.prefab";
        private const string AcolytePrefabPath = EnemyPrefabFolder + "/Acolyte.prefab";
        private const string ElitePrefabPath = EnemyPrefabFolder + "/EliteAcolyte.prefab";
        private const string TurretPrefabPath = EnemyPrefabFolder + "/Turret.prefab";

        private static readonly Color EnemySpellColor = new Color(1f, 0.25f, 0.3f);
        private static readonly Color EliteSpellColor = new Color(0.85f, 0.3f, 1f);

        [MenuItem("GameObject/Mage Tower/Enemy: Acolyte", false, 41)]
        private static void AddAcolyte(MenuCommand command) => AddPrefabFromMenu(AcolytePrefabPath, command);

        [MenuItem("GameObject/Mage Tower/Enemy: Elite Acolyte", false, 42)]
        private static void AddEliteAcolyte(MenuCommand command) => AddPrefabFromMenu(ElitePrefabPath, command);

        [MenuItem("GameObject/Mage Tower/Enemy: Turret", false, 43)]
        private static void AddTurret(MenuCommand command) => AddPrefabFromMenu(TurretPrefabPath, command);

        // Spell assets (only when missing) and enemy prefabs. With overwrite the prefabs are rebuilt.
        private static void EnsureEnemyAssets(bool overwrite)
        {
            EnsureFolder(EnemySpellFolder);
            EnsureFolder(EnemyPrefabFolder);

            Material shotMaterial = GetOrCreateLit("EnemyProjectile", EnemySpellColor, 0.8f, EnemySpellColor * 2.5f);
            Material trailMaterial = GetOrCreateTransparent("BlinkTrail", "Universal Render Pipeline/Particles/Unlit",
                new Color(0.6f, 0.8f, 1f, 1f), additive: true);
            SavePrefab(EnemyProjectilePrefabPath, overwrite, () => CreateEnemyProjectileObject(shotMaterial, trailMaterial));
            var projectilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyProjectilePrefabPath);
            var impactPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ImpactPrefabPath);

            var missileDamage = GetOrCreateAsset<DamageEffect>(EnemyMissileDamagePath, so =>
            {
                so.FindProperty("damage").floatValue = 12f;
            });
            var missileDelivery = GetOrCreateAsset<ProjectileDelivery>(EnemyMissileDeliveryPath, so =>
            {
                // Slow on purpose: a missile you can see coming and blink away from.
                so.FindProperty("speed").floatValue = 15f;
                so.FindProperty("maxDistance").floatValue = 45f;
                so.FindProperty("radius").floatValue = 0.2f;
                so.FindProperty("count").intValue = 1;
                so.FindProperty("projectilePrefab").objectReferenceValue = projectilePrefab;
                so.FindProperty("impactPrefab").objectReferenceValue = impactPrefab;
            });
            GetOrCreateAsset<SpellDefinition>(EnemyMissilePath, so =>
            {
                so.FindProperty("displayName").stringValue = "Misil enemigo";
                so.FindProperty("description").stringValue = "Una esfera lenta que dispara cualquier enemigo.";
                so.FindProperty("color").colorValue = EnemySpellColor;
                so.FindProperty("manaCost").floatValue = 0f;
                so.FindProperty("cooldown").floatValue = 0f;
                so.FindProperty("delivery").objectReferenceValue = missileDelivery;
                SetObjectList(so.FindProperty("effects"), missileDamage);
                SetStringList(so.FindProperty("tags"), "Proyectil", "Enemigo");
            });

            var volleyDamage = GetOrCreateAsset<DamageEffect>(EliteVolleyDamagePath, so =>
            {
                so.FindProperty("damage").floatValue = 9f;
            });
            var volleyDelivery = GetOrCreateAsset<ProjectileDelivery>(EliteVolleyDeliveryPath, so =>
            {
                so.FindProperty("speed").floatValue = 17f;
                so.FindProperty("maxDistance").floatValue = 45f;
                so.FindProperty("radius").floatValue = 0.2f;
                so.FindProperty("count").intValue = 3;
                so.FindProperty("spreadAngle").floatValue = 24f;
                so.FindProperty("projectilePrefab").objectReferenceValue = projectilePrefab;
                so.FindProperty("impactPrefab").objectReferenceValue = impactPrefab;
            });
            GetOrCreateAsset<SpellDefinition>(EliteVolleyPath, so =>
            {
                so.FindProperty("displayName").stringValue = "Ráfaga élite";
                so.FindProperty("description").stringValue = "Tres misiles en abanico.";
                so.FindProperty("color").colorValue = EliteSpellColor;
                so.FindProperty("manaCost").floatValue = 0f;
                so.FindProperty("cooldown").floatValue = 0f;
                so.FindProperty("delivery").objectReferenceValue = volleyDelivery;
                SetObjectList(so.FindProperty("effects"), volleyDamage);
                SetStringList(so.FindProperty("tags"), "Proyectil", "Enemigo");
            });
            AssetDatabase.SaveAssets();

            SavePrefab(AcolytePrefabPath, overwrite, () => CreateAcolyteObject(elite: false));
            SavePrefab(ElitePrefabPath, overwrite, () => CreateAcolyteObject(elite: true));
            SavePrefab(TurretPrefabPath, overwrite, CreateTurretObject);
        }

        private static GameObject CreateEnemyProjectileObject(Material material, Material trailMaterial)
        {
            var root = new GameObject("Enemy projectile");
            root.AddComponent<SpellProjectile>();

            // Visual only: SpellProjectile handles collision with the delivery's radius.
            Transform sphere = EnemyPart("Sphere", PrimitiveType.Sphere, root.transform, Vector3.zero,
                Vector3.one * 0.4f, material);
            sphere.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            var trailObject = new GameObject("Trail");
            trailObject.transform.SetParent(root.transform, false);
            var trail = trailObject.AddComponent<TrailRenderer>();
            trail.time = 0.2f;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.32f), new Keyframe(1f, 0f));
            trail.colorGradient = MakeGradient(new Color(1f, 0.6f, 0.55f), 0.9f, EnemySpellColor, 0f);
            trail.sharedMaterial = trailMaterial;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;

            var lightObject = new GameObject("Light");
            lightObject.transform.SetParent(root.transform, false);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = EnemySpellColor;
            light.range = 3.5f;
            light.intensity = 2.5f;
            light.shadows = LightShadows.None;
            return root;
        }

        // A hooded caster with a staff; the spell comes out of the gem on top of the staff.
        private static GameObject CreateAcolyteObject(bool elite)
        {
            Color robeColor = elite ? new Color(0.22f, 0.08f, 0.3f) : new Color(0.45f, 0.1f, 0.12f);
            Color gemColor = elite ? EliteSpellColor : EnemySpellColor;
            Material robe = GetOrCreateLit(elite ? "EnemyEliteRobe" : "EnemyRobe", robeColor, 0.3f);
            Material trim = GetOrCreateLit("EnemyTrim", new Color(0.12f, 0.1f, 0.12f), 0.3f);
            Material face = GetOrCreateLit("EnemyFace", new Color(0.05f, 0.04f, 0.06f), 0.6f);
            Material eyes = GetOrCreateLit(elite ? "EnemyEliteEyes" : "EnemyEyes", gemColor, 0.8f, gemColor * 3f);
            Material staff = GetOrCreateLit("MageStaff", new Color(0.45f, 0.3f, 0.18f), 0.25f);
            Material gem = GetOrCreateLit(elite ? "EnemyEliteGem" : "EnemyGem", gemColor, 0.9f, gemColor * 2.5f);
            Material glow = GetOrCreateTransparent(elite ? "EnemyEliteWarning" : "EnemyWarning",
                "Universal Render Pipeline/Particles/Unlit", new Color(gemColor.r, gemColor.g, gemColor.b, 0.85f), additive: true);

            var root = new GameObject(elite ? "Elite acolyte" : "Acolyte");
            float scale = elite ? 1.25f : 1f;

            var collider = root.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.9f * scale, 0f);
            collider.height = 1.8f * scale;
            collider.radius = 0.4f * scale;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.4f * scale;
            agent.height = 1.8f * scale;
            agent.speed = 4f;
            agent.acceleration = 20f;
            agent.angularSpeed = 0f;
            agent.stoppingDistance = 0.3f;
            agent.autoBraking = true;

            Health health = root.AddComponent<Health>();
            SetFloat(health, "maxValue", elite ? 150f : 60f);
            SetFloat(health, "startValue", -1f);
            SetFloat(health, "regenPerSecond", 0f);
            // Every hit counts, also the beam's quick ticks.
            SetFloat(health, "invulnerabilityTime", 0f);

            root.AddComponent<Allegiance>().SetTeam(Team.Enemy);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localScale = Vector3.one * scale;
            EnemyPart("Robe", PrimitiveType.Capsule, visual, new Vector3(0f, 0.75f, 0f), new Vector3(0.75f, 0.75f, 0.75f), robe);
            EnemyPart("Sash", PrimitiveType.Cylinder, visual, new Vector3(0f, 0.85f, 0f), new Vector3(0.62f, 0.05f, 0.62f), trim);
            EnemyPart("Hood", PrimitiveType.Sphere, visual, new Vector3(0f, 1.55f, 0f), new Vector3(0.52f, 0.55f, 0.52f), robe);
            EnemyPart("Face", PrimitiveType.Sphere, visual, new Vector3(0f, 1.52f, 0.12f), new Vector3(0.36f, 0.38f, 0.32f), face);
            EnemyPart("Left eye", PrimitiveType.Sphere, visual, new Vector3(-0.07f, 1.55f, 0.27f), Vector3.one * 0.06f, eyes);
            EnemyPart("Right eye", PrimitiveType.Sphere, visual, new Vector3(0.07f, 1.55f, 0.27f), Vector3.one * 0.06f, eyes);
            if (elite)
            {
                EnemyPart("Left pauldron", PrimitiveType.Cube, visual, new Vector3(-0.33f, 1.25f, 0f), new Vector3(0.25f, 0.12f, 0.35f), trim);
                EnemyPart("Right pauldron", PrimitiveType.Cube, visual, new Vector3(0.33f, 1.25f, 0f), new Vector3(0.25f, 0.12f, 0.35f), trim);
            }

            // Staff held in front of the right side, leaning forward a little.
            var staffPivot = new GameObject("Staff").transform;
            staffPivot.SetParent(visual, false);
            staffPivot.localPosition = new Vector3(0.42f, 0f, 0.22f);
            staffPivot.localRotation = Quaternion.Euler(8f, 0f, 0f);
            EnemyPart("Rod", PrimitiveType.Cylinder, staffPivot, new Vector3(0f, 0.95f, 0f), new Vector3(0.06f, 0.95f, 0.06f), staff);
            Transform gemTransform = EnemyPart("Gem", PrimitiveType.Sphere, staffPivot, new Vector3(0f, 1.95f, 0f),
                Vector3.one * 0.16f, gem);

            // Cast origin a bit in front of the gem, so the shot doesn't start inside it.
            var castOrigin = new GameObject("Spell origin").transform;
            castOrigin.SetParent(gemTransform.parent, false);
            castOrigin.localPosition = gemTransform.localPosition + new Vector3(0f, 0f, 0.15f);

            Transform warning = CreateTelegraph(castOrigin, glow, gemColor, out Light warningLight);

            var eye = new GameObject("Eyes (sight)").transform;
            eye.SetParent(root.transform, false);
            eye.localPosition = new Vector3(0f, 1.55f * scale, 0.2f);

            EnemySpellCaster caster = root.AddComponent<EnemySpellCaster>();
            SetReference(caster, "spell", AssetDatabase.LoadAssetAtPath<SpellDefinition>(elite ? EliteVolleyPath : EnemyMissilePath));
            SetReference(caster, "castOrigin", castOrigin);
            SetFloat(caster, "inaccuracy", elite ? 1f : 2.5f);
            SetFloat(caster, "leadFactor", elite ? 0.5f : 0.25f);

            Enemy enemy = root.AddComponent<Enemy>();
            SetReference(enemy, "eyePoint", eye);
            SetBrain(enemy, detection: 24f, attackRange: elite ? 16f : 14f, windup: elite ? 0.65f : 0.55f,
                cooldown: elite ? 1.6f : 1.5f, stagger: 0.6f, canMove: true);
            SetFloat(enemy, "preferredDistance", elite ? 11f : 9f);
            SetFloat(enemy, "chaseSpeed", elite ? 3.4f : 4f);
            SetFloat(enemy, "staggerDamage", elite ? 40f : 20f);

            EnemyFeedback feedback = root.AddComponent<EnemyFeedback>();
            SetReference(feedback, "telegraphVisual", warning);
            SetReference(feedback, "telegraphLight", warningLight);
            SetReference(feedback, "visualRoot", visual);

            EnemyHealthBar bar = root.AddComponent<EnemyHealthBar>();
            SetFloat(bar, "height", 2.2f * scale);
            return root;
        }

        // A stone pillar with a crystal head that turns to track the mage.
        private static GameObject CreateTurretObject()
        {
            Material stone = GetOrCreateLit("TurretStone", new Color(0.4f, 0.38f, 0.42f), 0.15f);
            Material metal = GetOrCreateLit("EnemyTrim", new Color(0.12f, 0.1f, 0.12f), 0.3f);
            Material gem = GetOrCreateLit("EnemyGem", EnemySpellColor, 0.9f, EnemySpellColor * 2.5f);
            Material glow = GetOrCreateTransparent("EnemyWarning", "Universal Render Pipeline/Particles/Unlit",
                new Color(EnemySpellColor.r, EnemySpellColor.g, EnemySpellColor.b, 0.85f), additive: true);

            var root = new GameObject("Turret");
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 1.1f, 0f);
            collider.size = new Vector3(1.2f, 2.2f, 1.2f);

            Health health = root.AddComponent<Health>();
            SetFloat(health, "maxValue", 90f);
            SetFloat(health, "startValue", -1f);
            SetFloat(health, "regenPerSecond", 0f);
            SetFloat(health, "invulnerabilityTime", 0f);

            root.AddComponent<Allegiance>().SetTeam(Team.Enemy);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            EnemyPart("Base", PrimitiveType.Cylinder, visual, new Vector3(0f, 0.15f, 0f), new Vector3(1.3f, 0.15f, 1.3f), stone);
            EnemyPart("Pillar", PrimitiveType.Cylinder, visual, new Vector3(0f, 0.85f, 0f), new Vector3(0.7f, 0.6f, 0.7f), stone);

            var head = new GameObject("Head").transform;
            head.SetParent(visual, false);
            head.localPosition = new Vector3(0f, 1.75f, 0f);
            EnemyPart("Ring", PrimitiveType.Cylinder, head, Vector3.zero, new Vector3(0.95f, 0.08f, 0.95f), metal);
            Transform crystal = EnemyPart("Crystal", PrimitiveType.Cube, head, new Vector3(0f, 0.3f, 0f),
                new Vector3(0.38f, 0.38f, 0.38f), gem);
            crystal.localRotation = Quaternion.Euler(45f, 0f, 45f);
            EnemyPart("Barrel", PrimitiveType.Cylinder, head, new Vector3(0f, 0.3f, 0.4f), new Vector3(0.16f, 0.25f, 0.16f), metal,
                Quaternion.Euler(90f, 0f, 0f));

            var castOrigin = new GameObject("Spell origin").transform;
            castOrigin.SetParent(head, false);
            castOrigin.localPosition = new Vector3(0f, 0.3f, 0.75f);
            Transform warning = CreateTelegraph(castOrigin, glow, EnemySpellColor, out Light warningLight);

            EnemySpellCaster caster = root.AddComponent<EnemySpellCaster>();
            SetReference(caster, "spell", AssetDatabase.LoadAssetAtPath<SpellDefinition>(EnemyMissilePath));
            SetReference(caster, "castOrigin", castOrigin);
            SetFloat(caster, "speedMultiplier", 1.25f);
            SetFloat(caster, "inaccuracy", 1.5f);
            SetFloat(caster, "leadFactor", 0f);

            Enemy enemy = root.AddComponent<Enemy>();
            SetReference(enemy, "eyePoint", castOrigin);
            SetReference(enemy, "turnRoot", head);
            SetBrain(enemy, detection: 28f, attackRange: 24f, windup: 0.7f, cooldown: 1.8f, stagger: 0f, canMove: false);
            SetFloat(enemy, "turnSpeed", 120f);
            SetFloat(enemy, "staggerDamage", 0f);
            SetFloat(enemy, "corpseLifetime", 1.5f);

            EnemyFeedback feedback = root.AddComponent<EnemyFeedback>();
            SetReference(feedback, "telegraphVisual", warning);
            SetReference(feedback, "telegraphLight", warningLight);
            SetReference(feedback, "visualRoot", visual);

            EnemyHealthBar bar = root.AddComponent<EnemyHealthBar>();
            SetFloat(bar, "height", 2.7f);
            return root;
        }

        // Glowing sphere plus light at the cast origin; EnemyFeedback grows it while the shot charges.
        private static Transform CreateTelegraph(Transform castOrigin, Material material, Color color, out Light light)
        {
            Transform warning = EnemyPart("Shot warning", PrimitiveType.Sphere, castOrigin, Vector3.zero, Vector3.zero, material);
            warning.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            var lightObject = new GameObject("Warning light");
            lightObject.transform.SetParent(castOrigin, false);
            light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 4f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            return warning;
        }

        private static void SetBrain(Enemy enemy, float detection, float attackRange, float windup, float cooldown,
            float stagger, bool canMove)
        {
            var so = new SerializedObject(enemy);
            SerializedProperty brain = so.FindProperty("brain");
            brain.FindPropertyRelative("detectionRange").floatValue = detection;
            brain.FindPropertyRelative("memoryTime").floatValue = 4f;
            brain.FindPropertyRelative("attackRange").floatValue = attackRange;
            brain.FindPropertyRelative("attackRangeHysteresis").floatValue = 1.2f;
            brain.FindPropertyRelative("windupTime").floatValue = windup;
            brain.FindPropertyRelative("attackCooldown").floatValue = cooldown;
            brain.FindPropertyRelative("staggerTime").floatValue = stagger;
            brain.FindPropertyRelative("canMove").boolValue = canMove;
            brain.FindPropertyRelative("hasPatrolRoute").boolValue = canMove;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform EnemyPart(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale,
            Material material, Quaternion? rotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            RemoveCollider(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }
    }
}
