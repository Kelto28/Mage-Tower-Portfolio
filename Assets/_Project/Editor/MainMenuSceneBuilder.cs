using System.Collections.Generic;
using System.IO;
using MageTower.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MageTower.EditorTools
{
    /// <summary>
    /// Editor tool that generates the main menu scene once (Assets/_Project/Scenes/MainMenu.unity).
    /// After that the scene is the source of truth and is edited by hand; running the tool again opens it,
    /// and regenerating it asks for confirmation.
    ///
    /// Menu "Mage Tower":
    /// - Create Main Menu Scene: creates (or opens) the menu scene and updates the scene list.
    /// - Add Game Scenes to Build Profiles: puts MainMenu first and the prototype scene second.
    /// </summary>
    public static class MainMenuSceneBuilder
    {
        private const string SceneFolder = "Assets/_Project/Scenes";
        private const string MenuScenePath = SceneFolder + "/MainMenu.unity";
        private const string GameScenePath = SceneFolder + "/Prototype.unity";
        private const string ArenaScenePath = SceneFolder + "/Arena.unity";

        // Palette shared by every generated control.
        private static readonly Color BackgroundColor = new Color(0.07f, 0.06f, 0.12f);
        private static readonly Color PanelColor = new Color(0.11f, 0.09f, 0.18f, 0.94f);
        private static readonly Color ButtonColor = new Color(0.17f, 0.14f, 0.28f);
        private static readonly Color AccentColor = new Color(0.95f, 0.76f, 0.31f);
        private static readonly Color SoftTextColor = new Color(0.78f, 0.76f, 0.86f);

        /// <summary>Default "Cómo jugar" text. Once generated, edit it directly on the Text in the scene.</summary>
        private const string HowToPlayText =
            "<color=#F2C14E><b>Objetivo</b></color>\n" +
            "Recorre el nivel con tu mago. Vigila la vida y el maná: el blink y los hechizos gastan maná, " +
            "que se recupera solo unos segundos después de usarlo.\n\n" +
            "<color=#F2C14E><b>Controles</b></color>   (teclado y ratón  /  mando)\n" +
            "<b>Moverse:</b>  WASD o flechas  /  stick izquierdo\n" +
            "<b>Cámara:</b>  ratón  /  stick derecho\n" +
            "<b>Saltar:</b>  Espacio  /  A (Cruz). Mantén pulsado para saltar más alto.\n" +
            "<b>Blink (teletransporte corto):</b>  Shift izquierdo o clic derecho  /  B (Círculo) o RB (R1)\n" +
            "<b>Lanzar hechizo:</b>  clic izquierdo  /  RT (R2)\n" +
            "<b>Elegir hechizo:</b>  1 a 4  /  cruceta izquierda y derecha\n" +
            "<b>Opciones de cámara:</b>  Tab o F1  /  Start\n" +
            "<b>Liberar el cursor:</b>  Escape (haz clic para volver a jugar)";

        // Menus

        [MenuItem("Mage Tower/Create Main Menu Scene", priority = 2)]
        public static void CreateOrOpenMainMenuScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (File.Exists(MenuScenePath))
            {
                int choice = EditorUtility.DisplayDialogComplex("Mage Tower",
                    "The main menu scene already exists.\n\n" +
                    "\"Open\" opens it as you left it.\n" +
                    "\"Regenerate\" rebuilds it from scratch and discards your changes to it.",
                    "Open", "Cancel", "Regenerate");
                switch (choice)
                {
                    case 0:
                        EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
                        AddGameScenesToBuildProfiles();
                        return;
                    case 1:
                        return;
                }
            }

            BuildMainMenuScene();
        }

        [MenuItem("Mage Tower/Add Game Scenes to Build Profiles", priority = 3)]
        public static void AddGameScenesToBuildProfiles()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == MenuScenePath || s.path == GameScenePath || s.path == ArenaScenePath);

            int index = 0;
            if (File.Exists(MenuScenePath)) scenes.Insert(index++, new EditorBuildSettingsScene(MenuScenePath, true));
            if (File.Exists(GameScenePath)) scenes.Insert(index++, new EditorBuildSettingsScene(GameScenePath, true));
            else Debug.LogWarning("[Mage Tower] " + GameScenePath + " does not exist: create the game scene so that \"Jugar\" works.");
            if (File.Exists(ArenaScenePath)) scenes.Insert(index, new EditorBuildSettingsScene(ArenaScenePath, true));

            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[Mage Tower] Scene list: MainMenu first, then Prototype and Arena.");
        }

        // Scene

        private static void BuildMainMenuScene()
        {
            EnsureFolder(SceneFolder);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera that only clears to the background color (the menu is pure UI).
            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = BackgroundColor;

            MainMenu.EnsureEventSystem();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            RectTransform canvasRect = CreateCanvas();
            var menu = canvasRect.gameObject.AddComponent<MainMenu>();

            // Title, always visible above the panels.
            Text title = CreateText("Title", canvasRect, font, 120, TextAnchor.MiddleCenter, AccentColor, true);
            title.text = "MAGE TOWER";
            SetAnchored(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(1400f, 170f));

            // --- Main panel ---
            RectTransform mainPanel = CreatePanel("MainPanel", canvasRect, new Vector2(480f, 480f), new Vector2(0f, -110f),
                false, 20, new RectOffset(0, 0, 0, 0));
            Button play = CreateButton("Play", mainPanel, font, "Jugar");
            Button arena = CreateButton("Arena", mainPanel, font, "Arena");
            Button options = CreateButton("Options", mainPanel, font, "Opciones");
            Button howToPlay = CreateButton("HowToPlay", mainPanel, font, "Cómo jugar");
            Button exit = CreateButton("Exit", mainPanel, font, "Salir");

            // --- Options panel ---
            RectTransform optionsPanel = CreatePanel("OptionsPanel", canvasRect, new Vector2(960f, 640f), new Vector2(0f, -110f),
                true, 18, new RectOffset(56, 56, 40, 40));
            CreateHeader(optionsPanel, font, "Opciones");
            Slider volume = CreateSliderRow(optionsPanel, font, "Volumen general", 0f, 1f, false, out Text volumeValue);
            Slider quality = CreateSliderRow(optionsPanel, font, "Calidad gráfica", 0f, Mathf.Max(0, QualitySettings.names.Length - 1),
                true, out Text qualityValue);
            Toggle fullscreen = CreateToggleRow(optionsPanel, font, "Pantalla completa");
            Toggle vSync = CreateToggleRow(optionsPanel, font, "Sincronización vertical");
            Text cameraNote = CreateText("CameraNote", optionsPanel, font, 22, TextAnchor.MiddleLeft, SoftTextColor, false);
            cameraNote.fontStyle = FontStyle.Italic;
            cameraNote.text = "Las opciones de cámara (sensibilidad, invertir ejes...) se cambian durante la partida con Tab / F1 / Start.";
            cameraNote.horizontalOverflow = HorizontalWrapMode.Wrap;
            AddFlexibleSpace(optionsPanel);
            Button optionsBack = CreateButton("Back", optionsPanel, font, "Volver");

            // --- How to play panel ---
            RectTransform howToPlayPanel = CreatePanel("HowToPlayPanel", canvasRect, new Vector2(1200f, 760f), new Vector2(0f, -140f),
                true, 14, new RectOffset(56, 56, 36, 36));
            CreateHeader(howToPlayPanel, font, "Cómo jugar");
            Text instructions = CreateText("Instructions", howToPlayPanel, font, 27, TextAnchor.UpperLeft, Color.white, false);
            instructions.fontStyle = FontStyle.Normal;
            instructions.horizontalOverflow = HorizontalWrapMode.Wrap;
            instructions.verticalOverflow = VerticalWrapMode.Overflow;
            instructions.lineSpacing = 1.15f;
            instructions.supportRichText = true;
            instructions.text = HowToPlayText;
            instructions.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
            Button howToPlayBack = CreateButton("Back", howToPlayPanel, font, "Volver");

            optionsPanel.gameObject.SetActive(false);
            howToPlayPanel.gameObject.SetActive(false);

            // Wire the controller.
            var so = new SerializedObject(menu);
            so.FindProperty("mainPanel").objectReferenceValue = mainPanel.gameObject;
            so.FindProperty("optionsPanel").objectReferenceValue = optionsPanel.gameObject;
            so.FindProperty("howToPlayPanel").objectReferenceValue = howToPlayPanel.gameObject;
            so.FindProperty("playButton").objectReferenceValue = play;
            so.FindProperty("arenaButton").objectReferenceValue = arena;
            so.FindProperty("optionsButton").objectReferenceValue = options;
            so.FindProperty("howToPlayButton").objectReferenceValue = howToPlay;
            so.FindProperty("exitButton").objectReferenceValue = exit;
            so.FindProperty("volumeSlider").objectReferenceValue = volume;
            so.FindProperty("volumeValueLabel").objectReferenceValue = volumeValue;
            so.FindProperty("qualitySlider").objectReferenceValue = quality;
            so.FindProperty("qualityValueLabel").objectReferenceValue = qualityValue;
            so.FindProperty("fullscreenToggle").objectReferenceValue = fullscreen;
            so.FindProperty("vSyncToggle").objectReferenceValue = vSync;
            so.FindProperty("optionsBackButton").objectReferenceValue = optionsBack;
            so.FindProperty("howToPlayBackButton").objectReferenceValue = howToPlayBack;
            so.FindProperty("gameSceneName").stringValue = Path.GetFileNameWithoutExtension(GameScenePath);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MenuScenePath);
            AddGameScenesToBuildProfiles();
            Selection.activeObject = menu.gameObject;
            Debug.Log("[Mage Tower] Main menu scene created at " + MenuScenePath);
        }

        // UI building blocks

        private static RectTransform CreateCanvas()
        {
            var go = new GameObject("Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = LayerMask.NameToLayer("UI");
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return (RectTransform)go.transform;
        }

        private static RectTransform CreatePanel(string name, Transform parent, Vector2 size, Vector2 position,
            bool withBackground, float spacing, RectOffset padding)
        {
            RectTransform rect = CreateRect(name, parent);
            SetAnchored(rect, new Vector2(0.5f, 0.5f), position, size);
            if (withBackground)
            {
                var image = rect.gameObject.AddComponent<Image>();
                image.sprite = BuiltinSprite("UI/Skin/UISprite.psd");
                image.type = Image.Type.Sliced;
                image.color = PanelColor;
            }

            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = padding;
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rect;
        }

        private static void CreateHeader(Transform parent, Font font, string label)
        {
            Text header = CreateText("Header", parent, font, 54, TextAnchor.MiddleCenter, AccentColor, true);
            header.text = label;
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 80f;
        }

        private static Button CreateButton(string name, Transform parent, Font font, string label)
        {
            RectTransform rect = CreateRect("Button" + name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = BuiltinSprite("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.color = Color.white;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = new Color(0.33f, 0.26f, 0.54f);
            colors.selectedColor = new Color(0.33f, 0.26f, 0.54f);
            colors.pressedColor = new Color(0.47f, 0.37f, 0.72f);
            colors.disabledColor = new Color(0.2f, 0.2f, 0.2f, 0.5f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var layoutElement = rect.gameObject.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = 76f;
            layoutElement.minHeight = 76f;

            Text text = CreateText("Text", rect, font, 36, TextAnchor.MiddleCenter, Color.white, true);
            text.text = label;
            Stretch(text.rectTransform);
            return button;
        }

        private static RectTransform CreateRow(string name, Transform parent, Font font, string label)
        {
            RectTransform row = CreateRect("Row" + name, parent);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 24f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;

            Text text = CreateText("Label", row, font, 30, TextAnchor.MiddleLeft, Color.white, false);
            text.text = label;
            var element = text.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = 360f;
            element.preferredHeight = 60f;
            return row;
        }

        private static Slider CreateSliderRow(Transform parent, Font font, string label, float min, float max,
            bool wholeNumbers, out Text valueLabel)
        {
            RectTransform row = CreateRow(label, parent, font, label);

            GameObject sliderObject = DefaultControls.CreateSlider(DefaultResources());
            sliderObject.name = "Slider";
            sliderObject.transform.SetParent(row, false);
            SetLayerRecursively(sliderObject, row.gameObject.layer);
            var slider = sliderObject.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.value = max;
            ColorSlider(sliderObject.transform);
            var element = sliderObject.AddComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            element.preferredHeight = 28f;

            valueLabel = CreateText("Value", row, font, 28, TextAnchor.MiddleRight, SoftTextColor, false);
            valueLabel.text = "-";
            var valueElement = valueLabel.gameObject.AddComponent<LayoutElement>();
            valueElement.preferredWidth = 170f;
            valueElement.preferredHeight = 60f;
            return slider;
        }

        private static Toggle CreateToggleRow(Transform parent, Font font, string label)
        {
            RectTransform row = CreateRow(label, parent, font, label);

            GameObject toggleObject = DefaultControls.CreateToggle(DefaultResources());
            toggleObject.name = "Checkbox";
            toggleObject.transform.SetParent(row, false);
            SetLayerRecursively(toggleObject, row.gameObject.layer);

            // The row already has its own label: drop the default one and enlarge the box.
            Transform defaultLabel = toggleObject.transform.Find("Label");
            if (defaultLabel != null) Object.DestroyImmediate(defaultLabel.gameObject);
            var background = (RectTransform)toggleObject.transform.Find("Background");
            if (background != null)
            {
                background.anchorMin = background.anchorMax = new Vector2(0f, 0.5f);
                background.pivot = new Vector2(0f, 0.5f);
                background.anchoredPosition = Vector2.zero;
                background.sizeDelta = new Vector2(44f, 44f);
                var checkmark = background.Find("Checkmark") as RectTransform;
                if (checkmark != null) checkmark.GetComponent<Image>().color = AccentColor;
            }

            var element = toggleObject.AddComponent<LayoutElement>();
            element.preferredWidth = 60f;
            element.preferredHeight = 44f;
            return toggleObject.GetComponent<Toggle>();
        }

        private static void ColorSlider(Transform slider)
        {
            var background = slider.Find("Background")?.GetComponent<Image>();
            if (background != null) background.color = new Color(0.25f, 0.22f, 0.36f);
            var fill = slider.Find("Fill Area/Fill")?.GetComponent<Image>();
            if (fill != null) fill.color = AccentColor;
        }

        private static void AddFlexibleSpace(Transform parent)
        {
            RectTransform spacer = CreateRect("Spacer", parent);
            spacer.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
        }

        private static Text CreateText(string name, Transform parent, Font font, int fontSize, TextAnchor alignment,
            Color color, bool bold)
        {
            RectTransform rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer("UI");
            return (RectTransform)go.transform;
        }

        private static void SetAnchored(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursively(child.gameObject, layer);
        }

        private static DefaultControls.Resources DefaultResources()
        {
            return new DefaultControls.Resources
            {
                standard = BuiltinSprite("UI/Skin/UISprite.psd"),
                background = BuiltinSprite("UI/Skin/Background.psd"),
                inputField = BuiltinSprite("UI/Skin/InputFieldBackground.psd"),
                knob = BuiltinSprite("UI/Skin/Knob.psd"),
                checkmark = BuiltinSprite("UI/Skin/Checkmark.psd"),
                dropdown = BuiltinSprite("UI/Skin/DropdownArrow.psd"),
                mask = BuiltinSprite("UI/Skin/UIMask.psd")
            };
        }

        private static Sprite BuiltinSprite(string path) => AssetDatabase.GetBuiltinExtraResource<Sprite>(path);

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string folderName = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}
