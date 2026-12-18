using System.Collections.Generic;
using MageTower.Player;
using MageTower.Spells;
using UnityEngine;

namespace MageTower.Feedback
{
    // Feeds MageMotor and SpellCaster state into the model's Animator (read-only). Parameters the
    // controller doesn't have are skipped, so older controllers keep working.
    public sealed class MageAnimationDriver : MonoBehaviour
    {
        // Ground speeds the Walk and Run clips are built for (WALK_SPEED / RUN_SPEED in
        // Tools/Blender/build_mage.py): at these speeds the planted foot doesn't skate.
        public const float WalkClipSpeed = 1.2f;
        public const float RunClipSpeed = 4.5f;

        public const string CastingLayerName = "Casting";

        [Header("References")]
        [Tooltip("The model's Animator. Empty = searched in children.")]
        [SerializeField] private Animator animator;
        [Tooltip("The mage's motor. Empty = searched in parents.")]
        [SerializeField] private MageMotor motor;
        [Tooltip("The mage's spell caster, for the cast and channel poses. Empty = searched in parents.")]
        [SerializeField] private SpellCaster caster;
        [Tooltip("Tells when the mage backpedals (run played backwards). Empty = searched on this object and its parents.")]
        [SerializeField] private MageBodyOrientation bodyOrientation;

        [Header("Locomotion")]
        [Tooltip("Damping for the speed parameters (seconds). Smooths starts and stops between idle, walk and run.")]
        [SerializeField, Min(0f)] private float speedDampTime = 0.1f;
        [Tooltip("Above the Run clip's speed the clip plays faster, up to this rate, so the feet keep up with the ground.")]
        [SerializeField, Min(1f)] private float maxRunPlaybackRate = 1.35f;

        [Header("Air")]
        [Tooltip("Time off the ground before switching to the air pose. Avoids flicker on steps and ramps.")]
        [SerializeField, Min(0f)] private float groundedGraceTime = 0.08f;
        [Tooltip("Damping for the vertical speed that blends the rising and falling poses (seconds).")]
        [SerializeField, Min(0f)] private float verticalSpeedDampTime = 0.06f;

        [Header("Casting")]
        [Tooltip("How long the upper-body layer stays on after an instant cast (s). About the Cast clip's length.")]
        [SerializeField, Min(0f)] private float castHoldTime = 0.4f;
        [Tooltip("Time to blend the upper-body layer in (s).")]
        [SerializeField, Min(0.001f)] private float castBlendIn = 0.05f;
        [Tooltip("Time to blend the upper-body layer back out to the locomotion arms (s).")]
        [SerializeField, Min(0.001f)] private float castBlendOut = 0.2f;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int MoveSpeedId = Animator.StringToHash("MoveSpeed");
        private static readonly int LocomotionRateId = Animator.StringToHash("LocomotionRate");
        private static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");
        private static readonly int CastId = Animator.StringToHash("Cast");
        private static readonly int ChannelingId = Animator.StringToHash("Channeling");

        private readonly HashSet<int> parameters = new HashSet<int>();
        private RuntimeAnimatorController cachedController;
        private int castingLayer = -1;
        private float castingWeight;
        private float castTimer;
        private float airTime;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (motor == null) motor = GetComponentInParent<MageMotor>();
            if (caster == null) caster = GetComponentInParent<SpellCaster>();
            if (bodyOrientation == null) bodyOrientation = GetComponentInParent<MageBodyOrientation>();
        }

        private void OnEnable()
        {
            if (caster == null) return;
            caster.SpellCast += OnSpellCast;
            caster.ChannelStarted += OnChannelStarted;
            caster.ChannelEnded += OnChannelEnded;
        }

        private void OnDisable()
        {
            if (caster == null) return;
            caster.SpellCast -= OnSpellCast;
            caster.ChannelStarted -= OnChannelStarted;
            caster.ChannelEnded -= OnChannelEnded;
        }

        private void Update()
        {
            if (animator == null || motor == null || animator.runtimeAnimatorController == null) return;
            if (cachedController != animator.runtimeAnimatorController) CacheParameters();

            float dt = Time.deltaTime;

            // The motor isn't grounded during a blink; without this every blink would play the jump pose.
            bool grounded = motor.IsGrounded || motor.IsUnderExternalControl;
            airTime = grounded ? 0f : airTime + dt;
            bool showGrounded = airTime <= groundedGraceTime && (grounded || motor.VerticalVelocity <= 0.5f);

            float horizontalSpeed = motor.HorizontalVelocity.magnitude;
            float maxSpeed = Mathf.Max(0.01f, motor.MoveSpeed);
            float rate = Mathf.Clamp(horizontalSpeed / RunClipSpeed, 1f, maxRunPlaybackRate);
            // Moving away from the camera while aiming: the same gait played backwards.
            if (bodyOrientation != null && bodyOrientation.IsBackpedaling) rate = -rate;

            SetFloat(SpeedId, Mathf.Clamp01(horizontalSpeed / maxSpeed), speedDampTime, dt);
            SetFloat(MoveSpeedId, horizontalSpeed, speedDampTime, dt);
            // Not damped: damping would freeze the legs for a moment when the sign flips.
            if (parameters.Contains(LocomotionRateId)) animator.SetFloat(LocomotionRateId, rate);
            SetFloat(VerticalSpeedId, grounded ? 0f : motor.VerticalVelocity, verticalSpeedDampTime, dt);
            if (parameters.Contains(GroundedId)) animator.SetBool(GroundedId, showGrounded);

            UpdateCastingLayer(dt);
        }

        private void UpdateCastingLayer(float dt)
        {
            if (castingLayer < 0) return;

            castTimer = Mathf.Max(0f, castTimer - dt);
            bool casting = castTimer > 0f || (caster != null && caster.IsChanneling);
            float speed = casting ? 1f / castBlendIn : 1f / castBlendOut;
            castingWeight = Mathf.MoveTowards(castingWeight, casting ? 1f : 0f, speed * dt);
            animator.SetLayerWeight(castingLayer, castingWeight);
        }

        private void OnSpellCast(SpellCastContext context)
        {
            // A channel also raises SpellCast; it holds the Channel pose instead.
            if (caster != null && caster.IsChanneling) return;
            castTimer = castHoldTime;
            if (animator != null && parameters.Contains(CastId)) animator.SetTrigger(CastId);
        }

        private void OnChannelStarted(SpellCastContext context)
        {
            if (animator != null && parameters.Contains(ChannelingId)) animator.SetBool(ChannelingId, true);
        }

        private void OnChannelEnded(SpellDefinition spell)
        {
            if (animator != null && parameters.Contains(ChannelingId)) animator.SetBool(ChannelingId, false);
        }

        private void CacheParameters()
        {
            cachedController = animator.runtimeAnimatorController;
            parameters.Clear();
            foreach (AnimatorControllerParameter parameter in animator.parameters) parameters.Add(parameter.nameHash);
            castingLayer = animator.GetLayerIndex(CastingLayerName);
        }

        private void SetFloat(int id, float value, float dampTime, float dt)
        {
            if (parameters.Contains(id)) animator.SetFloat(id, value, dampTime, dt);
        }
    }
}
