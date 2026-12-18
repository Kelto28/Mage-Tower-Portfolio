using UnityEngine;

namespace MageTower.Input
{
    /// <summary>
    /// What gameplay reads from the player's controls. <see cref="PlayerInputReader"/> is the real
    /// implementation; tests or an AI-driven mage can provide their own.
    /// </summary>
    /// <remarks>
    /// The TryConsume methods return true if the button was pressed within the last
    /// <c>bufferTime</c> seconds, and clear the press so it only fires once.
    /// </remarks>
    public interface IPlayerInput
    {
        /// <summary>Movement, -1..1 per axis.</summary>
        Vector2 Move { get; }

        /// <summary>Mouse delta in pixels this frame; don't scale by deltaTime.</summary>
        Vector2 LookMouseDelta { get; }

        /// <summary>Right stick, -1..1; scale by speed and deltaTime.</summary>
        Vector2 LookStick { get; }

        bool JumpHeld { get; }
        bool CastHeld { get; }
        bool IsGameplayBlocked { get; }

        bool TryConsumeJump(float bufferTime);
        bool TryConsumeBlink(float bufferTime);
        bool TryConsumeCast(float bufferTime);

        /// <summary>Zero-based slot picked with the number keys.</summary>
        bool TryConsumeSpellSlot(out int slot);

        /// <summary>Slot steps from the d-pad (+1 next, -1 previous).</summary>
        int ConsumeSpellCycle();

        /// <summary>Open or cancel spell crafting.</summary>
        bool TryConsumeCraft(float bufferTime);

        /// <summary>
        /// Zero-based crafting component picked with the d-pad (left 0, up 1, right 2, down 3) or Y / Triangle (4).
        /// Number keys come through <see cref="TryConsumeSpellSlot"/>.
        /// </summary>
        bool TryConsumeComponentPick(out int index);
    }
}
