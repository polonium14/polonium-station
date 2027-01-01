using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Protects the mind of the mutated mob from the mutations of others.
/// </summary>
[RegisterComponent, Access(typeof(PsyResistMutationSystem))]
public sealed partial class PsyResistMutationComponent : Component;
