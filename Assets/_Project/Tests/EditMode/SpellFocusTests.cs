using System.Collections.Generic;
using MageTower.Spells;
using NUnit.Framework;
using UnityEngine;

namespace MageTower.Tests
{
    public class SpellFocusTests
    {
        private readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in created) Object.DestroyImmediate(go);
            created.Clear();
        }

        private SpellFocus MakeFocus(int priority, Transform parent = null)
        {
            var go = new GameObject("Focus");
            created.Add(go);
            if (parent != null) go.transform.SetParent(parent, false);
            var focus = go.AddComponent<SpellFocus>();
            focus.SetPriority(priority);
            return focus;
        }

        [Test]
        public void PickBest_TakesTheHighestPriority()
        {
            SpellFocus low = MakeFocus(0);
            SpellFocus high = MakeFocus(5);

            Assert.That(SpellFocus.PickBest(new[] { low, high }), Is.SameAs(high));
        }

        [Test]
        public void PickBest_SkipsDisabledAndInactiveFoci()
        {
            SpellFocus usable = MakeFocus(0);
            SpellFocus disabled = MakeFocus(5);
            disabled.enabled = false;
            SpellFocus inactive = MakeFocus(9);
            inactive.gameObject.SetActive(false);

            Assert.That(SpellFocus.PickBest(new[] { disabled, inactive, usable }), Is.SameAs(usable));
            Assert.That(SpellFocus.PickBest(new SpellFocus[0]), Is.Null);
        }

        [Test]
        public void Caster_UsesTheFocusInItsChildren()
        {
            var mage = new GameObject("Mage");
            created.Add(mage);
            var caster = mage.AddComponent<SpellCaster>();
            var staff = new GameObject("Staff");
            created.Add(staff);
            staff.transform.SetParent(mage.transform, false);
            SpellFocus gem = MakeFocus(0, staff.transform);

            Assert.That(caster.ActiveFocus, Is.SameAs(gem));
        }
    }
}
