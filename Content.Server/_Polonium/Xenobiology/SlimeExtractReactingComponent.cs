using Content.Shared._Polonium.Xenobiology;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// This extract has used up the reagents and is about to show what it can do.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SlimeExtractSystem))]
public sealed partial class SlimeExtractReactingComponent : Component
{
    [DataField]
    public ProtoId<SlimeReactionPrototype> Reaction;

    /// <summary>
    /// How many helpings of reagents the reaction has used up.
    /// </summary>
    [DataField]
    public float Helpings = 1f;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndsAt;
}
