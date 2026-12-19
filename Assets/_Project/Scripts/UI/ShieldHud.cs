using MageTower.Abilities;
using MageTower.Player;
using UnityEngine;
using UnityEngine.UI;

namespace MageTower.UI
{
    // Shield row of the HUD: shield health bar and, while broken or recharging, the wait left.
    // Only reads SpellShield.
    public sealed class ShieldHud : MonoBehaviour
    {
        [Header("Player")]
        [Tooltip("Empty = looked up on the object tagged Player.")]
        [SerializeField] private SpellShield shield;

        [Header("Widgets")]
        [Tooltip("Hidden when the player has no shield.")]
        [SerializeField] private GameObject row;
        [Tooltip("Fill of the shield bar (scaled with anchors).")]
        [SerializeField] private RectTransform fill;
        [SerializeField] private Graphic fillGraphic;
        [SerializeField] private Text statusText;

        [Header("Colors")]
        [SerializeField] private Color readyColor = new Color(0.55f, 0.75f, 1f, 0.9f);
        [SerializeField] private Color raisedColor = new Color(0.8f, 0.92f, 1f, 1f);
        [SerializeField] private Color brokenColor = new Color(1f, 0.45f, 0.3f, 0.6f);

        private void Update()
        {
            if (shield == null)
            {
                GameObject player = PlayerLocator.Current;
                if (player != null) shield = player.GetComponent<SpellShield>();
            }

            bool hasShield = shield != null && shield.isActiveAndEnabled;
            if (row != null && row.activeSelf != hasShield) row.SetActive(hasShield);
            if (!hasShield) return;

            if (fill != null)
            {
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(Mathf.Clamp01(shield.HealthNormalized), 1f);
                fill.offsetMin = Vector2.zero;
                fill.offsetMax = Vector2.zero;
            }

            if (fillGraphic != null)
            {
                fillGraphic.color = shield.IsBroken ? brokenColor : shield.IsRaised ? raisedColor : readyColor;
            }

            if (statusText != null)
            {
                float wait = shield.CooldownRemaining;
                statusText.text = shield.IsBroken ? $"Broken {wait:0.0} s" : shield.IsRaised ? "Active" : string.Empty;
            }
        }
    }
}
