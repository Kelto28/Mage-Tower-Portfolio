using UnityEngine;
using UnityEngine.SceneManagement;

namespace MageTower.Levels
{
    // Loads scenes and hands a MageConfig to the next one. The config stays pending until the
    // new scene's LevelSetup picks it up; if there is none, the scene uses its own.
    //
    //   LevelLoader.Load("Level2", hardConfig);
    public static class LevelLoader
    {
        private static MageConfig pendingConfig;

        public static MageConfig PendingConfig => pendingConfig;

        // Used by ReloadCurrent.
        public static MageConfig LastAppliedConfig { get; internal set; }

        // For when another system loads the scene.
        public static void SetPendingConfig(MageConfig config) => pendingConfig = config;

        // Cleared once taken.
        public static bool TryTakePendingConfig(out MageConfig config)
        {
            config = pendingConfig;
            pendingConfig = null;
            return config != null;
        }

        // The scene has to be listed in Build Profiles / Scenes in Build.
        public static void Load(string sceneName, MageConfig config = null)
        {
            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogWarning("[Mage Tower] LevelLoader.Load: missing scene name.");
                return;
            }

            pendingConfig = config;
            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
        }

        public static void Load(int buildIndex, MageConfig config = null)
        {
            pendingConfig = config;
            SceneManager.LoadScene(buildIndex, LoadSceneMode.Single);
        }

        // Also carries over the mage's current health and mana.
        public static void LoadKeepingState(string sceneName, GameObject player)
        {
            Load(sceneName, MageConfig.CaptureFrom(player));
        }

        public static void ReloadCurrent()
        {
            pendingConfig = LastAppliedConfig;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex, LoadSceneMode.Single);
        }

        // With domain reload off, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pendingConfig = null;
            LastAppliedConfig = null;
        }
    }
}
