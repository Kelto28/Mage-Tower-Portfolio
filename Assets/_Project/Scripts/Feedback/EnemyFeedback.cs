using MageTower.Enemies;
using UnityEngine;

namespace MageTower.Feedback
{
    // Enemy visuals only: the glow that warns of a shot, the flash when hit and the death collapse.
    // Reads the Enemy's state and events; never changes gameplay.
    [RequireComponent(typeof(Enemy))]
    public sealed class EnemyFeedback : MonoBehaviour
    {
        [Header("Shot warning")]
        [Tooltip("Grows while the shot charges (a glowing sphere on the staff gem). Optional.")]
        [SerializeField] private Transform telegraphVisual;
        [Tooltip("Light that brightens while the shot charges. Optional.")]
        [SerializeField] private Light telegraphLight;
        [Tooltip("Size of the warning sphere when fully charged (m).")]
        [Min(0f)]
        [SerializeField] private float telegraphSize = 0.45f;
        [Tooltip("Light intensity when fully charged.")]
        [Min(0f)]
        [SerializeField] private float telegraphLightIntensity = 6f;
        [Tooltip("Seconds the glow takes to fade after firing.")]
        [Min(0.01f)]
        [SerializeField] private float releaseTime = 0.15f;

        [Header("Hit flash")]
        [Tooltip("Model that flashes when hit and collapses on death. Empty = this object.")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Color flashColor = new Color(1f, 0.35f, 0.3f);
        [Min(0.01f)]
        [SerializeField] private float flashDuration = 0.1f;

        [Header("Death")]
        [Tooltip("Seconds the model takes to shrink away.")]
        [Min(0.01f)]
        [SerializeField] private float deathDuration = 0.45f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Enemy enemy;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private float flashTimer;
        private float releaseTimer;
        private float deathTimer = -1f;
        private Vector3 visualScale;

        private void Awake()
        {
            enemy = GetComponent<Enemy>();
            if (visualRoot == null) visualRoot = transform;
            visualScale = visualRoot.localScale;
            renderers = visualRoot.GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            SetTelegraph(0f);
        }

        private void OnEnable()
        {
            enemy.Health.Damaged += OnDamaged;
            enemy.Fired += OnFired;
            enemy.Died += OnDied;
        }

        private void OnDisable()
        {
            enemy.Health.Damaged -= OnDamaged;
            enemy.Fired -= OnFired;
            enemy.Died -= OnDied;
        }

        private void OnDamaged(float amount) => flashTimer = flashDuration;

        private void OnFired(Enemy _) => releaseTimer = releaseTime;

        private void OnDied(Enemy _)
        {
            deathTimer = 0f;
            SetTelegraph(0f);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            UpdateTelegraph(dt);
            UpdateFlash(dt);
            UpdateDeath(dt);
        }

        private void UpdateTelegraph(float dt)
        {
            if (deathTimer >= 0f) return;

            if (enemy.Brain.IsWindingUp)
            {
                // Ease in, so the last moment before the shot reads clearly.
                float t = enemy.Brain.WindupProgress;
                SetTelegraph(t * t);
                releaseTimer = 0f;
            }
            else if (releaseTimer > 0f)
            {
                releaseTimer -= dt;
                SetTelegraph(Mathf.Clamp01(releaseTimer / releaseTime));
            }
            else
            {
                SetTelegraph(0f);
            }
        }

        private void SetTelegraph(float amount)
        {
            if (telegraphVisual != null)
            {
                bool visible = amount > 0.001f;
                if (telegraphVisual.gameObject.activeSelf != visible) telegraphVisual.gameObject.SetActive(visible);
                telegraphVisual.localScale = Vector3.one * (telegraphSize * amount);
            }
            if (telegraphLight != null)
            {
                telegraphLight.intensity = telegraphLightIntensity * amount;
                telegraphLight.enabled = amount > 0.001f;
            }
        }

        private void UpdateFlash(float dt)
        {
            if (flashTimer <= 0f) return;
            flashTimer -= dt;
            bool flashing = flashTimer > 0f;

            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                if (telegraphVisual != null && r.transform.IsChildOf(telegraphVisual)) continue;
                if (flashing)
                {
                    r.GetPropertyBlock(block);
                    block.SetColor(BaseColorId, flashColor);
                    r.SetPropertyBlock(block);
                }
                else
                {
                    r.SetPropertyBlock(null);
                }
            }
        }

        private void UpdateDeath(float dt)
        {
            if (deathTimer < 0f || deathTimer > deathDuration) return;
            deathTimer += dt;
            float t = Mathf.Clamp01(deathTimer / deathDuration);
            // Squash down and shrink, like the magic holding it together gives out.
            float shrink = 1f - t * t;
            visualRoot.localScale = new Vector3(visualScale.x * (1f + t * 0.4f) * shrink,
                visualScale.y * shrink * shrink, visualScale.z * (1f + t * 0.4f) * shrink);
            if (t >= 1f && visualRoot != transform) visualRoot.gameObject.SetActive(false);
        }
    }
}
