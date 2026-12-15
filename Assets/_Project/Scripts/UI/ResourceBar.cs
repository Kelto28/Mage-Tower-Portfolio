using MageTower.Stats;
using UnityEngine;
using UnityEngine.UI;

namespace MageTower.UI
{
    // uGUI health or mana bar. On a loss, a light strip marks what was lost and drains after
    // a pause. The fill uses anchors, so no sprites needed.
    public sealed class ResourceBar : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RectTransform fill;
        [SerializeField] private RectTransform delayedFill;
        [SerializeField] private Graphic fillGraphic;
        [SerializeField] private Text valueLabel;
        [Tooltip("What shakes when there isn't enough (usually the bar itself).")]
        [SerializeField] private RectTransform shakeRoot;

        [Header("Text")]
        [SerializeField] private string prefix = "";
        [SerializeField] private bool showMax = true;

        [Header("Animation")]
        [Tooltip("How fast the fill catches up with the real value.")]
        [SerializeField] private float fillSharpness = 18f;
        [Tooltip("Seconds the loss strip waits before draining.")]
        [SerializeField] private float delayedHoldTime = 0.45f;
        [SerializeField] private float delayedSharpness = 6f;

        [Header("Colors")]
        [SerializeField] private Color fillColor = Color.red;
        [SerializeField] private Color lowColor = new Color(1f, 0.25f, 0.2f);
        [Tooltip("Below this fraction the bar uses the low color and pulses.")]
        [Range(0f, 1f)] [SerializeField] private float lowThreshold = 0f;
        [SerializeField] private Color lossFlashColor = Color.white;
        [SerializeField] private Color gainFlashColor = new Color(0.8f, 1f, 0.8f);
        [SerializeField] private float flashDuration = 0.18f;

        private ResourcePool pool;
        private float displayed = 1f;
        private float delayed = 1f;
        private float delayedHoldTimer;
        private float flashTimer;
        private Color flashColor;
        private float shakeTimer;
        private Vector2 shakeBasePosition;
        private int shownCurrent = -1;
        private int shownMax = -1;

        public ResourcePool Pool => pool;

        private void Awake()
        {
            if (shakeRoot != null) shakeBasePosition = shakeRoot.anchoredPosition;
        }

        private void OnDestroy()
        {
            Bind(null);
        }

        // Snaps to the current value without animating.
        public void Bind(ResourcePool newPool)
        {
            if (pool != null) pool.Changed -= OnChanged;
            pool = newPool;
            if (pool == null) return;

            pool.Changed += OnChanged;
            displayed = delayed = pool.Normalized;
            ApplyFill();
            shownCurrent = shownMax = -1;
            UpdateLabel();
        }

        public void Shake(float duration = 0.25f)
        {
            shakeTimer = duration;
        }

        private void OnChanged(float current, float max, float delta)
        {
            if (delta < 0f)
            {
                delayedHoldTimer = delayedHoldTime;
                Flash(lossFlashColor);
            }
            else if (delta > 0.5f)
            {
                // Regeneration adds tiny amounts; that shouldn't flash.
                Flash(gainFlashColor);
            }
        }

        private void Flash(Color color)
        {
            flashColor = color;
            flashTimer = flashDuration;
        }

        private void Update()
        {
            if (pool == null) return;

            float dt = Time.unscaledDeltaTime;
            float target = pool.Normalized;

            displayed = Mathf.Lerp(displayed, target, 1f - Mathf.Exp(-fillSharpness * dt));
            if (Mathf.Abs(displayed - target) < 0.001f) displayed = target;

            if (delayed < displayed)
            {
                delayed = displayed;
            }
            else if (delayedHoldTimer > 0f)
            {
                delayedHoldTimer -= dt;
            }
            else
            {
                delayed = Mathf.Lerp(delayed, displayed, 1f - Mathf.Exp(-delayedSharpness * dt));
            }

            ApplyFill();
            UpdateColor(dt);
            UpdateShake(dt);
            UpdateLabel();
        }

        private void ApplyFill()
        {
            SetWidth(fill, displayed);
            SetWidth(delayedFill, delayed);
        }

        private static void SetWidth(RectTransform rect, float fraction)
        {
            if (rect == null) return;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void UpdateColor(float dt)
        {
            if (fillGraphic == null) return;

            Color baseColor = fillColor;
            if (lowThreshold > 0f && pool.Normalized <= lowThreshold && pool.Normalized > 0f)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
                baseColor = Color.Lerp(lowColor, fillColor, pulse * 0.5f);
            }

            if (flashTimer > 0f)
            {
                flashTimer -= dt;
                float t = Mathf.Clamp01(flashTimer / flashDuration);
                baseColor = Color.Lerp(baseColor, flashColor, t);
            }

            fillGraphic.color = baseColor;
        }

        private void UpdateShake(float dt)
        {
            if (shakeRoot == null) return;

            if (shakeTimer > 0f)
            {
                shakeTimer -= dt;
                float strength = 6f * Mathf.Clamp01(shakeTimer / 0.25f);
                shakeRoot.anchoredPosition = shakeBasePosition + new Vector2(Mathf.Sin(Time.unscaledTime * 70f) * strength, 0f);
            }
            else
            {
                shakeRoot.anchoredPosition = shakeBasePosition;
            }
        }

        private void UpdateLabel()
        {
            if (valueLabel == null || pool == null) return;
            int current = Mathf.CeilToInt(pool.Current);
            int max = Mathf.RoundToInt(pool.Max);
            // Avoids building a string every frame.
            if (current == shownCurrent && max == shownMax) return;
            shownCurrent = current;
            shownMax = max;
            valueLabel.text = showMax ? $"{prefix}{current} / {max}" : $"{prefix}{current}";
        }
    }
}
