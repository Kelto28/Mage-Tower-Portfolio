using System.Collections;
using MageTower.CameraSystem;
using MageTower.Input;
using MageTower.Player;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Gameplay
{
    // On death: blocks input, waits respawnDelay and respawns with full health and mana.
    // Also kills the player when they fall below killHeight.
    [RequireComponent(typeof(Health))]
    public sealed class PlayerRespawn : MonoBehaviour
    {
        [Tooltip("Where to respawn. Empty = starting position.")]
        [SerializeField] private Transform respawnPoint;
        [Tooltip("Seconds between death and respawn.")]
        [SerializeField] private float respawnDelay = 1.5f;
        [Tooltip("Below this height the player dies (fell off the map).")]
        [SerializeField] private float killHeight = -25f;
        [Tooltip("Model hidden while dead (optional).")]
        [SerializeField] private GameObject visualRoot;

        private Health health;
        private Mana mana;
        private MageMotor motor;
        private PlayerInputReader input;
        private Vector3 startPosition;
        private Quaternion startRotation;
        private Coroutine respawnRoutine;

        private void Awake()
        {
            health = GetComponent<Health>();
            mana = GetComponent<Mana>();
            motor = GetComponent<MageMotor>();
            input = GetComponent<PlayerInputReader>();
            startPosition = transform.position;
            startRotation = transform.rotation;
        }

        public float RespawnDelay => respawnDelay;
        public float KillHeight => killHeight;

        // null = go back to the starting position.
        public void SetRespawnPoint(Transform point) => respawnPoint = point;

        public void SetStartPose(Vector3 position, Quaternion rotation)
        {
            startPosition = position;
            startRotation = rotation;
        }

        public void SetRespawnDelay(float seconds) => respawnDelay = Mathf.Max(0f, seconds);

        public void SetKillHeight(float height) => killHeight = height;

        private void OnEnable() => health.Died += OnDied;
        private void OnDisable() => health.Died -= OnDied;

        private void Update()
        {
            if (!health.IsDead && transform.position.y < killHeight)
            {
                health.Kill();
            }
        }

        private void OnDied()
        {
            if (respawnRoutine != null) StopCoroutine(respawnRoutine);
            respawnRoutine = StartCoroutine(RespawnAfterDelay());
        }

        private IEnumerator RespawnAfterDelay()
        {
            if (input != null) input.SetGameplayBlocked(this, true);
            if (visualRoot != null) visualRoot.SetActive(false);

            yield return new WaitForSeconds(respawnDelay);

            Vector3 position = respawnPoint != null ? respawnPoint.position : startPosition;
            Quaternion rotation = respawnPoint != null ? respawnPoint.rotation : startRotation;

            if (motor != null)
            {
                motor.Teleport(position, rotation);
            }
            else
            {
                transform.SetPositionAndRotation(position, rotation);
            }

            health.Revive();
            if (mana != null) mana.Refill();
            if (visualRoot != null) visualRoot.SetActive(true);
            if (input != null) input.SetGameplayBlocked(this, false);

            Camera main = Camera.main;
            if (main != null && main.TryGetComponent(out ThirdPersonCamera followCamera))
            {
                followCamera.SnapBehindTarget();
            }

            respawnRoutine = null;
        }
    }
}
