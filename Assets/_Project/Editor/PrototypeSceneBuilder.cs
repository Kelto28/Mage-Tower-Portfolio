using System.Collections.Generic;
using System.IO;
using MageTower.Abilities;
using MageTower.CameraSystem;
using MageTower.DebugTools;
using MageTower.Feedback;
using MageTower.Gameplay;
using MageTower.Input;
using MageTower.Levels;
using MageTower.Player;
using MageTower.Stats;
using MageTower.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace MageTower.EditorTools
{
    // "Mage Tower" and "GameObject > Mage Tower" menus. Generates the test scene, prefabs and
    // materials once; after that they're edited by hand and never overwritten here without
    // confirmation. Spell-related generation lives in PrototypeSceneBuilder.Spells.cs.
    public static partial class PrototypeSceneBuilder
    {
        private const string RootFolder = "Assets/_Project";
        private const string SceneFolder = RootFolder + "/Scenes";
        private const string MaterialFolder = RootFolder + "/Materials";
        private const string TextureFolder = RootFolder + "/Textures";
        private const string SettingsFolder = RootFolder + "/Settings";
        private const string CameraSettingsPath = SettingsFolder + "/DefaultCameraSettings.asset";
        private const string DefaultMageConfigPath = SettingsFolder + "/ConfigMagoPorDefecto.asset";
        private const string PrefabFolder = RootFolder + "/Prefabs";
        private const string ZonePrefabFolder = PrefabFolder + "/Zonas";
        private const string PlayerPrefabPath = PrefabFolder + "/Mago.prefab";
        private const string CameraPrefabPath = PrefabFolder + "/CamaraTerceraPersona.prefab";
        private const string InterfacePrefabPath = PrefabFolder + "/Interfaz.prefab";
        private const string DamageZonePath = ZonePrefabFolder + "/ZonaDanio.prefab";
        private const string HealZonePath = ZonePrefabFolder + "/ZonaCuracion.prefab";
        private const string ManaZonePath = ZonePrefabFolder + "/ZonaMana.prefab";
        private const string DrainZonePath = ZonePrefabFolder + "/ZonaDrenajeMana.prefab";
        private const string ScenePath = SceneFolder + "/Prototype.unity";
        private const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";
        private const string MageModelPath = RootFolder + "/Art/Mago/Mago.fbx";
        private const string MageControllerPath = RootFolder + "/Art/Mago/Mago.controller";

        private class Materials
        {
            public Material Ground;
            public Material Block;
            public Material BlockAlt;
            public Material Accent;
            public Material Marker;
            public Material MarkerHighlight;
            public Material Robe;
            public Material RobeDark;
            public Material Skin;
            public Material Hat;
            public Material Staff;
            public Material Orb;
            public Material Eyes;
            public Material Afterimage;
            public Material Trail;
            public Material ZoneDamage;
            public Material ZoneHeal;
            public Material ZoneMana;
            public Material ZoneDrain;
        }

        // Menus

        [MenuItem("Mage Tower/Create Prototype Scene", priority = 0)]
        public static void CreateOrOpenPrototypeScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (File.Exists(ScenePath))
            {
                int choice = EditorUtility.DisplayDialogComplex("Mage Tower",
                    "The prototype scene already exists.\n\n" +
                    "\"Open\" opens it as you left it.\n" +
                    "\"Regenerate\" rebuilds it from scratch and any changes made to it are lost.",
                    "Open", "Cancel", "Regenerate");
                switch (choice)
                {
                    case 0:
                        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                        return;
                    case 1:
                        return;
                }
            }

            BuildPrototypeScene();
        }

        [MenuItem("Mage Tower/Set Up Current Scene", priority = 1)]
        public static void SetupCurrentScene()
        {
            EnsureAssetsAndPrefabs();
            var scene = SceneManager.GetActiveScene();
            var added = new List<string>();

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                player = InstantiatePrefab(PlayerPrefabPath, null);
                player.transform.position = GetSpawnPosition();
                added.Add("mage");
            }

            if (Object.FindAnyObjectByType<LevelSetup>() == null)
            {
                GameObject manager = CreateLevelSetupObject(null);
                Undo.RegisterCreatedObjectUndo(manager, "Add Scene Manager");
                added.Add("scene manager");
            }

            if (Object.FindAnyObjectByType<ThirdPersonCamera>() == null)
            {
                // Another main camera would fight ours. It gets disabled, not deleted.
                foreach (Camera existing in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                {
                    if (!existing.CompareTag("MainCamera")) continue;
                    Undo.RecordObject(existing.gameObject, "Disable Previous Camera");
                    existing.gameObject.tag = "Untagged";
                    existing.gameObject.SetActive(false);
                    Debug.Log($"[Mage Tower] Disabled camera '{existing.name}' in favor of the third-person camera.");
                }
                GameObject cameraObject = InstantiatePrefab(CameraPrefabPath, null);
                cameraObject.GetComponent<ThirdPersonCamera>().PlaceBehindTarget();
                added.Add("camera");
            }

            if (Object.FindAnyObjectByType<PlayerHud>() == null)
            {
                InstantiatePrefab(InterfacePrefabPath, null);
                added.Add("interface");
            }

            bool hasSun = false;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional) hasSun = true;
            }
            if (!hasSun)
            {
                GameObject sun = CreateSun();
                Undo.RegisterCreatedObjectUndo(sun, "Add Sun");
                added.Add("light");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = player;
            Debug.Log(added.Count > 0
                ? $"[Mage Tower] Added to '{scene.name}': {string.Join(", ", added)}."
                : $"[Mage Tower] '{scene.name}' already had everything it needs.");
        }

        [MenuItem("Mage Tower/Regenerate Prefabs", priority = 20)]
        public static void RegeneratePrefabsMenu()
        {
            if (!EditorUtility.DisplayDialog("Mage Tower",
                    "This rebuilds the prefabs in Assets/_Project/Prefabs from scratch " +
                    "(mage, camera, interface and zones). Any changes made to them are lost.\n\n" +
                    "Scenes using them update automatically.",
                    "Regenerate", "Cancel"))
            {
                return;
            }

            Materials mats = EnsureAssets();
            CreatePrefabs(mats, overwrite: true);
            Debug.Log("[Mage Tower] Prefabs regenerated.");
        }

        [MenuItem("Mage Tower/Use 3D Mage Model in Prefab", priority = 21)]
        public static void UseMageModelInPrefabMenu()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(MageModelPath) == null)
            {
                EditorUtility.DisplayDialog("Mage Tower",
                    $"Model not found: {MageModelPath}.\n\n" +
                    "Generate it with Tools/Blender/build_mago.py or export it from Tools/Blender/Mago.blend.", "OK");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                EnsureAssetsAndPrefabs();
                Debug.Log("[Mage Tower] Mage prefab created with the 3D model.");
                return;
            }

            if (!EditorUtility.DisplayDialog("Mage Tower",
                    "Everything inside the \"Visual\" object of the Mago prefab will be replaced " +
                    "by the 3D model (Art/Mago/Mago.fbx) and its animations.\n\n" +
                    "The rest of the prefab (components and settings) is left alone.",
                    "Replace", "Cancel"))
            {
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Transform visual = root.transform.Find("Visual");
                if (visual == null)
                {
                    visual = new GameObject("Visual").transform;
                    visual.SetParent(root.transform, false);
                }

                for (int i = visual.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(visual.GetChild(i).gameObject);
                }

                AddMageModel(root, visual);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                Debug.Log("[Mage Tower] The Mago prefab now uses the 3D model.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem("GameObject/Mage Tower/Mage", false, 10)]
        private static void AddPlayer(MenuCommand command) => AddPrefabFromMenu(PlayerPrefabPath, command);

        [MenuItem("GameObject/Mage Tower/Third-Person Camera", false, 11)]
        private static void AddCamera(MenuCommand command) => AddPrefabFromMenu(CameraPrefabPath, command);

        [MenuItem("GameObject/Mage Tower/Interface (HUD and Options)", false, 12)]
        private static void AddInterface(MenuCommand command) => AddPrefabFromMenu(InterfacePrefabPath, command);

        [MenuItem("GameObject/Mage Tower/Scene Manager (Mage Config)", false, 13)]
        private static void AddLevelSetup(MenuCommand command)
        {
            EnsureAssetsAndPrefabs();
            LevelSetup existing = Object.FindAnyObjectByType<LevelSetup>();
            if (existing != null)
            {
                Debug.Log("[Mage Tower] The scene already has a scene manager.", existing);
                Selection.activeGameObject = existing.gameObject;
                return;
            }

            GameObject manager = CreateLevelSetupObject(null);
            Undo.RegisterCreatedObjectUndo(manager, "Add Scene Manager");
            Selection.activeGameObject = manager;
        }

        [MenuItem("GameObject/Mage Tower/Portal to Another Scene", false, 14)]
        private static void AddLevelPortal(MenuCommand command)
        {
            var parent = (command.context as GameObject)?.transform;
            var portal = new GameObject("Portal a escena");
            if (parent != null) GameObjectUtility.SetParentAndAlign(portal, parent.gameObject);
            else portal.transform.position = GetSpawnPosition() + Vector3.up;

            var box = portal.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2f, 3f, 1f);
            box.center = new Vector3(0f, 0.5f, 0f);
            portal.AddComponent<LevelPortal>();

            Undo.RegisterCreatedObjectUndo(portal, "Add Portal");
            Selection.activeGameObject = portal;
        }

        [MenuItem("GameObject/Mage Tower/Damage Zone", false, 30)]
        private static void AddDamageZone(MenuCommand command) => AddPrefabFromMenu(DamageZonePath, command);

        [MenuItem("GameObject/Mage Tower/Healing Zone", false, 31)]
        private static void AddHealZone(MenuCommand command) => AddPrefabFromMenu(HealZonePath, command);

        [MenuItem("GameObject/Mage Tower/Mana Zone", false, 32)]
        private static void AddManaZone(MenuCommand command) => AddPrefabFromMenu(ManaZonePath, command);

        [MenuItem("GameObject/Mage Tower/Mana Drain Zone", false, 33)]
        private static void AddDrainZone(MenuCommand command) => AddPrefabFromMenu(DrainZonePath, command);

        [MenuItem("GameObject/Mage Tower/Gray Block", false, 50)]
        private static void AddBlock(MenuCommand command)
        {
            Materials mats = EnsureAssets();
            var parent = (command.context as GameObject)?.transform;
            GameObject block = Block("Bloque", Vector3.zero, new Vector3(2f, 2f, 2f), mats.Block, parent);
            if (parent == null) block.transform.position = GetSpawnPosition() + Vector3.up;
            Undo.RegisterCreatedObjectUndo(block, "Add Block");
            Selection.activeGameObject = block;
        }

        private static void AddPrefabFromMenu(string prefabPath, MenuCommand command)
        {
            EnsureAssetsAndPrefabs();
            var parent = (command.context as GameObject)?.transform;
            GameObject instance = InstantiatePrefab(prefabPath, parent);
            if (parent == null) instance.transform.position = GetSpawnPosition();
            Selection.activeGameObject = instance;
        }

        // Prototype scene

        public static void BuildPrototypeScene()
        {
            Materials mats = EnsureAssets();
            CreatePrefabs(mats, overwrite: false);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateLighting();
            CreateLevel(mats);

            var respawnPoint = new GameObject("Punto de reaparición").transform;
            GameObject player = InstantiatePrefab(PlayerPrefabPath, null);
            player.transform.position = respawnPoint.position;
            SetReference(player.GetComponent<PlayerRespawn>(), "respawnPoint", respawnPoint);

            GameObject cameraObject = InstantiatePrefab(CameraPrefabPath, null);
            cameraObject.transform.position = player.transform.position + new Vector3(0.35f, 3f, -5.3f);
            var follow = cameraObject.GetComponent<ThirdPersonCamera>();
            SetReference(follow, "target", player.transform);
            follow.PlaceBehindTarget();
            SetReference(player.GetComponent<MageMotor>(), "cameraTransform", cameraObject.transform);

            InstantiatePrefab(InterfacePrefabPath, null);
            CreateLevelSetupObject(respawnPoint);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            Selection.activeGameObject = player;

            Debug.Log($"[Mage Tower] Prototype scene created at {ScenePath}. Feel free to edit it.");
        }

        // Assets and prefabs

        private static Materials EnsureAssets()
        {
            EnsureFolder(RootFolder);
            EnsureFolder(SceneFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(TextureFolder);
            EnsureFolder(SettingsFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ZonePrefabFolder);
            GetOrCreateCameraSettings();
            GetOrCreateDefaultMageConfig();
            return CreateMaterials();
        }

        private static void EnsureAssetsAndPrefabs()
        {
            Materials mats = EnsureAssets();
            CreatePrefabs(mats, overwrite: false);
        }

        private static void CreatePrefabs(Materials mats, bool overwrite)
        {
            // Spells first: the mage prefab references them.
            EnsureSpellAssets(mats, overwrite);
            SavePrefab(PlayerPrefabPath, overwrite, () => CreatePlayerObject(mats));
            SavePrefab(CameraPrefabPath, overwrite, () => CreateCameraObject(GetOrCreateCameraSettings()));
            SavePrefab(InterfacePrefabPath, overwrite, CreateInterfaceObject);
            SavePrefab(DamageZonePath, overwrite, () =>
                CreateZoneObject("Zona de daño", ResourceZone.ZoneEffect.Damage, 12f, 0.5f, mats.ZoneDamage));
            SavePrefab(HealZonePath, overwrite, () =>
                CreateZoneObject("Zona de curación", ResourceZone.ZoneEffect.Heal, 10f, 0.25f, mats.ZoneHeal));
            SavePrefab(ManaZonePath, overwrite, () =>
                CreateZoneObject("Zona de maná", ResourceZone.ZoneEffect.RestoreMana, 15f, 0.25f, mats.ZoneMana));
            SavePrefab(DrainZonePath, overwrite, () =>
                CreateZoneObject("Zona de drenaje de maná", ResourceZone.ZoneEffect.DrainMana, 15f, 0.25f, mats.ZoneDrain));
            SavePrefab(DummyPrefabPath, overwrite, CreateTrainingDummyObject);
        }

        private static void SavePrefab(string path, bool overwrite, System.Func<GameObject> build)
        {
            if (!overwrite && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

            GameObject temp = build();
            PrefabUtility.SaveAsPrefabAsset(temp, path);
            Object.DestroyImmediate(temp);
        }

        private static GameObject InstantiatePrefab(string path, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                throw new FileNotFoundException($"[Mage Tower] Prefab not found: {path}.");
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
            if (parent != null) GameObjectUtility.SetParentAndAlign(instance, parent.gameObject);
            Undo.RegisterCreatedObjectUndo(instance, $"Add {instance.name}");
            return instance;
        }

        // Center of the scene view, or the origin if there's no view.
        private static Vector3 GetSpawnPosition()
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null) return Vector3.zero;

            Vector3 pivot = view.pivot;
            // If there's ground under the view center, rest the object on it.
            if (Physics.Raycast(pivot + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }
            return pivot;
        }

        // Materials

        private static Materials CreateMaterials()
        {
            Texture2D checker = GetOrCreateCheckerTexture(TextureFolder + "/Checker.png");

            var m = new Materials
            {
                Ground = GetOrCreateLit("Ground", new Color(1f, 1f, 1f), 0.15f),
                Block = GetOrCreateLit("Block", new Color(0.62f, 0.64f, 0.70f), 0.2f),
                BlockAlt = GetOrCreateLit("BlockAlt", new Color(0.48f, 0.52f, 0.62f), 0.2f),
                Accent = GetOrCreateLit("Accent", new Color(0.86f, 0.55f, 0.28f), 0.3f),
                Marker = GetOrCreateLit("Marker", new Color(0.85f, 0.87f, 0.92f), 0.1f),
                MarkerHighlight = GetOrCreateLit("MarkerHighlight", new Color(0.35f, 0.6f, 1f), 0.3f,
                    new Color(0.2f, 0.45f, 1f) * 0.6f),
                Robe = GetOrCreateLit("MageRobe", new Color(0.33f, 0.2f, 0.62f), 0.35f),
                RobeDark = GetOrCreateLit("MageRobeDark", new Color(0.2f, 0.12f, 0.4f), 0.3f),
                Skin = GetOrCreateLit("MageSkin", new Color(0.95f, 0.78f, 0.65f), 0.3f),
                Hat = GetOrCreateLit("MageHat", new Color(0.14f, 0.16f, 0.42f), 0.3f),
                Staff = GetOrCreateLit("MageStaff", new Color(0.45f, 0.3f, 0.18f), 0.25f),
                Orb = GetOrCreateLit("MageOrb", new Color(0.55f, 0.85f, 1f), 0.9f, new Color(0.35f, 0.75f, 1f) * 2.5f),
                Eyes = GetOrCreateLit("MageEyes", new Color(0.08f, 0.08f, 0.12f), 0.6f),
                Afterimage = GetOrCreateTransparent("BlinkAfterimage", "Universal Render Pipeline/Unlit",
                    new Color(0.45f, 0.65f, 1f, 0.55f), additive: false),
                Trail = GetOrCreateTransparent("BlinkTrail", "Universal Render Pipeline/Particles/Unlit",
                    new Color(0.6f, 0.8f, 1f, 1f), additive: true),
                ZoneDamage = GetOrCreateLit("ZoneDamage", new Color(0.9f, 0.2f, 0.15f), 0.4f, new Color(1f, 0.15f, 0.1f) * 1.2f),
                ZoneHeal = GetOrCreateLit("ZoneHeal", new Color(0.25f, 0.85f, 0.35f), 0.4f, new Color(0.2f, 1f, 0.3f) * 1.0f),
                ZoneMana = GetOrCreateLit("ZoneMana", new Color(0.25f, 0.45f, 1f), 0.4f, new Color(0.2f, 0.45f, 1f) * 1.2f),
                ZoneDrain = GetOrCreateLit("ZoneDrain", new Color(0.6f, 0.25f, 0.85f), 0.4f, new Color(0.6f, 0.2f, 1f) * 1.0f)
            };

            // Only the first time (while the floor has no texture yet).
            if (checker != null && m.Ground.GetTexture("_BaseMap") == null)
            {
                m.Ground.SetTexture("_BaseMap", checker);
                // The floor is 80 m and the texture has 2x2 squares: 40 repeats = 1 m squares.
                m.Ground.SetTextureScale("_BaseMap", new Vector2(40f, 40f));
                EditorUtility.SetDirty(m.Ground);
            }

            AssetDatabase.SaveAssets();
            return m;
        }

        private static Material GetOrCreateLit(string name, Color color, float smoothness, Color? emission = null)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            // Left untouched if it already exists.
            if (material != null) return material;

            material = new Material(FindShader("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material GetOrCreateTransparent(string name, string shaderName, Color color, bool additive)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            material = new Material(FindShader(shaderName));
            AssetDatabase.CreateAsset(material, path);

            material.SetColor("_BaseColor", color);

            // URP transparent surface setup.
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("ShadowCaster", false);

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Shader FindShader(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[Mage Tower] Shader '{shaderName}' not found. Falling back to the default.");
                shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            }
            return shader;
        }

        private static Texture2D GetOrCreateCheckerTexture(string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int size = 128;
            const int half = size / 2;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var light = new Color(0.46f, 0.48f, 0.52f);
            var dark = new Color(0.40f, 0.42f, 0.46f);
            var line = new Color(0.33f, 0.35f, 0.39f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isLine = x % half == 0 || y % half == 0;
                    bool a = (x < half) ^ (y < half);
                    tex.SetPixel(x, y, isLine ? line : (a ? light : dark));
                }
            }
            tex.Apply();

            File.WriteAllBytes(Path.GetFullPath(path), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.anisoLevel = 8;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Lighting

        private static GameObject CreateSun()
        {
            var sun = new GameObject("Sol");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.86f);
            light.intensity = 1.3f;
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.sun = light;
            return sun;
        }

        private static void CreateLighting()
        {
            CreateSun();

            var skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            if (skybox != null) RenderSettings.skybox = skybox;
            // Three-color ambient light: no baked lighting needed.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.64f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.47f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.22f, 0.21f);

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null)
            {
                var volumeObject = new GameObject("Post-procesado global");
                var volume = volumeObject.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = profile;
            }
        }

        // Test level

        private static void CreateLevel(Materials mats)
        {
            var level = new GameObject("Nivel").transform;

            // Floor with a 1 m grid.
            Block("Suelo", new Vector3(0f, -0.5f, 0f), new Vector3(80f, 1f, 80f), mats.Ground, level);

            // 1) Measuring lane: a mark every meter, the 6 m one (blink range) highlighted.
            var lane = new GameObject("Pista de medición (blink = 6 m)").transform;
            lane.SetParent(level, false);
            for (int i = 1; i <= 12; i++)
            {
                Material mat = i % 6 == 0 ? mats.MarkerHighlight : mats.Marker;
                float width = i % 6 == 0 ? 2.2f : 1.4f;
                var stripe = Block($"Marca {i} m", new Vector3(4f, 0.005f, i), new Vector3(width, 0.01f, 0.08f), mat, lane);
                RemoveCollider(stripe);
            }

            // 2) Wall in front of the start point: check the blink stops short of walls.
            Block("Muro de prueba", new Vector3(0f, 2f, 14f), new Vector3(10f, 4f, 1f), mats.BlockAlt, level);

            // 3) Low edges: ledge assist should put you on top.
            var ledges = new GameObject("Bordes (asistencia de cornisa)").transform;
            ledges.SetParent(level, false);
            Block("Borde 0.5 m", new Vector3(-10f, 0.25f, 6f), new Vector3(4f, 0.5f, 4f), mats.Block, ledges);
            Block("Borde 1.0 m", new Vector3(-10f, 0.5f, 12f), new Vector3(4f, 1f, 4f), mats.Block, ledges);
            Block("Borde 1.5 m (saltar)", new Vector3(-10f, 0.75f, 18f), new Vector3(4f, 1.5f, 4f), mats.BlockAlt, ledges);

            // 4) Jump staircase.
            var stairs = new GameObject("Escalera de saltos").transform;
            stairs.SetParent(level, false);
            for (int i = 0; i < 5; i++)
            {
                float h = 1.1f * (i + 1);
                Block($"Escalón {i + 1}", new Vector3(-20f, h * 0.5f, i * 3.5f), new Vector3(3f, h, 3f),
                    i % 2 == 0 ? mats.Block : mats.BlockAlt, stairs);
            }

            // 5) Elevated course: gaps that need jump + blink.
            var gaps = new GameObject("Recorrido de huecos").transform;
            gaps.SetParent(level, false);
            Ramp("Rampa", new Vector3(15f, 0f, -15f), new Vector3(15f, 4f, -2.5f), 4f, 0.5f, mats.Block, gaps);
            Block("Plataforma A", new Vector3(15f, 2f, 0f), new Vector3(5f, 4f, 5f), mats.BlockAlt, gaps);
            Block("Plataforma B (hueco 4 m)", new Vector3(15f, 2f, 9f), new Vector3(5f, 4f, 5f), mats.Block, gaps);
            Block("Plataforma C (hueco 5 m)", new Vector3(15f, 2f, 19f), new Vector3(5f, 4f, 5f), mats.BlockAlt, gaps);
            Block("Plataforma D (más alta)", new Vector3(15f, 3f, 29f), new Vector3(5f, 6f, 5f), mats.Accent, gaps);

            // 6) Column forest behind the start: tests camera collision.
            var columns = new GameObject("Columnas (colisión de cámara)").transform;
            columns.SetParent(level, false);
            for (int x = -2; x <= 2; x++)
            {
                for (int z = 0; z < 3; z++)
                {
                    Block($"Columna {x + 2}-{z}", new Vector3(x * 3f, 3f, -10f - z * 3f), new Vector3(0.8f, 6f, 0.8f),
                        mats.Block, columns);
                }
            }

            // 7) Low tunnel: ceiling close to the head.
            var tunnel = new GameObject("Túnel").transform;
            tunnel.SetParent(level, false);
            Block("Pared izq.", new Vector3(-26f, 1.5f, -12f), new Vector3(0.5f, 3f, 12f), mats.BlockAlt, tunnel);
            Block("Pared der.", new Vector3(-22f, 1.5f, -12f), new Vector3(0.5f, 3f, 12f), mats.BlockAlt, tunnel);
            Block("Techo", new Vector3(-24f, 3.25f, -12f), new Vector3(4.5f, 0.5f, 12f), mats.Block, tunnel);

            // 8) Zones to test health and mana.
            var zones = new GameObject("Zonas de vida y maná").transform;
            zones.SetParent(level, false);
            InstantiatePrefab(DamageZonePath, zones).transform.localPosition = new Vector3(-6f, 0f, -4f);
            InstantiatePrefab(HealZonePath, zones).transform.localPosition = new Vector3(-9f, 0f, -4f);
            InstantiatePrefab(ManaZonePath, zones).transform.localPosition = new Vector3(-12f, 0f, -4f);
            InstantiatePrefab(DrainZonePath, zones).transform.localPosition = new Vector3(-15f, 0f, -4f);

            // 9) Shooting gallery: targets and loose cubes to test spells.
            CreateShootingGallery(level, mats);
        }

        private static GameObject CreateZoneObject(string name, ResourceZone.ZoneEffect effect, float amount, float interval,
            Material material)
        {
            const float size = 2.5f;
            var root = new GameObject(name).transform;

            var pad = Block("Placa", new Vector3(0f, 0.02f, 0f), new Vector3(size, 0.04f, size), material, root);
            RemoveCollider(pad);

            var trigger = new GameObject("Trigger");
            trigger.transform.SetParent(root, false);
            trigger.transform.localPosition = new Vector3(0f, 1f, 0f);
            var box = trigger.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(size, 2f, size);
            // Kinematic Rigidbody to make sure triggers fire with the CharacterController.
            var body = trigger.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var zone = trigger.AddComponent<ResourceZone>();
            var so = new SerializedObject(zone);
            so.FindProperty("effect").enumValueIndex = (int)effect;
            so.FindProperty("amountPerTick").floatValue = amount;
            so.FindProperty("tickInterval").floatValue = interval;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root.gameObject;
        }

        private static GameObject Block(string name, Vector3 position, Vector3 size, Material material, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            return go;
        }

        // bottom and top are points on the top face.
        private static GameObject Ramp(string name, Vector3 bottom, Vector3 top, float width, float thickness,
            Material material, Transform parent)
        {
            Vector3 along = top - bottom;
            float length = along.magnitude;
            Quaternion rotation = Quaternion.LookRotation(along.normalized, Vector3.up);
            Vector3 up = rotation * Vector3.up;
            Vector3 center = (bottom + top) * 0.5f - up * (thickness * 0.5f);

            var go = Block(name, center, new Vector3(width, thickness, length + 0.3f), material, parent);
            go.transform.localRotation = rotation;
            return go;
        }

        private static void RemoveCollider(GameObject go)
        {
            var collider = go.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
        }

        // Mage

        private static GameObject CreatePlayerObject(Materials mats)
        {
            var player = new GameObject("Mago");
            player.tag = "Player";

            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.35f;
            controller.slopeLimit = 50f;
            controller.skinWidth = 0.04f;
            controller.minMoveDistance = 0f;

            player.AddComponent<PlayerInputReader>();
            player.AddComponent<MageMotor>();
            player.AddComponent<BlinkAbility>();

            var health = player.AddComponent<Health>();
            SetFloat(health, "maxValue", 100f);
            SetFloat(health, "startValue", -1f);
            SetFloat(health, "regenPerSecond", 2f);
            SetFloat(health, "regenDelay", 4f);
            SetFloat(health, "invulnerabilityTime", 0.5f);

            var mana = player.AddComponent<Mana>();
            SetFloat(mana, "maxValue", 100f);
            SetFloat(mana, "startValue", -1f);
            SetFloat(mana, "regenPerSecond", 12f);
            SetFloat(mana, "regenDelay", 0.8f);

            // Model: the FBX in Art/Mago if present; otherwise a placeholder made of primitives.
            var visual = new GameObject("Visual").transform;
            visual.SetParent(player.transform, false);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(MageModelPath) != null)
            {
                AddMageModel(player, visual);
            }
            else
            {
                BuildPrimitiveMage(visual, mats);
            }

            // Blink trail (outside "Visual" so it isn't hidden with the model).
            var trailObject = new GameObject("Estela de blink");
            trailObject.transform.SetParent(player.transform, false);
            trailObject.transform.localPosition = new Vector3(0f, 1f, 0f);
            var trail = trailObject.AddComponent<TrailRenderer>();
            trail.time = 0.22f;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.9f), new Keyframe(1f, 0f));
            trail.colorGradient = MakeGradient(new Color(0.6f, 0.85f, 1f), 0.9f, new Color(0.35f, 0.4f, 1f), 0f);
            trail.sharedMaterial = mats.Trail;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            // Particle burst at origin and destination.
            var burstObject = new GameObject("Destello de blink");
            burstObject.transform.SetParent(player.transform, false);
            burstObject.transform.localPosition = new Vector3(0f, 1f, 0f);
            var particles = burstObject.AddComponent<ParticleSystem>();
            ConfigureBurstParticles(particles, mats.Trail);

            var feedback = player.AddComponent<BlinkFeedback>();
            SetReference(feedback, "visualRoot", visual);
            SetReference(feedback, "trail", trail);
            SetReference(feedback, "burstParticles", particles);
            SetReference(feedback, "afterimageMaterial", mats.Afterimage);

            // With no respawn point assigned, the mage's starting position in the scene is used.
            var respawn = player.AddComponent<PlayerRespawn>();
            SetReference(respawn, "visualRoot", visual.gameObject);

            AddSpellCaster(player);

            return player;
        }

        // Primitive mage for when the FBX is missing. No colliders.
        private static void BuildPrimitiveMage(Transform visual, Materials mats)
        {
            Part("Túnica", PrimitiveType.Capsule, visual, new Vector3(0f, 0.85f, 0f), new Vector3(0.66f, 0.62f, 0.66f), mats.Robe);
            Part("Falda", PrimitiveType.Cylinder, visual, new Vector3(0f, 0.32f, 0f), new Vector3(0.8f, 0.32f, 0.8f), mats.RobeDark);
            Part("Cabeza", PrimitiveType.Sphere, visual, new Vector3(0f, 1.55f, 0f), new Vector3(0.42f, 0.42f, 0.42f), mats.Skin);
            Part("Ojo izq.", PrimitiveType.Sphere, visual, new Vector3(-0.08f, 1.58f, 0.18f), Vector3.one * 0.06f, mats.Eyes);
            Part("Ojo der.", PrimitiveType.Sphere, visual, new Vector3(0.08f, 1.58f, 0.18f), Vector3.one * 0.06f, mats.Eyes);
            Part("Ala del sombrero", PrimitiveType.Cylinder, visual, new Vector3(0f, 1.74f, 0f), new Vector3(0.8f, 0.025f, 0.8f), mats.Hat);
            Part("Sombrero 1", PrimitiveType.Cylinder, visual, new Vector3(0f, 1.9f, 0f), new Vector3(0.42f, 0.15f, 0.42f), mats.Hat);
            Part("Sombrero 2", PrimitiveType.Cylinder, visual, new Vector3(0f, 2.12f, -0.03f), new Vector3(0.28f, 0.1f, 0.28f), mats.Hat,
                Quaternion.Euler(-10f, 0f, 0f));
            Part("Sombrero 3", PrimitiveType.Cylinder, visual, new Vector3(0f, 2.28f, -0.08f), new Vector3(0.14f, 0.08f, 0.14f), mats.Hat,
                Quaternion.Euler(-22f, 0f, 0f));
            Part("Bastón", PrimitiveType.Cylinder, visual, new Vector3(0.42f, 0.95f, 0.12f), new Vector3(0.06f, 0.95f, 0.06f), mats.Staff);
            Part("Orbe", PrimitiveType.Sphere, visual, new Vector3(0.42f, 1.95f, 0.12f), Vector3.one * 0.2f, mats.Orb);
        }

        // MageAnimationDriver goes on the player root, not on the model.
        private static void AddMageModel(GameObject player, Transform visual)
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MageModelPath);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, visual);
            model.name = "Modelo";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = GetOrCreateMageAnimatorController();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var driver = player.GetComponent<MageAnimationDriver>();
            if (driver == null) driver = player.AddComponent<MageAnimationDriver>();
            SetReference(driver, "animator", animator);
            SetReference(driver, "motor", player.GetComponent<MageMotor>());
        }

        // Locomotion (Idle/Run blend by Speed) and Air (Jump). Only if missing.
        private static RuntimeAnimatorController GetOrCreateMageAnimatorController()
        {
            var existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MageControllerPath);
            if (existing != null) return existing;

            AnimationClip idle = FindModelClip("Idle");
            AnimationClip run = FindModelClip("Run");
            AnimationClip jump = FindModelClip("Jump");

            var controller = AnimatorController.CreateAnimatorControllerAtPath(MageControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "Grounded",
                type = AnimatorControllerParameterType.Bool,
                defaultBool = true
            });

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            if (idle != null) tree.AddChild(idle, 0f);
            if (run != null) tree.AddChild(run, 1f);
            EditorUtility.SetDirty(tree);

            AnimatorState air = machine.AddState("Air");
            air.motion = jump;

            machine.defaultState = locomotion;

            AnimatorStateTransition toAir = locomotion.AddTransition(air);
            toAir.hasExitTime = false;
            toAir.duration = 0.1f;
            toAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");

            AnimatorStateTransition toGround = air.AddTransition(locomotion);
            toGround.hasExitTime = false;
            toGround.duration = 0.08f;
            toGround.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            if (idle == null || run == null || jump == null)
            {
                Debug.LogWarning("[Mage Tower] Missing animations (Idle, Run or Jump) in " + MageModelPath +
                                 ". Check the Animator Controller " + MageControllerPath + ".");
            }

            return controller;
        }

        // Accepts "Idle" and "Armature|Idle".
        private static AnimationClip FindModelClip(string clipName)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(MageModelPath))
            {
                if (!(asset is AnimationClip clip) || clip.name.StartsWith("__preview__")) continue;
                if (clip.name == clipName || clip.name.EndsWith("|" + clipName)) return clip;
            }

            return null;
        }

        private static void Part(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale,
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
        }

        private static void ConfigureBurstParticles(ParticleSystem particles, Material material)
        {
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new Color(0.6f, 0.85f, 1f, 1f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            main.maxParticles = 200;

            // BlinkFeedback emits manually.
            var emission = particles.emission;
            emission.rateOverTime = 0f;

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.45f;

            var colorOverLifetime = particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = MakeGradient(Color.white, 1f, new Color(0.4f, 0.5f, 1f), 0f);

            var sizeOverLifetime = particles.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

            var limit = particles.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.15f;
            limit.limit = 0.5f;

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Gradient MakeGradient(Color startColor, float startAlpha, Color endColor, float endAlpha)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(startColor, 0f), new GradientColorKey(endColor, 1f) },
                new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(endAlpha, 1f) });
            return gradient;
        }

        // Camera and HUD

        private static MageConfig GetOrCreateDefaultMageConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<MageConfig>(DefaultMageConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<MageConfig>();
                AssetDatabase.CreateAsset(config, DefaultMageConfigPath);
                AssetDatabase.SaveAssets();
            }
            return config;
        }

        // Also gets the mage prefab, in case the scene has none.
        private static GameObject CreateLevelSetupObject(Transform respawnPoint)
        {
            var manager = new GameObject("Gestor de escena");
            var setup = manager.AddComponent<LevelSetup>();
            SetReference(setup, "defaultConfig", GetOrCreateDefaultMageConfig());
            SetReference(setup, "playerPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath));
            if (respawnPoint != null) SetReference(setup, "respawnPoint", respawnPoint);
            return manager;
        }

        private static CameraSettings GetOrCreateCameraSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CameraSettings>(CameraSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<CameraSettings>();
                AssetDatabase.CreateAsset(settings, CameraSettingsPath);
                AssetDatabase.SaveAssets();
            }
            return settings;
        }

        private static GameObject CreateCameraObject(CameraSettings settings)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var cam = cameraObject.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            cam.fieldOfView = 60f;
            cameraObject.AddComponent<AudioListener>();

            // With no target assigned, the camera looks for the Player tag on start.
            var follow = cameraObject.AddComponent<ThirdPersonCamera>();
            SetReference(follow, "settingsProfile", settings);

            cameraObject.transform.rotation = Quaternion.Euler(15f, 0f, 0f);
            return cameraObject;
        }

        // HUD, camera options and debug. No references: each component finds the player and the
        // main camera on its own.
        private static GameObject CreateInterfaceObject()
        {
            var root = new GameObject("Interfaz");

            var debugObject = new GameObject("HUD de depuración");
            debugObject.transform.SetParent(root.transform, false);
            debugObject.AddComponent<PrototypeHud>();

            var optionsObject = new GameObject("Opciones de cámara");
            optionsObject.transform.SetParent(root.transform, false);
            optionsObject.AddComponent<CameraOptionsMenu>();

            GameObject hud = CreatePlayerHud();
            hud.transform.SetParent(root.transform, false);
            return root;
        }

        private static GameObject CreatePlayerHud()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasObject = new GameObject("HUD", typeof(RectTransform));
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Status panel, top left.
            RectTransform panel = CreateRect("Estado", canvasObject.transform);
            panel.anchorMin = panel.anchorMax = new Vector2(0f, 1f);
            panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(36f, -32f);
            panel.sizeDelta = new Vector2(440f, 130f);

            ResourceBar healthBar = CreateBar("Barra de vida", panel, new Vector2(0f, 0f), new Vector2(440f, 34f),
                new Color(0.86f, 0.2f, 0.22f), new Color(1f, 0.85f, 0.75f, 0.85f), "Vida  ", 0.25f, 18, font);
            ResourceBar manaBar = CreateBar("Barra de maná", panel, new Vector2(0f, -44f), new Vector2(360f, 24f),
                new Color(0.25f, 0.5f, 1f), new Color(0.75f, 0.85f, 1f, 0.85f), "Maná  ", 0f, 15, font);

            // Blink charges.
            RectTransform chargesRow = CreateRect("Cargas de blink", panel);
            chargesRow.anchorMin = chargesRow.anchorMax = new Vector2(0f, 1f);
            chargesRow.pivot = new Vector2(0f, 1f);
            chargesRow.anchoredPosition = new Vector2(0f, -80f);
            chargesRow.sizeDelta = new Vector2(200f, 26f);

            Text chargesLabel = CreateText("Etiqueta", chargesRow, font, 14, TextAnchor.MiddleLeft);
            chargesLabel.text = "Blink";
            var labelRect = chargesLabel.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0f, 1f);
            labelRect.pivot = new Vector2(0f, 0.5f);
            labelRect.sizeDelta = new Vector2(48f, 0f);

            const int maxChargeSlots = 4;
            var chargeFills = new Object[maxChargeSlots];
            var chargeGraphics = new Object[maxChargeSlots];
            for (int i = 0; i < maxChargeSlots; i++)
            {
                RectTransform slot = CreateRect($"Carga {i + 1}", chargesRow);
                slot.anchorMin = slot.anchorMax = new Vector2(0f, 0.5f);
                slot.pivot = new Vector2(0f, 0.5f);
                slot.anchoredPosition = new Vector2(50f + i * 32f, 0f);
                slot.sizeDelta = new Vector2(24f, 24f);
                var slotImage = slot.gameObject.AddComponent<Image>();
                slotImage.color = new Color(0f, 0f, 0f, 0.55f);
                slotImage.raycastTarget = false;

                RectTransform fillRect = CreateRect("Relleno", slot);
                fillRect.anchorMin = Vector2.zero;
                fillRect.anchorMax = Vector2.one;
                fillRect.offsetMin = new Vector2(3f, 3f);
                fillRect.offsetMax = new Vector2(-3f, -3f);
                // The actual fill goes inside so it can scale with anchors and keep the margin.
                RectTransform fillInner = CreateRect("Nivel", fillRect);
                var fillImage = fillInner.gameObject.AddComponent<Image>();
                fillImage.color = new Color(0.55f, 0.8f, 1f);
                fillImage.raycastTarget = false;

                chargeFills[i] = fillInner;
                chargeGraphics[i] = fillImage;
            }

            // Full-screen death notice.
            RectTransform overlay = CreateRect("Aviso de muerte", canvasObject.transform);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            var overlayImage = overlay.gameObject.AddComponent<Image>();
            overlayImage.color = new Color(0.08f, 0f, 0.02f, 0.55f);
            overlayImage.raycastTarget = false;
            var overlayGroup = overlay.gameObject.AddComponent<CanvasGroup>();
            overlayGroup.alpha = 0f;
            overlayGroup.blocksRaycasts = false;
            overlayGroup.interactable = false;
            Text deathText = CreateText("Texto", overlay, font, 42, TextAnchor.MiddleCenter);
            deathText.text = "Has caído...";
            Stretch(deathText.rectTransform, 0f);

            var hud = canvasObject.AddComponent<PlayerHud>();
            SetReference(hud, "healthBar", healthBar);
            SetReference(hud, "manaBar", manaBar);
            SetReferenceArray(hud, "chargeFills", chargeFills);
            SetReferenceArray(hud, "chargeGraphics", chargeGraphics);
            SetReference(hud, "deathOverlay", overlayGroup);

            CreateSpellHud(canvasObject.transform, font);
            return canvasObject;
        }

        private static ResourceBar CreateBar(string name, RectTransform parent, Vector2 position, Vector2 size,
            Color fillColor, Color delayedColor, string prefix, float lowThreshold, int fontSize, Font font)
        {
            RectTransform root = CreateRect(name, parent);
            root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
            root.pivot = new Vector2(0f, 1f);
            root.anchoredPosition = position;
            root.sizeDelta = size;
            var background = root.gameObject.AddComponent<Image>();
            background.color = new Color(0.04f, 0.04f, 0.08f, 0.7f);
            background.raycastTarget = false;
            var outline = root.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
            outline.effectDistance = new Vector2(2f, -2f);

            RectTransform inner = CreateRect("Interior", root);
            Stretch(inner, 3f);

            RectTransform delayed = CreateRect("Pérdida", inner);
            var delayedImage = delayed.gameObject.AddComponent<Image>();
            delayedImage.color = delayedColor;
            delayedImage.raycastTarget = false;

            RectTransform fill = CreateRect("Relleno", inner);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = fillColor;
            fillImage.raycastTarget = false;

            Text label = CreateText("Valor", root, font, fontSize, TextAnchor.MiddleLeft);
            Stretch(label.rectTransform, 0f);
            label.rectTransform.offsetMin = new Vector2(12f, 0f);

            var bar = root.gameObject.AddComponent<ResourceBar>();
            SetReference(bar, "fill", fill);
            SetReference(bar, "delayedFill", delayed);
            SetReference(bar, "fillGraphic", fillImage);
            SetReference(bar, "valueLabel", label);
            SetReference(bar, "shakeRoot", root);
            var so = new SerializedObject(bar);
            so.FindProperty("prefix").stringValue = prefix;
            so.FindProperty("fillColor").colorValue = fillColor;
            so.FindProperty("lowThreshold").floatValue = lowThreshold;
            so.ApplyModifiedPropertiesWithoutUndo();
            return bar;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer("UI");
            return (RectTransform)go.transform;
        }

        private static Text CreateText(string name, Transform parent, Font font, int fontSize, TextAnchor alignment)
        {
            RectTransform rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }

        private static void Stretch(RectTransform rect, float padding)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
        }

        // Utilities

        private static void SetReference(Object component, string fieldName, Object value)
        {
            var serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogError($"[Mage Tower] Field '{fieldName}' doesn't exist on {component.GetType().Name}.");
                return;
            }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetReferenceArray(Object component, string fieldName, Object[] values)
        {
            var serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property == null || !property.isArray)
            {
                Debug.LogError($"[Mage Tower] Array '{fieldName}' doesn't exist on {component.GetType().Name}.");
                return;
            }
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object component, string fieldName, float value)
        {
            var serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogError($"[Mage Tower] Field '{fieldName}' doesn't exist on {component.GetType().Name}.");
                return;
            }
            property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string folderName = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folderName);
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
