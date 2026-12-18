using MageTower.Levels;
using MageTower.Options;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MageTower.UI
{
    /// <summary>
    /// Main menu controller (uGUI): Play, Options, How to Play and Exit.
    /// The scene and its Canvas are generated once by "Mage Tower > Create Main Menu Scene" and then
    /// edited by hand; this component only wires the buttons and shows one panel at a time.
    /// Keyboard, mouse and gamepad all work (the first button of each panel is selected for gamepad navigation).
    /// Escape / gamepad East returns to the main panel.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [Header("Game scene")]
        [Tooltip("Scene loaded by \"Jugar\" (Play). It must be in the Build Profiles scene list.")]
        [SerializeField] private string gameSceneName = "Prototype";
        [Tooltip("Scene loaded by \"Arena\". Empty, or not in the Build Profiles list = no Arena button.")]
        [SerializeField] private string arenaSceneName = "Arena";

        [Header("Panels")]
        [Tooltip("Panel with the main buttons.")]
        [SerializeField] private GameObject mainPanel;
        [Tooltip("General options panel.")]
        [SerializeField] private GameObject optionsPanel;
        [Tooltip("Panel with the instructions.")]
        [SerializeField] private GameObject howToPlayPanel;

        [Header("Main panel buttons")]
        [Tooltip("Loads the game scene.")]
        [SerializeField] private Button playButton;
        [Tooltip("Loads the arena scene. Empty = a copy of the Play button is added under it at runtime.")]
        [SerializeField] private Button arenaButton;
        [Tooltip("Opens the options panel.")]
        [SerializeField] private Button optionsButton;
        [Tooltip("Opens the instructions panel.")]
        [SerializeField] private Button howToPlayButton;
        [Tooltip("Quits the game. Hidden on WebGL, where quitting is not possible.")]
        [SerializeField] private Button exitButton;

        [Header("Options")]
        [Tooltip("Master volume (0-1).")]
        [SerializeField] private Slider volumeSlider;
        [Tooltip("Label showing the volume as a percentage.")]
        [SerializeField] private Text volumeValueLabel;
        [Tooltip("Graphics quality level (whole numbers, one per Quality Settings level).")]
        [SerializeField] private Slider qualitySlider;
        [Tooltip("Label showing the quality level name.")]
        [SerializeField] private Text qualityValueLabel;
        [Tooltip("Fullscreen / windowed.")]
        [SerializeField] private Toggle fullscreenToggle;
        [Tooltip("Vertical sync.")]
        [SerializeField] private Toggle vSyncToggle;
        [Tooltip("Returns to the main panel from the options.")]
        [SerializeField] private Button optionsBackButton;

        [Header("How to play")]
        [Tooltip("Returns to the main panel from the instructions.")]
        [SerializeField] private Button howToPlayBackButton;

        private InputAction backAction;

        private void Awake()
        {
            EnsureEventSystem();
            SetUpArenaButton();

            if (playButton != null) playButton.onClick.AddListener(Play);
            if (arenaButton != null) arenaButton.onClick.AddListener(PlayArena);
            if (optionsButton != null) optionsButton.onClick.AddListener(ShowOptions);
            if (howToPlayButton != null) howToPlayButton.onClick.AddListener(ShowHowToPlay);
            if (exitButton != null)
            {
                exitButton.onClick.AddListener(Exit);
                if (Application.platform == RuntimePlatform.WebGLPlayer) exitButton.gameObject.SetActive(false);
            }
            if (optionsBackButton != null) optionsBackButton.onClick.AddListener(ShowMain);
            if (howToPlayBackButton != null) howToPlayBackButton.onClick.AddListener(ShowMain);

            if (volumeSlider != null) volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            if (qualitySlider != null)
            {
                qualitySlider.wholeNumbers = true;
                qualitySlider.minValue = 0;
                qualitySlider.maxValue = GameOptions.QualityLevelCount - 1;
                qualitySlider.onValueChanged.AddListener(OnQualityChanged);
            }
            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(GameOptions.SetFullscreen);
            if (vSyncToggle != null) vSyncToggle.onValueChanged.AddListener(GameOptions.SetVSync);

            backAction = new InputAction("MenuBack", InputActionType.Button);
            backAction.AddBinding("<Keyboard>/escape");
            backAction.AddBinding("<Gamepad>/buttonEast");
            backAction.performed += _ => { if (mainPanel != null && !mainPanel.activeSelf) ShowMain(); };
        }

        private void OnEnable()
        {
            backAction.Enable();
            // Coming back from gameplay: make sure time runs and the cursor is usable but stays in the window.
            Time.timeScale = 1f;
            ShowMenuCursor();
        }

        private void OnDisable() => backAction.Disable();

        private void OnDestroy() => backAction.Dispose();

        private void Start() => ShowMain();

        private void OnApplicationFocus(bool hasFocus)
        {
            // The OS releases the cursor when the window loses focus; confine it again on return.
            if (hasFocus) ShowMenuCursor();
        }

        // Actions

        public void Play()
        {
            if (!Application.CanStreamedLevelBeLoaded(gameSceneName))
            {
                Debug.LogWarning($"[Mage Tower] Scene \"{gameSceneName}\" is not in the Build Profiles scene list. " +
                                 "Run \"Mage Tower > Add Game Scenes to Build Profiles\".");
                return;
            }
            LevelLoader.Load(gameSceneName);
        }

        public void PlayArena()
        {
            if (string.IsNullOrEmpty(arenaSceneName) || !Application.CanStreamedLevelBeLoaded(arenaSceneName)) return;
            LevelLoader.Load(arenaSceneName);
        }

        // Menus generated before the arena existed have no Arena button: copy Play's look and
        // place it right below. Hidden when the scene isn't in the build.
        private void SetUpArenaButton()
        {
            bool available = !string.IsNullOrEmpty(arenaSceneName) && Application.CanStreamedLevelBeLoaded(arenaSceneName);
            if (arenaButton != null)
            {
                arenaButton.gameObject.SetActive(available);
                return;
            }
            if (!available || playButton == null) return;

            arenaButton = Instantiate(playButton, playButton.transform.parent);
            arenaButton.name = "Arena";
            // Drop any click handlers set up in the Inspector for Play.
            arenaButton.onClick = new Button.ButtonClickedEvent();
            arenaButton.transform.SetSiblingIndex(playButton.transform.GetSiblingIndex() + 1);
            var label = arenaButton.GetComponentInChildren<Text>();
            if (label != null) label.text = "Arena";

            // Make room in the button column for one more button.
            if (playButton.transform.parent is RectTransform column &&
                column.TryGetComponent(out VerticalLayoutGroup layout))
            {
                // The layout may not have run yet in Awake, so prefer the LayoutElement's height.
                float height = playButton.TryGetComponent(out LayoutElement element) && element.preferredHeight > 0f
                    ? element.preferredHeight
                    : ((RectTransform)playButton.transform).rect.height;
                column.sizeDelta += new Vector2(0f, height + layout.spacing);
            }
        }

        public void Exit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void ShowMain() => ShowPanel(mainPanel, playButton);

        public void ShowOptions()
        {
            RefreshOptionControls();
            ShowPanel(optionsPanel, volumeSlider != null ? volumeSlider : (Selectable)optionsBackButton);
        }

        public void ShowHowToPlay() => ShowPanel(howToPlayPanel, howToPlayBackButton);

        // Helpers

        private void ShowPanel(GameObject panel, Selectable firstSelected)
        {
            if (mainPanel != null) mainPanel.SetActive(panel == mainPanel);
            if (optionsPanel != null) optionsPanel.SetActive(panel == optionsPanel);
            if (howToPlayPanel != null) howToPlayPanel.SetActive(panel == howToPlayPanel);

            // Selecting a control lets the gamepad and the arrow keys navigate right away.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(firstSelected != null ? firstSelected.gameObject : null);
            }
        }

        private void RefreshOptionControls()
        {
            if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(GameOptions.Volume);
            if (qualitySlider != null) qualitySlider.SetValueWithoutNotify(GameOptions.QualityLevel);
            if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(GameOptions.Fullscreen);
            if (vSyncToggle != null) vSyncToggle.SetIsOnWithoutNotify(GameOptions.VSync);
            UpdateVolumeLabel(GameOptions.Volume);
            UpdateQualityLabel(GameOptions.QualityLevel);
        }

        private void OnVolumeChanged(float value)
        {
            GameOptions.SetVolume(value);
            UpdateVolumeLabel(value);
        }

        private void OnQualityChanged(float value)
        {
            int level = Mathf.RoundToInt(value);
            GameOptions.SetQualityLevel(level);
            UpdateQualityLabel(level);
        }

        private void UpdateVolumeLabel(float value)
        {
            if (volumeValueLabel != null) volumeValueLabel.text = Mathf.RoundToInt(value * 100f) + " %";
        }

        private void UpdateQualityLabel(int level)
        {
            if (qualityValueLabel != null) qualityValueLabel.text = GameOptions.QualityLevelName(level);
        }

        /// <summary>Visible cursor, confined to the game window (Windows/Linux players; macOS ignores Confined).</summary>
        private static void ShowMenuCursor()
        {
            Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible = true;
        }

        /// <summary>
        /// Makes sure the scene has an EventSystem with the Input System UI module (the legacy input
        /// manager is disabled, so StandaloneInputModule would not work). Also used by the editor builder.
        /// </summary>
        public static EventSystem EnsureEventSystem()
        {
            EventSystem eventSystem = FindAnyObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                eventSystem = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();
            }

            var module = eventSystem.GetComponent<InputSystemUIInputModule>();
            if (module == null) module = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();

            // In the Editor, Reset() assigns the package's default UI actions asset. At runtime, fall back to
            // an in-memory copy if nothing is assigned.
            if (Application.isPlaying && module.actionsAsset == null) module.AssignDefaultActions();
            return eventSystem;
        }
    }
}
