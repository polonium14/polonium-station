using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// An extract that slowly gets its uses back, as long as it has at least one left.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SlimeReusableExtractSystem))]
public sealed partial class SlimeRecurringExtractComponent : Component
{
    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(30);

    [DataField]
    public int MaxUses = 5;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUse;
}

/// <summary>
/// An extract that reacts without any reagents.
/// </summary>
[RegisterComponent, Access(typeof(SlimeReusableExtractSystem))]
public sealed partial class SlimeSelfSustainingExtractComponent : Component;
