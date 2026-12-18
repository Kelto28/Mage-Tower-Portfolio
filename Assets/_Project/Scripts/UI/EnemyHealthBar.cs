using MageTower.Stats;
using UnityEngine;
using UnityEngine.UI;

namespace MageTower.UI
{
    // Small world-space health bar over an enemy's head. Builds its own canvas, faces the camera,
    // and only shows once the enemy has been hurt.
    public sealed class EnemyHealthBar : MonoBehaviour
    {
        [Tooltip("Health to show. Empty = the one on this object or its parents.")]
        [SerializeField] private Health health;
        [Tooltip("Height above this object's pivot (m).")]
        [SerializeField] private float height = 2.3f;
        [Tooltip("Bar size in meters.")]
        [SerializeField] private Vector2 size = new Vector2(1.1f, 0.12f);
        [SerializeField] private Color fillColor = new Color(0.9f, 0.22f, 0.2f);
        [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.6f);
        [Tooltip("Speed at which the bar catches up with the real value.")]
        [Min(0.1f)]
        [SerializeField] private float sharpness = 14f;

        // The canvas works in pixels; this keeps the bar crisp at world scale.
        private const float PixelsPerMeter = 100f;

        private RectTransform canvasRect;
        private RectTransform fill;
        private float displayed = 1f;
        private Transform cameraTransform;

        private void Awake()
        {
            if (health == null) health = GetComponentInParent<Health>();
            Build();
        }

        private void Build()
        {
            var canvasObject = new GameObject("Health bar", typeof(RectTransform), typeof(Canvas));
            canvasRect = (RectTransform)canvasObject.transform;
            canvasRect.SetParent(transform, false);
            canvasRect.localPosition = Vector3.up * height;
            canvasRect.sizeDelta = size * PixelsPerMeter;
            canvasRect.localScale = Vector3.one / PixelsPerMeter;
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            Image background = CreateImage("Background", canvasRect, backgroundColor);
            Stretch(background.rectTransform, 0f);
            Image fillImage = CreateImage("Fill", canvasRect, fillColor);
            fill = fillImage.rectTransform;
            Stretch(fill, 2f);

            canvasObject.SetActive(false);
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void Stretch(RectTransform rect, float padding)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
        }

        private void LateUpdate()
        {
            if (health == null) return;

            bool visible = !health.IsDead && health.Normalized < 0.999f;
            if (canvasRect.gameObject.activeSelf != visible) canvasRect.gameObject.SetActive(visible);
            if (!visible) return;

            displayed = Mathf.Lerp(displayed, health.Normalized, 1f - Mathf.Exp(-sharpness * Time.deltaTime));
            fill.anchorMax = new Vector2(Mathf.Clamp01(displayed), 1f);

            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            if (cameraTransform != null) canvasRect.rotation = cameraTransform.rotation;
        }
    }
}
