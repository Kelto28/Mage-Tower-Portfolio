using System;
using MageTower.CameraSystem;
using MageTower.Input;
using MageTower.Player;
using UnityEngine;

namespace MageTower.UI
{
    // Camera options (Tab / F1 / Start). Edits ThirdPersonCamera.Settings live and saves to
    // PlayerPrefs on close. IMGUI for now; the save format still works if it moves to uGUI.
    public sealed class CameraOptionsMenu : MonoBehaviour
    {
        private const string PrefsKey = "MageTower.CameraOptions.v1";

        [SerializeField] private ThirdPersonCamera followCamera;
        [SerializeField] private PlayerInputReader input;

        private bool isOpen;
        private Vector2 scroll;
        private GUIStyle titleStyle;
        private GUIStyle headerStyle;
        private GUIStyle labelStyle;

        // What gets saved. To add an option: a field here, in Capture/Apply, and its slider.
        [Serializable]
        private struct SavedOptions
        {
            public float mouseSensitivity;
            public float stickSpeedHorizontal;
            public float stickSpeedVertical;
            public bool invertX;
            public bool invertY;
            public float rotationSmoothTime;
            public float distance;
            public float fieldOfView;
            public float shoulderOffset;
            public float horizontalSmoothTime;
            public float verticalSmoothTime;
            public float airborneVerticalSmoothTime;
            public float blinkHorizontalSmoothTime;
            public float blinkVerticalSmoothTime;
            public float blinkRecoveryTime;
            public float blinkFovKick;
        }

        public bool IsOpen => isOpen;

        private void Awake()
        {
            if (followCamera == null && Camera.main != null) followCamera = Camera.main.GetComponent<ThirdPersonCamera>();
            if (input == null) PlayerLocator.TryGet(out input);
        }

        private void OnEnable()
        {
            if (input != null) input.OptionsMenuPressed += Toggle;
        }

        private void OnDisable()
        {
            if (input != null) input.OptionsMenuPressed -= Toggle;
            if (isOpen) SetOpen(false);
        }

        private void Start()
        {
            Load();
        }

        public void Toggle() => SetOpen(!isOpen);

        public void SetOpen(bool open)
        {
            if (isOpen == open) return;
            isOpen = open;
            if (input != null)
            {
                input.SetGameplayBlocked(this, open);
                input.SetCursorReleased(this, open);
            }
            if (!open) Save();
        }

        // Saving

        private void Load()
        {
            if (followCamera == null || !PlayerPrefs.HasKey(PrefsKey)) return;
            try
            {
                var saved = JsonUtility.FromJson<SavedOptions>(PlayerPrefs.GetString(PrefsKey));
                Apply(saved, followCamera.Settings);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Mage Tower] Couldn't load camera options: {e.Message}");
            }
        }

        private void Save()
        {
            if (followCamera == null) return;
            PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(Capture(followCamera.Settings)));
            PlayerPrefs.Save();
        }

        private void ResetToDefaults()
        {
            if (followCamera == null) return;
            followCamera.ResetToProfile();
            PlayerPrefs.DeleteKey(PrefsKey);
        }

        private static SavedOptions Capture(CameraSettings s)
        {
            return new SavedOptions
            {
                mouseSensitivity = s.mouseSensitivity,
                stickSpeedHorizontal = s.stickSpeedHorizontal,
                stickSpeedVertical = s.stickSpeedVertical,
                invertX = s.invertX,
                invertY = s.invertY,
                rotationSmoothTime = s.rotationSmoothTime,
                distance = s.distance,
                fieldOfView = s.fieldOfView,
                shoulderOffset = s.shoulderOffset,
                horizontalSmoothTime = s.horizontalSmoothTime,
                verticalSmoothTime = s.verticalSmoothTime,
                airborneVerticalSmoothTime = s.airborneVerticalSmoothTime,
                blinkHorizontalSmoothTime = s.blinkHorizontalSmoothTime,
                blinkVerticalSmoothTime = s.blinkVerticalSmoothTime,
                blinkRecoveryTime = s.blinkRecoveryTime,
                blinkFovKick = s.blinkFovKick
            };
        }

        private static void Apply(SavedOptions o, CameraSettings s)
        {
            s.mouseSensitivity = o.mouseSensitivity;
            s.stickSpeedHorizontal = o.stickSpeedHorizontal;
            s.stickSpeedVertical = o.stickSpeedVertical;
            s.invertX = o.invertX;
            s.invertY = o.invertY;
            s.rotationSmoothTime = o.rotationSmoothTime;
            s.distance = o.distance;
            s.fieldOfView = o.fieldOfView;
            s.shoulderOffset = o.shoulderOffset;
            s.horizontalSmoothTime = o.horizontalSmoothTime;
            s.verticalSmoothTime = o.verticalSmoothTime;
            s.airborneVerticalSmoothTime = o.airborneVerticalSmoothTime;
            s.blinkHorizontalSmoothTime = o.blinkHorizontalSmoothTime;
            s.blinkVerticalSmoothTime = o.blinkVerticalSmoothTime;
            s.blinkRecoveryTime = o.blinkRecoveryTime;
            s.blinkFovKick = o.blinkFovKick;
        }

        // UI (player-facing text stays in Spanish)

        private void OnGUI()
        {
            if (!isOpen || followCamera == null) return;
            EnsureStyles();

            CameraSettings s = followCamera.Settings;
            const float width = 460f;
            float height = Mathf.Min(Screen.height - 40f, 720f);
            var area = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            // Two boxes so the background is more opaque.
            GUI.Box(area, GUIContent.none);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 16f, area.y + 12f, area.width - 32f, area.height - 24f));

            GUILayout.Label("Opciones de cámara", titleStyle);
            GUILayout.Space(6f);
            scroll = GUILayout.BeginScrollView(scroll);

            Header("Control");
            s.mouseSensitivity = Slider("Sensibilidad del ratón", s.mouseSensitivity, 0.01f, 0.5f, "0.00");
            s.stickSpeedHorizontal = Slider("Velocidad stick (horizontal)", s.stickSpeedHorizontal, 30f, 600f, "0");
            s.stickSpeedVertical = Slider("Velocidad stick (vertical)", s.stickSpeedVertical, 30f, 600f, "0");
            s.invertX = Toggle("Invertir eje X", s.invertX);
            s.invertY = Toggle("Invertir eje Y", s.invertY);
            s.rotationSmoothTime = Slider("Suavizado del giro", s.rotationSmoothTime, 0f, 0.2f, "0.00 s");

            Header("Encuadre");
            s.distance = Slider("Distancia", s.distance, 2f, 12f, "0.0 m");
            s.fieldOfView = Slider("Campo de visión", s.fieldOfView, 40f, 100f, "0°");
            s.shoulderOffset = Slider("Desplazamiento lateral", s.shoulderOffset, -1.5f, 1.5f, "0.00 m");

            Header("Suavizado del seguimiento");
            s.horizontalSmoothTime = Slider("Horizontal", s.horizontalSmoothTime, 0f, 0.5f, "0.00 s");
            s.verticalSmoothTime = Slider("Vertical (suelo)", s.verticalSmoothTime, 0f, 0.5f, "0.00 s");
            s.airborneVerticalSmoothTime = Slider("Vertical (en el aire)", s.airborneVerticalSmoothTime, 0f, 1f, "0.00 s");

            Header("Blink");
            s.blinkHorizontalSmoothTime = Slider("Suavizado horizontal", s.blinkHorizontalSmoothTime, 0f, 1f, "0.00 s");
            s.blinkVerticalSmoothTime = Slider("Suavizado vertical", s.blinkVerticalSmoothTime, 0f, 1f, "0.00 s");
            s.blinkRecoveryTime = Slider("Tiempo de recuperación", s.blinkRecoveryTime, 0f, 1.5f, "0.00 s");
            s.blinkFovKick = Slider("Aumento de FOV", s.blinkFovKick, 0f, 20f, "0.0°");

            GUILayout.EndScrollView();

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restablecer", GUILayout.Height(30f))) ResetToDefaults();
            if (GUILayout.Button("Cerrar (Tab)", GUILayout.Height(30f))) SetOpen(false);
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            headerStyle.normal.textColor = new Color(0.6f, 0.8f, 1f);
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13 };
        }

        private void Header(string text)
        {
            GUILayout.Space(10f);
            GUILayout.Label(text, headerStyle);
        }

        private float Slider(string label, float value, float min, float max, string format)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, labelStyle, GUILayout.Width(190f));
            value = GUILayout.HorizontalSlider(value, min, max, GUILayout.ExpandWidth(true));
            GUILayout.Label(FormatValue(value, format), labelStyle, GUILayout.Width(70f));
            GUILayout.EndHorizontal();
            return value;
        }

        private bool Toggle(string label, bool value)
        {
            return GUILayout.Toggle(value, " " + label);
        }

        private static string FormatValue(float value, string format)
        {
            // "0.00 s" -> number formatted with "0.00" + " s".
            int space = format.IndexOf(' ');
            if (space < 0 && format.EndsWith("°"))
            {
                return value.ToString(format.TrimEnd('°')) + "°";
            }
            if (space < 0) return value.ToString(format);
            return value.ToString(format.Substring(0, space)) + format.Substring(space);
        }
    }
}
