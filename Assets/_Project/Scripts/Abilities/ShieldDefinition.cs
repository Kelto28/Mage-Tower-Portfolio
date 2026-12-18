using UnityEngine;

namespace MageTower.Abilities
{
    /// <summary>
    /// Tuning for a <see cref="SpellShield"/>. Kept as an asset so different shields (and, later,
    /// crafted ones with per-element blocking) are just different assets.
    /// </summary>
    [CreateAssetMenu(fileName = "Escudo", menuName = "Mage Tower/Shield", order = 30)]
    public sealed class ShieldDefinition : ScriptableObject
    {
        [Header("Display")]
        [SerializeField] private string displayName = "Escudo arcano";
        [SerializeField] private Color color = new Color(0.55f, 0.75f, 1f);

        [Header("Shape")]
        [Tooltip("Dome radius around the mage's chest (m).")]
        [Min(0.3f)]
        [SerializeField] private float radius = 1.3f;
        [Tooltip("Width of the dome in degrees, centered on where the camera aims.")]
        [Range(30f, 360f)]
        [SerializeField] private float arcAngle = 120f;

        [Header("Movement")]
        [Tooltip("How much slower the mage moves while the shield is up (0.4 = 40 % slower).")]
        [Range(0f, 1f)]
        [SerializeField] private float moveSlow = 0.4f;

        [Header("Mana")]
        [Tooltip("Mana spent to raise the shield.")]
        [Min(0f)]
        [SerializeField] private float raiseManaCost = 5f;
        [Tooltip("Mana per second while the shield is up.")]
        [Min(0f)]
        [SerializeField] private float manaPerSecond = 8f;

        [Header("Durability")]
        [Tooltip("Damage the shield soaks before it breaks.")]
        [Min(1f)]
        [SerializeField] private float maxHealth = 60f;
        [Tooltip("Seconds without being hit before the shield starts to recover.")]
        [Min(0f)]
        [SerializeField] private float regenDelay = 2f;
        [Tooltip("Shield health recovered per second, raised or not.")]
        [Min(0f)]
        [SerializeField] private float regenPerSecond = 30f;
        [Tooltip("Share of each blocked hit's damage the shield takes (1 = all of it).")]
        [Min(0f)]
        [SerializeField] private float damageTakenMultiplier = 1f;

        [Header("Timing")]
        [Tooltip("Wait after lowering the shield before it can go up again (s).")]
        [Min(0f)]
        [SerializeField] private float lowerCooldown = 0.5f;
        [Tooltip("Wait after the shield breaks (s).")]
        [Min(0f)]
        [SerializeField] private float breakCooldown = 3f;
        [Tooltip("Shield health it comes back with after breaking (share of max).")]
        [Range(0f, 1f)]
        [SerializeField] private float healthAfterBreak = 0.5f;

        [Header("Perfect parry")]
        [Tooltip("A projectile that hits within this many seconds of raising the shield is sent back for free.")]
        [Min(0f)]
        [SerializeField] private float parryWindow = 0.2f;
        [Tooltip("Damage multiplier of a parried projectile.")]
        [Min(0f)]
        [SerializeField] private float parryDamageMultiplier = 1.5f;
        [Tooltip("Speed multiplier of a parried projectile.")]
        [Min(0.1f)]
        [SerializeField] private float parrySpeedMultiplier = 1.3f;
        [Tooltip("Brief slow motion on a parry (real seconds). 0 = none.")]
        [Min(0f)]
        [SerializeField] private float parryHitStopDuration = 0.08f;
        [Tooltip("Time scale during the parry slow motion.")]
        [Range(0.01f, 1f)]
        [SerializeField] private float parryHitStopTimeScale = 0.15f;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public Color Color => color;
        public float Radius => radius;
        public float ArcAngle => arcAngle;
        public float MoveSlow => moveSlow;
        public float RaiseManaCost => raiseManaCost;
        public float ManaPerSecond => manaPerSecond;
        public float MaxHealth => maxHealth;
        public float RegenDelay => regenDelay;
        public float RegenPerSecond => regenPerSecond;
        public float DamageTakenMultiplier => damageTakenMultiplier;
        public float LowerCooldown => lowerCooldown;
        public float BreakCooldown => breakCooldown;
        public float HealthAfterBreak => healthAfterBreak;
        public float ParryWindow => parryWindow;
        public float ParryDamageMultiplier => parryDamageMultiplier;
        public float ParrySpeedMultiplier => parrySpeedMultiplier;
        public float ParryHitStopDuration => parryHitStopDuration;
        public float ParryHitStopTimeScale => parryHitStopTimeScale;
    }
}
