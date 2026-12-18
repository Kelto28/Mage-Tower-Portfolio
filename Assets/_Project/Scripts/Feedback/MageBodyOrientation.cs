using MageTower.Abilities;
using MageTower.Player;
using MageTower.Spells;
using UnityEngine;

namespace MageTower.Feedback
{
    // Visual-only orientation of the mage model. While aiming (casting, channeling, shield up and a
    // moment after) the legs follow the movement and the chest twists toward the camera; moving
    // away from the camera the legs face it and the run plays backwards. It also leans the model
    // into acceleration. It turns the "Visual" object and two spine bones, never the player root,
    // so the instant turn SpellCaster gives the root on a cast never shows.
    [DefaultExecutionOrder(100)]
    public sealed class MageBodyOrientation : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The object that holds the model (\"Visual\"). It's rotated in world space every frame.")]
        [SerializeField] private Transform visualRoot;
        [Tooltip("The model's Animator, used to find the spine bones. Empty = searched in children.")]
        [SerializeField] private Animator animator;
        [Tooltip("Lower spine bone; takes part of the twist. Empty = the bone named \"Spine\".")]
        [SerializeField] private Transform spineBone;
        [Tooltip("Chest bone; takes the rest of the twist and the aim pitch. Empty = the bone named \"Chest\".")]
        [SerializeField] private Transform chestBone;
        [Tooltip("Empty = searched in parents.")]
        [SerializeField] private MageMotor motor;
        [Tooltip("Empty = searched in parents.")]
        [SerializeField] private SpellCaster caster;
        [Tooltip("Empty = searched in parents.")]
        [SerializeField] private SpellShield shield;
        [Tooltip("Camera the torso aims with. Empty = Camera.main.")]
        [SerializeField] private Transform cameraTransform;

        [Header("Aiming")]
        [Tooltip("Keep aiming this long after the last cast (s), so a burst of shots doesn't make the body swing back and forth.")]
        [SerializeField, Min(0f)] private float aimHoldTime = 1f;
        [Tooltip("Time to blend the torso toward the camera when aiming starts (s).")]
        [SerializeField, Min(0.001f)] private float aimBlendIn = 0.1f;
        [Tooltip("Time to blend the torso back when aiming ends (s).")]
        [SerializeField, Min(0.001f)] private float aimBlendOut = 0.3f;
        [Tooltip("Most the legs can point away from the aim while moving (degrees). Beyond it the chest twist covers the rest.")]
        [SerializeField, Range(0f, 120f)] private float maxLegOffset = 70f;
        [Tooltip("Movement this far from the aim (degrees) switches to backpedaling: legs toward the camera, run played backwards.")]
        [SerializeField, Range(90f, 180f)] private float backpedalAngle = 115f;
        [Tooltip("Most the chest can twist from the legs (degrees).")]
        [SerializeField, Range(0f, 150f)] private float maxTwist = 100f;
        [Tooltip("Share of the twist taken by the lower spine; the chest takes the rest.")]
        [SerializeField, Range(0f, 1f)] private float spineTwistShare = 0.35f;
        [Tooltip("How much of the camera's up/down angle the chest follows.")]
        [SerializeField, Range(0f, 1f)] private float pitchFollow = 0.6f;
        [Tooltip("Most the chest bends up or down with the camera (degrees).")]
        [SerializeField, Range(0f, 60f)] private float maxPitch = 30f;

        [Header("Turning")]
        [Tooltip("Smoothing for the model's turn (s). Hides instant turns of the player root.")]
        [SerializeField, Min(0f)] private float turnSmoothTime = 0.08f;
        [Tooltip("Standing still while aiming, the feet turn to the aim once the twist passes this (degrees).")]
        [SerializeField, Range(0f, 120f)] private float idleTurnThreshold = 60f;
        [Tooltip("Below this speed (m/s) the mage counts as standing still.")]
        [SerializeField, Min(0f)] private float movingSpeed = 0.4f;

        [Header("Lean")]
        [Tooltip("Lean per m/s² of acceleration (degrees). Forward when speeding up, back when braking, inward in turns.")]
        [SerializeField, Min(0f)] private float leanPerAcceleration = 0.15f;
        [Tooltip("Most the model leans (degrees).")]
        [SerializeField, Range(0f, 30f)] private float maxLean = 9f;
        [Tooltip("Smoothing for the lean (s).")]
        [SerializeField, Min(0.001f)] private float leanSmoothTime = 0.12f;

        private float yaw;
        private float yawVelocity;
        private float aimWeight;
        private float aimTimer;
        private float pitchLean;
        private float rollLean;
        private Vector3 lastVelocity;
        private bool initialized;

        public bool IsAiming => aimWeight > 0f;
        public bool IsBackpedaling { get; private set; }

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (motor == null) motor = GetComponentInParent<MageMotor>();
            if (caster == null) caster = GetComponentInParent<SpellCaster>();
            if (shield == null) shield = GetComponentInParent<SpellShield>();
            if (visualRoot == null && animator != null) visualRoot = animator.transform.parent;
            if (animator != null)
            {
                if (spineBone == null) spineBone = FindBone(animator.transform, "Spine");
                if (chestBone == null) chestBone = FindBone(animator.transform, "Chest");
            }
        }

        private void OnEnable()
        {
            if (caster != null) caster.SpellCast += OnSpellCast;
        }

        private void OnDisable()
        {
            if (caster != null) caster.SpellCast -= OnSpellCast;
        }

        private void LateUpdate()
        {
            if (visualRoot == null || motor == null) return;
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;

            float dt = Time.deltaTime;
            float rootYaw = motor.transform.eulerAngles.y;
            if (!initialized)
            {
                yaw = rootYaw;
                lastVelocity = motor.HorizontalVelocity;
                initialized = true;
            }

            bool aiming = UpdateAimState(dt);
            Vector3 aimForward = cameraTransform != null ? cameraTransform.forward : motor.transform.forward;
            float aimYaw = Mathf.Atan2(aimForward.x, aimForward.z) * Mathf.Rad2Deg;

            float targetYaw = aiming || aimWeight > 0f ? AimingLegYaw(aimYaw, rootYaw) : rootYaw;
            if (!aiming && aimWeight <= 0f) IsBackpedaling = false;
            yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVelocity, turnSmoothTime, Mathf.Infinity, dt);

            UpdateLean(dt);
            visualRoot.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitchLean, 0f, -rollLean);

            if (aimWeight > 0f) ApplyTorsoAim(aimForward, aimYaw);
        }

        private bool UpdateAimState(float dt)
        {
            aimTimer = Mathf.Max(0f, aimTimer - dt);
            bool aiming = aimTimer > 0f
                          || (caster != null && caster.IsChanneling)
                          || (shield != null && shield.IsRaised);
            float speed = aiming ? 1f / aimBlendIn : 1f / aimBlendOut;
            aimWeight = Mathf.MoveTowards(aimWeight, aiming ? 1f : 0f, speed * dt);
            return aiming;
        }

        private float AimingLegYaw(float aimYaw, float rootYaw)
        {
            Vector3 velocity = motor.HorizontalVelocity;
            if (velocity.magnitude < movingSpeed || motor.IsUnderExternalControl)
            {
                IsBackpedaling = false;
                // Standing: keep the feet until the twist gets too big, then turn them to the aim.
                return Mathf.Abs(Mathf.DeltaAngle(yaw, aimYaw)) > idleTurnThreshold ? aimYaw : yaw;
            }

            float moveYaw = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
            float offset = Mathf.DeltaAngle(aimYaw, moveYaw);
            // Hysteresis so a diagonal doesn't flicker between running and backpedaling.
            float threshold = IsBackpedaling ? backpedalAngle - 20f : backpedalAngle;
            IsBackpedaling = Mathf.Abs(offset) > threshold;
            if (IsBackpedaling) offset = Mathf.DeltaAngle(aimYaw, moveYaw + 180f);
            return aimYaw + Mathf.Clamp(offset, -maxLegOffset, maxLegOffset);
        }

        private void UpdateLean(float dt)
        {
            Vector3 velocity = motor.HorizontalVelocity;
            Vector3 acceleration = dt > 0f ? (velocity - lastVelocity) / dt : Vector3.zero;
            lastVelocity = velocity;

            float targetPitch = 0f;
            float targetRoll = 0f;
            if (motor.IsGrounded && !motor.IsUnderExternalControl)
            {
                Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
                Vector3 local = Quaternion.Inverse(facing) * acceleration;
                targetPitch = Mathf.Clamp(local.z * leanPerAcceleration, -maxLean, maxLean);
                targetRoll = Mathf.Clamp(local.x * leanPerAcceleration, -maxLean, maxLean);
            }

            float k = 1f - Mathf.Exp(-dt / leanSmoothTime);
            pitchLean = Mathf.Lerp(pitchLean, targetPitch, k);
            rollLean = Mathf.Lerp(rollLean, targetRoll, k);
        }

        // Runs after the Animator has posed the bones, on top of whatever the clips (and the
        // casting layer) set.
        private void ApplyTorsoAim(Vector3 aimForward, float aimYaw)
        {
            float twist = Mathf.Clamp(Mathf.DeltaAngle(yaw, aimYaw), -maxTwist, maxTwist) * aimWeight;
            float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(aimForward.y, -1f, 1f)) * Mathf.Rad2Deg * pitchFollow,
                -maxPitch, maxPitch) * aimWeight;

            if (spineBone != null)
            {
                spineBone.rotation = Quaternion.AngleAxis(twist * spineTwistShare, Vector3.up) * spineBone.rotation;
            }

            if (chestBone != null)
            {
                float chestTwist = spineBone != null ? twist * (1f - spineTwistShare) : twist;
                Vector3 right = Quaternion.Euler(0f, aimYaw, 0f) * Vector3.right;
                chestBone.rotation = Quaternion.AngleAxis(pitch, right)
                                     * Quaternion.AngleAxis(chestTwist, Vector3.up)
                                     * chestBone.rotation;
            }
        }

        private void OnSpellCast(SpellCastContext context) => aimTimer = aimHoldTime;

        private static Transform FindBone(Transform root, string boneName)
        {
            if (root.name == boneName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindBone(root.GetChild(i), boneName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
