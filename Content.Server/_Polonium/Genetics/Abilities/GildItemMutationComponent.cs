using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation covers an item with gold. It's only for looks.
/// </summary>
[RegisterComponent, Access(typeof(GildItemMutationSystem))]
public sealed partial class GildItemMutationComponent : Component
{
    /// <summary>
    /// Chance to cover the user instead.
    /// </summary>
    [DataField]
    public float MisfireChance = 0.15f;
}
