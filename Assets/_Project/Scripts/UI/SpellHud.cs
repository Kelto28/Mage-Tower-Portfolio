using MageTower.Player;
using MageTower.Spells;
using MageTower.Stats;
using UnityEngine;
using UnityEngine.UI;

namespace MageTower.UI
{
    // Spell part of the HUD: crosshair in the middle, active spell name and its cooldown.
    // Only reads SpellCaster.
    public sealed class SpellHud : MonoBehaviour
    {
        [Header("Player")]
        [Tooltip("Empty = looked up on the object tagged Player.")]
        [SerializeField] private SpellCaster caster;

        [Header("Crosshair")]
        [Tooltip("Crosshair in the middle of the screen.")]
        [SerializeField] private Graphic crosshair;
        [SerializeField] private Color crosshairReadyColor = new Color(1f, 1f, 1f, 0.9f);
        [Tooltip("Crosshair color during cooldown or without enough mana.")]
        [SerializeField] private Color crosshairUnavailableColor = new Color(1f, 1f, 1f, 0.3f);
        [Tooltip("How much the crosshair grows on cast (1 = none).")]
        [Min(1f)]
        [SerializeField] private float castPunchScale = 1.6f;
        [Tooltip("Speed at which the crosshair returns to its size.")]
        [Min(0.1f)]
        [SerializeField] private float punchRecoverSpeed = 10f;

        [Header("Active spell")]
        [Tooltip("Container for the spell indicator (hidden when there are no spells).")]
        [SerializeField] private GameObject spellPanel;
        [SerializeField] private Text spellNameText;
        [Tooltip("Fill of the cooldown bar (scaled with anchors).")]
        [SerializeField] private RectTransform cooldownFill;
        [SerializeField] private Graphic cooldownGraphic;
        [Tooltip("Bar color during cooldown (ready = the spell's color).")]
        [SerializeField] private Color cooldownColor = new Color(1f, 1f, 1f, 0.35f);

        private Health health;
        private float punch = 1f;
        private bool subscribed;

        private void Awake() => FindCaster();

        private void OnEnable() => Subscribe();

        private void OnDisable()
        {
            if (caster != null && subscribed) caster.SpellCast -= OnSpellCast;
            subscribed = false;
        }

        private void FindCaster()
        {
            if (caster != null) return;
            GameObject player = PlayerLocator.Current;
            if (player == null) return;
            caster = player.GetComponent<SpellCaster>();
            health = player.GetComponent<Health>();
        }

        private void Subscribe()
        {
            if (caster == null || subscribed) return;
            caster.SpellCast += OnSpellCast;
            subscribed = true;
        }

        private void OnSpellCast(SpellCastContext context) => punch = castPunchScale;

        private void Update()
        {
            // The scene config can add the caster after the HUD has started.
            if (caster == null)
            {
                FindCaster();
                Subscribe();
            }

            int slot = caster != null ? caster.ActiveSlot : -1;
            SpellDefinition spell = caster != null && caster.enabled ? caster.GetSpell(slot) : null;
            bool dead = health != null && health.IsDead;
            bool visible = spell != null && !dead;

            if (spellPanel != null) spellPanel.SetActive(visible);
            if (crosshair != null) crosshair.enabled = visible;
            if (!visible) return;

            bool channeling = caster.IsChanneling && caster.ChannelSlot == slot;
            bool ready = channeling || (caster.IsReady(slot) && caster.HasManaFor(slot));
            punch = Mathf.MoveTowards(punch, 1f, punchRecoverSpeed * Time.deltaTime);

            if (crosshair != null)
            {
                crosshair.color = ready ? crosshairReadyColor : crosshairUnavailableColor;
                crosshair.rectTransform.localScale = Vector3.one * punch;
            }

            if (spellNameText != null)
            {
                spellNameText.text = caster.SlotCount > 1
                    ? $"{slot + 1}. {spell.DisplayName}"
                    : spell.DisplayName;
            }

            // While channeling, the bar shows the time left (if the spell has a limit).
            float progress = channeling ? 1f - caster.GetChannelProgress() : caster.GetCooldownProgress(slot);
            if (cooldownFill != null)
            {
                cooldownFill.anchorMin = Vector2.zero;
                cooldownFill.anchorMax = new Vector2(progress, 1f);
                cooldownFill.offsetMin = Vector2.zero;
                cooldownFill.offsetMax = Vector2.zero;
            }
            if (cooldownGraphic != null)
            {
                cooldownGraphic.color = progress >= 1f || channeling ? spell.Color : cooldownColor;
            }
        }
    }
}
