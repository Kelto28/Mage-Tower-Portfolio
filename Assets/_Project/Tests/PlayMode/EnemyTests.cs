using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MageTower.Enemies;
using MageTower.Player;
using MageTower.Spells;
using MageTower.Stats;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MageTower.Tests
{
    public class EnemyTests
    {
        private TestWorld world;
        private readonly List<Object> assets = new List<Object>();
        private SpellDefinition missile;
        private DamageEffect damage;

        [SetUp]
        public void SetUp()
        {
            world = new TestWorld();
            world.Ground();

            var delivery = ScriptableObject.CreateInstance<ProjectileDelivery>();
            damage = ScriptableObject.CreateInstance<DamageEffect>();
            missile = ScriptableObject.CreateInstance<SpellDefinition>();
            // The spell assets have no runtime setters: they're authored in the Inspector.
            SetField(missile, "delivery", delivery);
            SetField(missile, "effects", new List<SpellEffect> { damage });
            assets.Add(delivery);
            assets.Add(damage);
            assets.Add(missile);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            world.Dispose();
            foreach (Object asset in assets) Object.Destroy(asset);
            assets.Clear();
        }

        [UnityTest]
        public IEnumerator Turret_WarnsThenHitsThePlayer()
        {
            Health player = Player(new Vector3(0f, 0f, 8f));
            Enemy turret = Turret(Vector3.zero);
            bool warned = false;
            turret.Brain.WindupStarted += () => warned = true;

            yield return WaitUntilDamaged(player, 3f);

            Assert.That(warned, Is.True, "The turret fired without warning first.");
            Assert.That(player.Current, Is.EqualTo(player.Max - damage.Damage).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator EnemyShots_PassThroughAllies()
        {
            Health player = Player(new Vector3(0f, 0f, 10f));
            Turret(Vector3.zero);

            // Another enemy standing right in the line of fire.
            GameObject ally = world.Block(new Vector3(0f, 1.2f, 5f), new Vector3(1f, 2.4f, 1f));
            ally.AddComponent<Allegiance>().SetTeam(Team.Enemy);
            Health allyHealth = ally.AddComponent<Health>();
            allyHealth.SetMax(100f, keepRatio: false);
            allyHealth.SetCurrent(100f);

            yield return WaitUntilDamaged(player, 3f);

            Assert.That(player.Current, Is.LessThan(player.Max), "The shot never reached the player.");
            Assert.That(allyHealth.Current, Is.EqualTo(100f), "The shot hurt another enemy.");
        }

        [UnityTest]
        public IEnumerator Turret_DoesNotShootThroughWalls()
        {
            Health player = Player(new Vector3(0f, 0f, 8f));
            world.Block(new Vector3(0f, 2f, 4f), new Vector3(6f, 4f, 0.5f));
            Physics.SyncTransforms();
            Enemy turret = Turret(Vector3.zero);
            bool warned = false;
            turret.Brain.WindupStarted += () => warned = true;

            yield return new WaitForSeconds(1.5f);

            Assert.That(warned, Is.False, "It started a shot without line of sight.");
            Assert.That(player.Current, Is.EqualTo(player.Max));
        }

        [UnityTest]
        public IEnumerator DeadEnemy_StopsFiring_AndRaisesDied()
        {
            Player(new Vector3(0f, 0f, 8f));
            Enemy turret = Turret(Vector3.zero);
            int died = 0, shots = 0;
            turret.Died += _ => died++;
            turret.Fired += _ => shots++;

            yield return null;
            turret.Health.Kill();
            yield return new WaitForSeconds(1.5f);

            Assert.That(died, Is.EqualTo(1));
            Assert.That(shots, Is.Zero);
            Assert.That(turret.State, Is.EqualTo(EnemyState.Dead));
        }

        private IEnumerator WaitUntilDamaged(Health health, float timeout)
        {
            float end = Time.time + timeout;
            while (health.Current >= health.Max && Time.time < end) yield return null;
        }

        private Health Player(Vector3 position)
        {
            var player = new GameObject("Test player") { tag = PlayerLocator.PlayerTag };
            player.transform.position = position;
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            var health = player.AddComponent<Health>();
            health.SetMax(100f, keepRatio: false);
            health.SetCurrent(100f);
            world.Track(player);
            PlayerLocator.Register(player);
            Physics.SyncTransforms();
            return health;
        }

        // Stationary enemy (no NavMeshAgent), perfect aim, fires the test missile.
        private Enemy Turret(Vector3 position)
        {
            var go = new GameObject("Test turret");
            go.SetActive(false);
            go.transform.position = position;
            go.AddComponent<BoxCollider>().center = new Vector3(0f, 1f, 0f);
            go.AddComponent<Health>();
            go.AddComponent<Allegiance>().SetTeam(Team.Enemy);
            // Like the staff gem: above the ground and just in front of its own collider.
            var origin = new GameObject("Cast origin").transform;
            origin.SetParent(go.transform, false);
            origin.localPosition = new Vector3(0f, 1.2f, 0.6f);
            var caster = go.AddComponent<EnemySpellCaster>();
            caster.SetSpell(missile);
            SetField(caster, "castOrigin", origin);
            SetField(caster, "inaccuracy", 0f);
            SetField(caster, "leadFactor", 0f);
            var enemy = go.AddComponent<Enemy>();
            SetField(enemy, "corpseLifetime", 0f);
            world.Track(go);

            go.SetActive(true);
            Physics.SyncTransforms();
            return enemy;
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, $"{target.GetType().Name} has no field '{name}'.");
            field.SetValue(target, value);
        }
    }
}
