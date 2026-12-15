using System.Collections.Generic;
using MageTower.Abilities;
using MageTower.Player;
using MageTower.Stats;
using UnityEngine;

namespace MageTower.Tests
{
    // Builds throwaway geometry and a mage with the same collider as the prefab, and
    // destroys all of it afterwards.
    public sealed class TestWorld
    {
        private readonly List<GameObject> objects = new List<GameObject>();

        public GameObject Block(Vector3 center, Vector3 size)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.transform.position = center;
            block.transform.localScale = size;
            objects.Add(block);
            return block;
        }

        public GameObject Ground() => Block(new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f));

        // Feet at the origin, facing +Z.
        public GameObject Mage(FakePlayerInput input = null)
        {
            var mage = new GameObject("Test mage");
            var controller = mage.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.35f;
            controller.skinWidth = 0.04f;

            // Mana before the blink: BlinkAbility looks it up in Awake.
            mage.AddComponent<Mana>();
            var motor = mage.AddComponent<MageMotor>();
            motor.SetInput(input ?? new FakePlayerInput());
            mage.AddComponent<BlinkAbility>();

            objects.Add(mage);
            Physics.SyncTransforms();
            return mage;
        }

        public void Track(GameObject go) => objects.Add(go);

        public void Dispose()
        {
            foreach (GameObject go in objects)
            {
                if (go != null) Object.Destroy(go);
            }
            objects.Clear();
        }
    }
}
