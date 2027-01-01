using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared._Polonium.Genetics;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation copies the name and look of somebody else, or gives the original one back when used on oneself.
/// </summary>
[RegisterComponent, Access(typeof(MimicryMutationSystem))]
public sealed partial class MimicryMutationComponent : Component
{
    /// <summary>
    /// How the user looked before copying anyone.
    /// </summary>
    [DataField]
    public UniqueEnzymes? Original;
}
