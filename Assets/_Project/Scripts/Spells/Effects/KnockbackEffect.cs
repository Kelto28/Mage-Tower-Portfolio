using UnityEngine;

namespace MageTower.Spells
{
    // Pushes whatever was hit along the spell's direction (needs a non-kinematic Rigidbody).
    [CreateAssetMenu(fileName = "KnockbackEffect", menuName = "Mage Tower/Spells/Effect: Knockback", order = 21)]
    public sealed class KnockbackEffect : SpellEffect
    {
        [Tooltip("Impulse applied (N·s). A 1 kg cube leaves at this speed in m/s.")]
        [Min(0f)]
        [SerializeField] private float impulse = 6f;
        [Tooltip("Share of the impulse that goes upward (0 = only along the spell direction).")]
        [Range(0f, 1f)]
        [SerializeField] private float upwardBias = 0.2f;

        public override void Apply(in SpellHitContext hit)
        {
            Rigidbody body = hit.Body;
            if (body == null || body.isKinematic) return;
            if (ShouldSkip(hit.Cast, body.transform)) return;

            Vector3 direction = Vector3.Lerp(hit.Direction, Vector3.up, upwardBias).normalized;
            body.AddForceAtPosition(direction * (impulse * hit.Stats.ForceMultiplier), hit.Point, ForceMode.Impulse);
        }
    }
}
