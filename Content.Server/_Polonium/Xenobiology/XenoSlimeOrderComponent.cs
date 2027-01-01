using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// This person told some slimes to attack, and the slimes wait to be shown whom.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(XenoSlimeBehaviorSystem))]
public sealed partial class XenoSlimeOrderComponent : Component
{
    [ViewVariables]
    public readonly HashSet<EntityUid> Slimes = new();

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ExpiresAt;
}
