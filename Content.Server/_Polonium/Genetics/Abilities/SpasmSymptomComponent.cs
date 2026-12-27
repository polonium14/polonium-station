using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Makes the limbs of the mutated mob do random things when the symptom shows up.
/// </summary>
[RegisterComponent, Access(typeof(SpasmSymptomSystem))]
public sealed partial class SpasmSymptomComponent : Component
{
    /// <summary>
    /// How hard the mob is thrown when its legs spasm.
    /// </summary>
    [DataField]
    public float JumpSpeed = 3f;

    /// <summary>
    /// How hard the held item is thrown when an arm spasms.
    /// </summary>
    [DataField]
    public float ThrowSpeed = 6f;

    /// <summary>
    /// Range for hitting a random mob nearby.
    /// </summary>
    [DataField]
    public float AttackRange = 1.5f;
}
