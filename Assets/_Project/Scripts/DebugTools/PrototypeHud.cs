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
                    "E / LT (mantener): escudo (levantarlo justo antes del impacto devuelve el proyectil)\n" +
                    "Clic izq / RT: lanzar hechizo (mantener = repetir)\n" +
                    "Q / L1: crear hechizo, luego 3 componentes con 1-5 / cruceta / Y\n" +
                    "   (1.º forma, 2.º elemento, 3.º efecto; Q otra vez cancela)\n" +
                    "1-4 / cruceta: elegir hechizo\n" +
                    "Tab / F1 / Start: opciones de cámara\n" +
                    "Esc: liberar cursor";
                GUI.Label(new Rect(Screen.width - 420f, Screen.height - 195f, 400f, 185f), controls, rightStyle);
            }
        }
    }
}
