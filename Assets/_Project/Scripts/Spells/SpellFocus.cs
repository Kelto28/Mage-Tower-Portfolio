using System.Collections.Generic;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>
    /// Marks where the mage's spells come out (the staff gem). Put one on any held item; the
    /// <see cref="SpellCaster"/> above it uses the enabled focus with the highest priority, so a new
    /// staff only needs its own focus at the tip.
    /// </summary>
    public sealed class SpellFocus : MonoBehaviour
    {
        [Tooltip("When the mage holds several foci, the highest one is used (e.g. a picked-up staff over the default one).")]
        [SerializeField] private int priority;

        // Bumped whenever a focus appears, disappears or moves to another parent, so casters
        // only search their children again when something changed.
        internal static int Version { get; private set; }

        public int Priority => priority;
        public Vector3 Position => transform.position;

        public void SetPriority(int value)
        {
            priority = value;
            Version++;
        }

        public static SpellFocus PickBest(IReadOnlyList<SpellFocus> foci)
        {
            SpellFocus best = null;
            for (int i = 0; i < foci.Count; i++)
            {
                SpellFocus focus = foci[i];
                if (focus == null || !focus.enabled || !focus.gameObject.activeInHierarchy) continue;
                if (best == null || focus.priority > best.priority) best = focus;
            }
            return best;
        }

        private void OnEnable() => Version++;
        private void OnDisable() => Version++;
        private void OnTransformParentChanged() => Version++;
        private void OnValidate() => Version++;
    }
}
