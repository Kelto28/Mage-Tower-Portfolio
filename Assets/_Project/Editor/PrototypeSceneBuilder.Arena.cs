using System.Collections.Generic;
using System.IO;
using MageTower.Arena;
using MageTower.CameraSystem;
using MageTower.Enemies;
using MageTower.Gameplay;
using MageTower.Player;
using MageTower.UI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace MageTower.EditorTools
{
    // "Mage Tower > Create Arena Scene": a round arena with cover, enemy spawn points around the
    // edge, a baked NavMesh, three waves and the arena HUD. Generated once, then edited by hand.
    public static partial class PrototypeSceneBuilder
    {
        private const string ArenaScenePath = SceneFolder + "/Arena.unity";
        private const string ArenaNavMeshPath = SceneFolder + "/Arena_NavMesh.asset";
        private const float ArenaRadius = 24f;

        [MenuItem("Mage Tower/Create Arena Scene", priority = 4)]
        public static void CreateOrOpenArenaScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (File.Exists(ArenaScenePath))
            {
                int choice = EditorUtility.DisplayDialogComplex("Mage Tower",
                    "The arena scene already exists.\n\n" +
                    "\"Open\" opens it as you left it.\n" +
                    "\"Regenerate\" rebuilds it from scratch and any changes made to it are lost.",
                    "Open", "Cancel", "Regenerate");
                switch (choice)
                {
                    case 0:
                        EditorSceneManager.OpenScene(ArenaScenePath, OpenSceneMode.Single);
                        return;
                    case 1:
                        return;
                }
            }

            BuildArenaScene();
        }

        [MenuItem("Mage Tower/Rebake Arena NavMesh", priority = 5)]
        public static void RebakeArenaNavMesh()
        {
            NavMeshSurface surface = Object.FindAnyObjectByType<NavMeshSurface>();
            if (surface == null)
            {
                EditorUtility.DisplayDialog("Mage Tower", "The open scene has no NavMeshSurface.", "OK");
                return;
            }
            BakeNavMesh(surface);
            EditorSceneManager.MarkSceneDirty(surface.gameObject.scene);
            Debug.Log("[Mage Tower] NavMesh rebaked. Save the scene to keep it.", surface);
        }

        public static void BuildArenaScene()
        {
            Materials mats = EnsureAssets();
            CreatePrefabs(mats, overwrite: false);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateLighting();

            Transform level = CreateArenaLevel(mats);

            var respawnPoint = new GameObject("Respawn point").transform;
            respawnPoint.SetPositionAndRotation(new Vector3(0f, 0f, -ArenaRadius + 5f), Quaternion.identity);

            GameObject player = InstantiatePrefab(PlayerPrefabPath, null);
            player.transform.SetPositionAndRotation(respawnPoint.position, respawnPoint.rotation);
            SetReference(player.GetComponent<PlayerRespawn>(), "respawnPoint", respawnPoint);

            GameObject cameraObject = InstantiatePrefab(CameraPrefabPath, null);
            cameraObject.transform.position = player.transform.position + new Vector3(0.35f, 3f, -5.3f);
            var follow = cameraObject.GetComponent<ThirdPersonCamera>();
            SetReference(follow, "target", player.transform);
            follow.PlaceBehindTarget();
            SetReference(player.GetComponent<MageMotor>(), "cameraTransform", cameraObject.transform);

            InstantiatePrefab(InterfacePrefabPath, null);
            CreateLevelSetupObject(respawnPoint);

            WaveDirector director = CreateWaveDirector();
            var hudObject = new GameObject("Arena interface");
            SetReference(hudObject.AddComponent<ArenaHud>(), "director", director);

            var surface = level.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            BakeNavMesh(surface);

            EditorSceneManager.SaveScene(scene, ArenaScenePath);
            AddSceneToBuildListEnd(ArenaScenePath);
            Selection.activeGameObject = director.gameObject;

            Debug.Log($"[Mage Tower] Arena scene created at {ArenaScenePath}. After moving cover around, " +
                      "run \"Mage Tower > Rebake Arena NavMesh\" so the enemies walk around it.");
        }

        private static void BakeNavMesh(NavMeshSurface surface)
        {
            surface.BuildNavMesh();
            if (surface.navMeshData == null) return;

            // Saved as an asset so the scene keeps it; replaces the previous bake.
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(ArenaNavMeshPath) != null) AssetDatabase.DeleteAsset(ArenaNavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, ArenaNavMeshPath);
            EditorUtility.SetDirty(surface);
            AssetDatabase.SaveAssets();
        }

        private static Transform CreateArenaLevel(Materials mats)
        {
            var level = new GameObject("Level").transform;
            Material stone = GetOrCreateLit("ArenaStone", new Color(0.5f, 0.47f, 0.52f), 0.15f);
            Material stoneDark = GetOrCreateLit("ArenaStoneDark", new Color(0.33f, 0.3f, 0.38f), 0.15f);
            Material rune = GetOrCreateLit("ArenaRune", new Color(0.45f, 0.7f, 1f), 0.6f, new Color(0.3f, 0.6f, 1f) * 1.5f);

            Block("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(ArenaRadius * 2.4f, 1f, ArenaRadius * 2.4f), mats.Ground, level);

            // Glowing ring on the floor: a landmark to read your position in the middle of a fight.
            var ring = new GameObject("Center ring").transform;
            ring.SetParent(level, false);
            const int ringSegments = 32;
            for (int i = 0; i < ringSegments; i++)
            {
                float angle = i * 360f / ringSegments;
                Vector3 position = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0.01f, 7f);
                GameObject segment = Block($"Rune {i + 1}", position, new Vector3(1.45f, 0.02f, 0.15f), rune, ring);
                segment.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
                RemoveCollider(segment);
            }

            // Outer wall: a 24-sided ring, tall enough that you can't blink over it.
            var wall = new GameObject("Outer wall").transform;
            wall.SetParent(level, false);
            const int wallSegments = 24;
            float segmentWidth = 2f * Mathf.PI * ArenaRadius / wallSegments + 0.4f;
            for (int i = 0; i < wallSegments; i++)
            {
                float angle = i * 360f / wallSegments;
                Quaternion rotation = Quaternion.Euler(0f, angle, 0f);
                GameObject segment = Block($"Wall {i + 1}", rotation * new Vector3(0f, 3f, ArenaRadius + 0.5f),
                    new Vector3(segmentWidth, 6f, 1f), i % 2 == 0 ? stone : stoneDark, wall);
                segment.transform.localRotation = rotation;
            }

            var cover = new GameObject("Cover").transform;
            cover.SetParent(level, false);

            // Four pillars: full cover from turrets and line-of-sight breakers for acolytes.
            for (int i = 0; i < 4; i++)
            {
                Vector3 position = Quaternion.Euler(0f, 45f + i * 90f, 0f) * new Vector3(0f, 3f, 11f);
                Block($"Pillar {i + 1}", position, new Vector3(2f, 6f, 2f), stoneDark, cover);
            }

            // Low walls: crouch-height cover that projectiles hit but the mage can jump or blink over.
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f;
                Quaternion rotation = Quaternion.Euler(0f, angle, 0f);
                GameObject low = Block($"Low wall {i + 1}", rotation * new Vector3(0f, 0.6f, 16f),
                    new Vector3(5f, 1.2f, 0.7f), stone, cover);
                low.transform.localRotation = rotation;
            }

            // Two raised platforms with ramps toward the center: height advantage, blink targets.
            for (int i = 0; i < 2; i++)
            {
                float angle = 60f + i * 180f;
                Quaternion rotation = Quaternion.Euler(0f, angle, 0f);
                Vector3 center = rotation * new Vector3(0f, 0.9f, 18f);
                GameObject platform = Block($"Platform {i + 1}", center, new Vector3(6f, 1.8f, 5f), stone, cover);
                platform.transform.localRotation = rotation;

                Vector3 rampTop = rotation * new Vector3(0f, 1.8f, 15.5f);
                Vector3 rampBottom = rotation * new Vector3(0f, 0f, 11.5f);
                Ramp($"Ramp {i + 1}", rampBottom, rampTop, 3f, 0.4f, stoneDark, cover);
            }

            return level;
        }

        private static WaveDirector CreateWaveDirector()
        {
            var directorObject = new GameObject("Wave director");
            var director = directorObject.AddComponent<WaveDirector>();

            // Spawn points around the edge, between the cover pieces.
            var spawnRoot = new GameObject("Spawn points").transform;
            spawnRoot.SetParent(directorObject.transform, false);
            var spawnPoints = new List<Object>();
            for (int i = 0; i < 8; i++)
            {
                var point = new GameObject($"Spawn {i + 1}").transform;
                point.SetParent(spawnRoot, false);
                point.localPosition = Quaternion.Euler(0f, 22.5f + i * 45f, 0f) * new Vector3(0f, 0f, ArenaRadius - 2f);
                spawnPoints.Add(point);
            }
            SetReferenceArray(director, "spawnPoints", spawnPoints.ToArray());

            // A loop around the middle, for enemies that lose sight of the mage.
            var patrolRoot = new GameObject("Patrol route").transform;
            patrolRoot.SetParent(directorObject.transform, false);
            var patrolPoints = new List<Object>();
            for (int i = 0; i < 4; i++)
            {
                var point = new GameObject($"Patrol {i + 1}").transform;
                point.SetParent(patrolRoot, false);
                point.localPosition = Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0f, 0f, 8f);
                patrolPoints.Add(point);
            }
            SetReferenceArray(director, "patrolPoints", patrolPoints.ToArray());

            Enemy acolyte = LoadEnemy(AcolytePrefabPath);
            Enemy elite = LoadEnemy(ElitePrefabPath);
            Enemy turret = LoadEnemy(TurretPrefabPath);

            var so = new SerializedObject(director);
            SerializedProperty waves = so.FindProperty("waves");
            waves.arraySize = 3;
            SetWave(waves.GetArrayElementAtIndex(0), "Oleada 1", (acolyte, 3));
            SetWave(waves.GetArrayElementAtIndex(1), "Oleada 2", (acolyte, 2), (turret, 2));
            SetWave(waves.GetArrayElementAtIndex(2), "Oleada final", (acolyte, 4), (elite, 1));
            so.ApplyModifiedPropertiesWithoutUndo();
            return director;
        }

        private static Enemy LoadEnemy(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return prefab != null ? prefab.GetComponent<Enemy>() : null;
        }

        private static void SetWave(SerializedProperty wave, string title, params (Enemy prefab, int count)[] spawns)
        {
            wave.FindPropertyRelative("title").stringValue = title;
            SerializedProperty list = wave.FindPropertyRelative("spawns");
            list.arraySize = spawns.Length;
            for (int i = 0; i < spawns.Length; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("prefab").objectReferenceValue = spawns[i].prefab;
                entry.FindPropertyRelative("count").intValue = spawns[i].count;
            }
        }

        // Unlike the prototype scene, the arena goes after the menu and the prototype, not first.
        private static void AddSceneToBuildListEnd(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
