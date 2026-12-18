using UnityEngine;

namespace MageTower.Stats
{
    public enum Team
    {
        /// <summary>Hurts and is hurt by everyone (training dummies, crates).</summary>
        Neutral,
        Player,
        Enemy
    }

    /// <summary>
    /// Which side an object is on. Spells never damage or collide with allies of their caster,
    /// so enemies don't shoot each other. Objects without one are <see cref="Team.Neutral"/>,
    /// except the player (found by tag), so the mage prefab needs no extra component.
    /// </summary>
    public sealed class Allegiance : MonoBehaviour
    {
        [Tooltip("Side this object (and its children) is on.")]
        [SerializeField] private Team team = Team.Enemy;

        public Team Team => team;

        public void SetTeam(Team value) => team = value;

        public static Team Of(Transform target)
        {
            if (target == null) return Team.Neutral;
            var allegiance = target.GetComponentInParent<Allegiance>();
            if (allegiance != null) return allegiance.team;
            return target.root.CompareTag("Player") ? Team.Player : Team.Neutral;
        }

        // Neutral objects are nobody's ally, not even each other's.
        public static bool AreAllies(Transform a, Transform b)
        {
            if (a == null || b == null) return false;
            Team team = Of(a);
            return team != Team.Neutral && team == Of(b);
        }
    }
}
