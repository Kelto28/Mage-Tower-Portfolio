using UnityEngine;

namespace MageTower.Levels
{
    // Trigger that loads another scene when the mage walks in. The collider must be Is Trigger.
    [RequireComponent(typeof(Collider))]
    public sealed class LevelPortal : MonoBehaviour
    {
        public enum ConfigMode
        {
            [Tooltip("The destination scene uses its own default config.")]
            DestinationDefault,
            [Tooltip("Sends the config assigned on this portal.")]
            UseAsset,
            [Tooltip("Carries the mage's current state over (current health and mana included).")]
            KeepCurrentState
        }

        [Header("Destination")]
        [Tooltip("Name of the scene to load (must be in the build scene list).")]
        [SerializeField] private string sceneName;

        [Header("Mage config")]
        [Tooltip("Which config the mage gets in the destination scene.")]
        [SerializeField] private ConfigMode mode = ConfigMode.UseAsset;
        [Tooltip("Config sent in \"UseAsset\" mode.")]
        [SerializeField] private MageConfig config;

        private bool used;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (used || !other.CompareTag("Player")) return;
            used = true;

            switch (mode)
            {
                case ConfigMode.KeepCurrentState:
                    LevelLoader.LoadKeepingState(sceneName, other.gameObject);
                    break;
                case ConfigMode.UseAsset:
                    LevelLoader.Load(sceneName, config);
                    break;
                default:
                    LevelLoader.Load(sceneName);
                    break;
            }
        }
    }
}
