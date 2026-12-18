using System;
using System.Collections.Generic;
using UnityEngine;

namespace MageTower.Gameplay
{
    /// <summary>
    /// Slows and roots on anything that moves (the mage, later enemies). Movers multiply their speed
    /// by <see cref="SpeedMultiplier"/>; spells and terrain add entries with <see cref="ApplySlow"/>.
    /// Entries don't stack: the strongest active one wins.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MovementStatus : MonoBehaviour
    {
        private struct Entry
        {
            public float SpeedMultiplier;
            public float EndTime;
            public Color Tint;
        }

        // Keyed by source, so a terrain zone or a spell refreshes its own entry instead of adding more.
        private readonly Dictionary<object, Entry> entries = new Dictionary<object, Entry>();
        private readonly List<object> expired = new List<object>();
        private float cachedMultiplier = 1f;
        private Color cachedTint = Color.clear;
        private int cachedFrame = -1;

        public event Action Changed;

        /// <summary>1 = normal speed, 0 = rooted.</summary>
        public float SpeedMultiplier
        {
            get
            {
                Refresh();
                return cachedMultiplier;
            }
        }

        public bool IsSlowed => SpeedMultiplier < 0.999f;
        public bool IsRooted => SpeedMultiplier <= 0.001f;

        /// <summary>Color of the strongest active entry (clear when none), for visuals.</summary>
        public Color Tint
        {
            get
            {
                Refresh();
                return cachedTint;
            }
        }

        /// <summary>
        /// slowFraction: 0.4 = 40 % slower, 1 = rooted. Re-applying with the same source refreshes it
        /// and keeps whichever end time is later.
        /// </summary>
        public void ApplySlow(object source, float slowFraction, float duration, Color tint)
        {
            if (source == null || duration <= 0f) return;
            float multiplier = 1f - Mathf.Clamp01(slowFraction);
            float end = Time.time + duration;
            if (entries.TryGetValue(source, out Entry existing))
            {
                end = Mathf.Max(end, existing.EndTime);
                multiplier = Mathf.Min(multiplier, existing.SpeedMultiplier);
            }
            entries[source] = new Entry { SpeedMultiplier = multiplier, EndTime = end, Tint = tint };
            cachedFrame = -1;
            Changed?.Invoke();
        }

        public void Clear(object source)
        {
            if (source != null && entries.Remove(source))
            {
                cachedFrame = -1;
                Changed?.Invoke();
            }
        }

        public void ClearAll()
        {
            if (entries.Count == 0) return;
            entries.Clear();
            cachedFrame = -1;
            Changed?.Invoke();
        }

        private void Refresh()
        {
            if (cachedFrame == Time.frameCount) return;
            cachedFrame = Time.frameCount;

            float now = Time.time;
            float best = 1f;
            Color tint = Color.clear;
            expired.Clear();
            foreach (KeyValuePair<object, Entry> pair in entries)
            {
                // Destroyed Unity objects compare equal to null.
                bool sourceGone = pair.Key is UnityEngine.Object unityObject && unityObject == null;
                if (pair.Value.EndTime <= now || sourceGone)
                {
                    expired.Add(pair.Key);
                    continue;
                }
                if (pair.Value.SpeedMultiplier < best)
                {
                    best = pair.Value.SpeedMultiplier;
                    tint = pair.Value.Tint;
                }
            }
            for (int i = 0; i < expired.Count; i++) entries.Remove(expired[i]);

            bool changed = expired.Count > 0;
            cachedMultiplier = best;
            cachedTint = tint;
            if (changed) Changed?.Invoke();
        }

        // Finds or adds the status on whatever owns this collider (an entity or a character).
        public static MovementStatus For(Component target)
        {
            if (target == null) return null;
            if (target.TryGetComponent(out MovementStatus status)) return status;
            return target.gameObject.AddComponent<MovementStatus>();
        }
    }
}
