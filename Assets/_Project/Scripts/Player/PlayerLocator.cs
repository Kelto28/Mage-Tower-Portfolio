using UnityEngine;

namespace MageTower.Player
{
    /// <summary>
    /// The one place to find the player. <c>LevelSetup</c> registers the mage when the scene
    /// starts; until then (or in scenes without one) it falls back to the <c>Player</c> tag, so
    /// prefabs dropped into any scene still find each other without references.
    /// </summary>
    public static class PlayerLocator
    {
        public const string PlayerTag = "Player";

        private static GameObject current;

        public static GameObject Current
        {
            get
            {
                if (current == null) current = GameObject.FindGameObjectWithTag(PlayerTag);
                return current;
            }
        }

        public static void Register(GameObject player) => current = player;

        public static void Unregister(GameObject player)
        {
            if (current == player) current = null;
        }

        public static bool TryGet<T>(out T component)
        {
            component = default;
            GameObject player = Current;
            return player != null && player.TryGetComponent(out component);
        }

        // With domain reload off, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => current = null;
    }
}
