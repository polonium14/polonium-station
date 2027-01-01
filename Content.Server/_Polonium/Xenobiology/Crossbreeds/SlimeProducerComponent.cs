using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A crossbreed that turns a reagent into things over and over again.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SlimeProducerSystem))]
public sealed partial class SlimeProducerComponent : Component
{
    [DataField]
    public string Solution = "extract";

    [DataField]
    public ProtoId<ReagentPrototype> Reagent = "Plasma";

    /// <summary>
    /// How much of the reagent goes into one product.
    /// </summary>
    [DataField(required: true)]
    public FixedPoint2 Cost;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(5);

    [DataField(required: true)]
    public EntityTableSelector Table = default!;

    /// <summary>
    /// When the product that has already been paid for is ready.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? ReadyAt;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg");
}
