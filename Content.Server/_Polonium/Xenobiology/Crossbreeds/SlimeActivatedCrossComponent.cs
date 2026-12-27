using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A crossbreed that works once, when somebody squeezes it with enough of a reagent inside.
/// </summary>
[RegisterComponent, Access(typeof(SlimeActivatedCrossSystem))]
public sealed partial class SlimeActivatedCrossComponent : Component
{
    [DataField]
    public string Solution = "extract";

    [DataField]
    public ProtoId<ReagentPrototype> Reagent = "Plasma";

    [DataField]
    public FixedPoint2 Amount = 10;

    /// <summary>
    /// The time between squeezing and the effects.
    /// </summary>
    [DataField]
    public TimeSpan Delay;

    /// <summary>
    /// How many slimes the effects make. It does not work without room for them.
    /// </summary>
    [DataField]
    public int Slimes;

    /// <summary>
    /// Applied to the crossbreed itself.
    /// </summary>
    [DataField]
    public EntityEffect[] Effects = [];

    /// <summary>
    /// Applied to whoever squeezed it.
    /// </summary>
    [DataField]
    public EntityEffect[] UserEffects = [];

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Effects/Chemistry/bubbles.ogg");
}

/// <summary>
/// The crossbreed has been squeezed and is about to work.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SlimeActivatedCrossSystem))]
public sealed partial class SlimeActivatingCrossComponent : Component
{
    [ViewVariables]
    public EntityUid User;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndsAt;
}
