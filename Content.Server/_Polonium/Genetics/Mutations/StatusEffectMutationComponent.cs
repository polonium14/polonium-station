using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Mutations;

/// <summary>
/// Gives the mutated mob permanent status effects until the mutation is removed.
/// The status effects should not be used by anything else, so removing the mutation doesn't end somebody else's effect.
/// </summary>
[RegisterComponent, Access(typeof(StatusEffectMutationSystem))]
public sealed partial class StatusEffectMutationComponent : Component
{
    [DataField(required: true)]
    public List<EntProtoId<StatusEffectComponent>> Effects = new();
}
