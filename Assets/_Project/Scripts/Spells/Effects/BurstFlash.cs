using UnityEngine;

namespace MageTower.Spells
{
    // Placeholder explosion visual: grows to its size, then shrinks away and destroys itself.
    public sealed class BurstFlash : MonoBehaviour
    {
        private float diameter = 1f;
        private float duration = 0.2f;
        private float time;

        public void Play(float targetDiameter, float seconds)
        {
            diameter = targetDiameter;
            duration = Mathf.Max(0.02f, seconds);
            time = 0f;
            transform.localScale = Vector3.zero;
        }

        private void Update()
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            // Fast growth for the first 40 %, then it collapses.
            float scale = t < 0.4f ? Mathf.SmoothStep(0f, 1f, t / 0.4f) : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.4f) / 0.6f) * 0.9f;
            transform.localScale = Vector3.one * (diameter * scale);
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
