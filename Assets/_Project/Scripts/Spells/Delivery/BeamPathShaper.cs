using System.Collections.Generic;
using UnityEngine;

namespace MageTower.Spells
{
    /// <summary>
    /// Decides the shape of a beam: the centre line it follows before collisions are checked.
    /// <see cref="BeamDelivery"/> sweeps a sphere along each segment of this line, so any shape
    /// (straight, curved, homing, zig-zag...) gets the same width, piercing and blocking rules.
    ///
    /// With no shaper the beam is a straight line. To add a new shape, inherit from this class,
    /// give it a CreateAssetMenu and assign the asset to the beam delivery.
    /// </summary>
    public abstract class BeamPathShaper : ScriptableObject
    {
        /// <summary>
        /// Fills <paramref name="points"/> (already cleared) with the beam's centre line.
        /// The first point must be <c>context.Origin</c>; the total length should be about
        /// <paramref name="range"/>. Called every frame while a beam is channelled.
        /// </summary>
        public abstract void BuildPath(in SpellCastContext context, float range, List<Vector3> points);

        /// <summary>Helper: straight line from the origin along the aim direction.</summary>
        public static void BuildStraight(in SpellCastContext context, float range, List<Vector3> points)
        {
            points.Add(context.Origin);
            points.Add(context.Origin + context.Direction * range);
        }
    }
}
