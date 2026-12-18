using MageTower.Arena;
using MageTower.Input;
using MageTower.Levels;
using MageTower.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MageTower.UI
{
    // Arena interface: wave counter, enemies left, banners between waves and the victory screen.
    // Builds its own canvas so the arena needs no hand-made UI. Reads the WaveDirector; the only
    // thing it changes is the input (blocked and cursor released while the victory screen is up).
    public sealed class ArenaHud : MonoBehaviour
    {
        [Tooltip("Arena to show. Empty = the first one in the scene.")]
        [SerializeField] private WaveDirector director;
        [Tooltip("Scene loaded by \"Menú principal\" on the victory screen. Hidden if it's not in the build.")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";
        [Tooltip("Seconds a banner stays fully visible.")]
        [Min(0.1f)]
        [SerializeField] private float bannerTime = 1.6f;

        private const float BannerFade = 0.35f;

        private Font font;
        private Text counterLabel;
        private Text bannerTitle;
        private Text bannerSubtitle;
        private CanvasGroup bannerGroup;
        private GameObject victoryPanel;
        private Text victoryTime;
        private Button retryButton;
        private Button menuButton;

        private float bannerTimer;
        private bool countdownBanner;
        private PlayerInputReader input;

        private void Awake()
        {
            if (director == null) director = FindAnyObjectByType<WaveDirector>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
        }

        private void OnEnable()
        {
            if (director == null) return;
            director.PhaseChanged += OnPhaseChanged;
            director.WaveStarted += OnWaveStarted;
            director.WaveCleared += OnWaveCleared;
            director.RemainingChanged += OnRemainingChanged;
            director.Won += OnWon;
        }

        private void OnDisable()
        {
            if (director != null)
            {
                director.PhaseChanged -= OnPhaseChanged;
                director.WaveStarted -= OnWaveStarted;
                director.WaveCleared -= OnWaveCleared;
                director.RemainingChanged -= OnRemainingChanged;
                director.Won -= OnWon;
            }
            ReleaseInput();
        }

        private void Start() => RefreshCounter();

        private void OnPhaseChanged(ArenaPhase phase)
        {
            countdownBanner = phase == ArenaPhase.Countdown;
            if (phase == ArenaPhase.Countdown)
            {
                ShowBanner(director.WaveTitle(director.UpcomingWave), "¡Prepárate!");
            }
            else if (phase == ArenaPhase.PlayerDown)
            {
                ShowBanner("Has caído", "La oleada empieza de nuevo");
            }
            RefreshCounter();
        }

        private void OnWaveStarted(int wave, int total)
        {
            countdownBanner = false;
            ShowBanner(director.WaveTitle(wave), "¡Que empiece!");
            RefreshCounter();
        }

        private void OnWaveCleared(int wave)
        {
            if (wave < director.WaveCount) ShowBanner("¡Oleada superada!", "Recupera el aliento");
            RefreshCounter();
        }

        private void OnRemainingChanged(int remaining) => RefreshCounter();

        private void OnWon(float seconds)
        {
            bannerGroup.alpha = 0f;
            bannerTimer = 0f;
            int total = Mathf.FloorToInt(seconds);
            victoryTime.text = $"Tiempo: {total / 60:00}:{total % 60:00}";
            victoryPanel.SetActive(true);

            menuButton.gameObject.SetActive(Application.CanStreamedLevelBeLoaded(mainMenuSceneName));
            EventSystem eventSystem = MainMenu.EnsureEventSystem();
            eventSystem.SetSelectedGameObject(retryButton.gameObject);

            if (input == null) PlayerLocator.TryGet(out input);
            if (input != null)
            {
                input.SetGameplayBlocked(this, true);
                input.SetCursorReleased(this, true);
            }
            RefreshCounter();
        }

        private void ReleaseInput()
        {
            if (input == null) return;
            input.SetGameplayBlocked(this, false);
            input.SetCursorReleased(this, false);
        }

        private void Retry()
        {
            ReleaseInput();
            LevelLoader.ReloadCurrent();
        }

        private void GoToMenu()
        {
            ReleaseInput();
            LevelLoader.Load(mainMenuSceneName);
        }

        private void Update()
        {
            if (countdownBanner && director != null)
            {
                int seconds = Mathf.CeilToInt(director.PhaseTimeLeft);
                bannerSubtitle.text = seconds > 0 ? seconds.ToString() : "¡Que empiece!";
                bannerTimer = bannerTime;
            }

            if (bannerTimer > 0f)
            {
                bannerTimer -= Time.deltaTime;
                bannerGroup.alpha = Mathf.Clamp01(bannerTimer / BannerFade);
            }
        }

        private void ShowBanner(string title, string subtitle)
        {
            bannerTitle.text = title;
            bannerSubtitle.text = subtitle;
            bannerGroup.alpha = 1f;
            bannerTimer = bannerTime + BannerFade;
        }

        private void RefreshCounter()
        {
            if (director == null)
            {
                counterLabel.text = string.Empty;
                return;
            }

            if (director.Phase == ArenaPhase.Victory)
            {
                counterLabel.text = "Arena completada";
                return;
            }
            int wave = Mathf.Clamp(director.UpcomingWave, 1, Mathf.Max(1, director.WaveCount));
            counterLabel.text = director.Phase == ArenaPhase.Fighting
                ? $"Oleada {wave}/{director.WaveCount}    Enemigos: {director.Remaining}"
                : $"Oleada {wave}/{director.WaveCount}";
        }

        // Layout

        private void Build()
        {
            var canvasObject = new GameObject("Arena interface", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Above the player HUD, below nothing else that matters.
            canvas.sortingOrder = 20;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvasObject.transform;

            counterLabel = CreateText("Counter", root, 34, TextAnchor.UpperCenter);
            Place(counterLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(900f, 50f));

            RectTransform banner = CreateRect("Banner", root);
            Place(banner, new Vector2(0.5f, 0.68f), Vector2.zero, new Vector2(1200f, 200f));
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerGroup.blocksRaycasts = false;
            bannerTitle = CreateText("Title", banner, 84, TextAnchor.MiddleCenter);
            Place(bannerTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(1200f, 110f));
            bannerSubtitle = CreateText("Subtitle", banner, 40, TextAnchor.MiddleCenter);
            Place(bannerSubtitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -55f), new Vector2(1200f, 60f));

            BuildVictoryPanel(root);
        }

        private void BuildVictoryPanel(Transform root)
        {
            RectTransform panel = CreateRect("Victoria", root);
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;
            var shade = panel.gameObject.AddComponent<Image>();
            shade.color = new Color(0.03f, 0.02f, 0.08f, 0.72f);
            victoryPanel = panel.gameObject;

            Text title = CreateText("Title", panel, 120, TextAnchor.MiddleCenter);
            title.text = "¡Victoria!";
            title.color = new Color(1f, 0.86f, 0.45f);
            Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1200f, 160f));

            Text subtitle = CreateText("Subtitle", panel, 40, TextAnchor.MiddleCenter);
            subtitle.text = "Has superado todas las oleadas";
            Place(subtitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1200f, 60f));

            victoryTime = CreateText("Time", panel, 48, TextAnchor.MiddleCenter);
            Place(victoryTime.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1200f, 70f));

            retryButton = CreateButton("Reintentar", panel, "Reintentar", new Vector2(0f, -90f));
            retryButton.onClick.AddListener(Retry);
            menuButton = CreateButton("Menu", panel, "Menú principal", new Vector2(0f, -180f));
            menuButton.onClick.AddListener(GoToMenu);

            var retryNav = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = menuButton };
            retryButton.navigation = retryNav;
            var menuNav = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = retryButton };
            menuButton.navigation = menuNav;

            victoryPanel.SetActive(false);
        }

        private Button CreateButton(string name, Transform parent, string label, Vector2 position)
        {
            RectTransform rect = CreateRect(name, parent);
            Place(rect, new Vector2(0.5f, 0.5f), position, new Vector2(420f, 72f));
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.25f, 0.18f, 0.5f, 0.95f);
            var button = rect.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.75f, 0.65f, 1f);
            colors.selectedColor = new Color(0.75f, 0.65f, 1f);
            colors.pressedColor = new Color(0.55f, 0.45f, 0.85f);
            button.colors = colors;

            Text text = CreateText("Text", rect, 36, TextAnchor.MiddleCenter);
            text.text = label;
            Place(text.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 72f));
            return button;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer("UI");
            return (RectTransform)go.transform;
        }

        private Text CreateText(string name, Transform parent, int size, TextAnchor alignment)
        {
            RectTransform rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
