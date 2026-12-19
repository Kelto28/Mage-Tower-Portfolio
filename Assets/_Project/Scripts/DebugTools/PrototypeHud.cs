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
                    $"Grounded: {(motor.IsGrounded ? "yes" : "no")}   Speed: {v.magnitude:0.0} m/s   Vert: {motor.VerticalVelocity:0.0}",
                    rightStyle);
            }

            if (showControls)
            {
                const string controls =
                    "WASD / left stick: move\n" +
                    "Mouse / right stick: camera\n" +
                    "Space / A: jump (hold = higher)\n" +
                    "Shift / right click / B / R1: blink\n" +
                    "E / LT (hold): shield (raise it just before impact to reflect the projectile)\n" +
                    "Left click / RT: cast spell (hold = repeat)\n" +
                    "Q / L1: craft a spell, then 3 components with 1-5 / d-pad / Y\n" +
                    "   (1st form, 2nd element, 3rd effect; Q again cancels)\n" +
                    "1-4 / d-pad: select spell\n" +
                    "Tab / F1 / Start: camera options\n" +
                    "Esc: release cursor";
                GUI.Label(new Rect(Screen.width - 420f, Screen.height - 195f, 400f, 185f), controls, rightStyle);
            }
        }
    }
}
