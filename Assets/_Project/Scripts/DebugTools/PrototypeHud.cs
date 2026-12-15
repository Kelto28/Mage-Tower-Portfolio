using MageTower.Player;
using UnityEngine;

namespace MageTower.DebugTools
{
    // Debug text (IMGUI): motor state and the controls list.
    // Health, mana and charges are in PlayerHud.
    public sealed class PrototypeHud : MonoBehaviour
    {
        [SerializeField] private MageMotor motor;
        [SerializeField] private bool showControls = true;
        [SerializeField] private bool showDebugInfo = true;

        private GUIStyle labelStyle;
        private GUIStyle rightStyle;

        private void Awake()
        {
            if (motor == null) PlayerLocator.TryGet(out motor);
        }

        private void OnGUI()
        {
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13 };
                labelStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
                rightStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.UpperRight };
            }

            if (showDebugInfo && motor != null)
            {
                Vector3 v = motor.HorizontalVelocity;
                GUI.Label(new Rect(Screen.width - 420f, 16f, 400f, 22f),
                    $"Suelo: {(motor.IsGrounded ? "sí" : "no")}   Vel: {v.magnitude:0.0} m/s   Vert: {motor.VerticalVelocity:0.0}",
                    rightStyle);
            }

            if (showControls)
            {
                const string controls =
                    "WASD / stick izq: mover\n" +
                    "Ratón / stick der: cámara\n" +
                    "Espacio / A: saltar (mantener = más alto)\n" +
                    "Shift / clic der / B / R1: blink\n" +
                    "Clic izq / RT: lanzar hechizo (mantener = repetir)\n" +
                    "1-4 / cruceta: elegir hechizo (1 misil, 2 rayo, 3 rayo canalizado)\n" +
                    "Tab / F1 / Start: opciones de cámara\n" +
                    "Esc: liberar cursor";
                GUI.Label(new Rect(Screen.width - 420f, Screen.height - 160f, 400f, 150f), controls, rightStyle);
            }
        }
    }
}
