using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// A slime is feeding on this creature.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(XenoSlimeLatchSystem))]
public sealed partial class XenoSlimeVictimComponent : Component
{
    [ViewVariables]
    public EntityUid Slime;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextFeed;
}
