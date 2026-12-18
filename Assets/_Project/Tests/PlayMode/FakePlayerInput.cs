using MageTower.Input;
using UnityEngine;

namespace MageTower.Tests
{
    // Scripted controls for tests. A press stays queued until something consumes it.
    public sealed class FakePlayerInput : IPlayerInput
    {
        public Vector2 Move { get; set; }
        public Vector2 LookMouseDelta { get; set; }
        public Vector2 LookStick { get; set; }
        public bool JumpHeld { get; set; }
        public bool CastHeld { get; set; }
        public bool IsGameplayBlocked { get; set; }

        public bool JumpPressed { get; set; }
        public bool BlinkPressed { get; set; }
        public bool CastPressed { get; set; }

        public bool TryConsumeJump(float bufferTime)
        {
            bool pressed = JumpPressed;
            JumpPressed = false;
            return pressed;
        }

        public bool TryConsumeBlink(float bufferTime)
        {
            bool pressed = BlinkPressed;
            BlinkPressed = false;
            return pressed;
        }

        public bool TryConsumeCast(float bufferTime)
        {
            bool pressed = CastPressed;
            CastPressed = false;
            return pressed;
        }

        public bool TryConsumeSpellSlot(out int slot)
        {
            slot = -1;
            return false;
        }

        public int ConsumeSpellCycle() => 0;

        public bool TryConsumeCraft(float bufferTime) => false;

        public bool TryConsumeComponentPick(out int index)
        {
            index = -1;
            return false;
        }
    }
}
