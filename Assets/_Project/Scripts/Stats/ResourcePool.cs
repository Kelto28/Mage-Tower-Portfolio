using System;
using UnityEngine;

namespace MageTower.Stats
{
    // Base for health and mana: current/max value plus regeneration that waits a bit
    // after every loss.
    public abstract class ResourcePool : MonoBehaviour
    {
        [Header("Values")]
        [Tooltip("Maximum value.")]
        [SerializeField] protected float maxValue = 100f;
        [Tooltip("Starting value. Negative = start at max.")]
        [SerializeField] protected float startValue = -1f;

        [Header("Regeneration")]
        [Tooltip("Units per second. 0 = no regeneration.")]
        [SerializeField] protected float regenPerSecond;
        [Tooltip("Seconds without regeneration after losing some.")]
        [SerializeField] protected float regenDelay = 1f;

        private float current;
        private bool initialized;
        private float lastLossTime = float.NegativeInfinity;

        public float Current
        {
            get
            {
                EnsureInitialized();
                return current;
            }
        }

        public float Max => maxValue;
        public float Normalized => maxValue > 0f ? Current / maxValue : 0f;
        public bool IsFull => Current >= maxValue;
        public bool IsEmpty => Current <= 0f;
        public float RegenPerSecond => regenPerSecond;
        public float RegenDelay => regenDelay;

        // (current, max, delta)
        public event Action<float, float, float> Changed;

        protected virtual void Awake() => EnsureInitialized();

        // Also runs on the first read or change, so a pool configured before Awake (a config applied
        // early, or Edit Mode, where Awake never runs) starts from its start value instead of 0.
        // Starting from 0 would count as a death for Health.
        private void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            current = startValue < 0f ? maxValue : Mathf.Clamp(startValue, 0f, maxValue);
        }

        protected virtual void Update()
        {
            if (regenPerSecond > 0f && !IsFull && CanRegenerate() && Time.time - lastLossTime >= regenDelay)
            {
                SetValue(Current + regenPerSecond * Time.deltaTime);
            }
        }

        protected virtual bool CanRegenerate() => true;

        // Add and Remove return what actually changed after clamping to 0..max.
        public float Add(float amount)
        {
            if (amount <= 0f) return 0f;
            float before = Current;
            SetValue(before + amount);
            return current - before;
        }

        public float Remove(float amount)
        {
            if (amount <= 0f) return 0f;
            float before = Current;
            lastLossTime = Time.time;
            SetValue(before - amount);
            return before - current;
        }

        public bool TrySpend(float amount)
        {
            if (amount <= 0f) return true;
            if (Current + 0.0001f < amount) return false;
            Remove(amount);
            return true;
        }

        public bool Has(float amount) => Current + 0.0001f >= amount;

        public void Refill() => SetValue(maxValue);

        // keepRatio: keep the percentage (50% of 100 becomes 50% of 200).
        public void SetMax(float newMax, bool keepRatio = true)
        {
            newMax = Mathf.Max(1f, newMax);
            float ratio = Normalized;
            maxValue = newMax;
            SetValue(keepRatio ? ratio * maxValue : Current);
        }

        // Meant for scene setup. During play prefer Add/Remove: SetCurrent doesn't pause regeneration.
        public void SetCurrent(float value) => SetValue(value);

        public void SetRegeneration(float perSecond, float delay)
        {
            regenPerSecond = Mathf.Max(0f, perSecond);
            regenDelay = Mathf.Max(0f, delay);
        }

        protected void SetValue(float value)
        {
            EnsureInitialized();
            float clamped = Mathf.Clamp(value, 0f, maxValue);
            float delta = clamped - current;
            current = clamped;
            if (!Mathf.Approximately(delta, 0f) || clamped <= 0f)
            {
                OnValueChanged(delta);
                Changed?.Invoke(current, maxValue, delta);
            }
        }

        // Called before Changed is raised.
        protected virtual void OnValueChanged(float delta) { }

        protected virtual void OnValidate()
        {
            maxValue = Mathf.Max(1f, maxValue);
            regenPerSecond = Mathf.Max(0f, regenPerSecond);
            regenDelay = Mathf.Max(0f, regenDelay);
        }
    }
}
