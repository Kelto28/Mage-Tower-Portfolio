using System;
using MageTower.CameraSystem;
using MageTower.Gameplay;
using MageTower.Player;
using UnityEngine;

namespace MageTower.Levels
{
    // Prepares the mage when the scene starts: finds it (Player tag) or spawns it from the
    // prefab, applies the config coming from LevelLoader or, if none, defaultConfig, and
    // places it at spawnPoint.
    // Order -100 so the HUD and camera already read the right values on their first frame.
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class LevelSetup : MonoBehaviour
    {
        [Header("Config")]
        [Tooltip("Mage config for this scene when no other scene sends one. " +
                 "Empty = keep the mage prefab's values.")]
        [SerializeField] private MageConfig defaultConfig;
        [Tooltip("Accept the config another scene sends through LevelLoader. " +
                 "Turn off to always use this scene's default config.")]
        [SerializeField] private bool acceptExternalConfig = true;

        [Header("Mage")]
        [Tooltip("Mage prefab spawned if the scene has none (optional).")]
        [SerializeField] private GameObject playerPrefab;
        [Tooltip("Where the mage starts. Empty = wherever it's placed in the scene.")]
        [SerializeField] private Transform spawnPoint;
        [Tooltip("Where it respawns after dying. Empty = keep the prefab's (or the start point).")]
        [SerializeField] private Transform respawnPoint;

        public GameObject Player { get; private set; }

        public MageConfig ActiveConfig { get; private set; }

        public bool UsingExternalConfig { get; private set; }

        // The config may be null.
        public event Action<MageConfig> PlayerConfigured;

        private void Awake()
        {
            Player = GameObject.FindGameObjectWithTag(PlayerLocator.PlayerTag);
            if (Player == null && playerPrefab != null)
            {
                // Spawned in Awake so the camera and HUD find it in their Start.
                Transform at = spawnPoint != null ? spawnPoint : transform;
                Player = Instantiate(playerPrefab, at.position, at.rotation);
                Player.name = playerPrefab.name;
            }
            if (Player != null) PlayerLocator.Register(Player);
        }

        private void OnDestroy()
        {
            if (Player != null) PlayerLocator.Unregister(Player);
        }

        private void Start()
        {
            // Here rather than Awake: Health/Mana are initialized and the HUD hasn't read anything yet.
            if (Player == null)
            {
                Debug.LogWarning("[Mage Tower] LevelSetup: no mage in the scene (Player tag) and no prefab assigned.", this);
                return;
            }

            MageConfig config = null;
            UsingExternalConfig = acceptExternalConfig && LevelLoader.TryTakePendingConfig(out config);
            if (!UsingExternalConfig) config = defaultConfig;

            ApplyConfig(config);
            PlaceAtSpawn();
        }

        // Can be called at any time. null changes nothing.
        public void ApplyConfig(MageConfig config)
        {
            ActiveConfig = config;
            if (config != null)
            {
                config.ApplyTo(Player);
                LevelLoader.LastAppliedConfig = config;
            }
            PlayerConfigured?.Invoke(config);
        }

        private void PlaceAtSpawn()
        {
            var respawn = Player.GetComponent<PlayerRespawn>();
            if (respawn != null && respawnPoint != null) respawn.SetRespawnPoint(respawnPoint);

            if (spawnPoint == null) return;

            if (Player.TryGetComponent(out MageMotor motor))
            {
                motor.Teleport(spawnPoint.position, spawnPoint.rotation);
            }
            else
            {
                Player.transform.SetPositionAndRotation(spawnPoint.position, spawnPoint.rotation);
            }

            if (respawn != null) respawn.SetStartPose(spawnPoint.position, spawnPoint.rotation);

            Camera main = Camera.main;
            if (main != null && main.TryGetComponent(out ThirdPersonCamera followCamera))
            {
                followCamera.SnapBehindTarget();
            }
        }

        private void OnDrawGizmos()
        {
            DrawPoint(spawnPoint, new Color(0.4f, 0.8f, 1f));
            DrawPoint(respawnPoint, new Color(1f, 0.75f, 0.3f));
        }

        private static void DrawPoint(Transform point, Color color)
        {
            if (point == null) return;
            Gizmos.color = color;
            Gizmos.DrawWireSphere(point.position + Vector3.up * 0.9f, 0.4f);
            Gizmos.DrawLine(point.position + Vector3.up * 0.9f, point.position + Vector3.up * 0.9f + point.forward * 0.8f);
        }
    }
}
