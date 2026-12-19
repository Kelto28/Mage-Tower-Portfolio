using MageTower.Player;
using MageTower.Spells;
using UnityEngine;
using UnityEngine.UI;

namespace MageTower.UI
{
    // Crafting part of the HUD: three sockets (form, element, effect) that fill with each
    // component's color, the key legend while crafting, and the new spell's name once crafted.
    // Only reads SpellCrafter.
    public sealed class CraftingHud : MonoBehaviour
    {
        [Header("Player")]
        [Tooltip("Empty = looked up on the object tagged Player.")]
        [SerializeField] private SpellCrafter crafter;

        [Header("Parts")]
        [Tooltip("Shown while crafting.")]
        [SerializeField] private GameObject craftingPanel;
        [Tooltip("One per slot, in order: form, element, effect.")]
        [SerializeField] private Graphic[] sockets = new Graphic[0];
        [Tooltip("Name of the component in each socket (optional).")]
        [SerializeField] private Text[] socketLabels = new Text[0];
        [Tooltip("Key legend (\"1 Fire  2 Wind...\").")]
        [SerializeField] private Text legendText;
        [Tooltip("Message under the crosshair: the crafted spell's name, or why crafting failed.")]
        [SerializeField] private Text messageText;

        [Header("Look")]
        [SerializeField] private Color emptySocketColor = new Color(1f, 1f, 1f, 0.18f);
        [Tooltip("Seconds the message stays on screen.")]
        [Min(0.1f)]
        [SerializeField] private float messageDuration = 1.6f;

        private static readonly string[] DpadNames = { "◄", "▲", "►", "▼", "Y" };

        private float messageTimer;
        private Color messageColor;
        private bool subscribed;

        private void Awake()
        {
            FindCrafter();
            // With five components the legend is wider than its box; let it spill sideways instead of wrapping.
            if (legendText != null) legendText.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        private void OnEnable() => Subscribe();

        private void OnDisable()
        {
            if (crafter != null && subscribed)
            {
                crafter.CraftingStarted -= Refresh;
                crafter.ComponentAdded -= OnComponentAdded;
                crafter.CraftingCancelled -= Refresh;
                crafter.SpellCrafted -= OnSpellCrafted;
                crafter.CraftFailed -= OnCraftFailed;
            }
            subscribed = false;
        }

        private void FindCrafter()
        {
            if (crafter == null && PlayerLocator.Current != null)
            {
                crafter = PlayerLocator.Current.GetComponent<SpellCrafter>();
            }
        }

        private void Subscribe()
        {
            if (crafter == null || subscribed) return;
            crafter.CraftingStarted += Refresh;
            crafter.ComponentAdded += OnComponentAdded;
            crafter.CraftingCancelled += Refresh;
            crafter.SpellCrafted += OnSpellCrafted;
            crafter.CraftFailed += OnCraftFailed;
            subscribed = true;
            Refresh();
        }

        private void OnComponentAdded(int slot, SpellComponent component) => Refresh();

        private void OnSpellCrafted(SpellDefinition spell)
        {
            ShowMessage(spell.DisplayName, spell.Color);
            Refresh();
        }

        private void OnCraftFailed(CraftFailReason reason)
        {
            switch (reason)
            {
                case CraftFailReason.Cooldown:
                    ShowMessage("You can't craft another spell yet", new Color(1f, 1f, 1f, 0.7f));
                    break;
                case CraftFailReason.NotEnoughMana:
                    ShowMessage("Not enough mana to craft", new Color(0.55f, 0.7f, 1f));
                    break;
                case CraftFailReason.InvalidCombination:
                    ShowMessage("The combination falls apart", new Color(1f, 0.5f, 0.45f));
                    break;
            }
            Refresh();
        }

        private void ShowMessage(string text, Color color)
        {
            if (messageText == null) return;
            messageText.text = text;
            messageColor = color;
            messageTimer = messageDuration;
        }

        private void Update()
        {
            // The scene config can add the crafter after the HUD has started.
            if (crafter == null)
            {
                FindCrafter();
                Subscribe();
                if (crafter == null)
                {
                    if (craftingPanel != null) craftingPanel.SetActive(false);
                    if (messageText != null) messageText.enabled = false;
                    return;
                }
            }

            if (messageText != null)
            {
                messageTimer -= Time.deltaTime;
                messageText.enabled = messageTimer > 0f;
                if (messageTimer > 0f)
                {
                    // Fades out over the last 0.3 s.
                    Color c = messageColor;
                    c.a *= Mathf.Clamp01(messageTimer / 0.3f);
                    messageText.color = c;
                }
            }
        }

        private void Refresh()
        {
            bool crafting = crafter != null && crafter.isActiveAndEnabled && crafter.IsCrafting;
            if (craftingPanel != null) craftingPanel.SetActive(crafting);
            if (!crafting) return;

            for (int i = 0; i < sockets.Length; i++)
            {
                SpellComponent component = i < crafter.Picked.Count ? crafter.Picked[i] : null;
                if (sockets[i] != null) sockets[i].color = component != null ? component.Color : emptySocketColor;
                if (i < socketLabels.Length && socketLabels[i] != null)
                {
                    socketLabels[i].text = component != null ? component.DisplayName : string.Empty;
                }
            }

            if (legendText != null)
            {
                var legend = new System.Text.StringBuilder();
                for (int i = 0; i < crafter.Components.Count; i++)
                {
                    SpellComponent component = crafter.Components[i];
                    if (component == null) continue;
                    if (legend.Length > 0) legend.Append("    ");
                    string dpad = i < DpadNames.Length ? DpadNames[i] : string.Empty;
                    legend.Append($"{i + 1}/{dpad} {component.DisplayName}");
                }
                legend.Append("    Q: cancel");
                legendText.text = legend.ToString();
            }
        }
    }
}
