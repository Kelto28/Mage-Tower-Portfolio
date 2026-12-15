using System;
using MageTower.Input;
using MageTower.Player;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Abilities
{
    // Handed to the camera and the effects.
    public readonly struct BlinkInfo
    {
        public readonly Vector3 From;
        public readonly Vector3 To;
        public readonly Vector3 Direction;
        public readonly float Duration;

        public BlinkInfo(Vector3 from, Vector3 to, Vector3 direction, float duration)
        {
            From = from;
            To = to;
            Direction = direction;
            Duration = duration;
        }

        public float Distance => Vector3.Distance(From, To);
    }

    // Short-range blink: fires instantly, covers the distance in ~0.1 s (hidden, with a trail)
    // and keeps momentum on arrival.
    //
    // The destination comes from a CapsuleCast the size of the CharacterController: it stops
    // short of walls, climbs low edges (ledge assist) and, when starting grounded, snaps to
    // the ground to follow ramps and steps.
    [RequireComponent(typeof(MageMotor))]
    public sealed class BlinkAbility : MonoBehaviour
    {
        [Header("Travel")]
        [Tooltip("Max blink distance in meters.")]
        [SerializeField] private float distance = 6f;
        [Tooltip("Travel time. 0 = instant. 0.08 to 0.12 feels fast but readable.")]
        [SerializeField] private float travelDuration = 0.1f;
        [Tooltip("Below this distance the blink doesn't happen (and costs no charge).")]
        [SerializeField] private float minimumDistance = 0.5f;
        [Tooltip("Layers that block the blink.")]
        [SerializeField] private LayerMask obstacleMask = ~0;
        [Tooltip("Gap kept from walls.")]
        [SerializeField] private float wallClearance = 0.05f;

        [Header("Ground and ledges")]
        [Tooltip("When starting grounded, look this far below the destination for ground to snap to.")]
        [SerializeField] private float groundSnapDistance = 1.2f;
        [Tooltip("Highest edge the blink climbs on its own.")]
        [SerializeField] private float ledgeAssistHeight = 1.1f;
        [Tooltip("In the air, aiming the camera up or down tilts the blink up to this many degrees.")]
        [SerializeField] private float maxAirPitch = 25f;
        [Tooltip("Camera degrees below horizontal that count as neutral for an air blink.")]
        [SerializeField] private float airPitchNeutralAngle = 12f;

        [Header("Charges")]
        [SerializeField] private int maxCharges = 2;
        [Tooltip("Seconds to recover one charge.")]
        [SerializeField] private float rechargeTime = 1.2f;
        [Tooltip("Minimum time between two blinks.")]
        [SerializeField] private float minimumInterval = 0.18f;
        [Tooltip("A blink press slightly before it's available is remembered for this long.")]
        [SerializeField] private float inputBufferTime = 0.12f;

        [Header("Cost")]
        [Tooltip("Mana per blink (if the character has a Mana component). 0 = free.")]
        [SerializeField] private float manaCost = 10f;

        [Header("Exit")]
        [Tooltip("Horizontal speed on exit, as a fraction of run speed.")]
        [SerializeField] private float exitSpeedFactor = 1.1f;
        [Tooltip("After an air blink, gravity drops for a moment so the mage hangs briefly.")]
        [SerializeField] private float airHangGravityScale = 0.35f;
        [SerializeField] private float airHangDuration = 0.12f;

        private MageMotor motor;
        private IPlayerInput input;
        private Mana mana;
        private Transform cameraTransform;

        private int charges;
        private float rechargeTimer;
        private float lastBlinkEndTime = float.NegativeInfinity;

        private bool isBlinking;
        private float blinkTimer;
        private Vector3 blinkFrom;
        private Vector3 blinkTo;
        private Vector3 blinkDirection;
        private bool blinkUsesLedgeArc;
        private float blinkArcHeight;
        private bool startedGrounded;

        // Squared length below which a direction counts as zero.
        private const float MinDirectionSqr = 0.0001f;
        // Slack when comparing cast distances, so float noise doesn't count as a hit.
        private const float DistanceTolerance = 0.01f;
        // Step used to back off from a destination that doesn't fit.
        private const float BackoffStep = 0.2f;

        private readonly RaycastHit[] hitBuffer = new RaycastHit[16];
        private readonly Collider[] overlapBuffer = new Collider[16];

        // Before the character moves.
        public event Action<BlinkInfo> BlinkStarted;
        // With the character already at the destination.
        public event Action<BlinkInfo> BlinkEnded;
        // No charges, no mana or no room.
        public event Action BlinkFailed;

        public bool IsBlinking => isBlinking;
        public int Charges => charges;
        public int MaxCharges => maxCharges;
        public float ManaCost => manaCost;
        public float Distance => distance;
        public float RechargeTime => rechargeTime;
        // 0..1 for the charge being recovered.
        public float RechargeProgress => charges >= maxCharges ? 1f : rechargeTimer / rechargeTime;

        private void Awake()
        {
            motor = GetComponent<MageMotor>();
            input = GetComponent<IPlayerInput>();
            mana = GetComponent<Mana>();
            charges = maxCharges;
        }

        private void Start()
        {
            if (Camera.main != null) cameraTransform = Camera.main.transform;
        }

        private void Update()
        {
            UpdateRecharge(Time.deltaTime);

            if (isBlinking)
            {
                UpdateBlinkTravel(Time.deltaTime);
                return;
            }

            if (input != null && Time.time - lastBlinkEndTime >= minimumInterval && input.TryConsumeBlink(inputBufferTime))
            {
                TryBlink();
            }
        }

        private void UpdateRecharge(float dt)
        {
            if (charges >= maxCharges)
            {
                rechargeTimer = 0f;
                return;
            }

            rechargeTimer += dt;
            if (rechargeTimer >= rechargeTime)
            {
                rechargeTimer -= rechargeTime;
                charges++;
            }
        }

        public void SetDistance(float value) => distance = Mathf.Max(minimumDistance, value);

        public void SetManaCost(float value) => manaCost = Mathf.Max(0f, value);

        public void SetRechargeTime(float seconds) => rechargeTime = Mathf.Max(0.01f, seconds);

        public void SetMaxCharges(int value, bool refill = true)
        {
            maxCharges = Mathf.Max(1, value);
            charges = refill ? maxCharges : Mathf.Min(charges, maxCharges);
            rechargeTimer = 0f;
        }

        public bool TryBlink()
        {
            if (isBlinking || charges <= 0 || motor.IsUnderExternalControl)
            {
                BlinkFailed?.Invoke();
                return false;
            }

            Vector3 direction = ResolveDirection();
            if (!TryFindDestination(direction, out Vector3 destination, out bool usesLedge, out float arcHeight))
            {
                BlinkFailed?.Invoke();
                return false;
            }

            // Mana is charged last, so a blink that doesn't happen costs nothing.
            if (mana != null && manaCost > 0f && !mana.TryConsume(manaCost))
            {
                BlinkFailed?.Invoke();
                return false;
            }

            charges--;
            StartBlink(direction, destination, usesLedge, arcHeight);
            return true;
        }

        // Stick direction or, with no input, where the mage faces. In the air the camera tilts it.
        private Vector3 ResolveDirection()
        {
            Vector3 direction = motor.GetDesiredMoveDirection(out _);
            if (direction.sqrMagnitude < MinDirectionSqr)
            {
                direction = transform.forward;
                direction.y = 0f;
                direction.Normalize();
            }

            if (motor.IsGrounded)
            {
                Vector3 onSlope = Vector3.ProjectOnPlane(direction, motor.GroundNormal);
                if (onSlope.sqrMagnitude > MinDirectionSqr) direction = onSlope.normalized;
            }
            else if (cameraTransform != null && maxAirPitch > 0f)
            {
                float cameraPitch = -Mathf.Asin(Mathf.Clamp(cameraTransform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                float pitch = Mathf.Clamp((cameraPitch - airPitchNeutralAngle) * 0.5f, -maxAirPitch, maxAirPitch);
                Vector3 axis = Vector3.Cross(Vector3.up, direction);
                direction = Quaternion.AngleAxis(pitch, axis) * direction;
            }

            return direction.normalized;
        }

        private bool TryFindDestination(Vector3 direction, out Vector3 destination, out bool usesLedge, out float arcHeight)
        {
            CharacterController cc = motor.Controller;
            Vector3 origin = transform.position;
            usesLedge = false;
            arcHeight = 0f;

            float directDistance = CastCapsule(origin, direction, distance);
            destination = origin + direction * directDistance;

            // Ledge assist: if something stops us early, try the same path higher up.
            bool blocked = directDistance < distance - DistanceTolerance;
            if (blocked && ledgeAssistHeight > 0f)
            {
                Vector3 raisedOrigin = origin + Vector3.up * ledgeAssistHeight;
                float headroom = CastCapsule(origin, Vector3.up, ledgeAssistHeight);
                if (headroom >= ledgeAssistHeight - DistanceTolerance)
                {
                    float raisedDistance = CastCapsule(raisedOrigin, direction, distance);
                    // Only worth it if we get noticeably further than down below.
                    if (raisedDistance > directDistance + cc.radius * 2f)
                    {
                        Vector3 raisedEnd = raisedOrigin + direction * raisedDistance;
                        if (TrySnapToGround(raisedEnd, ledgeAssistHeight + 0.2f, out Vector3 grounded))
                        {
                            destination = grounded;
                            usesLedge = true;
                            // Going over the top and dropping down the other side makes the path an arc.
                            arcHeight = Mathf.Max(0f, raisedOrigin.y - grounded.y) * 0.6f;
                        }
                    }
                }
            }

            if (!usesLedge && motor.IsGrounded && groundSnapDistance > 0f)
            {
                if (TrySnapToGround(destination, groundSnapDistance, out Vector3 grounded))
                {
                    destination = grounded;
                }
            }

            // If the destination doesn't fit, back off toward the origin.
            if (!IsCapsuleFree(destination))
            {
                bool found = false;
                Vector3 back = (origin - destination);
                float backLength = back.magnitude;
                if (backLength > 0.001f)
                {
                    back /= backLength;
                    for (float d = BackoffStep; d < backLength; d += BackoffStep)
                    {
                        Vector3 candidate = destination + back * d;
                        if (IsCapsuleFree(candidate))
                        {
                            destination = candidate;
                            found = true;
                            break;
                        }
                    }
                }
                if (!found) return false;
            }

            return Vector3.Distance(origin, destination) >= minimumDistance;
        }

        // Free distance, wall gap already subtracted.
        private float CastCapsule(Vector3 footPosition, Vector3 direction, float maxDistance)
        {
            GetCapsulePoints(footPosition, 0.02f, out Vector3 bottom, out Vector3 top, out float radius);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, direction, hitBuffer, maxDistance,
                obstacleMask, QueryTriggerInteraction.Ignore);

            float closest = maxDistance;
            bool hitSomething = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hitBuffer[i];
                if (IsOwnCollider(hit.collider)) continue;
                // distance 0 = already overlapping at the start; counting it gets the blink stuck.
                if (hit.distance <= 0f) continue;
                if (hit.distance < closest)
                {
                    closest = hit.distance;
                    hitSomething = true;
                }
            }

            return hitSomething ? Mathf.Max(0f, closest - wallClearance) : maxDistance;
        }

        private bool TrySnapToGround(Vector3 footPosition, float maxDrop, out Vector3 grounded)
        {
            float down = CastCapsuleRaw(footPosition, Vector3.down, maxDrop, out bool hitSomething);
            grounded = footPosition + Vector3.down * down;
            return hitSomething;
        }

        private float CastCapsuleRaw(Vector3 footPosition, Vector3 direction, float maxDistance, out bool hitSomething)
        {
            GetCapsulePoints(footPosition, 0.02f, out Vector3 bottom, out Vector3 top, out float radius);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, direction, hitBuffer, maxDistance,
                obstacleMask, QueryTriggerInteraction.Ignore);

            float closest = maxDistance;
            hitSomething = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hitBuffer[i];
                if (IsOwnCollider(hit.collider) || hit.distance <= 0f) continue;
                if (hit.distance < closest)
                {
                    closest = hit.distance;
                    hitSomething = true;
                }
            }

            return Mathf.Max(0f, closest - motor.Controller.skinWidth);
        }

        private bool IsCapsuleFree(Vector3 footPosition)
        {
            GetCapsulePoints(footPosition, 0.04f, out Vector3 bottom, out Vector3 top, out float radius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, overlapBuffer, obstacleMask,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!IsOwnCollider(overlapBuffer[i])) return false;
            }
            return true;
        }

        private void GetCapsulePoints(Vector3 footPosition, float shrink, out Vector3 bottom, out Vector3 top, out float radius)
        {
            CharacterController cc = motor.Controller;
            radius = Mathf.Max(0.01f, cc.radius - shrink);
            Vector3 center = footPosition + transform.rotation * cc.center;
            float half = Mathf.Max(0f, cc.height * 0.5f - cc.radius);
            bottom = center + Vector3.down * half;
            top = center + Vector3.up * half;
        }

        private bool IsOwnCollider(Collider other)
        {
            return other != null && other.transform.IsChildOf(transform);
        }

        private void StartBlink(Vector3 direction, Vector3 destination, bool usesLedge, float arcHeight)
        {
            isBlinking = true;
            blinkTimer = 0f;
            blinkFrom = transform.position;
            blinkTo = destination;
            blinkDirection = direction;
            blinkUsesLedgeArc = usesLedge;
            blinkArcHeight = arcHeight;
            startedGrounded = motor.IsGrounded;

            motor.BeginExternalMotion();
            motor.FaceDirection(direction);

            BlinkStarted?.Invoke(new BlinkInfo(blinkFrom, blinkTo, direction, travelDuration));

            if (travelDuration <= 0f)
            {
                FinishBlink();
            }
        }

        private void UpdateBlinkTravel(float dt)
        {
            blinkTimer += dt;
            float t = Mathf.Clamp01(blinkTimer / travelDuration);
            motor.SetExternalPosition(EvaluatePath(t));

            if (t >= 1f)
            {
                FinishBlink();
            }
        }

        // Ease-out (shoots off, then brakes). With a ledge it rises before moving forward,
        // otherwise it looks like it clips through the edge.
        private Vector3 EvaluatePath(float t)
        {
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            if (!blinkUsesLedgeArc)
            {
                return Vector3.LerpUnclamped(blinkFrom, blinkTo, eased);
            }

            Vector3 horizontalFrom = new Vector3(blinkFrom.x, 0f, blinkFrom.z);
            Vector3 horizontalTo = new Vector3(blinkTo.x, 0f, blinkTo.z);
            Vector3 horizontal = Vector3.LerpUnclamped(horizontalFrom, horizontalTo, eased);
            float rise = 1f - Mathf.Pow(1f - Mathf.Clamp01(t * 1.8f), 2f);
            float y = Mathf.LerpUnclamped(blinkFrom.y, blinkTo.y, rise) + Mathf.Sin(eased * Mathf.PI) * blinkArcHeight;
            return new Vector3(horizontal.x, y, horizontal.z);
        }

        private void FinishBlink()
        {
            motor.SetExternalPosition(blinkTo);
            isBlinking = false;
            lastBlinkEndTime = Time.time;

            Vector3 exitHorizontal = blinkDirection;
            exitHorizontal.y = 0f;
            float exitSpeed = Mathf.Max(motor.HorizontalVelocity.magnitude, motor.MoveSpeed * exitSpeedFactor);
            exitHorizontal = exitHorizontal.sqrMagnitude > MinDirectionSqr ? exitHorizontal.normalized * exitSpeed : Vector3.zero;

            motor.EndExternalMotion(exitHorizontal, 0f);

            if (!motor.IsGrounded && !startedGrounded)
            {
                motor.SetTemporaryGravityScale(airHangGravityScale, airHangDuration);
            }

            BlinkEnded?.Invoke(new BlinkInfo(blinkFrom, blinkTo, blinkDirection, travelDuration));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.5f, 0.6f, 1f, 0.6f);
            Gizmos.DrawLine(transform.position + Vector3.up, transform.position + Vector3.up + transform.forward * distance);
        }
    }
}
