using MageTower.Gameplay;
using MageTower.Input;
using UnityEngine;
using UnityEngine.Serialization;

namespace MageTower.Player
{
    // CharacterController movement relative to the camera: acceleration, coyote time,
    // jump buffer and variable jump height (releasing the button cuts it short).
    // Abilities take over with BeginExternalMotion / EndExternalMotion.
    [RequireComponent(typeof(CharacterController))]
    public sealed class MageMotor : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Camera that defines forward. Empty = Camera.main.")]
        [SerializeField] private Transform cameraTransform;
        [Tooltip("Empty = the PlayerInputReader on this object.")]
        [FormerlySerializedAs("input")]
        [SerializeField] private PlayerInputReader inputReader;

        [Header("Ground movement")]
        [SerializeField] private float moveSpeed = 6f;
        [Tooltip("Acceleration toward the target speed (m/s²).")]
        [SerializeField] private float groundAcceleration = 60f;
        [Tooltip("Braking when the stick is released (m/s²).")]
        [SerializeField] private float groundDeceleration = 45f;
        [Tooltip("How fast the character turns toward its movement. Higher = faster.")]
        [SerializeField] private float turnSharpness = 14f;

        [Header("Air movement")]
        [SerializeField] private float airAcceleration = 25f;
        [SerializeField] private float airDeceleration = 6f;

        [Header("Jump")]
        [SerializeField] private float jumpHeight = 1.6f;
        [SerializeField] private float gravity = 28f;
        [Tooltip("Gravity multiplier while falling: makes the jump less floaty.")]
        [SerializeField] private float fallGravityMultiplier = 1.6f;
        [Tooltip("Gravity multiplier when jump is released while rising: allows short hops.")]
        [SerializeField] private float jumpCutGravityMultiplier = 2.4f;
        [SerializeField] private float maxFallSpeed = 35f;
        [Tooltip("Time after leaving the ground during which you can still jump.")]
        [SerializeField] private float coyoteTime = 0.12f;
        [Tooltip("Time before landing during which a jump press is remembered.")]
        [SerializeField] private float jumpBufferTime = 0.12f;
        [Tooltip("Downward speed applied on the ground to stick to ramps and steps.")]
        [SerializeField] private float groundStickSpeed = 4f;

        private CharacterController controller;
        private IPlayerInput input;
        private Vector3 horizontalVelocity;
        // Added on demand by slows and terrain; null until then.
        private MovementStatus movementStatus;
        private float verticalVelocity;
        private float lastGroundedTime = float.NegativeInfinity;
        private bool isJumping;
        private bool externalControl;
        private float gravityScale = 1f;
        private float gravityScaleTimer;

        public CharacterController Controller => controller;
        public bool IsGrounded { get; private set; }
        public bool IsUnderExternalControl => externalControl;
        public float MoveSpeed => moveSpeed;
        public float JumpHeight => jumpHeight;
        public Vector3 HorizontalVelocity => horizontalVelocity;
        public float VerticalVelocity => verticalVelocity;
        public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;
        public Vector3 GroundNormal { get; private set; } = Vector3.up;

        public event System.Action Jumped;
        // Vertical impact speed, as a positive number.
        public event System.Action<float> Landed;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (input == null) input = inputReader != null ? inputReader : GetComponent<IPlayerInput>();
        }

        // Swaps the control source (tests, AI, replays).
        public void SetInput(IPlayerInput source) => input = source;

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        private void Update()
        {
            if (externalControl) return;

            float dt = Time.deltaTime;
            UpdateGravityScale(dt);

            Vector3 desiredDirection = GetDesiredMoveDirection(out float inputMagnitude);
            UpdateHorizontalVelocity(desiredDirection, inputMagnitude, dt);
            UpdateVerticalVelocity(dt);

            Vector3 displacement = (horizontalVelocity + Vector3.up * verticalVelocity) * dt;
            CollisionFlags flags = controller.Move(displacement);
            UpdateGroundedState(flags);

            if (desiredDirection.sqrMagnitude > 0.0001f)
            {
                RotateTowards(desiredDirection, dt);
            }
        }

        // Horizontal direction relative to the camera; zero with no input.
        public Vector3 GetDesiredMoveDirection(out float magnitude)
        {
            Vector2 move = input != null ? input.Move : Vector2.zero;
            magnitude = move.magnitude;
            if (magnitude < 0.05f)
            {
                magnitude = 0f;
                return Vector3.zero;
            }

            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;
            if (cameraTransform != null)
            {
                forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
                if (forward.sqrMagnitude < 0.0001f)
                {
                    // Camera looking straight up or down: forward is useless, use up instead.
                    forward = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
                }
                forward.Normalize();
                right = Vector3.Cross(Vector3.up, forward);
            }

            return (forward * move.y + right * move.x).normalized;
        }

        private void UpdateHorizontalVelocity(Vector3 direction, float inputMagnitude, float dt)
        {
            if (movementStatus == null) TryGetComponent(out movementStatus);
            float speedMultiplier = movementStatus != null ? movementStatus.SpeedMultiplier : 1f;
            Vector3 target = direction * (moveSpeed * speedMultiplier * inputMagnitude);
            bool accelerating = target.sqrMagnitude > 0.0001f;
            float rate = IsGrounded
                ? (accelerating ? groundAcceleration : groundDeceleration)
                : (accelerating ? airAcceleration : airDeceleration);

            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, target, rate * dt);

            // Slowed on the ground (difficult terrain, chains): the cap applies at once, not after decelerating.
            if (speedMultiplier < 1f && IsGrounded)
            {
                horizontalVelocity = Vector3.ClampMagnitude(horizontalVelocity, moveSpeed * speedMultiplier);
            }
        }

        private void UpdateVerticalVelocity(float dt)
        {
            bool canUseCoyote = Time.time - lastGroundedTime <= coyoteTime;
            if (!isJumping && (IsGrounded || canUseCoyote) && input != null && input.TryConsumeJump(jumpBufferTime))
            {
                verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);
                isJumping = true;
                IsGrounded = false;
                lastGroundedTime = float.NegativeInfinity;
                Jumped?.Invoke();
                return;
            }

            if (IsGrounded && verticalVelocity <= 0f)
            {
                verticalVelocity = -groundStickSpeed;
                return;
            }

            float multiplier = 1f;
            if (verticalVelocity < 0f)
            {
                multiplier = fallGravityMultiplier;
            }
            else if (isJumping && (input == null || !input.JumpHeld))
            {
                multiplier = jumpCutGravityMultiplier;
            }

            verticalVelocity -= gravity * multiplier * gravityScale * dt;
            verticalVelocity = Mathf.Max(verticalVelocity, -maxFallSpeed);
        }

        private void UpdateGroundedState(CollisionFlags flags)
        {
            bool wasGrounded = IsGrounded;
            float impactSpeed = -verticalVelocity;

            IsGrounded = controller.isGrounded || (flags & CollisionFlags.Below) != 0;

            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            {
                // Bumped the ceiling.
                verticalVelocity = 0f;
            }

            if (IsGrounded)
            {
                lastGroundedTime = Time.time;
                isJumping = false;
                UpdateGroundNormal();
                if (!wasGrounded)
                {
                    Landed?.Invoke(Mathf.Max(0f, impactSpeed));
                }
            }
            else
            {
                GroundNormal = Vector3.up;
            }
        }

        private void UpdateGroundNormal()
        {
            Vector3 origin = transform.position + controller.center;
            float castDistance = controller.height * 0.5f + controller.skinWidth + 0.3f - controller.radius;
            if (Physics.SphereCast(origin, controller.radius * 0.9f, Vector3.down, out RaycastHit hit,
                    castDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                GroundNormal = hit.normal;
            }
            else
            {
                GroundNormal = Vector3.up;
            }
        }

        private void RotateTowards(Vector3 direction, float dt)
        {
            Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
            float t = 1f - Mathf.Exp(-turnSharpness * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, t);
        }

        private void UpdateGravityScale(float dt)
        {
            if (gravityScaleTimer > 0f)
            {
                gravityScaleTimer -= dt;
                if (gravityScaleTimer <= 0f) gravityScale = 1f;
            }
        }

        // Ability API

        // Stops applying input and gravity and turns off the CharacterController so the
        // transform can be moved by hand.
        public void BeginExternalMotion()
        {
            externalControl = true;
            controller.enabled = false;
        }

        // Only during external control.
        public void SetExternalPosition(Vector3 position)
        {
            transform.position = position;
        }

        public void EndExternalMotion(Vector3 exitHorizontalVelocity, float exitVerticalVelocity)
        {
            controller.enabled = true;
            externalControl = false;
            horizontalVelocity = exitHorizontalVelocity;
            verticalVelocity = exitVerticalVelocity;
            isJumping = false;

            // Check the ground right away, otherwise there's one frame in the air.
            CollisionFlags flags = controller.Move(Vector3.down * 0.01f);
            UpdateGroundedState(flags);
        }

        // For respawns, doors, etc. Stops all movement dead.
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            controller.enabled = true;

            externalControl = false;
            horizontalVelocity = Vector3.zero;
            verticalVelocity = 0f;
            isJumping = false;
            gravityScale = 1f;
            gravityScaleTimer = 0f;
            lastGroundedTime = float.NegativeInfinity;
            IsGrounded = false;
        }

        public void SetMoveSpeed(float speed) => moveSpeed = Mathf.Max(0f, speed);

        public void SetJumpHeight(float height) => jumpHeight = Mathf.Max(0f, height);

        public void FaceDirection(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        // Used by the blink to float for a moment after an air blink.
        public void SetTemporaryGravityScale(float scale, float duration)
        {
            gravityScale = scale;
            gravityScaleTimer = duration;
        }
    }
}
