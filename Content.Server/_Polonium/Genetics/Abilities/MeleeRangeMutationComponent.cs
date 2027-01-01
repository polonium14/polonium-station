using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Changes how far the mutated mob can reach with bare hands.
/// </summary>
[RegisterComponent, Access(typeof(MeleeRangeMutationSystem))]
public sealed partial class MeleeRangeMutationComponent : Component
{
    [DataField]
    public float Bonus = 1f;
}
