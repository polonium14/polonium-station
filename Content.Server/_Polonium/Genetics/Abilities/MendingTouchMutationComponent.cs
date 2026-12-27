using Content.Shared.FixedPoint;
using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Audio;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation moves some damage from the target to the user.
/// </summary>
[RegisterComponent, Access(typeof(MendingTouchMutationSystem))]
public sealed partial class MendingTouchMutationComponent : Component
{
    /// <summary>
    /// How much damage can be healed with one touch.
    /// </summary>
    [DataField]
    public FixedPoint2 Amount = 25;

    /// <summary>
    /// The part of the healed damage that the user takes.
    /// </summary>
    [DataField]
    public float TakenPart = 0.6f;

    [DataField]
    public SoundSpecifier? Sound;
}
