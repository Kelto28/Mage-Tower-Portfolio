using MageTower.Abilities;
using MageTower.Player;
using MageTower.Stats;
using UnityEngine;
using UnityEngine.UI;

namespace MageTower.UI
{
    // Health and mana bars, blink charges and the death notice. Only reads the player.
    public sealed class PlayerHud : MonoBehaviour
    {
        [Header("Player")]
        [Tooltip("Empty = looked up on the object tagged Player.")]
        [SerializeField] private Health health;
        [SerializeField] private Mana mana;
        [SerializeField] private BlinkAbility blink;

        [Header("Bars")]
        [SerializeField] private ResourceBar healthBar;
        [SerializeField] private ResourceBar manaBar;

        [Header("Blink charges")]
        [Tooltip("Fill of each charge (scaled with anchors).")]
        [SerializeField] private RectTransform[] chargeFills = new RectTransform[0];
        [SerializeField] private Graphic[] chargeGraphics = new Graphic[0];
        [SerializeField] private Color chargeReadyColor = new Color(0.55f, 0.8f, 1f, 1f);
        [SerializeField] private Color chargeRechargingColor = new Color(0.55f, 0.8f, 1f, 0.35f);

        [Header("Death")]
        [SerializeField] private CanvasGroup deathOverlay;
        [SerializeField] private float deathFadeSpeed = 3f;

        private void Awake()
        {
            if (health == null || mana == null || blink == null)
            {
                GameObject player = PlayerLocator.Current;
                if (player != null)
                {
                    if (health == null) health = player.GetComponent<Health>();
                    if (mana == null) mana = player.GetComponent<Mana>();
                    if (blink == null) blink = player.GetComponent<BlinkAbility>();
                }
            }
        }

        private void OnEnable()
        {
            if (mana != null) mana.NotEnoughMana += OnNotEnoughMana;
            if (deathOverlay != null) deathOverlay.alpha = 0f;
        }

        private void Start()
        {
            // In Start because Health and Mana initialize in Awake.
            if (healthBar != null) healthBar.Bind(health);
            if (manaBar != null) manaBar.Bind(mana);
        }

        private void OnDisable()
        {
            if (mana != null) mana.NotEnoughMana -= OnNotEnoughMana;
        }

        private void OnNotEnoughMana(float requested)
        {
            if (manaBar != null) manaBar.Shake();
        }

        private void Update()
        {
            UpdateCharges();
            UpdateDeathOverlay();
        }

        private void UpdateCharges()
        {
            if (blink == null) return;

            for (int i = 0; i < chargeFills.Length; i++)
            {
                bool visible = i < blink.MaxCharges;
                if (chargeFills[i] == null) continue;
                chargeFills[i].parent.gameObject.SetActive(visible);
                if (!visible) continue;

                bool ready = i < blink.Charges;
                float fill = ready ? 1f : (i == blink.Charges ? blink.RechargeProgress : 0f);

                chargeFills[i].anchorMin = Vector2.zero;
                chargeFills[i].anchorMax = new Vector2(1f, Mathf.Clamp01(fill));
                chargeFills[i].offsetMin = Vector2.zero;
                chargeFills[i].offsetMax = Vector2.zero;

                if (i < chargeGraphics.Length && chargeGraphics[i] != null)
                {
                    chargeGraphics[i].color = ready ? chargeReadyColor : chargeRechargingColor;
                }
            }
        }

        private void UpdateDeathOverlay()
        {
            if (deathOverlay == null || health == null) return;
            float target = health.IsDead ? 1f : 0f;
            deathOverlay.alpha = Mathf.MoveTowards(deathOverlay.alpha, target, deathFadeSpeed * Time.unscaledDeltaTime);
        }
    }
}
