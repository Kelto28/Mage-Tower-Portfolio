using System.Collections.Generic;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>
    /// Draws a beam: a LineRenderer along the beam's path and, optionally, particles and a light
    /// where it ends. Visual only: the hits are decided by <see cref="BeamDelivery"/>.
    ///
    /// The beam prefab only needs this component and a LineRenderer (on the same object or a child).
    /// Without a LineRenderer, a plain one in the spell's colour is created.
    /// </summary>
    public sealed class BeamVisual : MonoBehaviour
    {
        private static Material fallbackMaterial;

        [Header("Parts")]
        [Tooltip("Line drawn along the beam. Empty = the first LineRenderer in this object or its children.")]
        [SerializeField] private LineRenderer line;
        [Tooltip("Particles placed where the beam ends (sparks on the hit surface). Optional.")]
        [SerializeField] private ParticleSystem endParticles;
        [Tooltip("Light placed where the beam ends. Optional.")]
        [SerializeField] private Light endLight;

        [Header("Look")]
        [Tooltip("Tint the line with the spell's colour. Turn off to keep the prefab's own gradient.")]
        [SerializeField] private bool useSpellColor = true;
        [Tooltip("Width wobble while the beam is on (0 = steady). Makes channelled beams feel alive.")]
        [Range(0f, 0.5f)]
        [SerializeField] private float widthPulse = 0.15f;
        [Tooltip("Speed of the width wobble.")]
        [Min(0f)]
        [SerializeField] private float pulseSpeed = 40f;
        [Tooltip("Particles emitted at once when an instant beam hits something.")]
        [Min(0)]
        [SerializeField] private int burstCount = 12;

        private float baseWidth;
        private float fadeDuration;
        private float fadeTime;
        private bool fading;
        private bool shownOnce;
        private float lightIntensity;

        /// <summary>Sets up the parts. Called by the beam delivery right after spawning.</summary>
        public void Initialize(Color color)
        {
            if (line == null) line = GetComponentInChildren<LineRenderer>();
            if (line == null) line = CreateFallbackLine();
            line.useWorldSpace = true;
            line.positionCount = 0;

            if (useSpellColor)
            {
                line.startColor = Color.Lerp(color, Color.white, 0.6f);
                line.endColor = color;
            }
            if (endLight != null)
            {
                lightIntensity = endLight.intensity;
                if (useSpellColor) endLight.color = color;
            }
            SetEndEffects(false);
        }

        /// <summary>Updates the beam's path and end point.</summary>
        public void Show(List<Vector3> path, in BeamDelivery.BeamTrace trace, float width)
        {
            if (line == null) return;

            line.positionCount = path.Count;
            for (int i = 0; i < path.Count; i++) line.SetPosition(i, path[i]);
            baseWidth = width;
            if (!fading) line.widthMultiplier = PulsedWidth();

            Quaternion facing = Quaternion.LookRotation(trace.EndNormal.sqrMagnitude > 0.0001f ? trace.EndNormal : Vector3.up);
            if (endParticles != null) endParticles.transform.SetPositionAndRotation(trace.EndPoint, facing);
            if (endLight != null) endLight.transform.position = trace.EndPoint + trace.EndNormal * 0.2f;
            SetEndEffects(trace.Blocked);

            // An instant beam only lives a few frames: give it a burst so the hit reads.
            if (!shownOnce && trace.Blocked && endParticles != null && burstCount > 0) endParticles.Emit(burstCount);
            shownOnce = true;
        }

        /// <summary>Shrinks the beam to nothing over <paramref name="duration"/> and destroys it.</summary>
        public void FadeOut(float duration)
        {
            if (fading) return;
            fading = true;
            fadeDuration = Mathf.Max(0.01f, duration);
            fadeTime = 0f;
            DetachParticles();
        }

        private void Update()
        {
            if (line == null) return;

            if (!fading)
            {
                line.widthMultiplier = PulsedWidth();
                return;
            }

            fadeTime += Time.deltaTime;
            float t = Mathf.Clamp01(fadeTime / fadeDuration);
            line.widthMultiplier = baseWidth * (1f - t * t);
            if (endLight != null) endLight.intensity = lightIntensity * (1f - t);
            if (t >= 1f) Destroy(gameObject);
        }

        private float PulsedWidth()
        {
            if (widthPulse <= 0f) return baseWidth;
            return baseWidth * (1f + widthPulse * Mathf.Sin(Time.time * pulseSpeed));
        }

        private void SetEndEffects(bool on)
        {
            if (endParticles != null)
            {
                var emission = endParticles.emission;
                emission.enabled = on;
                if (on && !endParticles.isPlaying) endParticles.Play();
            }
            if (endLight != null) endLight.enabled = on;
        }

        /// <summary>Lets the end particles finish on their own instead of vanishing with the beam.</summary>
        private void DetachParticles()
        {
            if (endParticles == null) return;
            var emission = endParticles.emission;
            emission.enabled = false;
            endParticles.transform.SetParent(null, true);
            Destroy(endParticles.gameObject, endParticles.main.startLifetime.constantMax + 0.1f);
            endParticles = null;
        }

        private LineRenderer CreateFallbackLine()
        {
            var created = gameObject.AddComponent<LineRenderer>();
            created.numCapVertices = 4;
            created.numCornerVertices = 2;
            created.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.7f);
            created.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            created.receiveShadows = false;

            if (fallbackMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                if (shader != null) fallbackMaterial = new Material(shader);
            }
            if (fallbackMaterial != null) created.sharedMaterial = fallbackMaterial;
            return created;
        }
    }
}
