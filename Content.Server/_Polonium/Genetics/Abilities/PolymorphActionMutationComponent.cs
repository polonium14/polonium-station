using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Polymorph;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation polymorphs the user for some time.
/// </summary>
[RegisterComponent, Access(typeof(PolymorphActionMutationSystem))]
public sealed partial class PolymorphActionMutationComponent : Component
{
    [DataField(required: true)]
    public ProtoId<PolymorphPrototype> Polymorph;

    /// <summary>
    /// Popup shown to everyone near the user.
    /// </summary>
    [DataField]
    public LocId? Popup;
}
