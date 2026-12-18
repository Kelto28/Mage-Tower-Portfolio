using MageTower.Spells;
using UnityEngine;

namespace MageTower.Enemies
{
    // Casts spell assets for an enemy: no mana, no input, no camera. The enemy decides when;
    // this works out from where and toward where.
    public sealed class EnemySpellCaster : MonoBehaviour
    {
        [Header("Spell")]
        [Tooltip("Spell fired on every attack.")]
        [SerializeField] private SpellDefinition spell;
        [Tooltip("Multiplies the spell's damage (tune difficulty per enemy without new assets).")]
        [Min(0f)]
        [SerializeField] private float damageMultiplier = 1f;
        [Tooltip("Multiplies the projectile speed. Slower shots are easier to dodge.")]
        [Min(0.05f)]
        [SerializeField] private float speedMultiplier = 1f;

        [Header("Aim")]
        [Tooltip("Where the spell comes out (the gem on the staff). Empty = this object.")]
        [SerializeField] private Transform castOrigin;
        [Tooltip("Random error per shot (degrees). 0 = perfect aim.")]
        [Range(0f, 15f)]
        [SerializeField] private float inaccuracy = 2f;
        [Tooltip("How much it leads a moving target. 0 = shoots where the target is, 1 = where it will be.")]
        [Range(0f, 1f)]
        [SerializeField] private float leadFactor = 0.3f;

        public SpellDefinition Spell => spell;
        public Transform CastOrigin => castOrigin != null ? castOrigin : transform;

        public event System.Action<SpellCastContext> Cast;

        public void SetSpell(SpellDefinition value) => spell = value;

        public bool CanCast => spell != null && spell.Delivery != null;

        /// <param name="targetVelocity">Used to lead the shot (m/s).</param>
        public bool CastAt(Vector3 aimPoint, Vector3 targetVelocity)
        {
            if (!CanCast) return false;

            Vector3 origin = CastOrigin.position;
            Vector3 predicted = aimPoint + targetVelocity * (leadFactor * EstimateFlightTime(origin, aimPoint));
            Vector3 toTarget = predicted - origin;
            if (toTarget.sqrMagnitude < 0.0001f) return false;

            Vector3 direction = toTarget.normalized;
            if (inaccuracy > 0f)
            {
                direction = Quaternion.AngleAxis(Random.Range(-inaccuracy, inaccuracy), Vector3.up) *
                            Quaternion.AngleAxis(Random.Range(-inaccuracy, inaccuracy) * 0.5f,
                                Vector3.Cross(direction, Vector3.up).normalized) * direction;
            }

            SpellStats stats = SpellStats.Default;
            stats.DamageMultiplier = damageMultiplier;
            stats.SpeedMultiplier = speedMultiplier;

            var context = new SpellCastContext(null, transform, spell, origin, direction, predicted, stats);
            if (!spell.Delivery.CanCast(context)) return false;

            spell.Delivery.Cast(context);
            Cast?.Invoke(context);
            return true;
        }

        private float EstimateFlightTime(Vector3 origin, Vector3 target)
        {
            if (spell.Delivery is ProjectileDelivery projectile && projectile.Speed > 0f)
            {
                return Vector3.Distance(origin, target) / (projectile.Speed * speedMultiplier);
            }
            return 0f;
        }
    }
}
