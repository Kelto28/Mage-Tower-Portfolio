using MageTower.Abilities;
using MageTower.Input;
using MageTower.Player;
using UnityEngine;

namespace MageTower.CameraSystem
{
    // Orbit camera. It doesn't follow the character directly but a point smoothed with SmoothDamp
    // (horizontal and height separately, slower in the air). During a blink the smoothing gets
    // longer so the camera glides to the destination instead of snapping, then eases back.
    // maxLagDistance keeps the character from leaving the frame.
    //
    // Values come from CameraSettings; at runtime the Settings copy is used.
    // Context menu "Place Behind Target" previews the framing without entering Play mode.
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Camera))]
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [Tooltip("Who the camera follows. Empty = the object tagged Player.")]
        [SerializeField] private Transform target;
        [Tooltip("Settings profile. Empty = default values.")]
        [SerializeField] private CameraSettings settingsProfile;

        private Camera cam;
        private CameraSettings settings;
        private IPlayerInput input;
        private MageMotor motor;
        private BlinkAbility blink;

        private float yaw;
        private float pitch;
        private float targetYaw;
        private float targetPitch;
        private float yawVelocity;
        private float pitchVelocity;

        private Vector3 followPoint;
        private Vector3 horizontalVelocity;
        private float verticalVelocity;
        private float currentDistance;
        private float distanceVelocity;

        private float blinkWeight;
        private float fovKick;

        private readonly RaycastHit[] hitBuffer = new RaycastHit[16];

        public Transform Target => target;

        // The asset. Don't touch it at runtime; that's what Settings is for.
        public CameraSettings Profile => settingsProfile;

        public CameraSettings Settings
        {
            get
            {
                EnsureSettings();
                return settings;
            }
        }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            EnsureSettings();
        }

        private void Start()
        {
            SetTarget(target != null ? target : FindPlayer());
        }

        private static Transform FindPlayer()
        {
            GameObject player = PlayerLocator.Current;
            return player != null ? player.transform : null;
        }

        [ContextMenu("Place Behind Target")]
        public void PlaceBehindTarget()
        {
            Transform t = target != null ? target : FindPlayer();
            if (t == null)
            {
                Debug.LogWarning("[Mage Tower] The camera has no target and nothing is tagged Player.");
                return;
            }

            CameraSettings s = Application.isPlaying ? Settings : settingsProfile;
            bool temporary = s == null;
            if (temporary) s = ScriptableObject.CreateInstance<CameraSettings>();

            Quaternion rotation = Quaternion.Euler(s.startPitch, t.eulerAngles.y, 0f);
            Vector3 position = t.position + s.pivotOffset + rotation * new Vector3(s.shoulderOffset, 0f, 0f)
                               - rotation * Vector3.forward * s.distance;

#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.Undo.RecordObject(transform, "Place Camera");
#endif
            transform.SetPositionAndRotation(position, rotation);

            var unityCamera = GetComponent<Camera>();
            if (unityCamera != null) unityCamera.fieldOfView = s.fieldOfView;

            if (temporary)
            {
                if (Application.isPlaying) Destroy(s);
                else DestroyImmediate(s);
            }
        }

        private void OnDestroy()
        {
            if (blink != null) blink.BlinkStarted -= OnBlinkStarted;
            if (settings != null) Destroy(settings);
        }

        private void EnsureSettings()
        {
            if (settings != null) return;
            settings = ScriptableObject.CreateInstance<CameraSettings>();
            settings.name = "CameraSettings (runtime)";
            if (settingsProfile != null) settings.CopyFrom(settingsProfile);
        }

        public void ResetToProfile()
        {
            EnsureSettings();
            if (settingsProfile != null)
            {
                settings.CopyFrom(settingsProfile);
            }
            else
            {
                var defaults = ScriptableObject.CreateInstance<CameraSettings>();
                settings.CopyFrom(defaults);
                Destroy(defaults);
            }
        }

        public void SetTarget(Transform newTarget)
        {
            if (blink != null) blink.BlinkStarted -= OnBlinkStarted;

            target = newTarget;
            input = null;
            motor = null;
            blink = null;
            if (target == null) return;

            input = target.GetComponentInParent<IPlayerInput>();
            motor = target.GetComponentInParent<MageMotor>();
            blink = target.GetComponentInParent<BlinkAbility>();
            if (blink != null) blink.BlinkStarted += OnBlinkStarted;

            SnapBehindTarget();
        }

        // No transition. For respawns and teleports.
        public void SnapBehindTarget()
        {
            if (target == null) return;
            EnsureSettings();

            yaw = targetYaw = target.eulerAngles.y;
            pitch = targetPitch = settings.startPitch;
            yawVelocity = pitchVelocity = 0f;
            followPoint = GetPivot();
            horizontalVelocity = Vector3.zero;
            verticalVelocity = 0f;
            currentDistance = settings.distance;
            distanceVelocity = 0f;
            blinkWeight = 0f;
            fovKick = 0f;
            cam.fieldOfView = settings.fieldOfView;
            ApplyTransform(followPoint, currentDistance);
        }

        private void OnBlinkStarted(BlinkInfo info)
        {
            blinkWeight = 1f;
        }

        private void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdateRotation(dt);
            UpdateBlinkWeight(dt);
            UpdateFollowPoint(dt);
            UpdateDistance(dt);
            UpdateFov(dt);
            ApplyTransform(followPoint, currentDistance);
        }

        private void UpdateRotation(float dt)
        {
            if (input != null)
            {
                Vector2 look = input.LookMouseDelta * settings.mouseSensitivity;
                look += new Vector2(input.LookStick.x * settings.stickSpeedHorizontal,
                    input.LookStick.y * settings.stickSpeedVertical) * dt;

                targetYaw += settings.invertX ? -look.x : look.x;
                targetPitch += settings.invertY ? look.y : -look.y;
            }

            targetPitch = Mathf.Clamp(targetPitch, settings.minPitch, settings.maxPitch);

            if (settings.rotationSmoothTime > 0f)
            {
                yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVelocity, settings.rotationSmoothTime, Mathf.Infinity, dt);
                pitch = Mathf.SmoothDamp(pitch, targetPitch, ref pitchVelocity, settings.rotationSmoothTime, Mathf.Infinity, dt);
            }
            else
            {
                yaw = targetYaw;
                pitch = targetPitch;
            }

            // Keep yaw from growing forever; whole turns are taken off both so smoothing isn't broken.
            if (Mathf.Abs(targetYaw) > 3600f)
            {
                float offset = Mathf.Floor(targetYaw / 360f) * 360f;
                targetYaw -= offset;
                yaw -= offset;
            }
        }

        private void UpdateBlinkWeight(float dt)
        {
            bool blinking = blink != null && blink.IsBlinking;
            if (blinking)
            {
                blinkWeight = 1f;
            }
            else if (blinkWeight > 0f)
            {
                blinkWeight = Mathf.Max(0f, blinkWeight - dt / Mathf.Max(0.01f, settings.blinkRecoveryTime));
            }
        }

        private void UpdateFollowPoint(float dt)
        {
            Vector3 pivot = GetPivot();
            float w = Mathf.SmoothStep(0f, 1f, blinkWeight);

            bool airborne = motor != null && !motor.IsGrounded && !motor.IsUnderExternalControl;
            float vertical = airborne ? settings.airborneVerticalSmoothTime : settings.verticalSmoothTime;

            float hTime = Mathf.Lerp(settings.horizontalSmoothTime, settings.blinkHorizontalSmoothTime, w);
            float vTime = Mathf.Lerp(vertical, settings.blinkVerticalSmoothTime, w);

            Vector3 currentFlat = new Vector3(followPoint.x, 0f, followPoint.z);
            Vector3 targetFlat = new Vector3(pivot.x, 0f, pivot.z);
            Vector3 flat = hTime > 0f
                ? Vector3.SmoothDamp(currentFlat, targetFlat, ref horizontalVelocity, hTime, Mathf.Infinity, dt)
                : targetFlat;
            float y = vTime > 0f
                ? Mathf.SmoothDamp(followPoint.y, pivot.y, ref verticalVelocity, vTime, Mathf.Infinity, dt)
                : pivot.y;

            followPoint = new Vector3(flat.x, y, flat.z);

            Vector3 lag = followPoint - pivot;
            if (lag.magnitude > settings.maxLagDistance)
            {
                followPoint = pivot + lag.normalized * settings.maxLagDistance;
            }
        }

        private void UpdateDistance(float dt)
        {
            float allowed = ComputeAllowedDistance();
            float smooth = allowed < currentDistance ? settings.pullInSmoothTime : settings.pushOutSmoothTime;
            currentDistance = smooth > 0f
                ? Mathf.SmoothDamp(currentDistance, allowed, ref distanceVelocity, smooth, Mathf.Infinity, dt)
                : allowed;
            // Smoothed or not, never sit more than half a meter behind the wall.
            if (currentDistance > allowed + 0.5f)
            {
                currentDistance = allowed + 0.5f;
            }
        }

        private float ComputeAllowedDistance()
        {
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 origin = followPoint + rotation * new Vector3(settings.shoulderOffset, 0f, 0f);
            Vector3 direction = rotation * Vector3.back;

            int count = Physics.SphereCastNonAlloc(origin, settings.collisionRadius, direction, hitBuffer,
                settings.distance, settings.collisionMask, QueryTriggerInteraction.Ignore);

            float allowed = settings.distance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hitBuffer[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(target.root)) continue;
                if (hit.distance <= 0f) continue;
                allowed = Mathf.Min(allowed, hit.distance);
            }

            return Mathf.Clamp(allowed, Mathf.Min(settings.minDistance, settings.distance), settings.distance);
        }

        private void UpdateFov(float dt)
        {
            float targetKick = blink != null && blink.IsBlinking ? settings.blinkFovKick : 0f;
            float sharpness = targetKick > fovKick ? settings.fovKickInSharpness : settings.fovKickOutSharpness;
            fovKick = Mathf.Lerp(fovKick, targetKick, 1f - Mathf.Exp(-sharpness * dt));
            cam.fieldOfView = settings.fieldOfView + fovKick;
        }

        private void ApplyTransform(Vector3 point, float dist)
        {
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 shoulder = rotation * new Vector3(settings.shoulderOffset, 0f, 0f);
            transform.SetPositionAndRotation(point + shoulder - rotation * Vector3.forward * dist, rotation);
        }

        private Vector3 GetPivot()
        {
            return target.position + settings.pivotOffset;
        }
    }
}
