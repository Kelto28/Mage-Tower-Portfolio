namespace MageTower.Input
{
    // Kept apart from IPlayerInput so the shield can be added (or driven by tests and AI) without
    // every input implementation having to know about it.
    public interface IShieldInput
    {
        bool ShieldHeld { get; }
    }
}
