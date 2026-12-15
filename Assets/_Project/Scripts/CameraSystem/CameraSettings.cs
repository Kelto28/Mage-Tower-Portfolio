using UnityEngine;

namespace MageTower.CameraSystem
{
    // Camera profile. In play mode ThirdPersonCamera works on a copy, so the options menu
    // never dirties the asset.
    [CreateAssetMenu(fileName = "CameraSettings", menuName = "Mage Tower/Camera Settings")]
    public sealed class CameraSettings : ScriptableObject
    {
        [Header("Framing")]
        [Tooltip("Point the camera looks at, relative to the character's feet.")]
        public Vector3 pivotOffset = new Vector3(0f, 1.6f, 0f);
        [Tooltip("Sideways framing offset (positive = character on the left).")]
        [Range(-1.5f, 1.5f)] public float shoulderOffset = 0.35f;
        [Tooltip("Camera distance from the character.")]
        [Range(2f, 12f)] public float distance = 5.5f;
        [Tooltip("Vertical field of view in degrees.")]
        [Range(40f, 100f)] public float fieldOfView = 60f;

        [Header("Control")]
        [Tooltip("Degrees per mouse pixel.")]
        [Range(0.01f, 0.5f)] public float mouseSensitivity = 0.1f;
        [Tooltip("Degrees per second with the stick (horizontal).")]
        [Range(30f, 600f)] public float stickSpeedHorizontal = 220f;
        [Tooltip("Degrees per second with the stick (vertical).")]
        [Range(30f, 600f)] public float stickSpeedVertical = 140f;
        public bool invertX;
        public bool invertY;
        [Tooltip("Camera turn smoothing. 0 = direct response.")]
        [Range(0f, 0.2f)] public float rotationSmoothTime = 0f;
        [Range(-89f, 0f)] public float minPitch = -35f;
        [Range(0f, 89f)] public float maxPitch = 70f;
        [Range(-89f, 89f)] public float startPitch = 15f;

        [Header("Follow")]
        [Tooltip("Horizontal follow smoothing. Higher = lazier camera.")]
        [Range(0f, 0.5f)] public float horizontalSmoothTime = 0.06f;
        [Tooltip("Vertical follow smoothing on the ground.")]
        [Range(0f, 0.5f)] public float verticalSmoothTime = 0.1f;
        [Tooltip("Height smoothing while the character is airborne (jump/fall).")]
        [Range(0f, 1f)] public float airborneVerticalSmoothTime = 0.25f;
        [Tooltip("Max distance the follow point may trail behind.")]
        [Range(0.5f, 10f)] public float maxLagDistance = 4.5f;

        [Header("Blink")]
        [Tooltip("Horizontal smoothing during the blink: higher = the camera glides more.")]
        [Range(0f, 1f)] public float blinkHorizontalSmoothTime = 0.22f;
        [Range(0f, 1f)] public float blinkVerticalSmoothTime = 0.28f;
        [Tooltip("Time to return to normal follow after a blink.")]
        [Range(0f, 1.5f)] public float blinkRecoveryTime = 0.35f;
        [Tooltip("Extra FOV degrees during the blink. 0 = off.")]
        [Range(0f, 20f)] public float blinkFovKick = 7f;
        [Range(1f, 60f)] public float fovKickInSharpness = 30f;
        [Range(1f, 30f)] public float fovKickOutSharpness = 6f;

        [Header("Collision")]
        public LayerMask collisionMask = ~0;
        [Range(0.05f, 1f)] public float collisionRadius = 0.25f;
        [Range(0.2f, 3f)] public float minDistance = 0.6f;
        [Tooltip("Smoothing when pulled in by an obstacle (fast so it doesn't clip walls).")]
        [Range(0f, 0.3f)] public float pullInSmoothTime = 0.04f;
        [Tooltip("Smoothing when moving back out (slow so it doesn't breathe).")]
        [Range(0f, 1.5f)] public float pushOutSmoothTime = 0.35f;

        public void CopyFrom(CameraSettings other)
        {
            if (other == null) return;
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(other), this);
        }

        private void OnValidate()
        {
            if (maxPitch < minPitch) maxPitch = minPitch;
            startPitch = Mathf.Clamp(startPitch, minPitch, maxPitch);
        }
    }
}
