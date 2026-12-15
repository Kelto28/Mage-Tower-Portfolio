using System.Collections.Generic;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>How a spell is cast.</summary>
    public enum SpellCastMode
    {
        /// <summary>One cast per press (or repeated while held).</summary>
        Instant,
        /// <summary>Active while the button is held, draining mana per second.</summary>
        Channeled
    }

    /// <summary>
    /// A spell asset: name, cost, cooldown, how it travels and what it does.
    /// </summary>
    /// <remarks>
    /// Built from parts: a <see cref="SpellDelivery"/> (projectile, beam, area...), a list of
    /// <see cref="SpellEffect"/>s applied in order on each impact, and free-text tags ("Projectile",
    /// "Fire"...) that upgrades and enemies can react to without code changes. The asset holds no
    /// runtime state; cooldowns and mana live in <see cref="SpellCaster"/>.
    /// </remarks>
    [CreateAssetMenu(fileName = "Spell", menuName = "Mage Tower/Spells/Spell", order = 0)]
    public sealed class SpellDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Name the player sees.")]
        [SerializeField] private string displayName = "Hechizo";
        [Tooltip("Description for menus and tooltips.")]
        [TextArea(2, 4)]
        [SerializeField] private string description;
        [Tooltip("UI icon (optional).")]
        [SerializeField] private Sprite icon;
        [Tooltip("Spell color: used by the UI and by the placeholder projectile when there's no prefab.")]
        [SerializeField] private Color color = new Color(0.55f, 0.85f, 1f);

        [Header("Cost and timing")]
        [Tooltip("Mana per cast.")]
        [Min(0f)]
        [SerializeField] private float manaCost = 5f;
        [Tooltip("Seconds before this spell can be cast again.")]
        [Min(0f)]
        [SerializeField] private float cooldown = 0.35f;
        [Tooltip("When on, holding the button recasts it as soon as it's ready.")]
        [SerializeField] private bool repeatWhileHeld = true;

        [Header("Channeling")]
        [Tooltip("Instant = one cast per press. Channeled = active while the button is held " +
                 "(only if the delivery supports it, e.g. the beam). The mana cost above is charged on start.")]
        [SerializeField] private SpellCastMode castMode = SpellCastMode.Instant;
        [Tooltip("Mana per second while channeling.")]
        [Min(0f)]
        [SerializeField] private float manaPerSecond = 20f;
        [Tooltip("Max channel duration (s). 0 = no limit. The cooldown starts when it ends.")]
        [Min(0f)]
        [SerializeField] private float maxChannelDuration = 3f;

        [Header("Delivery")]
        [Tooltip("How the spell travels (projectile, beam...). Without one the spell does nothing.")]
        [SerializeField] private SpellDelivery delivery;

        [Header("Effects on impact")]
        [Tooltip("Applied in order on every impact.")]
        [SerializeField] private List<SpellEffect> effects = new List<SpellEffect>();

        [Header("Tags")]
        [Tooltip("Free text to classify the spell (\"Projectile\", \"Fire\"...). " +
                 "Upgrades and enemies can react to tags.")]
        [SerializeField] private List<string> tags = new List<string>();

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public string Description => description;
        public Sprite Icon => icon;
        public Color Color => color;
        public float ManaCost => manaCost;
        public float Cooldown => cooldown;
        public bool RepeatWhileHeld => repeatWhileHeld;
        public SpellCastMode CastMode => castMode;
        public float ManaPerSecond => manaPerSecond;
        public float MaxChannelDuration => maxChannelDuration;
        /// <summary>True when the spell actually channels (channeled mode and a delivery that supports it).</summary>
        public bool IsChanneled => castMode == SpellCastMode.Channeled && delivery != null && delivery.SupportsChannel;
        public SpellDelivery Delivery => delivery;
        public IReadOnlyList<SpellEffect> Effects => effects;
        public IReadOnlyList<string> Tags => tags;

        /// <summary>Case-insensitive.</summary>
        public bool HasTag(string tag)
        {
            for (int i = 0; i < tags.Count; i++)
            {
                if (string.Equals(tags[i], tag, System.StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public void ApplyEffects(in SpellHitContext hit)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i] != null) effects[i].Apply(hit);
            }
        }
    }
}
