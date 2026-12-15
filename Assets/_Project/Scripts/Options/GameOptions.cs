using UnityEngine;

namespace MageTower.Options
{
    /// <summary>
    /// General game options (volume, fullscreen, graphics quality, vertical sync) stored in PlayerPrefs.
    /// They are applied once at startup, before the first scene loads, so every scene starts with the
    /// player's choices. The main menu edits them through the setters, which apply and save immediately.
    /// Camera options live separately in <see cref="MageTower.UI.CameraOptionsMenu"/>.
    /// </summary>
    public static class GameOptions
    {
        private const string VolumeKey = "MageTower.Options.Volume";
        private const string FullscreenKey = "MageTower.Options.Fullscreen";
        private const string QualityKey = "MageTower.Options.Quality";
        private const string VSyncKey = "MageTower.Options.VSync";

        /// <summary>Master volume, 0..1 (drives <see cref="AudioListener.volume"/>).</summary>
        public static float Volume => PlayerPrefs.GetFloat(VolumeKey, 1f);

        public static bool Fullscreen => PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;

        /// <summary>Index into <see cref="QualitySettings.names"/>.</summary>
        public static int QualityLevel =>
            Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel()), 0, QualityLevelCount - 1);

        public static int QualityLevelCount => Mathf.Max(1, QualitySettings.names.Length);

        public static string QualityLevelName(int level)
        {
            string[] names = QualitySettings.names;
            return level >= 0 && level < names.Length ? names[level] : level.ToString();
        }

        public static bool VSync => PlayerPrefs.GetInt(VSyncKey, QualitySettings.vSyncCount > 0 ? 1 : 0) == 1;

        public static void SetVolume(float value)
        {
            value = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(VolumeKey, value);
            AudioListener.volume = value;
            PlayerPrefs.Save();
        }

        public static void SetFullscreen(bool value)
        {
            PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
            Screen.fullScreen = value;
            PlayerPrefs.Save();
        }

        public static void SetQualityLevel(int level)
        {
            level = Mathf.Clamp(level, 0, QualityLevelCount - 1);
            PlayerPrefs.SetInt(QualityKey, level);
            // Changing the quality level can reset vSyncCount, so re-apply our choice afterwards.
            QualitySettings.SetQualityLevel(level, true);
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            PlayerPrefs.Save();
        }

        public static void SetVSync(bool value)
        {
            PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0);
            QualitySettings.vSyncCount = value ? 1 : 0;
            PlayerPrefs.Save();
        }

        /// <summary>Applies every saved option. Called automatically at startup.</summary>
        public static void ApplySaved()
        {
            AudioListener.volume = Volume;

            // Only touch the settings the player actually saved, so the project defaults stay in charge otherwise.
            if (PlayerPrefs.HasKey(QualityKey)) QualitySettings.SetQualityLevel(QualityLevel, true);
            if (PlayerPrefs.HasKey(VSyncKey)) QualitySettings.vSyncCount = VSync ? 1 : 0;

            // Window mode is a player setting; the Editor's Game view ignores it.
            if (!Application.isEditor && PlayerPrefs.HasKey(FullscreenKey)) Screen.fullScreen = Fullscreen;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyOnStartup() => ApplySaved();
    }
}
