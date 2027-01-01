using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation spawns something at the target position.
/// </summary>
[RegisterComponent, Access(typeof(SpawnAtMutationSystem))]
public sealed partial class SpawnAtMutationComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Proto;
}
