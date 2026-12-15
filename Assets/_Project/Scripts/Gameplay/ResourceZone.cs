using System.Collections.Generic;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Gameplay
{
    // Test trigger: damages, heals, or gives/drains mana every tickInterval while you're inside.
    [RequireComponent(typeof(Collider))]
    public sealed class ResourceZone : MonoBehaviour
    {
        public enum ZoneEffect
        {
            Damage,
            Heal,
            RestoreMana,
            DrainMana
        }

        [SerializeField] private ZoneEffect effect = ZoneEffect.Damage;
        [Tooltip("Amount applied on each tick.")]
        [SerializeField] private float amountPerTick = 10f;
        [Tooltip("Seconds between ticks.")]
        [SerializeField] private float tickInterval = 0.5f;
        [Tooltip("Apply one tick right on entering.")]
        [SerializeField] private bool tickOnEnter = true;

        private readonly Dictionary<GameObject, float> occupants = new Dictionary<GameObject, float>();
        private readonly List<GameObject> toRemove = new List<GameObject>();

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            GameObject root = ResolveTarget(other);
            if (root == null || occupants.ContainsKey(root)) return;

            occupants[root] = tickOnEnter ? 0f : tickInterval;
        }

        private void OnTriggerExit(Collider other)
        {
            GameObject root = ResolveTarget(other);
            if (root != null) occupants.Remove(root);
        }

        private void Update()
        {
            if (occupants.Count == 0) return;

            toRemove.Clear();
            var keys = new List<GameObject>(occupants.Keys);
            foreach (GameObject root in keys)
            {
                if (root == null || !root.activeInHierarchy)
                {
                    toRemove.Add(root);
                    continue;
                }

                float timer = occupants[root] - Time.deltaTime;
                if (timer <= 0f)
                {
                    Apply(root);
                    timer += tickInterval;
                }
                occupants[root] = timer;
            }

            foreach (GameObject root in toRemove) occupants.Remove(root);
        }

        private void Apply(GameObject root)
        {
            switch (effect)
            {
                case ZoneEffect.Damage:
                    if (root.TryGetComponent(out IDamageable damageable)) damageable.TakeDamage(amountPerTick);
                    break;
                case ZoneEffect.Heal:
                    if (root.TryGetComponent(out IHealable healable)) healable.Heal(amountPerTick);
                    break;
                case ZoneEffect.RestoreMana:
                    if (root.TryGetComponent(out Mana mana)) mana.Add(amountPerTick);
                    break;
                case ZoneEffect.DrainMana:
                    if (root.TryGetComponent(out Mana drainTarget)) drainTarget.Remove(amountPerTick);
                    break;
            }
        }

        private static GameObject ResolveTarget(Collider other)
        {
            // Health/Mana usually live on the root, not on the collider that enters.
            if (other.GetComponentInParent<IDamageable>() is Component damageable) return damageable.gameObject;
            var mana = other.GetComponentInParent<Mana>();
            return mana != null ? mana.gameObject : null;
        }
    }
}
