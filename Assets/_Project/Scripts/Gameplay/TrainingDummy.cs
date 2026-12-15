using System.Collections;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Gameplay
{
    // Practice target for spells: has health, flashes when hit and, when it "dies",
    // hides and comes back with full health.
    [RequireComponent(typeof(Health))]
    public sealed class TrainingDummy : MonoBehaviour
    {
        [Tooltip("Seconds until it reappears after running out of health.")]
        [Min(0f)]
        [SerializeField] private float reviveDelay = 2f;
        [Tooltip("Model hidden on death that flashes when hit. Empty = this object and its children.")]
        [SerializeField] private GameObject visualRoot;
        [Tooltip("Flash color when hit.")]
        [SerializeField] private Color flashColor = new Color(1f, 0.35f, 0.3f);
        [Tooltip("Flash duration (s).")]
        [Min(0.01f)]
        [SerializeField] private float flashDuration = 0.12f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Health health;
        private Renderer[] renderers;
        private Collider[] colliders;
        private MaterialPropertyBlock block;
        private float flashTimer;

        private void Awake()
        {
            health = GetComponent<Health>();
            GameObject root = visualRoot != null ? visualRoot : gameObject;
            renderers = root.GetComponentsInChildren<Renderer>();
            colliders = GetComponentsInChildren<Collider>();
            block = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        private void OnDamaged(float amount) => flashTimer = flashDuration;

        private void OnDied() => StartCoroutine(ReviveAfterDelay());

        private IEnumerator ReviveAfterDelay()
        {
            SetVisible(false);
            yield return new WaitForSeconds(reviveDelay);
            health.Revive();
            SetVisible(true);
        }

        private void SetVisible(bool visible)
        {
            foreach (Renderer r in renderers) r.enabled = visible;
            foreach (Collider c in colliders) c.enabled = visible;
        }

        private void Update()
        {
            if (flashTimer <= 0f) return;
            flashTimer -= Time.deltaTime;

            bool flashing = flashTimer > 0f;
            foreach (Renderer r in renderers)
            {
                if (flashing)
                {
                    r.GetPropertyBlock(block);
                    block.SetColor(BaseColorId, flashColor);
                    r.SetPropertyBlock(block);
                }
                else
                {
                    // Without a property block the material color comes back.
                    r.SetPropertyBlock(null);
                }
            }
        }
    }
}
