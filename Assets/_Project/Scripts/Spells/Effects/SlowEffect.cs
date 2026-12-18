using MageTower.Gameplay;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Spells
{
    // Slows what was hit through its MovementStatus, optionally rooting it first (freeze) and
    // showing chains while it lasts. Only things that move read the status; on a training dummy
    // it shows as a tint.
    [CreateAssetMenu(fileName = "SlowEffect", menuName = "Mage Tower/Spells/Effect: Slow", order = 24)]
    public sealed class SlowEffect : SpellEffect
    {
        [Header("Slow")]
        [Tooltip("Seconds the target can't move at all before the slow (0 = no root).")]
        [Min(0f)]
        [SerializeField] private float rootDuration;
        [Tooltip("Share of speed lost (0.5 = half speed).")]
        [Range(0f, 1f)]
        [SerializeField] private float slowFraction = 0.5f;
        [Tooltip("Seconds of slow after the root.")]
        [Min(0f)]
        [SerializeField] private float slowDuration = 2.5f;
        [Tooltip("Tint on the target while it lasts.")]
        [SerializeField] private Color tint = new Color(0.7f, 0.5f, 1f);

        [Header("Visual")]
        [Tooltip("Draw chains from the target to the ground while it lasts.")]
        [SerializeField] private bool showChains;
        [Tooltip("Material for the chains. Empty = a plain unlit one.")]
        [SerializeField] private Material chainMaterial;

        public float RootDuration => rootDuration;
        public float SlowFraction => slowFraction;
        public float SlowDuration => slowDuration;

        public override void Apply(in SpellHitContext hit)
        {
            if (hit.Collider == null) return;

            Component owner = FindOwner(hit.Collider);
            if (owner == null) return;
            if (ShouldSkip(hit.Cast, owner.transform)) return;

            MovementStatus status = MovementStatus.For(owner);
            // Two entries: the root ends first and the slow carries on after it.
            if (rootDuration > 0f) status.ApplySlow((this, "root"), 1f, rootDuration, tint);
            if (slowDuration > 0f) status.ApplySlow(this, slowFraction, rootDuration + slowDuration, tint);

            if (showChains) ChainsVisual.Attach(owner.gameObject, rootDuration + slowDuration, tint, chainMaterial);
        }

        // The object that would move: the entity's root, or the rigidbody.
        private static Component FindOwner(Collider collider)
        {
            if (collider.GetComponentInParent<IDamageable>() is Component entity) return entity;
            return collider.attachedRigidbody;
        }
    }
}
