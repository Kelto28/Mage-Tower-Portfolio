namespace MageTower.Stats
{
    // Carried with every hit so enemies and the environment can react to it later (resistances,
    // burning grass...). Nothing reacts to it yet.
    public enum DamageType
    {
        None,
        Fire,
        Wind,
        Arcane,
        Ice,
        Earth
    }
}
