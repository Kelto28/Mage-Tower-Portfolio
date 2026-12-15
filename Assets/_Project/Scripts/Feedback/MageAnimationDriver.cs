using MageTower.Player;
using UnityEngine;

namespace MageTower.Feedback
{
    // Feeds Speed (0 idle .. 1 top speed) and Grounded from MageMotor into the Animator.
    public sealed class MageAnimationDriver : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The model's Animator. Empty = searched in children.")]
        [SerializeField] private Animator animator;
        [Tooltip("The mage's motor. Empty = searched in parents.")]
        [SerializeField] private MageMotor motor;

        [Header("Tuning")]
        [Tooltip("Damping for the Speed parameter (seconds). Avoids snapping between idle and run.")]
        [SerializeField, Min(0f)] private float speedDampTime = 0.08f;
        [Tooltip("Time off the ground before switching to the air pose. Avoids flicker on steps and ramps.")]
        [SerializeField, Min(0f)] private float groundedGraceTime = 0.08f;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");

        private float airTime;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (motor == null) motor = GetComponentInParent<MageMotor>();
        }

        private void Update()
        {
            if (animator == null || motor == null || animator.runtimeAnimatorController == null) return;

            // The motor isn't grounded during a blink; without this every blink would play the jump pose.
            bool grounded = motor.IsGrounded || motor.IsUnderExternalControl;
            airTime = grounded ? 0f : airTime + Time.deltaTime;
            bool showGrounded = airTime <= groundedGraceTime && (grounded || motor.VerticalVelocity <= 0.5f);

            float maxSpeed = Mathf.Max(0.01f, motor.MoveSpeed);
            float speed = Mathf.Clamp01(motor.HorizontalVelocity.magnitude / maxSpeed);

            animator.SetFloat(SpeedId, speed, speedDampTime, Time.deltaTime);
            animator.SetBool(GroundedId, showGrounded);
        }
    }
}
