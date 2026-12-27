using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Content.Shared.EntityEffects;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A crossbreed that is used up by pressing it against a living creature.
/// </summary>
[RegisterComponent, Access(typeof(SlimeAppliedCrossSystem))]
public sealed partial class SlimeAppliedCrossComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Applied to the creature.
    /// </summary>
    [DataField]
    public EntityEffect[] Effects = [];

    /// <summary>
    /// The extra effects of one particular breed, applied to the creature after the others.
    /// </summary>
    [DataField]
    public EntityEffect[] BreedEffects = [];

    /// <summary>
    /// Applied to whoever uses the crossbreed.
    /// </summary>
    [DataField]
    public EntityEffect[] UserEffects = [];

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg");
}

/// <summary>
/// A crossbreed that changes a slime for good.
/// </summary>
[RegisterComponent, Access(typeof(SlimeAppliedCrossSystem))]
public sealed partial class SlimeTransformativeComponent : Component
{
    /// <summary>
    /// The trait that the slime gets and passes on.
    /// </summary>
    [DataField]
    public ProtoId<SlimeTraitPrototype>? Trait;

    /// <summary>
    /// Applied to the slime once and never passed on.
    /// </summary>
    [DataField]
    public EntityEffect[] Effects = [];
}
