using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Turns the mutated mob into a hulk: its skin changes color and it calms down when badly hurt.
/// The strength itself comes from other components of the mutation.
/// </summary>
[RegisterComponent, Access(typeof(HulkMutationSystem))]
public sealed partial class HulkMutationComponent : Component
{
    [DataField]
    public Color SkinColor = Color.FromHex("#5EA83C");

    /// <summary>
    /// The skin color from before the mutation.
    /// </summary>
    [DataField]
    public Color? OldSkinColor;
}
